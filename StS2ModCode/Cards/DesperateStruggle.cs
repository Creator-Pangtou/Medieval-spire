using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 殊死一搏（Desperate Struggle）——1 费技能，稀有卡。
/// 获得 25（30）点格挡和 3 层疫病。消耗。
/// </summary>
public sealed class DesperateStruggle : StS2Card
{
    public override bool GainsBlock => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(25m, ValueProp.Move),
        new PowerVar<PlaguePower>(3m)
    ];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public DesperateStruggle()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<PlaguePower>(choiceContext, Owner.Creature, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：格挡 25→30。
        DynamicVars.Block.UpgradeValueBy(5m);
    }
}
