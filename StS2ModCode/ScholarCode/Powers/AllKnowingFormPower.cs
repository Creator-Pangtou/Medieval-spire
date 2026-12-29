using System.Threading.Tasks;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using StS2Mod.ScholarCode.Vfx;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 全知形态（All-Knowing Form）：**每回合开始时，随机打出抽牌堆中的 N 张牌，
/// 然后把这些牌放入手牌**（N = 层数，可叠加）。
///
/// 实现要点：
///   · 随机挑牌走 `Rng.CombatCardSelection`；先 `CardPileCmd.Add(card, Play)` 再 `CardCmd.AutoPlay`；
///   · **结果落点**用 `ModifyCardPlayResultLocation` 改成手牌——
///     这样无论打出来的是攻击/技能/能力，结算完都直接进手，不进弃牌/消耗/能力区；
///     用 `SpireField` 给这张牌打「本次由全知形态打出」的临时标记，钩子里读到才改落点；
///   · 不可打出的牌在 `MoveToResultPileWithoutPlaying` 里绕过结果落点钩子，
///     所以 AutoPlay 返回后再兜底把它从弃牌/消耗堆挪回手牌。
///   · **能力牌特例（2026-11-24 实机）**：本体打能力牌时会播 `PlayPowerCardFlyVfx`——
///     那张「卡飞进能力区」的特效会在结尾 **`CardNode.QueueFreeSafely()` 释放卡牌节点**，
///     而且它是 `TaskHelper.RunSafely` 后台播放、不随出牌流程结束。全知形态把能力牌送进手牌时，
///     手牌节点会和这个特效共用同一个 NCard：特效末尾把手牌里的卡节点释放掉 →
///     能力牌在手里「闪烁/消失」。所以本次由形态打出的**能力牌跳过该特效**
///     （<see cref="AllKnowingFormPowerFlyVfxPatch"/>），让卡牌走正常的「飞进手牌」补间。
/// </summary>
public sealed class AllKnowingFormPower : ScholarPower
{
    private static readonly SpireField<CardModel, bool> PlayedFromForm = new(_ => false);

    /// <summary>本次打出是「全知形态 → 能力牌 → 进手牌」，需要跳过本体的能力牌飞行特效。</summary>
    private static readonly SpireField<CardModel, bool> SkipPowerFlyVfx = new(_ => false);

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    private AllKnowingOrbit? _orbit;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        try
        {
            var owner = Owner;
            if (global::MedievalSpire.CardEffects.Bootstrap.Enabled && !Godot.GodotObject.IsInstanceValid(_orbit) &&
                owner.GetCreatureNode()?.Visuals is { } visuals)
            {
                var center = visuals.ToLocal(visuals.VfxSpawnPosition.GlobalPosition);
                _orbit = AllKnowingOrbit.Attach(visuals, center + Godot.Vector2.Down * 44f, () => !owner.IsDead);
            }
        }
        catch (System.Exception error)
        {
            Godot.GD.PushWarning($"[AllKnowingForm] Orbit unavailable: {error.Message}");
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (Godot.GodotObject.IsInstanceValid(_orbit)) _orbit!.Stop();
        _orbit = null;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;
        if (Owner.IsDead) return;
        if (Amount <= 0) return;

        for (int i = 0; i < Amount; i++)
        {
            if (Owner.IsDead) break;

            CardPile drawPile = PileType.Draw.GetPile(player);
            if (drawPile.Cards.Count == 0) break;

            CardModel? card = player.RunState.Rng.CombatCardSelection.NextItem(drawPile.Cards);
            if (card is null) break;

            PlayedFromForm[card] = true;
            await CardPileCmd.Add(card, PileType.Play);
            try
            {
                await CardCmd.AutoPlay(choiceContext, card, null);
            }
            finally
            {
                // 特效阶段早已过去，这个标志只服务于本次 AutoPlay。
                SkipPowerFlyVfx[card] = false;
            }

            // 正常打出的牌已在结果落点钩子里改成手牌并清掉标记；
            // 这里还剩标记说明是不可打出牌，被送到了弃牌/消耗堆——兜底挪回手牌。
            if (PlayedFromForm[card])
            {
                PlayedFromForm[card] = false;
                if (card.Pile is { } pile &&
                    pile.Type is PileType.Discard or PileType.Exhaust)
                {
                    await CardPileCmd.Add(card, PileType.Hand);
                }
            }
        }
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation cardLocation)
    {
        if (!PlayedFromForm[card]) return cardLocation;

        PlayedFromForm[card] = false;

        // 能力牌：拦截它自己的「飞进能力区」特效（该特效结尾会释放卡牌节点）。
        if (card.Type == CardType.Power)
        {
            SkipPowerFlyVfx[card] = true;
        }

        return new CardLocation(cardLocation.player, PileType.Hand, CardPilePosition.Bottom);
    }

    /// <summary>供补丁读取：本次出牌是否要跳过本体的能力牌飞行特效。</summary>
    internal static bool ShouldSkipPowerFlyVfx(CardModel card) => SkipPowerFlyVfx[card];
}

/// <summary>
/// 全知形态打出的能力牌：跳过 <c>CardModel.PlayPowerCardFlyVfx</c>。
/// 该特效会把**同一张 NCard 节点**飞向能力区并在结尾 `QueueFreeSafely()`；
/// 我们要把卡留在手牌，节点必须留给手牌的补间，不能再被特效释放。
/// 只对「本次由全知形态打出」的能力牌生效（普通手动打出的能力牌不受影响）。
/// </summary>
[HarmonyPatch(typeof(CardModel), "PlayPowerCardFlyVfx")]
internal static class AllKnowingFormPowerFlyVfxPatch
{
    /// <summary>
    /// ⚠️ `PlayPowerCardFlyVfx` 是 `async Task`：prefix 跳过它时**必须**把 `__result`
    /// 设成已完成 Task（见 [[sts2mod-harmony-async-prefix]]）。漏了的话调用方
    /// `await PlayPowerCardFlyVfx()` 拿到 null → NullReferenceException → 这次出牌动作
    /// 走不完（全知形态打出能力牌时卡住/异常，2026-11-29 作者报）。
    /// </summary>
    [HarmonyPrefix]
    private static bool Prefix(CardModel __instance, ref Task __result)
    {
        if (!AllKnowingFormPower.ShouldSkipPowerFlyVfx(__instance)) return true;

        __result = Task.CompletedTask;
        return false;
    }
}
