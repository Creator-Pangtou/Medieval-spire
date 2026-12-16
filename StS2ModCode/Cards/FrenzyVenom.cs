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
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 狂毒（Frenzy Venom）——0 费技能先古（Ancient）卡，只能被古老牙齿把猛毒变形而来。
/// 给予所有敌人 4（5）层中毒、疫病、灾厄和虚弱。
/// 先古稀有度 + 职业池（继承 StS2Card 的 [Pool]）：与原版破击（Break）一致，
/// 同时显示在图鉴职业（瘟疫医生）页面和“先古”筛选；Ancient 不进任何卡牌奖励，隐藏性质不变。
/// </summary>
public sealed class FrenzyVenom : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PoisonPower>(4m),
        new PowerVar<PlaguePower>(4m),
        new PowerVar<DoomPower>(4m),
        new PowerVar<WeakPower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<PlaguePower>(),
        HoverTipFactory.FromPower<DoomPower>(),
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public FrenzyVenom()
        : base(0, CardType.Skill, CardRarity.Ancient, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //施法动画 best-effort：动画/音效异常不能把后面的减益一起吞掉（同猛毒，2026-12-06）。
        await SafeAnim.Trigger(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<PoisonPower>(choiceContext, enemy, DynamicVars["PoisonPower"].BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<PlaguePower>(choiceContext, enemy, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<DoomPower>(choiceContext, enemy, DynamicVars["DoomPower"].BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, DynamicVars["WeakPower"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：各层数 4→5。
        DynamicVars["PoisonPower"].UpgradeValueBy(1m);
        DynamicVars["PlaguePower"].UpgradeValueBy(1m);
        DynamicVars["DoomPower"].UpgradeValueBy(1m);
        DynamicVars["WeakPower"].UpgradeValueBy(1m);
    }
}
