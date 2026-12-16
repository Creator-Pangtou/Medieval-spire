using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.StS2ModCode;
using StS2Mod.ThiefCode.Config;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 把光环球挂到战斗界面上（只在真正的战斗 <see cref="NCombatUi"/> 里）。
///
/// ⚠️ `NCombatPilesContainer` 这套场景也被选牌界面复用；只在**祖先链里含**
/// <see cref="NCombatUi"/> 时创建光环球，否则选牌界面也会长出一个球。
///
/// 光环球按**子节点名**查找（<see cref="OrbName"/>），不再用 ConditionalWeakTable 记映射——
/// 2026-11-08 实测 `Initialize` postfix 里查不到 `_Ready` 时登记的那颗球（防脚本节点重建/
/// 包装实例差异），改成 GetNodeOrNull 后与 Godot 的节点树同源，不存在键对不上的问题。
/// </summary>
[HarmonyPatch(typeof(NCombatPilesContainer), nameof(NCombatPilesContainer._Ready))]
internal static class AuraPileOrbAttachPatch
{
    internal const string OrbName = "AuraPileOrb";

    [HarmonyPostfix]
    private static void Postfix(NCombatPilesContainer __instance)
    {
        try
        {
            if (!CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry)) return;
            if (!IsInsideCombatUi(__instance)) return;
            if (__instance.GetNodeOrNull<NAuraPileButton>(OrbName) != null) return;

            var orb = new NAuraPileButton { Name = OrbName };
            __instance.AddChild(orb);

            // Godot 正常会在这里同步触发 _Ready；显式再调一次是兜底：
            // 自定义脚本类没被注册给 Godot 时 _Ready 不会跑。
            orb.EnsureBuilt();

            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 光环球已挂载（容器父节点 {__instance.GetParent()?.GetType().Name}）");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] AuraPileOrbAttachPatch failed: {e.Message}");
        }
    }

    /// <summary>容器是否在真正的战斗 UI 下（排除选牌界面复用的同一套场景）。</summary>
    internal static bool IsInsideCombatUi(Node node)
    {
        for (Node? current = node.GetParent(); current != null; current = current.GetParent())
        {
            if (current is NCombatUi) return true;
        }
        return false;
    }

    public static bool TryGet(NCombatPilesContainer container, out NAuraPileButton orb)
    {
        orb = container.GetNodeOrNull<NAuraPileButton>(OrbName)!;
        return orb != null;
    }
}

[HarmonyPatch(typeof(NCombatPilesContainer), nameof(NCombatPilesContainer.Initialize))]
internal static class AuraPileOrbInitializePatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatPilesContainer __instance, Player player)
    {
        try
        {
            if (!CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry)) return;
            if (!AuraPileOrbAttachPatch.IsInsideCombatUi(__instance)) return;

            if (!AuraPileOrbAttachPatch.TryGet(__instance, out NAuraPileButton orb))
            {
                MainFile.Logger.Warn(
                    $"[{MainFile.ModId}] 光环球绑定失败：战斗容器里没有 {AuraPileOrbAttachPatch.OrbName}");
                return;
            }

            orb.Initialize(player);
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 光环球已绑定玩家 {player.NetId}（光环堆 {orb.PileCardCount} 张）");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] AuraPileOrbInitializePatch failed: {e.Message}");
        }
    }
}

/// <summary>
/// 兜底绑定：战斗 UI 正式 <see cref="NCombatUi.Activate"/> 时再绑一次。
/// 万一 `Initialize` 早于光环球创建（或没被调用），这里也能把玩家绑上。
/// </summary>
[HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Activate))]
internal static class AuraPileOrbActivatePatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatUi __instance, CombatState state)
    {
        try
        {
            if (!CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry)) return;
            Player? player = LocalContext.GetMe((ICombatState?)state);
            if (player == null) return;

            var container = __instance.GetNodeOrNull<NCombatPilesContainer>("%CombatPileContainer");
            if (container == null)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] Activate：找不到 %CombatPileContainer");
                return;
            }

            if (!AuraPileOrbAttachPatch.TryGet(container, out NAuraPileButton orb))
            {
                MainFile.Logger.Warn(
                    $"[{MainFile.ModId}] Activate：容器里没有光环球（父={container.GetParent()?.GetType().Name}）");
                return;
            }

            orb.Initialize(player);
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 光环球在 Activate 兜底绑定（玩家 {player.NetId}，堆 {orb.PileCardCount} 张）");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] AuraPileOrbActivatePatch failed: {e.Message}");
        }
    }
}

[HarmonyPatch(typeof(NCombatPilesContainer), nameof(NCombatPilesContainer.AnimOut))]
internal static class AuraPileOrbAnimOutPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatPilesContainer __instance)
    {
        if (!CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry)) return;
        if (AuraPileOrbAttachPatch.TryGet(__instance, out NAuraPileButton orb))
        {
            orb.AnimOut();
        }
    }
}

[HarmonyPatch(typeof(NCombatPilesContainer), nameof(NCombatPilesContainer.Enable))]
internal static class AuraPileOrbEnablePatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatPilesContainer __instance)
    {
        if (!CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry)) return;
        if (AuraPileOrbAttachPatch.TryGet(__instance, out NAuraPileButton orb) && orb.Visible)
        {
            orb.Enable();
        }
    }
}

[HarmonyPatch(typeof(NCombatPilesContainer), nameof(NCombatPilesContainer.Disable))]
internal static class AuraPileOrbDisablePatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatPilesContainer __instance)
    {
        if (!CharacterToggles.IsEnabled(CharacterToggles.PaladinEntry)) return;
        if (AuraPileOrbAttachPatch.TryGet(__instance, out NAuraPileButton orb))
        {
            orb.Disable();
        }
    }
}
