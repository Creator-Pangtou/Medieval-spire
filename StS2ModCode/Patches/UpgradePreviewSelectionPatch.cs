using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// 「本次手牌选择要显示升级预览」的开关（主线程使用，选牌是玩家交互）。
///
/// · <see cref="Active"/>：把这次选择切到 <see cref="NPlayerHand.Mode.UpgradeSelect"/>，
///   单选 + 选中时显示本体自带的「升级前/后」对比面板（门道、书签 1 张的情况）。
/// · <see cref="HoverPreview"/>：保持普通多选（UpgradeSelect 只支持单选），
///   但**选牌期间悬停可升级的牌**会显示同一块对比面板（书签+ 一次选 2 张时用）。
///
/// ⚠️ 悬停预览**不能**用 `NCard.ShowUpgradePreview()`：它只是把卡面切到
/// `CardPreviewMode.Upgrade`，而 `DamageVar`/`BlockVar` 的 `UpdateCardPreview` 读的都是
/// `BaseValue`——**数值不会变成升级后的**，只有 `{IfUpgraded:...}` 的文案分支会变，
/// 看起来等于"没有预览"（2026-11-25 作者反馈）。
/// 真正的升级预览是**克隆一张牌并 `UpgradeInternal()`**（本体 `NUpgradePreview.Reload` 的做法），
/// 所以这里把 `NPlayerHand` 私有字段 `_upgradePreviewContainer` / `_upgradePreview` 借出来，
/// 悬停时 `preview.Card = 卡牌模型`，由本体自己生成前后对比。
/// （每次换牌都会克隆一个战斗牌模型，和本体 UpgradeSelect 单选用一次是同一机制；
///   只在选牌期间、鼠标真正换牌时触发，量级可控。）
/// </summary>
internal static class UpgradePreviewSelection
{
    internal static bool Active;

    internal static bool HoverPreview;

    // 懒初始化：本体改字段名时只在第一次用的时候报一次 Warn，不会把整个类的静态构造炸掉。
    private static bool _refsReady;
    private static bool _refsFailed;
    private static AccessTools.FieldRef<NPlayerHand, Control>? _previewContainerField;
    private static AccessTools.FieldRef<NPlayerHand, NUpgradePreview>? _previewField;

    private static bool EnsureRefs()
    {
        if (_refsReady) return true;
        if (_refsFailed) return false;

        try
        {
            _previewContainerField = AccessTools.FieldRefAccess<NPlayerHand, Control>("_upgradePreviewContainer");
            _previewField = AccessTools.FieldRefAccess<NPlayerHand, NUpgradePreview>("_upgradePreview");
            _refsReady = true;
            return true;
        }
        catch (Exception e)
        {
            _refsFailed = true;
            MainFile.Logger.Warn($"[{MainFile.ModId}] 找不到 NPlayerHand 的升级预览字段（本体改版？）: {e.Message}");
            return false;
        }
    }

    /// <summary>悬停可升级的牌：显示本体的升级前后对比面板。</summary>
    internal static void ShowHoverPreview(CardModel card)
    {
        if (NPlayerHand.Instance is not { } hand) return;

        try
        {
            if (!EnsureRefs()) return;

            NUpgradePreview preview = _previewField!(hand);
            if (preview.Card == card) return;

            _previewContainerField!(hand).Visible = true;
            preview.Card = card;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 书签悬停升级预览失败: {e.Message}");
        }
    }

    /// <summary>移开鼠标 / 选牌结束：收起面板并清掉预览卡（清掉很重要——本体在
    /// `OnSelectModeSourceFinished` 里会把 `_upgradePreview.Card` 再 Add 回手牌）。</summary>
    internal static void HideHoverPreview()
    {
        if (NPlayerHand.Instance is not { } hand) return;
        ClearPreview(hand);
    }

    /// <summary>清掉指定手牌界面的预览卡并收起面板。</summary>
    internal static void ClearPreview(NPlayerHand hand)
    {
        try
        {
            if (!EnsureRefs()) return;

            NUpgradePreview preview = _previewField!(hand);
            if (preview.Card != null) preview.Card = null;

            _previewContainerField!(hand).Visible = false;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 收起升级预览失败: {e.Message}");
        }
    }
}

/// <summary>
/// 把 `NPlayerHand.SelectCards` 的模式参数 `mode`（第 4 个参数）在开关打开时改成
/// `UpgradeSelect`——这样即使我们走的是多人同步的 <c>CardSelectCmd.FromHand</c>
/// （它内部只传 3 个参数、默认 SimpleSelect），也能拿到升级预览界面。
///
/// 为什么不用 `CardSelectCmd.FromHandForUpgrade`：那个 API 固定单选 + **只过滤可升级牌**，
/// 而我们要允许选已满级牌（只保留），并且多选时还得一次选完。
/// </summary>
[HarmonyPatch(typeof(NPlayerHand), nameof(NPlayerHand.SelectCards))]
internal static class NPlayerHandUpgradePreviewModePatch
{
    [HarmonyPrefix]
    private static void Prefix(ref NPlayerHand.Mode __3)
    {
        if (UpgradePreviewSelection.Active)
        {
            __3 = NPlayerHand.Mode.UpgradeSelect;
        }
    }
}

/// <summary>
/// 书签+（<see cref="UpgradePreviewSelection.HoverPreview"/>）选牌收尾前清掉预览卡。
///
/// 多选（SimpleSelect）下预览卡只是悬停展示，原牌 holder 仍留在手牌；若此时不清，
/// 本体 `OnSelectModeSourceFinished` 会无条件 `Add(NCard.Create(_upgradePreview.Card))`，
/// 同一张牌在手牌里出现**两个节点**——书签随后把它升级，两个节点都显示成「X+」，
/// 看起来就是多了一张复制（2026-12-02 玩家报「书签+升级复习后多出一张复习+」）。
///
/// 必须在原方法体**之前**清：`source: null` 时它是在 `await FromHand` 返回前同步执行的，
/// 书签里的 finally 清理来不及。
/// </summary>
[HarmonyPatch(typeof(NPlayerHand), "OnSelectModeSourceFinished")]
internal static class NPlayerHandClearHoverPreviewPatch
{
    [HarmonyPrefix]
    private static void Prefix(NPlayerHand __instance)
    {
        if (!UpgradePreviewSelection.HoverPreview) return;
        UpgradePreviewSelection.ClearPreview(__instance);
    }
}

/// <summary>
/// 书签+（一次多选 2 张）时的**悬停升级预览**：选牌期间把鼠标悬停到可升级的牌上，
/// 显示本体的升级前后对比面板；移开鼠标收起。
/// 满级牌没有可预览的变化，不弹面板；可多次升级的牌（魔法匕首）照常弹。
/// </summary>
[HarmonyPatch(typeof(NHandCardHolder), "DoCardHoverEffects")]
internal static class BookmarkHoverUpgradePreviewPatch
{
    [HarmonyPostfix]
    private static void Postfix(NHandCardHolder __instance, bool isHovered)
    {
        if (!UpgradePreviewSelection.HoverPreview) return;
        if (__instance.CardNode is not { } node) return;
        if (node.Model is not { } card) return;

        if (!isHovered)
        {
            UpgradePreviewSelection.HideHoverPreview();
            return;
        }

        // 满级（无法再升级）的牌没有可预览的变化，不弹面板；
        // 可多次升级的牌（魔法匕首）照常弹，预览下一级（如 +2）是正常的。
        if (!card.IsUpgradable) return;
        UpgradePreviewSelection.ShowHoverPreview(card);
    }
}
