using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using TrainerMod.Content.Cards;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Piles;
using TrainerMod.Content.Powers;
using TrainerMod.Localization;
using TrainerMod.UI;

namespace TrainerMod.Systems;

/// <summary>
/// 野兽与指令的全部游戏逻辑入口（唤醒 / 归属查询 / 交付 / 执行 / 回手）。
///
/// ## 联机纪律（改这里之前先读）
///  · 所有会改变状态的调用**只能**来自确定性逻辑：`OnPlay`、`MonsterModel` 的回合钩子、
///    以及 `CardSelectCmd` 这类走 `PlayerChoiceSynchronizer` 的同步选择。
///  · 搬牌一律 `await CardPileCmd.Add(...)`；**禁止**用 Godot 补间/计时器驱动搬牌
///    （补间按本机帧时间推进，两端会分叉 —— 旧实现就是这样）。
///  · **禁止** `ApplyInternal` 之类只在本机生效的写入。
/// </summary>
public static class BeastCommands
{
    /// <summary>取野兽身上的指令栏载体（没有就是 null）。</summary>
    public static BeastCommandPower? GetCommandPower(Creature? beast)
    {
        return beast?.Powers.OfType<BeastCommandPower>().FirstOrDefault(p => !p.Inherited);
    }

    /// <summary>把生物解析成野兽模型。**所有地方都走这个入口**，将来角色自己也有指令栏时只改这里。</summary>
    public static BeastModel? AsBeast(Creature? creature)
    {
        return creature?.Monster as BeastModel;
    }

    public static bool IsOwnedBeast(Creature? creature, Player? owner)
    {
        return creature != null && owner != null && creature.IsAlive
            && ((AsBeast(creature) != null && creature.PetOwner == owner)
                || (creature == owner.Creature && GetCommandPower(creature) is PrimalFormPower));
    }

    /// <summary>某位玩家场上所有活着的野兽（按 Allies 顺序，确定性）。</summary>
    public static IReadOnlyList<Creature> GetBeasts(Player owner)
    {
        var combatState = owner?.Creature?.CombatState;
        if (combatState == null) return Array.Empty<Creature>();
        return combatState.Allies
            .Where(c => IsOwnedBeast(c, owner)).OrderBy(c => c == owner!.Creature)
            .ToList();
    }

    /// <summary>
    /// 唤醒：**没有同种野兽时**召唤一只（设计稿）。已存在同种且活着则直接返回它。
    /// 召唤后立刻挂上指令栏 power（栏位状态就存在这个 power 里）。
    /// </summary>
    public static async Task<Creature?> Awaken<T>(PlayerChoiceContext choiceContext, Player owner) where T : BeastModel
    {
        var combatState = owner?.Creature?.CombatState;
        if (owner == null || combatState == null) return null;

        var existing = combatState.Allies.FirstOrDefault(c => c != null && c.IsAlive && c.Monster is T && c.PetOwner == owner);
        if (existing != null) return existing;

        try
        {
            //纯表现；战斗刚开始时角色节点可能还没建好，失败不该影响召唤。
            await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character?.CastAnimDelay ?? 0.4f);
        }
        catch
        {
            // 忽略。
        }

        Creature pet = await PlayerCmd.AddPet<T>(owner);
        if (pet.Monster is BeastModel beast)
        {
            //挂该野兽**自己的**状态 power（狼/鹰/熊各一种，描述取自设计稿）。
            await PowerCmd.Apply(choiceContext, beast.CreateCommandPower(), pet, 1m, null, null, silent: true);
        }
        CommandSlotBar.Refresh(pet);
        return pet;
    }

    internal static string? DeliveryIssue(Player owner, Creature? beast)
    {
        if (!IsOwnedBeast(beast, owner) || beast!.CombatState != owner.Creature.CombatState) return "invalid-beast";
        if (GetCommandPower(beast) is not { SlotCount: > 0 } power || power.Owner != beast) return "no-slot";
        return CommandPile.Resolve(owner) == null ? "missing-command-pile" : null;
    }

    // 仅处理未提交的交付。直接退回本次实付资源，避免获得能量的钩子再次修改退款。
    private static async Task Refund(Player owner, Creature beast, TrainerCommandCard card, int spent, int stars)
    {
        if (owner.PlayerCombatState is not { } state) return;
        if (spent > 0)
        {
            state.GainEnergy(spent);
            await global::StS2Mod.BardCode.Powers.UndulationPower.Settle(owner);
        }
        if (stars > 0) state.GainStars(stars);
        Patches.CommandDiagnostics.Trace(card, $"rollback energy={spent} stars={stars}", beast, warning: true);
        if (card.Pile == state.Hand || card.HasBeenRemovedFromState || owner.Creature.IsDead ||
            CombatManager.Instance.IsOverOrEnding) return;
        try
        {
            await CardPileCmd.Add(card, PileType.Hand, CardPilePosition.Top, null, false);
        }
        catch (Exception ex)
        {
            Patches.CommandDiagnostics.Trace(card, $"return-to-hand error={ex.GetBaseException().Message}", beast, warning: true);
        }
        // 原版满手时会把牌送去弃牌堆。回滚恢复原牌，不生成副本，不挤掉其他手牌。
        if (card.Pile != state.Hand && owner.PlayerCombatState == state && !card.HasBeenRemovedFromState &&
            !owner.Creature.IsDead && !CombatManager.Instance.IsOverOrEnding)
        {
            card.RemoveFromCurrentPile();
            state.Hand.AddInternal(card);
        }
        Patches.CommandDiagnostics.Trace(card, $"rollback pile={card.Pile?.Type}", beast);
    }

    public static async Task Deliver(PlayerChoiceContext choiceContext, Player owner, Creature beast,
        TrainerCommandCard card, int spent = 0, int stars = 0, bool manual = false)
    {
        if (card.Pile is CommandPile) return;
        const int index = 0;
        BeastCommandPower? power = null;
        BeastCommandPower.Slot? old = null;
        var incoming = new BeastCommandPower.Slot { LiveCard = card, CardId = card.Id };
        bool committed = false;
        bool replaced = false;
        try
        {
            if (CombatManager.Instance.IsOverOrEnding) return;
            // 原版出牌队列要先清理。扣费钩子或移牌钩子可能改变野兽状态，落槽前再次核对。
            if (manual) await CardPileCmd.AddDuringManualCardPlay(card);
            if (DeliveryIssue(owner, beast) is { } issue)
            {
                Patches.CommandDiagnostics.Trace(card, $"delivery failed={issue}", beast, warning: true);
                return;
            }
            power = GetCommandPower(beast)!;
            old = power.Peek(index);
            replaced = old?.LiveCard?.Pile is CommandPile;
            // 飞牌定位需要先登记新牌，原牌在提交前仍留在指令堆里。
            power.Set(index, incoming);
            var result = await CardPileCmd.Add(card, CommandPile.CommandPileType, CardPilePosition.Top, null, false);
            committed = result.success && card.Pile is CommandPile && ReferenceEquals(power.Peek(index), incoming)
                && GetCommandPower(beast) == power && IsOwnedBeast(beast, owner);
            if (!committed) Patches.CommandDiagnostics.Trace(card, "delivery failed=pile-move", beast, warning: true);
        }
        catch (Exception ex)
        {
            Patches.CommandDiagnostics.Trace(card, $"delivery failed={ex.GetBaseException().Message}", beast, warning: true);
        }
        finally
        {
            if (!committed)
            {
                try
                {
                    if (power != null && ReferenceEquals(power.Peek(index), incoming))
                        power.Set(index, old?.LiveCard?.Pile is CommandPile ? old : null);
                }
                finally
                {
                    await Refund(owner, beast, card, spent, stars);
                    CommandSlotBar.Refresh(beast);
                }
            }
        }
        if (!committed) return;

        // 提交后才清理一次性减费。下游效果失败不应重复返还资源或撤销已执行的指令。
        Patches.CommandDiagnostics.Trace(card, $"assigned replaced={replaced}", beast);
        OnDelivered(card);
        if (manual) await ConsumeBrilliantScarf(choiceContext, card, beast);
        const float flightSeconds = 0.85f;
        if (replaced && old?.LiveCard is { } outgoing)
        {
            // Add 只启动飞牌特效。回手留在出牌流程中，不能由本地 UI 回调搬牌。
            await Cmd.Wait(flightSeconds);
            CommandSlotBar.Refresh(beast);
            if (outgoing.Pile?.Type == CommandPile.CommandPileType)
            {
                await CardPileCmd.Add(outgoing, PileType.Hand, CardPilePosition.Bottom, null, false);
                if (outgoing.Pile?.Type == PileType.Hand) PlayReturnToHandAnim(outgoing);
            }
        }
        else
        {
            CommandSlotBar.DelayRefresh(beast, flightSeconds);
        }
        await InstinctEngine.Delivered(choiceContext, owner, beast, spent, replaced);
    }


    // 交付不广播出牌事件。仅在围巾已提供免费机会时通知它一次，避免换回的指令继续免费。
    private static Task ConsumeBrilliantScarf(PlayerChoiceContext context, TrainerCommandCard card, Creature beast)
    {
        foreach (var relic in card.Owner.Relics)
        {
            if (relic is not BrilliantScarf { IsMelted: false } scarf ||
                scarf.DisplayAmount != scarf.DynamicVars.Cards.BaseValue - 1m) continue;
            return scarf.AfterCardPlayed(context, new CardPlay
            {
                Card = card, Player = card.Owner, Target = beast, ResultPile = CommandPile.CommandPileType,
                Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1
            });
        }
        return Task.CompletedTask;
    }

    // 只有成功交付后才用掉沉眠精华积累的减费，不清除整场战斗或整回合的修正。
    internal static void OnDelivered(TrainerCommandCard live)
    {
        live.ConsumeFreeDelivery();
        if (live.Enchantment is SlumberingEssence && live.EnergyCost.AfterCardPlayedCleanup())
            live.InvokeEnergyCostChanged();
    }

    // 只用 CardPlay 描述本次执行的来源、目标和重放，不写入出牌历史或广播出牌事件。
    internal static CardPlay Execution(TrainerCommandCard live, Creature? target, int index, int repeats) => new()
    {
        Card = live, Player = live.Owner, Target = target, ResultPile = CommandPile.CommandPileType,
        Resources = default, IsAutoPlay = true, PlayIndex = index, PlayCount = repeats
    };

    internal static async Task FinishExecution(PlayerChoiceContext ctx, Creature beast, CardPlay execution)
    {
        var live = execution.Card;
        if (live.Enchantment is { Status: EnchantmentStatus.Normal } enchantment)
        {
            switch (enchantment)
            {
                case Corrupted:
                    await LegionEffects.Lose(ctx, beast, 2, live);
                    break;
                case Adroit:
                    if (beast.IsAlive)
                        await CreatureCmd.GainBlock(beast, enchantment.DynamicVars.Block, null, fast: true);
                    break;
                case Inky:
                    // 在攻击结算处按实际命中的目标施加，避免多段攻击重复施加。
                    break;
                default:
                    // 迅速、播种和动量等直接更新原牌的附魔实例。
                    await enchantment.OnPlay(ctx, execution);
                    break;
            }
            await enchantment.AfterCardPlayed(ctx, execution);
        }
        await live.AfterCardPlayed(ctx, execution);
    }

    internal static int ExecutionCount(CardModel card) => 1 + card.GetEnchantedReplayCount();

    internal static (string trigger, float delay) CommandAnimation(Creature beast, CardType type)
    {
        // 原始形态仍然使用角色的动画和动作时长。
        if (beast.Player is { } player)
            return type is CardType.Skill or CardType.Power
                ? ("Cast", player.Character.CastAnimDelay)
                : ("Attack", player.Character.AttackAnimDelay);
        // One cue per command, including multi-hit cards. Delivery alone never triggers it.
        (float attack, float spell) = beast.Monster switch
        {
            BeastModel { Ancient: not null } => (.43333f, .55f),
            WolfModel or VultureModel or BoarModel or HawkModel or StitchedModel or RabbitModel or ExperimentModel => (.43f, .55f),
            FoxModel => (.41f, .52f),
            LionModel => (.48f, .56f),
            ElephantModel => (.52f, .65f),
            BearModel => (.47f, .58f),
            RatModel => (.43f, .53f),
            TurtleModel => (.56f, .73f),
            _ => (.2f, 0f)
        };
        bool isSpell = spell > 0 && type is CardType.Skill or CardType.Power;
        return (isSpell ? "Cast" : "Attack", isSpell ? spell : attack);
    }

    internal static async Task<bool> ExecuteSlot(PlayerChoiceContext choiceContext, Player owner, Creature beast)
    {
        const int index = 0;
        var power = GetCommandPower(beast);
        var combatState = owner?.Creature?.CombatState;
        if (owner == null || power == null || combatState == null) return false;

        var slot = power.Get(index);
        if (slot == null || slot.IsEmpty) return false;

        if (!IsOwnedBeast(beast, owner) || slot.LiveCard is not TrainerCommandCard live
            || live.Pile?.Type != CommandPile.CommandPileType) return false;

        int repeats = ExecutionCount(live);
        bool isPowerCard = live.Type == CardType.Power;
        bool exhausts = live.Keywords.Contains(CardKeyword.Exhaust) || live.ExhaustOnNextPlay;

        CommandSlotBar.ShowExecuting(live, beast);
        var (trigger, delay) = CommandAnimation(beast, live.Type);
        await CreatureCmd.TriggerAnim(beast, trigger, delay);
        for (int r = 0; r < repeats; r++)
        {
            // 期间触发牌可能离槽，或野兽死亡。不能执行或移走后来替换的新指令。
            if (!beast.IsAlive || !ReferenceEquals(power.Peek(index), slot)
                || live.Pile?.Type != CommandPile.CommandPileType) return false;

            try
            {
                // 动画期间或上一次重放可能使最后一个敌人进入不可命中阶段。
                // 首次未出手则保留本能和指令；已出手则只停止重放，正常结算消耗。
                bool single = live.TargetType == TargetType.AnyEnemy;
                var target = single ? PursuitPower.Select(owner) : null;
                if (single ? !live.CanStrike(target) : live.Type == CardType.Attack && combatState.HittableEnemies.Count == 0)
                {
                    if (r == 0) return false;
                    break;
                }
                if (r == 0)
                {
                    if (!power.TrySpend()) return false;
                    CommandSlotBar.UpdateMeter(beast);
                }
                var execution = Execution(live, target, r, repeats);
                if (!await live.ExecuteAsBeast(choiceContext, beast, execution)) return false;
                await FinishExecution(choiceContext, beast, execution);
                if (live.Enchantment != null || live is FrenziedClawTrainer) power.RefreshCard(slot);
            }
            catch (Exception e)
            {
                Log.Error($"[TrainerMod] ExecuteAsBeast failed for {slot.CardId.Entry}: {e}", 2);
                return false;
            }
        }

        if (!ReferenceEquals(power.Peek(index), slot) || live.Pile?.Type != CommandPile.CommandPileType)
            return false;

        if (isPowerCard)
        {
            // 能力指令：如同打出能力一样，牌不进入任何牌堆，栏位回归空。
            await RemovePowerCard(power, index);
        }
        else if (exhausts)
        {
            await ConsumeSlot(choiceContext, beast, index);
        }

        CommandSlotBar.Refresh(beast);
        return true;
    }

    public static async Task ConsumeSlot(PlayerChoiceContext choiceContext, Creature beast, int index)
    {
        var power = GetCommandPower(beast);
        if (power == null) return;

        var slot = power.Take(index);
        if (slot?.LiveCard != null)
        {
            await CardCmd.Exhaust(choiceContext, slot.LiveCard, false, false);
        }
        CommandSlotBar.Refresh(beast);
    }

    /// <summary>
    /// 「旧指令回到手牌」的表现：卡先缩小到 55%、半透明，再弹回原尺寸并恢复不透明。
    /// 照搬原实现（Back/Out 0.22s + modulate 0.18s）。
    ///
    /// ⚠️ 这**只是视觉**，不驱动任何游戏状态 —— 牌已经在 `CardPileCmd.Add` 里搬完了。
    /// </summary>
    private static void PlayReturnToHandAnim(CardModel card)
    {
        try
        {
            var nCard = NCard.FindOnTable(card, null);
            if (nCard == null || !GodotObject.IsInstanceValid(nCard)) return;

            var control = (Control)nCard;
            Vector2 target = control.Scale;
            control.Modulate = new Color(1f, 1f, 1f, 0.35f);
            control.Scale = target * 0.55f;

            Tween tween = nCard.CreateTween();
            tween.SetParallel(true);
            tween.TweenProperty(nCard, "scale", target, 0.22)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.Out);
            tween.TweenProperty(nCard, "modulate", Colors.White, 0.18);
        }
        catch (Exception e)
        {
            Log.Warn($"[TrainerMod] failed to play return-to-hand animation: {e.Message}", 2);
        }
    }

    /// <summary>把某格的实体牌移出战斗（不进入任何牌堆）并清空该格。</summary>
    private static async Task RemovePowerCard(BeastCommandPower power, int index)
    {
        var slot = power.Take(index);
        if (slot?.LiveCard != null && slot.LiveCard.Pile?.Type == CommandPile.CommandPileType)
        {
            await CardPileCmd.RemoveFromCombat(slot.LiveCard, true);
        }
    }

    /// <summary>野兽死亡 / 被移出战斗：栏位里的指令牌全部回手。</summary>
    public static async Task ReturnAllCommands(PlayerChoiceContext choiceContext, BeastCommandPower power)
    {
        if (power == null) return;

        int n = power.PeekCount();
        for (int i = 0; i < n; i++)
        {
            var slot = power.Peek(i);
            if (slot?.LiveCard == null) { power.Take(i); continue; }

            power.Take(i);
            try
            {
                await CardPileCmd.Add(slot.LiveCard, PileType.Hand, CardPilePosition.Top, null, false);
            }
            catch (Exception e)
            {
                Log.Warn($"[TrainerMod] failed to return command card on death: {e.Message}", 2);
                await CardCmd.Exhaust(choiceContext, slot.LiveCard, false, false);
            }
        }
    }
}
