using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 血盾（Blood Shield）——普通技能：1 费。
/// 失去 1 点生命值，获得 10（13）点格挡；抽 1 张牌。
///
/// 掉血走 <see cref="DamageProps.cardHpLoss"/>（不可格挡、不吃增伤），与「奉献」同口径，
/// 会正常触发十字吊坠 / 忍受苦痛这类"失去生命值"钩子。
/// </summary>
public sealed class BloodShield : PaladinCard
{
    /// <summary>卡面描述里提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move)
    ];

    public BloodShield()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.Damage(
            choiceContext, Owner.Creature, 1m, DamageProps.cardHpLoss, Owner.Creature);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, 1, Owner);
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(3m);
}
