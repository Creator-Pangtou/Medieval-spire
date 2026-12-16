using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 巨盾（Tower Shield）——普通技能：3 费，保留。
/// 获得 16（20）点格挡。
///
/// 设计稿里「保留」没有括号 → **常驻关键词**（不是升级才有），
/// 所以写进 <see cref="CanonicalKeywords"/> 而不是 OnUpgrade。
/// </summary>
public sealed class TowerShield : PaladinCard
{
    /// <summary>卡面提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(16m, ValueProp.Move)
    ];

    public TowerShield()
        : base(3, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(4m);
}
