using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 病入膏肓（Terminal Illness）——1 费能力，稀有卡。
/// 每回合开始时，获得 1 点能量和 2（1）层疫病。
/// 能量与自染疫病拆分为两个独立 Counter power（buff + debuff），重复打出各自叠加。
/// </summary>
public sealed class TerminalIllness : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1),
        new PowerVar<TerminalIllnessCursePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        //2026-09-24 hover 审查补：
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public TerminalIllness()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<TerminalIllnessPower>(choiceContext, Owner.Creature, DynamicVars.Energy.IntValue, Owner.Creature, this);
        await PowerCmd.Apply<TerminalIllnessCursePower>(choiceContext, Owner.Creature, DynamicVars["TerminalIllnessCursePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：能量固定 1 点；疫病 2→1（代价降低）。
        DynamicVars["TerminalIllnessCursePower"].UpgradeValueBy(-1m);
    }
}
