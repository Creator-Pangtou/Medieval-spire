using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔法石（Magic Stone）——初始卡组里的技能牌：1 费，**本回合获得 1 点智慧**。
/// **守藏**：每当这张牌被保留时，给予随机敌人 1 层虚弱。
/// **升级只添加保留**（设计稿 2026-11-23 的「（保留）」），费用不变。
///
/// 基础版本**不带保留**——守藏不等于自带保留。
/// 默认回合末会被弃置；只有被别的效果保留（书签给的单回合保留等）时，
/// <see cref="ScholarCard.BeforeFlush"/> 才会调 <see cref="OnHoardRetainedAsync"/>。
/// 随机目标走 `Rng.CombatTargets`（多人两端一致）。
/// </summary>
public sealed class MagicStone : ScholarCard
{
    /// <summary>
    /// 只有守藏，**不带保留**：这张牌默认会在回合末被弃置，
    /// 只有被别的效果保留（书签的单回合保留、沉稳之类的全体保留）时才会触发守藏。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Wisdom", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom),
            HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)
        ]);

    public MagicStone()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<TemporaryWisdomPower>(
            choiceContext, owner.Creature, DynamicVars["Wisdom"].BaseValue, owner.Creature, this);
    }

    /// <summary>升级添加「保留」（设计稿：1 费技能：（保留）……）。</summary>
    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);

    /// <summary>守藏：被保留时给随机敌人 1 层虚弱。</summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } state) return;

        Creature? target = owner.RunState.Rng.CombatTargets.NextItem(state.HittableEnemies);
        if (target is null) return;

        //⚠️ cardSource 必须传 **null**：守藏触发不是"打出"。
        // 本体遗物「不安油灯」（UnsettlingLamp）的判定是——看到一张带 cardSource 的减益就把
        // 该来源牌挂起、之后只给这张牌翻倍，直到它**打出**后结束（AfterCardPlayed 收尾）。
        // 守藏触发的牌永远不会"被打出"，油灯会永久停在挂起状态：
        // 之后每次守藏虚弱都被 ×2，本场战斗也再不会给别的牌翻倍（2026-12-02 作者反馈）。
        await PowerCmd.Apply<WeakPower>(choiceContext, target, 1m, owner.Creature, null);
    }
}
