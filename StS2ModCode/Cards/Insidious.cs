using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 阴狠（Insidious）——0 费技能。
/// 给予所有敌人 1 层易伤；自身在下回合开始时获得 1 层虚弱（通过隐藏 debuff InsidiousCursePower 实现，可被净化）。
/// 升级：易伤层数变为 2。
/// </summary>
[Pool(typeof(PlagueDoctorCardPool))]
public sealed class Insidious : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(1m),
        new PowerVar<InsidiousCursePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        //2026-09-24 hover 审查补：
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public Insidious()
        : base(0, CardType.Skill, CardRarity.Basic, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //给所有敌人 X 层易伤。
        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }

        //自身获得“阴狠的代价”——下回合开始时转化为虚弱。
        await PowerCmd.Apply<InsidiousCursePower>(choiceContext, Owner.Creature, DynamicVars["InsidiousCursePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：易伤 1→2，虚弱保持 1 层。
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}