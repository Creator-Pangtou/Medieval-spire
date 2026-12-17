using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

using MedievalSpire.CardEffects;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 手术（Surgery）——1 费攻击，罕见卡（2026-12-02 作者重做）。
/// 造成 3（4）点伤害；**目标身上每有一种减益，这张牌就额外造成 1 次伤害**。
/// 战斗中显示具体命中次数：照本体「扯碎」TearAsunder 用 `{InCombat:…|}` 条件括号 +
/// CalculatedHits（CalculationBase 1 + CalculationExtra 1 × 目标减益种类数）。
/// </summary>
public sealed class Surgery : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new CalculationBaseVar(1m),
        new CalculationExtraVar(1m),
        new CalculatedVar("CalculatedHits").WithMultiplier(DebuffTypes)
    ];

    public Surgery()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //命中次数 = 1 + 目标身上的减益种类数（与卡面预览同源口径）。
        int hits = 1 + DebuffTypeCount(target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay).Targeting(target)
            .OnlyPlayAnimOnce()
            .Flourish(Motif.Surgery, hits)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 3→4（命中机制不变）。
        DynamicVars.Damage.UpgradeValueBy(1m);
    }

    /// <summary>卡面预览用的乘数（瞄准目标时实时显示；没有目标时只显示基础 1 次）。</summary>
    private static decimal DebuffTypes(CardModel card, Creature? target)
        => target == null ? 0m : DebuffTypeCount(target);

    /// <summary>目标身上**减益种类数**（排除临时型与机制型；与 WoundStab 的计数口径一致，只是按种类不按层数）。</summary>
    private static int DebuffTypeCount(Creature target)
    {
        try
        {
            return target.Powers
                .Where(p => p.IsDebuff() && !p.IsMechanicDebuff() && p is not ITemporaryPower)
                .Select(p => p.GetType())
                .Distinct()
                .Count();
        }
        catch
        {
            return 0;
        }
    }
}
