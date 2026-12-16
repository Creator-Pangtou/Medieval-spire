using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 紧急防御（Emergency Defense）——罕见技能：1 费。
/// 获得 16（20）点格挡；在下个回合开始时，失去 1 点能量。
///
/// 能量债由 <see cref="EnergyDebtPower"/> 承载：它在 `AfterEnergyReset`
/// （下回合能量重置之后）扣 1 能量并自我移除（本体「下回合获得能量」同款钩子，可叠加）。
/// </summary>
public sealed class EmergencyDefense : PaladinCard
{
    /// <summary>卡面描述里提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(16m, ValueProp.Move),
        new EnergyVar("LoseEnergy", 1)
    ];

    public EmergencyDefense()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        await PowerCmd.Apply<EnergyDebtPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(4m);
}
