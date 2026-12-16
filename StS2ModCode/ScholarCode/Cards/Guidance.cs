using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 点拨（Guidance）——普通攻击：1 费，造成 3（5）点伤害，获得 3（5）点格挡，抽 2 张牌。
/// 伤害与格挡一起升级，抽牌固定 2 张。
/// </summary>
public sealed class Guidance : ScholarCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new BlockVar(3m, ValueProp.Move),
        new CardsVar(2)
    ];

    public Guidance()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner is not { } owner) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        int draw = DynamicVars.Cards.IntValue;
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
