using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 和弦（Chord）——1 费技能。
/// 获得 3（4）点格挡两次。降调：所有敌人获得 1 层虚弱。升调：所有敌人获得 1 层易伤。
///
/// 升调/降调看的是**实际支付的费用**（见 BardCard.IsUpbeat / IsDownbeat），
/// 费用相等时两者都不触发。
/// </summary>
public sealed class Chord : BardCard
{
    public override bool GainsBlock => true;

    /// <summary>升调 / 降调。描述里手写金色关键词（游戏不会自动追加，见 PlagueDoctor 的熟练卡先例）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Upbeat, BardKeywords.Downbeat];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(3m, ValueProp.Move)
    ];

    public Chord()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //两段格挡分开结算（"获得格挡两次"）。韵律会对这两段分别加成，
        //这与活力作用于多段攻击的行为一致。
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is not { } combatState) return;

        //降调：费用比上一张牌更低 → 所有敌人获得虚弱。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, 1m, Owner.Creature, this);
            }
        });

        //升调：费用比上一张牌更高 → 所有敌人获得易伤。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, 1m, Owner.Creature, this);
            }
        });
    }

    /// <summary>滑弦强制触发：降调 = 全体虚弱；升调 = 全体易伤。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (CombatState is not { } combatState) return;

        if (keyword == BardKeywords.Downbeat)
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                //强制旋律（滑弦）不是"打出"：对敌减益的 cardSource 传 null（见 MagicStone 守藏同款注释）。
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, 1m, Owner.Creature, null);
            }
        }
        else if (keyword == BardKeywords.Upbeat)
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, 1m, Owner.Creature, null);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
