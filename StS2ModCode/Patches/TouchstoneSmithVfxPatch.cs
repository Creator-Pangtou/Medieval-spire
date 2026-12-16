using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Relics;

namespace StS2Mod.ScholarCode.Patches;

/// <summary>
/// 试金石：把"额外随机升级的那张牌"一起塞进铁匠的敲牌特效。
///
/// 流程：`SmithRestSiteOption.OnSelect` → 升级自选牌 → `Hook.AfterRestSiteSmith`
/// （<see cref="Touchstone"/> 在这里额外升一张并暂存）→ UI 之后才调
/// `DoLocalPostSelectVfx`，而它用私有字段 `_selection` 创建 `NCardSmithVfx`。
/// 本补丁在 VFX 方法的 prefix 里把暂存的牌 append 进 `_selection`，
/// 特效就会同时展示「自选的一张」和「随机的一张」（作者 2026-11-29 要求）。
///
/// 注：prefix 在 async 方法体（含第一个 await 之前）执行之前跑，所以改动一定先于
/// `NCardSmithVfx.Create(_selection.ToArray())`。
/// </summary>
[HarmonyPatch(typeof(SmithRestSiteOption), nameof(SmithRestSiteOption.DoLocalPostSelectVfx),
    new[] { typeof(CancellationToken) })]
internal static class TouchstoneSmithVfxPatch
{
    private static readonly AccessTools.FieldRef<SmithRestSiteOption, IEnumerable<CardModel>> SelectionRef =
        AccessTools.FieldRefAccess<SmithRestSiteOption, IEnumerable<CardModel>>("_selection");

    private static readonly AccessTools.FieldRef<RestSiteOption, Player> OwnerRef =
        AccessTools.FieldRefAccess<RestSiteOption, Player>("<Owner>k__BackingField");

    [HarmonyPrefix]
    private static void AppendExtraUpgrade(SmithRestSiteOption __instance)
    {
        Player owner = OwnerRef(__instance);
        CardModel? extra = Touchstone.TakePendingExtraUpgrade(owner);
        if (extra is null) return;

        IEnumerable<CardModel>? selection = SelectionRef(__instance);
        SelectionRef(__instance) = selection is null
            ? [extra]
            : selection.Append(extra).ToList();
    }
}
