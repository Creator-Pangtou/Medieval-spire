using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 飞沙（Flipping Sand）——1 费技能，普通卡。
/// 给予所有敌人 1 层虚弱；给予自身 1 层脆弱。
/// **升级：虚弱 1 → 2 层**（2026-12-04 作者：不再获得保留）。
/// </summary>
public sealed class FlippingSand : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(1m),
        new PowerVar<FrailPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<FrailPower>()
    ];

    public FlippingSand()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<WeakPower>(
                choiceContext, enemy, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
        }

        await PowerCmd.Apply<FrailPower>(
            choiceContext, Owner.Creature, DynamicVars["FrailPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：虚弱 1→2（2026-12-04 作者口径，不再添加保留）。
        DynamicVars["WeakPower"].UpgradeValueBy(1m);
    }
}
