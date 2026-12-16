using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens;   // NDeckViewScreen / NCardsViewScreen
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Testing;

/// <summary>
/// 【测试功能】"本局卡池"面板 —— **直接复用本体的牌组界面**（<see cref="NDeckViewScreen"/>），
/// 只是把它要显示的牌从"牌组"换成"本局抽到的其他职业牌"。
///
/// 这样做的理由（作者要求"点开后也类似于牌组"）：本体的牌组界面自带网格排布、四向焦点、
/// 卡牌悬停放大、点开细看、四种排序按钮，全都在一个**场景**里，模组不可能"继承"它
/// （`ShowScreen` 是从 `.tscn` 实例化的，实例的类被场景钉死）。所以正确做法是**照常打开它**，
/// 再在两个时机把内容换掉：
///  · <see cref="ReadyPatch"/> —— 它 `_Ready()` 从牌组抄完 `_cards` 之后，换成我们的清单并重画；
///  · <see cref="PileChangedPatch"/> —— 牌组变化时它会把 `_cards` 抄回牌组（那样一改牌组
///    这个面板就"变回牌组"了），所以开着本面板时直接掐掉那条回调。
///
/// ⚠️ 这一切靠 <see cref="Active"/> 这个开关收窄：只有**从我们的按钮**进来才生效，
/// 玩家自己按 D 看牌组时行为完全不变。
///
/// ⚠️ 与 <see cref="CrossPoolInjection"/> 同属一块【测试功能】，删除 `ThiefCode/Testing/` 即彻底移除。
/// </summary>
public static class PoolViewMode
{
    /// <summary>"这次打开的是本局卡池、不是牌组"。</summary>
    public static bool Active { get; private set; }

    /// <summary>打开面板前调用。</summary>
    public static void Enter() => Active = true;

    /// <summary>关闭时调用（按钮自己关、或玩家按 Esc 走 <see cref="ClosedPatch"/>）。</summary>
    public static void Leave() => Active = false;

    /// <summary>本面板底部那行说明用的本地化键（写在已有的 powers 表里，见 localization）。</summary>
    internal const string LocTable = "powers";
    internal const string LocKey = "STS2MOD-POOL_VIEW";

    /// <summary>把这份清单塞进牌组界面（<paramref name="screen"/> 就是刚 `_Ready` 完的那个）。</summary>
    internal static void Fill(NDeckViewScreen screen, IReadOnlyList<CardModel> cards)
    {
        //⚠️ 这几个成员在本体里是 protected/private —— 靠 csproj 里的 Krafs.Publicizer 才可见
        //   （本工程注释写明"允许访问原本 private/protected 成员"，跨池注入那处也用了同一条通道）。
        screen._cards = [.. cards];

        //底部那行字：默认会显示"牌组"那套说明，这里换成我们自己的。
        screen._bottomLabel.Text = new LocString(LocTable, LocKey + ".description").GetFormattedText();

        //重画（`DisplayCards` 是 private，Publicizer 之后可以直接调）。
        screen.DisplayCards();
    }

    /// <summary>
    /// 牌组界面 `_Ready` 之后：如果是"本局卡池"模式，把牌表换掉。
    /// **postfix 天然在本体 `_Ready` 全部跑完之后执行**（`_cards` 已经从牌组抄好、`DisplayCards()` 也画过一遍了），
    /// 所以这里同步换完再重画一次即可，不需要等帧。
    /// </summary>
    [HarmonyPatch(typeof(NDeckViewScreen), "_Ready")]
    internal static class ReadyPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NDeckViewScreen __instance)
        {
            try
            {
                if (!Active) return;
                if (__instance._player is not { } player) return;

                Fill(__instance, CrossPoolInjection.Extras(
                    player.UnlockState, player.RunState.CardMultiplayerConstraint));
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】本局卡池：换牌表失败（面板会显示成牌组）: {e.Message}");
            }
        }
    }

    /// <summary>牌组内容变化 → 本体要把 `_cards` 抄回牌组：开着本面板时掐掉。</summary>
    [HarmonyPatch(typeof(NDeckViewScreen), "OnPileContentsChanged")]
    internal static class PileChangedPatch
    {
        [HarmonyPrefix]
        private static bool Prefix() => !Active;
    }

    /// <summary>面板关掉（X / Esc / 再点一次按钮）时复位开关，别影响下一次正常看牌组。</summary>
    [HarmonyPatch(typeof(NDeckViewScreen), nameof(NDeckViewScreen.AfterCapstoneClosed))]
    internal static class ClosedPatch
    {
        [HarmonyPostfix]
        private static void Postfix() => Leave();
    }
}
