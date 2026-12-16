using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 连奏（Legato）——1 费攻击（普通）。**回声**。
/// 造成 9（12）点伤害。
///
/// 数值上是一张标准的 1 费攻击，特殊之处全在回声那条上：打完回手，可以一直打下去
/// （费用保底 ≥1 由 <see cref="BardCard"/> 统一处理，见那里的说明）。
/// 名字是"连奏"——音与音之间不留空隙，正对应它反复回手的节奏。
/// </summary>
public sealed class Legato : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Echo];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    public Legato()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>升级：伤害 9 → 12。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
