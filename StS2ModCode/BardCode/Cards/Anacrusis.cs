using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 清嗓（Anacrusis）——2 费技能（普通）。
/// 获得 8（11）点格挡。**下回合开始时**获得 1 点能量，并额外抽 1（2）张牌。
///
/// 一张"把这一回合的余力挪到下一回合"的牌：当回合换一手厚格挡，代价是这 2 费
/// 下回合才回到手上（净亏 1 费，赚的是那张牌）。
///
/// 两个下回合效果都用**本体已有的状态**，不自己写：
///  · 能量 → <c>EnergyNextTurnPower</c>（<c>AfterEnergyReset</c> 里给能量）
///  · 抽牌 → <c>DrawCardsNextTurnPower</c>（<c>ModifyHandDraw</c> 里加抽数，
///    抽完那一回合自己撤掉）
/// 两个都是 Counter、都可叠加，所以连续打两张就是下回合 +2 能量 +2 张牌。
///
/// 名字是音乐里的"弱起"（anacrusis）——正式乐句之前那一两个引子音，
/// 正对应这张牌"为下一回合起个头"的定位。
/// </summary>
public sealed class Anacrusis : BardCard
{
    /// <summary>下回合给的能量（固定 1，不随升级变化）。</summary>
    private const decimal EnergyNextTurn = 1m;

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        //下回合多抽几张（升级 1 → 2）。用 DynamicVar 而不是常量：卡面数值由它渲染、升级才有得涨。
        //口径与「潜行」一致——同一个 power 就用 PowerVar<DrawCardsNextTurnPower>，文案写 {...:diff()}。
        new PowerVar<DrawCardsNextTurnPower>(1m)
    ];

    public Anacrusis()
        : base(2, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature,
            EnergyNextTurn, Owner.Creature, this);

        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars["DrawCardsNextTurnPower"].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：格挡 8 → 11，下回合多抽 1 → 2 张（能量固定 1 不变）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["DrawCardsNextTurnPower"].UpgradeValueBy(1m);
    }
}
