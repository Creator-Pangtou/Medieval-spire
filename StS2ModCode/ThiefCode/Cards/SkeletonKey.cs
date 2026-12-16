using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Modifiers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 万能钥匙（Skeleton Key）—— **稀有**工具 token：1（0）费技能，**选择一张手牌中的能力牌，
/// 使其获得重放**。消耗。
///
/// ## 实现照抄本体「变形」`Transfigure`（亡灵契约师那张）
/// 核心只有一行：<c>card.BaseReplayCount++</c> —— 引擎的"重放层数"就存在卡的这个字段上，
/// `CardModel.GeneratePlayCount` 会把它算进 `GetEnchantedReplayCount() + 1`，
/// 所以**加几层就打几次**。
///
/// ⚠️ **不要再用 `CardModifier` + `ModifyCardPlayCount` 那套**（本卡第一版就是那么写的）：
///  · 钩子只在"每次被问到打几次"时返回 `playCount + 1`，**同一张牌贴两个 modifier 也只加一次**；
///  · 而 `BaseReplayCount++` 是**加在卡的字段上**，贴两次就是 2 层 → 打三次 ✓
///    （用户 2026-10-06 明确要求"同一张牌多次添加重放会提高重放次数"）。
///  · 另外字段版本会触发 `ReplayCountChanged`，卡面自己会刷新。
///
/// ⚠️ **文案与 hover 都不用我们操心**（2026-10-14 纠正）：`GetEnchantedReplayCount() > 0` 时，
/// 本体在 `CardModel.GetDescriptionForPile` 里**自己把「重放 N」拼进卡面描述**
/// （`static_hover_tips.REPLAY.extraText`，`{Times}` = 重放层数），悬停也自动挂。
/// ⇒ 我们**只需要那一句 `BaseReplayCount++`**；多挂一件"显示章"反而会在卡面上出现两条一模一样的行。
///
/// 悬停用 <c>StaticHoverTip.ReplayStatic</c>（不带数字的"重放"说明，与 `Transfigure` 同款）。
///
/// 升级只减费（设计稿的 `1（0）费`）。
/// </summary>
public sealed class SkeletonKey : ThiefTool
{
    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [.. base.CanonicalKeywords, CardKeyword.Exhaust];

    /// <summary>卡面提到「重放」→ 挂上本体的重放悬停（`Transfigure` 用的就是这一条静态说明）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.ReplayStatic)
    ];

    public SkeletonKey()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            card => card.Type == CardType.Power,
            this)).FirstOrDefault();

        //手牌里没有能力牌（或玩家没选）——什么都不发生，本牌的"消耗"照常生效。
        if (chosen is null) return;

        //见类注释：这就是"使其获得重放"，多次添加会累积层数。
        chosen.BaseReplayCount++;

        //⚠️ **不要再挂任何显示用的 modifier**：卡面那一行「重放 N」**引擎自己会追加** ——
        //   `GetDescriptionForPile` 在 `GetEnchantedReplayCount() > 0` 时把
        //   `static_hover_tips.REPLAY.extraText`（「[gold]重放[/gold] {Times}。」）拼进描述，
        //   数字直接取自 `BaseReplayCount` ⇒ 叠几层就显示几，不需要我们维护任何文案。
        //   曾经挂过一件纯显示章（`SkeletonKeyGift`），结果卡面上**出现两条一模一样的「重放1。」**
        //   （引擎那条 + 我们那条；2026-10-14 线上玩家报），该章已删除。
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
