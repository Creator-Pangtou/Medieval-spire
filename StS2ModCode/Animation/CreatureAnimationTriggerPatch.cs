using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.PaladinCode.Animation;
using StS2Mod.ScholarCode.Animation;

namespace StS2Mod.StS2ModCode.Animation;

/// <summary>
/// 引擎动画触发广播（非 Spine 视觉的"状态时机"来源）。
///
/// 背景：引擎的动画状态机（CreatureAnimator）只驱动 Spine；
/// 立绘序列帧（<see cref="PlagueSequenceAnimator"/>）需要同样的事件时机，因此把以下调用点
/// 广播出去，订阅方自行判断归属后切帧：
///   1. <c>CreatureCmd.TriggerAnim(Creature, string, float)</c> —— **首选主通道**，
///      所有战斗动作（Attack/PowerUp/Cast/Hit）最终都经它，且显式带 Creature 参数；
///   2. <c>NCreature.SetAnimationTrigger(string)</c> —— 补上绕过 TriggerAnim 的直调点
///      （NCreature 出生即死、StartReviveAnim、DoomPower）；
///   3. <c>NCreature.AnimShake()</c> —— 受击抖动，hurt 兜底；
///   4. <c>NCreature.StartDeathAnim(bool)</c> —— 死亡流程，die 兜底。
///
/// 去重由订阅方负责（Play 对"同状态且正在播放"的重复请求直接跳过），
/// 多个来源重复命中不会导致动画重启。
///
/// ⚠️ **为什么必须有 #1（根因，2026-09-18 玩家反馈联机 bug）**：
/// 多人联机时，`NCreature._Ready` 会给每个玩家生物挂一个 <c>NMultiplayerPlayerIntentHandler</c>，
/// 它内含卡牌场景，场景里有张叫 <c>Fire</c> 的 `AnimatedSprite2D`。
/// BaseLib 的 `CustomAnimation` 会**递归搜整棵 NCreature 子树**找动画源，命中这个无关节点后
/// `PlayCustomAnimation()` 返回 true（其语义是"存在动画源"，不是"播成功"），
/// 于是 BaseLib 挂在 `SetAnimationTrigger` 上的 **skipping prefix 返回 false** ——
/// 跳过原方法，**也跳过之后注册的所有 prefix**（本模组的就在其中）。
/// 单机没有 intent handler → 子树无动画节点 → BaseLib 放行 → 一切正常。
/// 这就是"只有联机时 attack/cast/hurt 不播，而 idle/die 正常"的原因：
/// idle 由驱动器的 `_Ready` 直接播、die 走 `StartDeathAnim`（BaseLib 在那只有 postfix，不吞）。
///
/// 【实测项】若自定义视觉（无 SpineSprite）时引擎完全不调用以上方法，
/// 则需改用战斗事件兜底（受击/出牌/死亡事件订阅，参照模组现有
/// Powers/VoodooDollPower.cs 的 BeforeDamageReceived 等用法）——见 animations.md「路线 C」。
/// </summary>
internal static class CreatureAnimationTriggerPatch
{
    /// <summary>(宿主生物, 目标状态名) 广播。仅在能映射到已知状态时触发。</summary>
    public static event Action<NCreature, string>? TriggerFired;

    /// <summary>诊断开关：打印每次触发（原始值 + 映射结果）。排查状态切换问题时开启，稳定后可关。
    /// 2026-09-18 关闭——序列帧已稳定，开着会每次动画触发都刷一条 Info 日志。
    /// 用 static readonly 而非 const：const 在关闭时会把下面的分支变成死代码，报 CS0162 警告。</summary>
    private static readonly bool DebugLogTriggers = false;

    internal static void Broadcast(NCreature creature, string trigger)
    {
        try
        {
            var state = PlagueSequenceAnimator.CanonicalizeTrigger(trigger);
            if (DebugLogTriggers)
            {
                MainFile.Logger.Info($"[StS2Mod] trigger '{trigger}' -> {(state ?? "(忽略)")} | {creature.Name}");
            }

            if (state != null)
            {
                TriggerFired?.Invoke(creature, state);
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[StS2Mod] 动画触发广播异常: {e.Message}");
        }
    }
}

/// <summary>
/// 首选主通道：所有战斗动作都会经过的上游漏斗。
///
/// 挂在命令层而不是节点层，是为了**绕开 BaseLib 在 <c>NCreature.SetAnimationTrigger</c> 上的
/// skipping prefix**（联机时它会返回 false 并连带跳过本模组的 prefix，根因见类注释）。
/// 命令层目前没有任何模组 patch，不存在同类风险。
///
/// ⚠️ 必须是 **void prefix**：返回 false 会把引擎的 TriggerAnim 整个跳过，
/// 动画之外的音效与等待时长（waitTime）都会一起丢失。
/// </summary>
[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.TriggerAnim))]
internal static class CreatureCmdTriggerAnimPatch
{
    //用位置绑定（__0 = Creature，__1 = triggerName）而不是同名参数：
    //Harmony 的 prefix 参数按**名字**绑定，名字猜错是运行时才炸的错；位置绑定没有这个风险。
    [HarmonyPrefix]
    private static void Prefix(Creature __0, string __1)
    {
        if (__0?.GetCreatureNode() is { } node)
        {
            CreatureAnimationTriggerPatch.Broadcast(node, __1);
            if (__1 == "Attack" && __0.IsPlayer && __0.IsAlive && __0.Player?.Character is TrainerMod.Content.Trainer)
                TrainerMod.Patches.TrainerSelectAudio.PlayWhip(node);
        }
    }
}

/// <summary>
/// 补充通道：绕过 TriggerAnim 的直调点（NCreature 出生即死、StartReviveAnim、DoomPower）。
///
/// ⚠️ <c>[HarmonyPriority]</c> 在这里是**必需的，不是优化**：BaseLib 在同一方法上有一个
/// skipping prefix（Normal=400，比本类先注册）。提到 HigherThanNormal=500 让本补丁排在它前面，
/// 这样即使它吞掉原方法，我们也已经拿到触发了。
/// （RitsuLib 的补丁是 800，仍在更前，但它只认自己造的 visuals / 实现特定接口的角色，
/// 瘟疫医生不属于，会放行。）
/// </summary>
[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
[HarmonyPriority(Priority.HigherThanNormal)]
internal static class NCreatureSetAnimationTriggerPatch
{
    [HarmonyPrefix]
    private static void Prefix(NCreature __instance, string __0)
    {
        CreatureAnimationTriggerPatch.Broadcast(__instance, __0);
    }
}

/// <summary>
/// 受击兜底：引擎的受击抖动呼叫点。
///
/// **对圣骑士的序列帧视觉要跳过原方法**（2026-11-10 定位）：原版 <c>AnimShake</c> 是给 Spine 角色的抖动，
/// 开头会把 <c>Visuals.Position</c> 清零、再在 0 附近抖动。对非 Spine 角色 <c>IsPlayingHurtAnimation()</c>
/// 永远返回 false，这个清零照常执行——战斗中 Visuals 本来就在原点所以无感，但**结算界面**把视觉节点
/// 连着世界坐标搬上舞台后，抖动一来就把角色扔回画布原点（屏幕左上角），表现是"死亡/放弃时人物卡一下
/// 然后消失"。圣骑士的序列帧驱动器自己播 hurt，不需要原版抖动，直接短路。
/// （只对含 PaladinSequenceAnimator / ScholarSequenceAnimator 的视觉生效，其它角色行为不变。）
/// </summary>
[HarmonyPatch(typeof(NCreature), nameof(NCreature.AnimShake))]
internal static class NCreatureAnimShakePatch
{
    [HarmonyPrefix]
    private static bool Prefix(NCreature __instance)
    {
        CreatureAnimationTriggerPatch.Broadcast(__instance, "Hit");

        if (__instance.Visuals is { } visuals)
        {
            foreach (Godot.Node child in visuals.GetChildren())
            {
                if (child is PaladinSequenceAnimator or ScholarSequenceAnimator)
                {
                    return false; // 跳过原版抖动（含 Visuals.Position 清零）
                }
            }
        }

        return true;
    }
}

/// <summary>死亡兜底：引擎开始死亡动画的呼叫点（前缀即广播，序列帧立刻进入 die）。</summary>
[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
internal static class NCreatureStartDeathAnimPatch
{
    [HarmonyPrefix]
    private static void Prefix(NCreature __instance)
    {
        CreatureAnimationTriggerPatch.Broadcast(__instance, "Dead");
    }
}
