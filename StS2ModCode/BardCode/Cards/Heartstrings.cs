using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 动人心弦（Heartstrings）——3 费攻击（稀有）。
/// 对所有敌人造成 10（15）点伤害。降调：击晕所有敌人。消耗。
///
/// 降调看的是本牌实际支付的费用是否**低于**上一张牌（见 BardCard.IsDownbeat）。
/// </summary>
public sealed class Heartstrings : BardCard
{
    /// <summary>降调。描述里手写金色关键词（游戏不会自动追加）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Downbeat, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    public Heartstrings()
        : base(3, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //降调：击晕所有敌人（合奏形态下触发多次）。
        //写法照瘟疫医生的「群体麻痹」（CombatState.GetOpponentsOf + CreatureCmd.Stun）。
        //先 ToList 再遍历——击晕过程中可能改变战斗状态，边遍历边改会出问题。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Creature enemy in combatState.GetOpponentsOf(Owner.Creature).Where(e => e.IsAlive).ToList())
            {
                await CreatureCmd.Stun(enemy);
            }
        });
    }

    /// <summary>滑弦强制触发：降调 = 击晕所有敌人。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Downbeat) return;
        if (CombatState is not { } combatState) return;

        foreach (Creature enemy in combatState.GetOpponentsOf(Owner.Creature).Where(e => e.IsAlive).ToList())
        {
            await CreatureCmd.Stun(enemy);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
    }
}
