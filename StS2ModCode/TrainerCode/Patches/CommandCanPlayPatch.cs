using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using TrainerMod.Content.Cards;
using TrainerMod.Systems;

namespace TrainerMod.Patches;

// 单机 AnyAlly 也可以指定野兽。全局 CanPlay 仍然反映普通出牌的限制。
[HarmonyPatch]
internal static class CommandCanPlayPatch
{
    internal static MethodInfo TargetMethod() =>
        AccessTools.Method(typeof(CardModel), nameof(CardModel.CanPlay),
            [typeof(UnplayableReason).MakeByRefType(), typeof(AbstractModel).MakeByRefType()]);

    private static void Postfix(CardModel __instance, ref UnplayableReason reason, ref bool __result)
    {
        if (!TrainerCard.CanTargetBeasts(__instance)) return;
        if (!reason.HasFlag(UnplayableReason.NoLivingAllies)) return;

        reason &= ~UnplayableReason.NoLivingAllies;
        __result = reason == UnplayableReason.None;
    }

    internal static bool AllowsDelivery(CardModel card, UnplayableReason reason, Creature? target) =>
        reason == UnplayableReason.BlockedByHook && card is TrainerCommandCard { CanTargetOwnBeast: true } &&
        BeastCommands.IsOwnedBeast(target, card.Owner);

    internal static bool CanStart(CardModel card, out UnplayableReason reason, out AbstractModel? preventer)
    {
        if (card.CanPlay(out reason, out preventer)) return true;
        if (reason != UnplayableReason.BlockedByHook || card is not TrainerCommandCard { CanTargetOwnBeast: true } ||
            BeastCommands.GetBeasts(card.Owner).Count == 0) return false;
        reason = UnplayableReason.None;
        preventer = null;
        return true;
    }
}

// 手牌的普通边框与起拖条件一致。保留原生红/金高亮和真正出牌时的限制。
[HarmonyPatch(typeof(NHandCardHolder), nameof(NHandCardHolder.UpdateCard))]
internal static class CommandHandHighlightPatch
{
    internal static bool CanHighlight(CardModel card) => CommandCanPlayPatch.CanStart(card, out _, out _);

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var canPlay = AccessTools.Method(typeof(CardModel), nameof(CardModel.CanPlay), Type.EmptyTypes);
        var highlight = AccessTools.Method(typeof(CommandHandHighlightPatch), nameof(CanHighlight));
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(canPlay))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = highlight;
                replaced++;
            }
            yield return instruction;
        }
        if (replaced != 1) throw new InvalidOperationException($"Unexpected hand CanPlay calls: {replaced}");
    }
}

// 拖牌时尚无目标，只允许开始选择。松手和联机队列执行时必须分别核对目标。
[HarmonyPatch]
internal static class CommandManualCheckPatch
{
    private static MethodBase MouseStart => AccessTools.AsyncMoveNext(AccessTools.Method(typeof(NMouseCardPlay), "StartAsync"));
    private static IEnumerable<MethodBase> TargetMethods() =>
        [MouseStart, AccessTools.Method(typeof(NControllerCardPlay), "Start")];

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(CommandCanPlayPatch.TargetMethod()))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(CommandCanPlayPatch), nameof(CommandCanPlayPatch.CanStart));
                replaced++;
            }
            yield return instruction;
        }
        if (replaced != 1) throw new InvalidOperationException($"Unexpected drag CanPlay calls: {replaced}");
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.CanPlayTargeting))]
internal static class CommandTargetCheckPatch
{
    private static bool Prefix(CardModel __instance, Creature? target, ref bool __result)
    {
        if (__instance is not TrainerCommandCard { CanTargetOwnBeast: true } card) return true;
        if (!BeastCommands.IsOwnedBeast(target, card.Owner)) return true;

        __result = card.IsValidTarget(target) && (card.CanPlay(out var reason, out _) ||
            CommandCanPlayPatch.AllowsDelivery(card, reason, target));
        return false;
    }
}
