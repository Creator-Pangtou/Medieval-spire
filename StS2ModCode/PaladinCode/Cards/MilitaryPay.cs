using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 军饷（Military Pay）——稀有能力：1 费。
/// 战斗结束时，如果荣耀为正，获得 2（3）点最大生命值；
/// 如果荣耀为负，回复 6（9）点生命值。
///
/// 一张牌拆成**两个记账 power**：<see cref="MilitaryPayMaxHpPower"/> 管最大生命值，
/// <see cref="MilitaryPayHealPower"/> 管回复。每次打出都把这张牌的面板值
/// （基础 2/6，升级 3/9）**加进对应 power 的层数**，战斗结束按荣耀正负结算对应那一边——
/// 所以打多少张、基础版与升级版混着打都会叠加。
///
/// 效果挂在 power 的 <c>AfterCombatEnd</c>：战斗结束清空 power 之前
/// 还能读到荣耀层数；不要改到 AfterCombatVictory（那时 power 已被清掉）。
/// </summary>
public sealed class MilitaryPay : PaladinCard
{
    /// <summary>
    /// 战斗内随机造牌（能力药水、大奖、发现等）不把军饷放进候选——照本体「王国资产」
    /// （Royalties，同为战斗结束结算的能力牌）的做法。这类"战后收益"牌被战斗内随机生成，
    /// 玩家等于白赚一个战斗外收益，本体明确把 Royalties 标了 false，军饷同理。
    /// </summary>
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GloryTip];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("MaxHpGain", 2m),
        new DynamicVar("Heal", 6m)
    ];

    public MilitaryPay()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 两个记账 power 各挂一份；层数 = 本场累积的面板值（升级 3/9，未升级 2/6），
        // 多打、混打都往上加。战末按荣耀正负只会结算其中一边。
        // 数值直接读卡面 DynamicVars，升级改动（OnUpgrade）自动跟上，不另抄一份常量。
        await PowerCmd.Apply<MilitaryPayMaxHpPower>(
            choiceContext, Owner.Creature, DynamicVars["MaxHpGain"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<MilitaryPayHealPower>(
            choiceContext, Owner.Creature, DynamicVars["Heal"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["MaxHpGain"].UpgradeValueBy(1m);
        DynamicVars["Heal"].UpgradeValueBy(3m);
    }
}
