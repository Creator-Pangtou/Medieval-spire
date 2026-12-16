using BaseLib.Utils;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using StS2Mod.BardCode.Animation;
using StS2Mod.PaladinCode.Animation;
using StS2Mod.ScholarCode.Animation;
using StS2Mod.ThiefCode.Animation;

namespace StS2Mod.StS2ModCode.Animation;

/// <summary>
/// 让**结算界面**（死亡 / 放弃冒险）也能演出角色的死亡动画。
///
/// 背景：引擎里主动播"角色死亡"的地方一共两处——
///  1. 战斗中的 <c>NCreature.StartDeathAnim</c>（由 `CreatureCmd.Kill` 调用）：
///     我们有 <see cref="NCreatureStartDeathAnimPatch"/> 广播，一直是好的；
///  2. <c>NGameOverScreen.MoveCreaturesToDifferentLayerAndDisableUi</c>：
///     结算界面按"当前在哪个场景"分四支把角色搬上台，**只有这一处会主动补播 die**。
///
/// 第 2 处的四支：
///  · 战斗中   → 直接复用战斗里那批 NCreature（它们的 die 已经由 1 播过了，**不要重播**）；
///  · 商店     → <c>NMerchantCharacter.PlayAnimation("die")</c>（Spine 路线，见 <see cref="MerchantDieFadePatch"/>）；
///  · 篝火     → 现场 `CreateVisuals()` + <c>SpineAnimation.SetAnimation("die")</c>；
///  · 其它     → 同上（**涅奥 / 地图 / 事件**走的就是这一支）。
///
/// 后两支的死亡动画全靠 <c>NCreatureVisuals.SpineAnimation</c>，而它是个包着
/// <c>MegaSprite?</c> 的只读结构：
/// <code>
/// public readonly struct SpineAnimationAccess(MegaSprite? sprite)
/// {
///     private readonly MegaSprite? _sprite = sprite;
///     public MegaTrackEntry? SetAnimation(string name, bool loop = true, int track = 0)
///         => _sprite?.GetAnimationState().SetAnimation(name, loop, track);   // null 即静默 no-op
/// }
/// </code>
/// 两个角色都是**非 Spine**（瘟疫医生/吟游都是序列帧或单张立绘，`SpineBody` 为 null），
/// 于是那句**什么都不做、连报错都没有**：角色被造出来摆到屏幕中间，我们的驱动器照常播 idle，
/// 表现就是"放弃了但角色站着不死"（玩家 2026-09-24 报告的是涅奥那一支）。
///
/// 这里在引擎那一步之后补上：遍历被搬上台的 <c>NCreatureVisuals</c>，找到其中的序列帧驱动器，
/// 让它播 die。篝火与涅奥/地图/事件两支因此一起覆盖。
/// </summary>
[HarmonyPatch(typeof(NGameOverScreen), "MoveCreaturesToDifferentLayerAndDisableUi")]
internal static class GameOverDeathAnimPatch
{
    [HarmonyPostfix]
    private static void Postfix(NGameOverScreen __instance)
    {
        if (__instance.GetNodeOrNull<Node>("%CreatureContainer") is not { } container)
        {
            return;
        }

        foreach (Node child in container.GetChildren())
        {
            TryPlayDeath(child);
        }

        //兜底：引擎用的 AddChildSafely 在"父节点尚未 _Ready"时会走 CallDeferred，
        //那样节点下一帧才进容器，上面这一轮就扫不到。挂一次信号把迟到的补上。
        //（正常情况下容器早已就绪、是同步 AddChild；这条只是保险，代价是一次订阅。）
        container.ChildEnteredTree += TryPlayDeath;
    }

    /// <summary>节点是"我们的角色视觉"就让它播死亡；其它节点直接忽略。</summary>
    private static void TryPlayDeath(Node node)
    {
        if (node is not NCreatureVisuals visuals)
        {
            return;
        }

        //驱动器是 CreateCustomVisuals 里 AddChild 上去的**直接子节点**（见两个角色类的实现）。
        foreach (Node inner in visuals.GetChildren())
        {
            switch (inner)
            {
                case PlagueSequenceAnimator plague:
                    plague.PlayDeathIfIdle();
                    break;
                case BardSequenceAnimator bard:
                    bard.PlayDeathIfIdle();
                    break;
                case ThiefSequenceAnimator thief:
                    thief.PlayDeathIfIdle();
                    break;
                case PaladinSequenceAnimator paladin:
                    paladin.PlayDeathIfIdle();
                    break;
                case ScholarSequenceAnimator scholar:
                    scholar.PlayDeathIfIdle();
                    break;
            }
        }
    }
}

/// <summary>
/// 商店形象的两道守卫（非 Spine 场景专用）。
///
/// 1) `NMerchantCharacter._Ready`：原版是
///    <code>this.RunWhenSpineReady(new MegaSprite(GetChild(0)), ...)</code>
///    —— **MegaSprite 的参数先求值**，子节点 0 不是 SpineSprite 时**构造就抛**
///    `Expected BoundObject to be a SpineSprite, but it is a Node2D!`，商人的 idle 动画永远不播。
///    （2026-12-03 玩家日志实测：BaseLib 自动转换**成功**后仍然抛 —— BaseLib 的守卫只认
///    `NodeFactory.CreatedFromFactory`，而它的 `TryAutoConvert` 给转换结果**没有打这个标记**。）
///    所以这里按"子节点 0 是不是 SpineSprite"直接跳过原版，不依赖任何标记。
///
/// 2) `NMerchantCharacter.PlayAnimation`：原版同样 `new MegaSprite(GetChild(0))` 必抛。
///    有 Spine 的照常走引擎（骨架未就绪时原版 `GetAnimationState()` 也会抛，用安全的
///    `TryGetAnimationState()` 判定）；没有的：`die` 做原地渐隐（结算界面"放弃冒险"那一支），
///    其它动画静默跳过。判据用节点类名而不是"是不是本模组的形象"——任何非 Spine 形象走原路都只会抛。
///
/// 两者都**先判 Spine**：带 SpineSprite 的形象一律原路（原版角色/BaseLib 自定义动画都走这条），
/// 只有非 Spine 的形象才拦（原版那句对它们必抛）。
/// </summary>
[HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter._Ready))]
internal static class NonSpineMerchantReadyPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NMerchantCharacter __instance)
    {
        if (__instance.GetChildCount() == 0) return false;
        return MerchantSpine.IsSpineSprite(__instance.GetChild(0));
    }
}

[HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter.PlayAnimation))]
internal static class MerchantDieFadePatch
{
    /// <summary>渐隐时长（秒）。</summary>
    private const float FadeSeconds = 0.5f;

    [HarmonyPrefix]
    private static bool Prefix(NMerchantCharacter __instance, string anim)
    {
        if (__instance.GetChildCount() == 0) return false;

        Node first = __instance.GetChild(0);
        if (MerchantSpine.IsSpineSprite(first))
        {
            // 有 Spine：骨架尚未加载时原版 GetAnimationState() 也会抛，用引擎自己那个安全版判定。
            return new MegaSprite(first).TryGetAnimationState() is not null;
        }

        // 非 Spine：BaseLib 注册过的自定义动画（AnimatedSprite2D / AnimationPlayer）交给它的守卫去播。
        if (CustomAnimation.HasCustomAnimation(__instance)) return true;

        // 其余非 Spine：跳过引擎那句（它会抛），die 改渐隐。
        if (anim == "die")
        {
            Tween tween = __instance.CreateTween();
            tween.TweenProperty(__instance, "modulate:a", 0f, FadeSeconds).SetEase(Tween.EaseType.In);

            // 记一笔，免得将来有人看到商店形象"没播死亡动画只有淡出"以为又漏了。
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 商店形象非 Spine，改用渐隐代替死亡动画：{__instance.Name}");
        }

        return false;
    }
}

/// <summary>
/// SpineSprite 判定：只读节点类名，**绝不**对非 Spine 节点构造 <c>MegaSprite</c>
/// （它的构造函数会 `ValidateBoundObject` 直接抛）。
/// </summary>
internal static class MerchantSpine
{
    internal static bool IsSpineSprite(Node node)
    {
        return node is GodotObject godotObject
               && GodotObject.IsInstanceValid(godotObject)
               && godotObject.GetClass().ToString() == MegaSprite.spineClassName;
    }
}
