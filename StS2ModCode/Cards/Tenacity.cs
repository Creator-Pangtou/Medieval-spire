using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 坚韧（Tenacity）——1 费技能，普通卡。
/// 获得 6 + 2（3）× 自身减益种类数 点格挡；**卡面正面的总格挡实时变化**（2026-12-02 作者口径）。
/// 合计用 CalculatedBlockVar（跑 Hook.ModifyBlock，与真实 GainBlock 同口径，照「答卷」）。
/// </summary>
public sealed class Tenacity : StS2Card
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new CalculationExtraVar(2m),
        new CalculatedBlockVar(ValueProp.Move)
            .WithMultiplier((card, _) => !card.IsCanonical && card.Owner is { } owner
                ? DebuffCount(owner)
                : 0m)
    ];

    public Tenacity()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //总格挡 = CalculationBase(6) + CalculationExtra(2/3) × 自身减益种类数（实时预览同源）。
        decimal block = ((CalculatedVar)DynamicVars["CalculatedBlock"]).Calculate(null);
        if (block > 0m)
        {
            await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Move, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：每减益额外格挡 2→3。
        DynamicVars.CalculationExtra.UpgradeValueBy(1m);
    }

    /// <summary>自身减益种类数（排除临时型；与旧版口径一致）。</summary>
    private static decimal DebuffCount(Player owner)
        => owner.Creature.Powers.Count(p => p.IsDebuff() && p is not ITemporaryPower);
}