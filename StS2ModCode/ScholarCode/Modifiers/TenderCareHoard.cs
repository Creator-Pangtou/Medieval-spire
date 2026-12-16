using System;
using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using StS2Mod.ScholarCode.Keywords;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Modifiers;

/// <summary>
/// 「呵护」的**守藏挂件**——贴在被选中的手牌上，承载「守藏：这张牌的耗能减少 e」的**卡面文本**。
///
/// 为什么需要它：`守藏` 是 BaseLib 的自定义关键词，游戏**不会**把自定义关键词自动排进卡面，
/// 所以只 `ApplyKeyword(Hoard)` 时卡面什么都看不到（2026-11-26 作者反馈「只添加了保留，
/// 没有守藏的文本」）。这里照「变形卷轴」的做法用 CardModifier：
///   · `ModifyDescription` 往卡面末尾追加一行「守藏：这张牌的耗能减少 {Amount}。」；
///   · `AddTips` 挂「守藏」关键词的 hover（词条说明）。
///
/// 层数 = 呵护标记数：重复呵护时 `ApplyStacked` 合并 `Amount`（不会叠出多条挂件），
/// 所以文案里的数字跟着涨。**效果本体**仍由 `HoardEffects` 的 SpireField 标记驱动，
/// 挂件只负责显示（挂件施加失败也不影响效果）。
/// </summary>
public sealed class TenderCareHoard : CardModifier
{
    /// <summary>同一张牌只保留一份，重复施加只叠加层数。</summary>
    public override bool ApplyStacked(CardModifier newApplied)
    {
        if (newApplied is not TenderCareHoard) return false;

        Amount += newApplied.Amount;
        return true;
    }

    /// <summary>卡面追加：「守藏：这张牌的耗能减少 {Amount}。」</summary>
    public override void ModifyDescription(Creature? target, ref string description)
    {
        try
        {
            LocString line = GetLoc("descriptionLine");
            line.Add("Stacks", (decimal)Math.Max(1, Amount));

            string text = line.GetFormattedText();
            if (!string.IsNullOrEmpty(text))
            {
                description += "\n" + text;
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 呵护卡面文本生成失败: {e.Message}");
        }
    }

    /// <summary>悬停时补一条「守藏」关键词说明（卡面上的守藏不是关键词 chip）。</summary>
    public override void AddTips(List<IHoverTip> tips)
        => tips.Add(HoverTipFactory.FromKeyword(ScholarKeywords.Hoard));
}
