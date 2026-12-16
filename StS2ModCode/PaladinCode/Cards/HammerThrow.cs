using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 飞锤（Hammer Throw）——普通攻击：1 费。
/// 造成 4（6）点伤害；然后失去 1 层荣耀，给予目标 3（4）层易伤。
/// </summary>
public sealed class HammerThrow : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [PaladinKeywords.Glory];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new PowerVar<VulnerablePower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public HammerThrow()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        // 设计稿顺序：先造成伤害，再失去荣耀、施加易伤。
        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        await GloryHelper.AddAsync(choiceContext, Owner.Creature, -1, Owner.Creature, this);

        if (target.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(
                choiceContext, target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}
