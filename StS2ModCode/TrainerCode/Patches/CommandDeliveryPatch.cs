using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using TrainerMod.Content.Cards;
using TrainerMod.Systems;

namespace TrainerMod.Patches;

// TryPlayCard 对自身和群体牌调用 TryManualPlay(null)。在同一个方法栈帧中
// 保存确认的目标，给校验和两个提交分支共用，不依赖 TryManualPlay 是否被内联。
[HarmonyPatch(typeof(NCardPlay), "TryPlayCard", typeof(Creature))]
internal static class CommandSubmissionPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var validate = AccessTools.Method(typeof(CardModel), nameof(CardModel.CanPlayTargeting), [typeof(Creature)]);
        var submit = AccessTools.Method(typeof(CardModel), nameof(CardModel.TryManualPlay), [typeof(Creature)]);
        var slot = generator.DeclareLocal(typeof(Creature));
        int checks = 0, submits = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(validate))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                yield return new CodeInstruction(OpCodes.Ldloca, slot);
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(CommandSubmissionPatch), nameof(Validate));
                checks++;
            }
            else if (instruction.Calls(submit))
            {
                yield return new CodeInstruction(OpCodes.Ldloc, slot).MoveLabelsFrom(instruction);
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(CommandSubmissionPatch), nameof(Submit));
                submits++;
            }
            yield return instruction;
        }
        if (checks != 1 || submits != 2)
            throw new System.InvalidOperationException($"Unexpected TryPlayCard shape: checks={checks} submits={submits}");
    }

    private static bool Validate(CardModel card, Creature? target, NCardPlay play, out Creature? slot)
    {
        slot = null;
        if (target == null && play is NMouseCardPlay mouse && TrainerCommandCard.UsesSlotDrop(card)
            && !CommandTargeting.TryFinish(mouse, card, out slot))
            return false;

        var selected = slot ?? target;
        if (card is TrainerCommandCard { CanTargetOwnBeast: true } &&
            (slot != null || BeastCommands.IsOwnedBeast(selected, card.Owner)))
        {
            // 已选中的野兽失效时取消本次操作，不能降级为普通打出。
            var issue = BeastCommands.DeliveryIssue(card.Owner, selected);
            if (issue != null || selected?.CombatId == null)
            {
                CommandDiagnostics.Trace(card, $"reject before-payment {issue ?? "missing-id"}", selected, warning: true);
                return false;
            }
        }
        return card.CanPlayTargeting(selected);
    }

    private static bool Submit(CardModel card, Creature? nativeTarget, Creature? slot)
    {
        var target = slot ?? nativeTarget;
        bool accepted = card.TryManualPlay(target);
        if (card is TrainerCommandCard)
            CommandDiagnostics.Trace(card, $"manual accepted={accepted}", target, warning: !accepted);
        return accepted;
    }
}

// 队列只看同步的目标 ID，不读本机 UI。扣费前校验与扣费后分流同时安装。
[HarmonyPatch]
internal static class CommandQueueDeliveryPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.AsyncMoveNext(AccessTools.Method(typeof(PlayCardAction), "ExecuteAction"));

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var wrapper = AccessTools.Method(typeof(CardModel), nameof(CardModel.OnPlayWrapper),
            [typeof(PlayerChoiceContext), typeof(Creature), typeof(bool), typeof(ResourceInfo), typeof(bool)]);
        var action = AccessTools.Field(original.DeclaringType, "<>4__this")
            ?? throw new System.MissingFieldException("PlayCardAction state machine");
        int checks = 0, calls = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(CommandCanPlayPatch.TargetMethod()))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                yield return new CodeInstruction(OpCodes.Ldfld, action);
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(CommandQueueDeliveryPatch), nameof(CanExecute));
                checks++;
            }
            else if (instruction.Calls(wrapper))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(CommandQueueDeliveryPatch), nameof(Route));
                calls++;
            }
            yield return instruction;
        }
        if (checks != 1 || calls != 1)
            throw new System.InvalidOperationException($"Unexpected PlayCardAction shape: checks={checks} plays={calls}");
    }

    private static bool CanExecute(CardModel card, out UnplayableReason reason, out AbstractModel? preventer,
        PlayCardAction action)
    {
        bool playable = card.CanPlay(out reason, out preventer);
        if (card is not TrainerCommandCard { CanTargetOwnBeast: true } || action.TargetId == null) return playable;
        var target = action.Target;
        if (target == null || (TrainerCommandCard.UsesSlotDrop(card) && !BeastCommands.IsOwnedBeast(target, card.Owner)))
        {
            CommandDiagnostics.Trace(card, "reject stale target", target, warning: true);
            return false;
        }
        if (playable) return true;
        if (!CommandCanPlayPatch.AllowsDelivery(card, reason, target)) return false;
        reason = UnplayableReason.None;
        preventer = null;
        return true;
    }

    private static Task Route(CardModel card, PlayerChoiceContext context, Creature? target,
        bool auto, ResourceInfo resources, bool skipVisuals)
    {
        if (!auto && card is TrainerCommandCard { CanTargetOwnBeast: true } command)
        {
            // 扣费钩子可能已移除野兽或原始形态。仍按交付处理，让 Deliver 负责退款。
            if (target != null && (TrainerCommandCard.UsesSlotDrop(card) ||
                target.Side == card.Owner.Creature.Side &&
                (BeastCommands.AsBeast(target) != null || target == card.Owner.Creature)))
            {
                CommandDiagnostics.Trace(command, $"route=queue paid={resources.EnergySpent}", target);
                return DeliverAsync(context, command, target, resources);
            }
            CommandDiagnostics.Trace(command, "execute direct", target);
        }
        return card.OnPlayWrapper(context, target, auto, resources, skipVisuals);
    }

    internal static async Task DeliverAsync(PlayerChoiceContext context, TrainerCommandCard card, Creature beast, ResourceInfo resources)
    {
        context.PushModel(card);
        try
        {
            await CombatManager.Instance.WaitForUnpause();
            CommandDiagnostics.Trace(card, "execute delivery", beast);
            var owner = card.Owner;
            var combatId = CombatManager.Instance.CurrentCombatId;
            await BeastCommands.Deliver(context, owner, beast, card, resources.EnergySpent, resources.StarsSpent, manual: true);
            // 施加绕过 OnPlayWrapper，等替换回手和本能结算后再做原版空手检查。
            if (owner.PlayerCombatState?.Hand.Cards.Count == 0 && owner.Creature.IsAlive)
                await CombatManager.Instance.CheckForEmptyHand(combatId, context, owner);
        }
        catch (System.Exception ex)
        {
            CommandDiagnostics.Trace(card, $"delivery error={ex.GetType().Name}", beast, warning: true);
            throw;
        }
        finally
        {
            context.PopModel(card);
        }
    }
}
