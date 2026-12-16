using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.UI;

/// <summary>
/// **拥有「隐匿」时把角色画成半透明**（作者 2026-10-08 要的效果）。
///
/// ## 调哪个节点：`NCreature.Visuals`（= `NCreatureVisuals` 实例）
/// 这是**本体自己用的那个把手** —— 本体在三处就是这么给生物整体调色的
/// （`NCombatRoom.PositionPlayersAndPets` / `AddCreature` / `NFakeMerchant.AfterRoomIsLoaded` 里的
/// `nCreature.Visuals.Modulate = new Color(0.5f, 0.5f, 0.5f)`），所以"整个角色"的色调/透明度就归它管。
/// `Modulate` 在 CanvasItem 上是**乘算向下传播**的，给这一个节点设 A 就能让底下整棵可视子树
/// （`%Visuals` 身体、序列帧 Sprite2D、SpineSprite、附加特效）一起半透明 —— 这就是"角色动画全部半透明"。
///
/// ## 为什么不是别的层
///  · **`NCreature` 自身** → 会把头顶的 <see cref="PremeditationBar"/>、血条、意图一起变淡 ✗
///    （它们都是 `NCreature` 的子节点，不是 `Visuals` 的子节点）；
///  · **`%Visuals`（身体）** → 只覆盖身体，本体/其它角色挂在 `Visuals` 下的额外可视节点会漏掉 ✗，
///    而且那个节点被 `SurroundedPower` 翻过 `Scale.X`、被驱动器逐帧改 `Position`/`Scale`，别去碰它更省心。
///
/// ## ⚠️ 只动 **A 通道**，且只撤自己上过的
/// 本体那三处调色改的是 **RGB**（0.5 灰 = 压暗），A 是 1。所以我们**只写 A**：
///  · 上色时先把当前 A 存进 Meta，再设成 <see cref="StealthAlpha"/>；
///  · 还原时把 A 写回存下的值，**不碰 RGB**，也就不会覆盖本体那边的压暗；
///  · 节点上打 <see cref="StealthMeta"/> 标记，**只撤自己上过的那一次**
///    （同 <see cref="Patches.FatedShadowCardVisualPatch"/> 的做法）。
///
/// ## 谁负责调用：<see cref="Patches.StealthVisualPatch"/>
/// 走 `NCreature` 自己的 power 事件（`OnPowerApplied` / `OnPowerRemoved`）+ `_Ready` 兜底，
/// **不做逐帧轮询** —— 隐匿的增减本来就会触发那些回调，而 `_Ready` 覆盖"节点重建时隐匿已经挂着"
/// 的情况（读档/重建）。
/// </summary>
public static class StealthTranslucency
{
    /// <summary>隐匿时的透明度（0 = 全透明、1 = 不透明）。想更浓/更淡就改这一个常量。</summary>
    private const float StealthAlpha = 0.5f;

    /// <summary>"这层半透明是我们上的"标记 —— 只在它还在时才还原，免得撤掉别人的调色。</summary>
    private static readonly StringName StealthMeta = new("sts2mod_stealth_alpha");

    /// <summary>上色前那个 A 值（还原时写回去，保住本体/别人设过的透明度）。</summary>
    private static readonly StringName BaseAlphaMeta = new("sts2mod_stealth_base_alpha");

    /// <summary>
    /// 按生物此刻有没有 <see cref="StealthPower"/>，把它的可视节点调成/还原成对应状态。
    /// **幂等**：状态没变时什么都不做，所以可以放心地在每个 power 事件里调它。
    /// </summary>
    public static void Sync(NCreature? node)
    {
        try
        {
            if (node is null) return;
            if (!GodotObject.IsInstanceValid(node)) return;
            if (node.Entity is not { } creature) return;
            if (node.Visuals is not { } visuals) return;
            if (!GodotObject.IsInstanceValid(visuals)) return;

            bool stealthed = creature.GetPower<StealthPower>() is not null;
            bool applied = visuals.HasMeta(StealthMeta);

            if (stealthed == applied) return;   // 已经是对的状态，不折腾

            if (stealthed) Apply(visuals);
            else Restore(visuals);
        }
        catch (System.Exception e)
        {
            //视觉效果绝不能把战斗拖垮：出问题就只是没有这层半透明。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 隐匿半透明同步失败（该角色不会变淡）: {e.Message}");
        }
    }

    /// <summary>上色：只改 A，并把原值记进 Meta。</summary>
    private static void Apply(Node2D visuals)
    {
        Color modulate = visuals.Modulate;
        visuals.SetMeta(BaseAlphaMeta, modulate.A);

        modulate.A = StealthAlpha;
        visuals.Modulate = modulate;

        visuals.SetMeta(StealthMeta, true);
    }

    /// <summary>还原：把 A 写回我们记下的那个值（不碰 RGB），并清掉标记。</summary>
    private static void Restore(Node2D visuals)
    {
        Color modulate = visuals.Modulate;
        modulate.A = visuals.HasMeta(BaseAlphaMeta) ? visuals.GetMeta(BaseAlphaMeta).AsSingle() : 1f;
        visuals.Modulate = modulate;

        visuals.RemoveMeta(BaseAlphaMeta);
        visuals.RemoveMeta(StealthMeta);
    }
}
