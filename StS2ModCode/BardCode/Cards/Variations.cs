using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 变奏曲（Variations）——1 费能力（罕见）。
/// [升调]：回合结束时，获得 4（5）层活力。[降调]：回合结束时，获得 4（5）层韵律。
///
/// 2026-10-30 与「迸发」**对调了效果**：这条"按当时成立的关键词二选一、挂回合末 power"
/// 的效果原属迸发；迸发改成"琴音数值 +1"的新能力。
///
/// 这张牌**不给自己上状态，而是按当时成立的那个关键词，二选一地施加一个能力**：
/// 升调 → <see cref="SurgeVigorPower"/>，降调 → <see cref="SurgeCadencePower"/>。
/// 两个关键词数学上互斥，所以只会拿到其中一个 ✓
/// ——**费用与上一张相同时两个都不成立，这张牌就白打了**（设计上如此，是它的风险）。
///
/// 走 TriggerUpbeat/TriggerDownbeat 包装，所以合奏形态下每次触发都会各施加一层，
/// 层数叠加 = 每回合给的层数翻倍。
/// </summary>
public sealed class Variations : BardCard
{
    /// <summary>回合结束时给的层数（基础 4，升级 5）——设计稿里的 `4（5）层`。</summary>
    private const string PerTurnKey = "PerTurn";

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(PerTurnKey, 4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    public Variations()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        decimal perTurn = DynamicVars[PerTurnKey].BaseValue;

        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<SurgeVigorPower>(choiceContext, Owner.Creature, perTurn, Owner.Creature, this);
        });

        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<SurgeCadencePower>(choiceContext, Owner.Creature, perTurn, Owner.Creature, this);
        });
    }

    /// <summary>滑弦强制触发：升调 = 活力 power；降调 = 韵律 power。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        decimal perTurn = DynamicVars[PerTurnKey].BaseValue;

        if (keyword == BardKeywords.Upbeat)
        {
            await PowerCmd.Apply<SurgeVigorPower>(choiceContext, Owner.Creature, perTurn, Owner.Creature, this);
        }
        else if (keyword == BardKeywords.Downbeat)
        {
            await PowerCmd.Apply<SurgeCadencePower>(choiceContext, Owner.Creature, perTurn, Owner.Creature, this);
        }
    }

    /// <summary>升级：每回合层数 4 → 5。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[PerTurnKey].UpgradeValueBy(1m);
    }
}
