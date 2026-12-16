using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 颤音（Trill）——1 费攻击（罕见）。
/// 造成 6（8）点伤害。
/// 升调：造成 6（8）点伤害。降调：获得 8（10）点格挡。落幕：获得 1 点敏捷。
///
/// 三条旋律各挂一件事，是张"看你怎么接"的牌：紧跟在贵牌后面（升调）就是两段伤害，
/// 跟在便宜牌后面（降调）就变成防御，正好把能量花光（落幕）再白赚一点敏捷。
/// 名字是"颤音"——主音与上方音快速交替，正对应它"两个音符来回"的两段伤害。
///
/// 因为它**能获得格挡**，所以 <see cref="BardCard.GainsBlock"/> 为 true：
/// 「韵律」会照常作用于它（这是"下一张能获得格挡的牌"的通用规则）。
///
/// 结算顺序就是卡面从上到下（升调 → 降调 → 落幕），所以**本张自己那 8 点格挡吃不到本次
/// 给的敏捷**——那 1 点敏捷从之后的格挡开始才计入（与本体"先格挡后加敏捷"的牌同序）。
///
/// 落幕给敏捷而不是能量，还顺带避开了一个判定陷阱：<c>IsFinale</c> 是用**实时**能量
/// 倒推"打出前能量"的，任何在它之前动能量的效果都会把判定打掉。敏捷不碰能量，
/// 所以降调与落幕能稳稳地同时触发。
///
/// 升级同时抬伤害与格挡（各 +2），落幕那 1 点敏捷不变。
/// </summary>
public sealed class Trill : BardCard
{
    /// <summary>落幕给的敏捷（固定 1，不随升级变化）。</summary>
    private const decimal DexterityGain = 1m;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat, BardKeywords.Finale];

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new BlockVar(8m, ValueProp.Move),
        new PowerVar<DexterityPower>(DexterityGain)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    public Trill()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //升调：费用比上一张牌更高 → 再打一段。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        });

        //降调：费用比上一张牌更低 → 改成防御。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        });

        //落幕：能量正好花光 → 获得敏捷。
        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature,
                DynamicVars["DexterityPower"].BaseValue, Owner.Creature, this);
        });
    }

    /// <summary>滑弦强制触发：升调 = 再打一段；降调 = 格挡；落幕 = 敏捷。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword == BardKeywords.Upbeat)
        {
            if (play?.Target is not { } target) return;
            await Attack(DynamicVars.Damage.BaseValue, play).Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
        else if (keyword == BardKeywords.Downbeat)
        {
            if (play is not { } cardPlay) return;
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
        else if (keyword == BardKeywords.Finale)
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature,
                DynamicVars["DexterityPower"].BaseValue, Owner.Creature, this);
        }
    }

    /// <summary>升级：伤害 6 → 8、格挡 8 → 10。敏捷不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
