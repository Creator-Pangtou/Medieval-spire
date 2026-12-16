using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ThiefCode.Modifiers;

/// <summary>
/// 「小工具贴给一张手牌」的共同基类 —— 三张稀有工具（软底鞋 / 万能钥匙 / 爪钩）都做同一件事：
/// **选择手牌里某一种类型的牌，让它"获得"一个额外效果**。
///
/// ## 为什么用 BaseLib 的 `CardModifier` 而不是自己写补丁
/// 它天生就是干这个的（BaseLib 自己的说明：*"A model that is attached to a card to modify its
/// behavior. Receives all combat hooks, and is capable of modifying the card's description."*）：
///  · `CardModifier.AddModifier&lt;T&gt;(card, 1)` 挂上去，随卡走、**会被存进存档**（挂的是战斗克隆，
///    所以战斗结束即消失，不会污染牌组）；
///  · BaseLib 用一个 `ModHelper.SubscribeForCombatStateHooks` 订阅把所有"在场牌的 modifier"
///    注册成**战斗钩子监听者** → 子类直接覆写 `AfterCardPlayed` 即可，不需要自己的 Harmony 补丁；
///  · 卡面描述由 <see cref="ModifyDescriptionPost"/> 追加一行，loc 走 **`card_modifiers` 表**
///    （`localization/{zhs,eng}/card_modifiers.json`，键 = `&lt;ID&gt;.description`）。
///
/// ## 叠加：一件 modifier，`Amount` 记"贴了几次"（2026-10-14 作者要求）
/// BaseLib 的合成入口是 `CardModifier.ApplyInternal`：
/// <code>
/// if (!card.TryGetModifier(Id, out var existing) || !existing.ApplyStacked(this)) 插入新实例;
/// </code>
/// 也就是说"已挂着的同款"的 <see cref="ApplyStacked"/> 被调用、返回 true 时**新实例被吸收掉**。
/// 本基类就在那里把次数累加进 <see cref="CardModifier.Amount"/>：
/// 于是同一张牌贴两件软底鞋 = 一件 modifier、Amount = 2 → 打它时**产 2 点能量**、卡面写"获得 ee"。
///
/// ⓘ `Amount` 是 BaseLib 自带且**会被序列化**的字段（`ModifierSave.Amount`），所以打多少件、
///   存读档之后都还在。`GetLoc()` 还会**白送**一个 `{Amount}` 占位符、并把本 modifier 的
///   `DynamicVars` 一起灌进文案 —— 所以三件工具的卡面文案全都直接用 `{Amount}` 写次数。
///
/// ## 一条纪律
///  · **追加时机用 `ModifyDescriptionPost`（后置）而不是前置**：`GetLoc().GetFormattedText()`
///    已经把占位符（含能量图标）格式化完了，前置的话这段成品文本还会被引擎再走一遍格式化。
///
/// ⚠️ **"重放"整条路都不走 modifier**（万能钥匙的第一版是 modifier 当效果，已删）：
///  · **效果**：重放要"贴几次就叠几层"，而 modifier 的 `ModifyCardPlayCount` 无论贴几个都只能把
///    playCount 加一 —— 正解是直接改卡自己的字段 `CardModel.BaseReplayCount++`（本体 `Transfigure` 的做法）；
///  · **文案**：**引擎自己就会画** —— `CardModel.GetDescriptionForPile` 在
///    `GetEnchantedReplayCount() > 0` 时把 `static_hover_tips.REPLAY.extraText`（「重放 {Times}。」）
///    拼进卡面描述，`{Times}` 直接取自重放层数。
///    ⚠️ 2026-10-14 教训：我们曾额外挂一件"纯显示章"来补这行字，结果卡面上出现**两条一模一样的
///    「重放1。」**（引擎那条 + 我们那条，线上玩家报）。**别再给"引擎已经会画的东西"加显示章。**
/// </summary>
public abstract class ToolGiftModifier : CardModifier
{
    /// <summary>把"这张牌获得了什么（几次）"追加到卡面描述最后一行（loc 在 `card_modifiers` 表）。</summary>
    public override void ModifyDescriptionPost(Creature? target, ref string description)
    {
        description = description + "\n" + GetLoc().GetFormattedText();
    }

    /// <summary>
    /// 再贴一件同款 → **并进已经挂着的那一件**（次数累加），而不是挂第二件。
    /// 见类注释：BaseLib 在"已有同 id modifier"时会调用本方法，返回 true 即吸收掉新实例。
    /// </summary>
    public override bool ApplyStacked(CardModifier newApplied)
    {
        Amount += newApplied.Amount;
        return true;
    }
}
