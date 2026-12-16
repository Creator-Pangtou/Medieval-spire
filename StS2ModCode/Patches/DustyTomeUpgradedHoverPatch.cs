using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Saves;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 达弗的先古遗物「尘封魔典」（<see cref="DustyTome"/>）的悬停预览改用**升级后**的卡牌数据。
///
/// 原版实现（0.111/0.113/0.114 同款）：<c>AncientCard</c> 的 setter 用**典范（未升级）模型**拼提示——
///   <c>cardModel.HoverTips.Concat(FromCard(cardModel, upgrade: true))</c>
/// 即：主卡预览是升级版（upgrade:true），但嵌套的「对子卡」提示来自未升级模型的 ExtraHoverTips。
/// 对本模组的古老法典 / 禁忌之书（守藏互相变化、`FromCard<对子>(IsUpgraded)`）就出现
/// 「禁忌之书+ 的预览里，对子古老法典显示成未升级、没有保留」——2026-12-09 作者截图反馈。
///
/// ## 修法（2026-12-10 收窄口径：只挂 getter，不碰 setter、不反射私有字段）
/// 旧实现是 <c>AncientCard</c> setter 的 postfix + <c>AccessTools.Field("_extraHoverTips")</c> 反射
/// 改私有字段——能用，但它是本补丁里最脆的部分（私有字段改名/换存储形态就失效、还要在 setter
/// 执行中途写内部状态）。现在改挂 **<c>ExtraHoverTips</c> getter 的 postfix**：
///   `RelicModel.HoverTips`（非虚）把 protected virtual 的 `ExtraHoverTips` 拼进去，虚调用落到
///   DustyTome 的 override —— 在 getter 层把返回值换成「升级版重建」的列表即可，效果与改字段完全一致。
/// 只用到公开 API（<c>AncientCard</c> / <c>HoverTips</c> / <c>HoverTipFactory.FromCard</c>），
/// 不改任何模型内部状态；结果按 <see cref="ModelId"/> 缓存（UI 每次悬停都会取，重建要克隆卡牌）。
///
/// 重建方式与原版 / <c>FromCard(…, upgrade:true)</c> 内部同款：
/// <c>MutableClone → UpgradeInternal → FinalizeUpgradeInternal</c>，
/// 于是嵌套对子卡与关键词（如升级才有的保留）全部按升级版显示。
/// 只影响尘封魔典这一件遗物的悬停展示，不影响百科（百科按被查看卡自身的升级状态渲染，本来就正确）。
/// 异常一律吞掉：重建失败就用原版 setter 已经算好的提示，绝不影响事件流程。
/// </summary>
[HarmonyPatch(typeof(DustyTome), "ExtraHoverTips", MethodType.Getter)]
internal static class DustyTomeUpgradedHoverPatch
{
    /// <summary>按目标卡 id 缓存升级版提示列表（典范卡跨实例共享，UI 悬停会反复取）。</summary>
    private static readonly Dictionary<ModelId, List<IHoverTip>> Cache = new();

    [HarmonyPostfix]
    private static void Postfix(DustyTome __instance, ref IEnumerable<IHoverTip> __result)
    {
        try
        {
            if (__instance.AncientCard is not { } id) return;
            if (Cache.TryGetValue(id, out List<IHoverTip>? cached))
            {
                __result = cached;
                return;
            }

            CardModel? canonical = SaveUtil.CardOrDeprecated(id);
            if (canonical is null) return;

            CardModel upgraded = (CardModel)canonical.MutableClone();
            // 版本兼容：0.111 是 UpgradeInternal()，0.114 是 UpgradeInternal(bool silent)。
            // 直接写无参调用在 0.114 上会在 JIT 本方法时抛 MissingMethodException（try/catch 拦不住），
            // 第一次打开遗物图鉴就会中断 LoadRelics、所有图标不显示（2026-12-10 实机）。
            InvokeUpgradeInternal(upgraded);
            upgraded.FinalizeUpgradeInternal();

            List<IHoverTip> tips = upgraded.HoverTips
                .Concat(new IHoverTip[] { HoverTipFactory.FromCard(upgraded) })
                .ToList();

            Cache[id] = tips;
            __result = tips;
        }
        catch (Exception e)
        {
            // 重建失败就保留原版 getter 的结果（setter 已经算好的未升级提示），绝不影响事件流程。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 尘封魔典悬停重建失败（保留原版提示）: {e.Message}");
        }
    }

    /// <summary>
    /// 0.111: <c>UpgradeInternal()</c>；0.114: <c>UpgradeInternal(bool silent = false)</c>。
    /// 用反射取运行时实际存在的重载，避免编译期绑定到旧签名导致 JIT MissingMethodException。
    /// </summary>
    private static void InvokeUpgradeInternal(CardModel card)
    {
        MethodInfo? noArg = typeof(CardModel).GetMethod(
            "UpgradeInternal",
            BindingFlags.Instance | BindingFlags.Public,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);
        if (noArg != null)
        {
            noArg.Invoke(card, null);
            return;
        }

        MethodInfo? withSilent = typeof(CardModel).GetMethod(
            "UpgradeInternal",
            BindingFlags.Instance | BindingFlags.Public,
            binder: null,
            types: [typeof(bool)],
            modifiers: null);
        if (withSilent == null)
        {
            throw new MissingMethodException("CardModel.UpgradeInternal");
        }

        withSilent.Invoke(card, [false]);
    }
}
