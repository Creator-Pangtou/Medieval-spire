using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Cards;

namespace StS2Mod.ThiefCode.Modifiers;

/// <summary>
/// 殒命暗影的**"本质"** —— 贴在"变成别人复制"之后的那张牌上，让它**继续跟着变**。
///
/// ## 为什么必须有这个挂件
/// <see cref="CardCmd.Transform"/> 变出来的是全新卡，**不继承原卡的任何挂件**
/// （关键词、附魔、BaseLib 的 `CardModifier` 都不会跟过去）。所以"这张牌会一直变化"
/// 只能靠**每次变完立刻重新挂上去**的这个小东西来延续 —— 它就是设计稿里那句
/// "保留自己的本质"的落地。
///
/// 挂件的 `Amount` 顺便记住**"要不要保住保留"**（1 = 要）：
/// 本卡升级过 → 变身后新卡也要带 `CardKeyword.Retain`。
/// 为什么存在 Amount 里而不是写在代码里：变身后那张牌已经不是本卡了，
/// "原本是不是升级过"这个信息只能由挂件自己带着走。
///
/// ## 卡面**不动**，改走 hover
/// 第一版是在描述末尾**追加一行**（`ModifyDescriptionPost`）说明"这张还是殒命暗影"，
/// 但 2026-10-06 用户要求去掉 —— 有了鼠标悬停（<see cref="AddTips"/>）之后，
/// 那行字是重复信息，而且会把被复制牌的原本描述挤长。
/// 所以本类**不覆写 `ModifyDescriptionPost`**：变身之后的卡面与真牌逐字一致，
/// "它其实还是殒命暗影"这条信息只通过 hover 传达。
/// </summary>
public sealed class FatedShadowEssence : CardModifier
{
    /// <summary>把变身逻辑转交给 <see cref="FatedShadow.MimicAsync"/>（口径只有那一份）。</summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } card) return;

        await FatedShadow.MimicAsync(choiceContext, card, cardPlay);
    }

    /// <summary>
    /// 变身之后也要能 hover 出「殒命暗影：这张牌始终是你打出的上一张牌的复制」——
    /// 与卡自身的 `ExtraHoverTips` 用同一条（<see cref="FatedShadow.EssenceTip"/>）。
    /// </summary>
    public override void AddTips(List<IHoverTip> tips)
    {
        tips.Add(FatedShadow.EssenceTip);
    }

    /// <summary>
    /// 同一张牌上只留一个"本质"（重复贴没有意义，而且会让 `Amount` 的含义变含糊）。
    /// ⚠️ 这条与 <see cref="ToolGiftModifier"/> 相反：那边是"布尔效果不许叠"，
    /// 这边是"它本来就只有一份"。
    /// </summary>
    public override bool ApplyStacked(CardModifier newApplied) => true;
}
