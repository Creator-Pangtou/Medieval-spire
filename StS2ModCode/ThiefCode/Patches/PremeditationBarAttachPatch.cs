using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.ThiefCode.UI;
using StS2Mod.ThiefCode.Config;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Patches;

/// <summary>
/// 给**玩家角色**挂上头顶的预谋分段槽。
///
/// ## 为什么补 `NCreature._Ready`
/// 按本体自己的执行顺序，走到这个方法末尾时：`Visuals` 已经 `AddChildSafely` 进树并
/// `MoveChildSafely(Visuals, 0)` 挪到 0 号、`Visuals.Position` 已被归零、
/// `UpdateBounds(Visuals)` 也已经跑完（`%Bounds` 是最终值）、远程玩家判定也备好了。
/// 本体自己的 `NOrbManager` 就是在这一步挂到 `NCreature` 上的 —— 我们跟它同层，后加 → 画得更靠上。
///
/// ## 为什么挂在 `NCreature` 而不是 `NCreatureVisuals`
/// 后者免疫 `SurroundedPower` 的转身，但 `NCreature.AnimShake` 动的正是它的 `Position` ——
/// 受击时槽会跟着晃。挂在 `NCreature` 则两者都免疫。详见 <see cref="PremeditationBar"/>。
///
/// ## 给谁挂
/// **所有玩家生物**（含多人下队友的）——预谋存在 power 里、本来就同步，把队友的槽也画出来是有用信息。
/// 若嫌杂乱，加一句 `LocalContext.IsMe(__instance.Entity)` 即可只画自己的。
///
/// 敌人/宠物/图鉴一律跳过（`Entity.IsPlayer` 那道闸）。
/// </summary>
[HarmonyPatch(typeof(NCreature), "_Ready")]
internal static class PremeditationBarAttachPatch
{
    /// <summary>槽的节点名，用于防止重复挂载（复活/重建走的是同一个 NCreature，正常不会重复）。</summary>
    private const string BarNodeName = "PremeditationBar";

    [HarmonyPostfix]
    private static void Postfix(NCreature __instance)
    {
        try
        {
            if (!CharacterToggles.IsEnabled(CharacterToggles.ThiefEntry)) return;
            if (__instance.Entity is not { IsPlayer: true } creature) return;
            if (creature.Player is null) return;

            if (__instance.Visuals is not { } visuals) return;

            if (__instance.GetNodeOrNull<PremeditationBar>(BarNodeName) is not null) return;

            var bar = new PremeditationBar(creature, visuals)
            {
                Name = BarNodeName,
            };

            __instance.AddChild(bar);
        }
        catch (Exception e)
        {
            //补丁绝不能把战斗拖垮：出问题就只是没有这条槽。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 预谋槽挂载失败（该角色的预谋槽不会显示）: {e.Message}");
        }
    }
}
