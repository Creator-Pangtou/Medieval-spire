using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Powers;

using MedievalSpire.CardEffects;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 最终试剂（Final Reagent）—— 66 费稀有技能（2026-12-02 作者：由 30 费上调）。
/// 给予敌人 66 层[易伤]、[虚弱]和[疫病]。
/// **本场战斗中，任何人每施加过一次减益，这张牌的耗能就减少 2**（基础 66 费；2026-12-02 由减 1 改为减 2）。
/// 消耗。**升级后获得"保留"**（设计稿的 `消耗。（保留。）` —— 括号 = 升级后才获得）。
///
/// ## 减费照抄本体「忧郁」（`Melancholy`）
/// 那张是"每当有任何生物死亡，这张牌的耗能减少 1"，实现只有两句：
///  ① 卡自己覆写广播钩子（卡本来就是钩子监听者）；
///  ② `EnergyCost.AddThisCombat(-1)` —— 费用修正存在卡自己的 `EnergyCost` 上，**卡面显示的数字就是它**，
///     不需要任何自定义补丁。
///
/// 本卡把"死亡"换成"**任何人施加过一次减益**"（`AfterPowerAmountChanged` 的 `amount > 0` +
/// `power.IsDebuff()`；`IsDebuff()` 是本工程的口径：按当前层数判，负数力量/敏捷也算）。
/// ⓘ 「任何人」是字面口径 —— **包括敌人给自己上的增益类减益/给玩家上的减益**，全都会帮你减费。
///
/// ⚠️ **两道闸**：
///  · `Pile is { IsCombatPile: true }` —— 只动**战斗副本**；牌组里那张原牌不碰（本工程铁律，照 Melancholy）；
///  · `amount <= 0` —— 只认"施加"，别人把减益**减掉**（净化、回合衰减）不减费。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/final_reagent.png` + `big/`。
/// </summary>
public sealed class FinalReagent : StS2Card
{
    /// <summary>
    /// 多人模式专属卡（照本体「午夜」——本卡的"任何单位每施加过一次减益就减 1 费"本来就是
    /// 按**全场**计的口径，单人局里队友那一份不存在，与设计稿不符）。
    /// ⚠️ 2026-10-14 补：此前两棵树都漏了这个覆写，卡会出现在单人卡池里（与「多重抵御」「荒疫来袭」不一致）。
    /// </summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    private const string _vulnerableKey = "VulnerablePower";
    private const string _weakKey = "WeakPower";
    private const string _plagueKey = "PlaguePower";
    private const string _energyKey = "Energy";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(66m),
        new PowerVar<WeakPower>(66m),
        new PowerVar<PlaguePower>(66m),

        //每次减益减 2 费（2026-12-02 作者口径）；同时是文案里 {Energy:energyIcons()} 的渲染宿主。
        new EnergyVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<PlaguePower>(),
        EnergyHoverTip
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public FinalReagent()
        : base(66, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    /// <summary>
    /// 任何人施加过一次减益 → 这张牌本场战斗的耗能 -1（照本体 Melancholy；细节与两道闸见类注释）。
    /// </summary>
    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        //① 只动战斗副本（牌组原牌不碰）。
        if (Pile is not { IsCombatPile: true }) return Task.CompletedTask;

        //② 只认"施加"（减少 / 清空不减费），且只认减益。
        if (amount <= 0m) return Task.CompletedTask;
        if (!power.IsDebuff()) return Task.CompletedTask;

        //reduceOnly: true —— 这条只会把费用往下调，绝不会因为什么奇怪的正数把 30 费抬上去。
        EnergyCost.AddThisCombat(-DynamicVars[_energyKey].IntValue, reduceOnly: true);
        return Task.CompletedTask;
    }

    /// <summary>
    /// 进场补账（照本体「午夜」Midnight 的 `AfterCardEnteredCombat`）：
    /// 本卡可能是**开战后才进堆**的（被生成/加入手牌），那时它错过了此前每一次减益 ——
    /// 用战斗历史一次性补齐（`PowerReceivedEntry` 就是"施加过状态"的历史条目）。
    /// 开战就在堆里的那张不需要担心重复：它进场时本次战斗的历史还是空的 → 补 0。
    /// </summary>
    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (card != this) return Task.CompletedTask;
        if (Pile is not { IsCombatPile: true }) return Task.CompletedTask;

        int missed = CombatManager.Instance.History.Entries
            .OfType<PowerReceivedEntry>()
            .Count(entry => entry.Amount > 0m && entry.Power.IsDebuff());

        if (missed > 0)
        {
            EnergyCost.AddThisCombat(-missed * DynamicVars[_energyKey].IntValue, reduceOnly: true);
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //66 层三连（层数不随升级变化，升级给的是"保留"）。
        await CombatFlourish.Cast(Motif.Reagent, Owner.Creature, target);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, target,
            DynamicVars[_vulnerableKey].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<WeakPower>(choiceContext, target,
            DynamicVars[_weakKey].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<PlaguePower>(choiceContext, target,
            DynamicVars[_plagueKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：获得"保留"（设计稿的 `消耗。（保留。）`；层数与费用都不变）。
        AddKeyword(CardKeyword.Retain);
    }
}
