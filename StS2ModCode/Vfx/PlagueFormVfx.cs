#if BETA
using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Vfx.Forms;
using StS2Mod.StS2ModCode;

namespace StS2Mod.StS2ModCode.Vfx;

/// <summary>
/// 瘟疫形态的形态虚影：直接复用本体 beta 的恶魔形态持久特效（NDemonFormVfx，
/// 场景 vfx/forms/demon/vfx_demon_form_idle_vfx），再把它的红色整体染成青色。
///
/// 只有 beta 0.113 有 NFormVfx/NDemonFormVfx；正式树（0.107）没有这套类，因此本文件
/// 整段用 #if BETA 包起来，stable 编译为空文件、不显示该特效。
///
/// 做法：
///   · N DemonFormVfx.Create(owner) 负责实例化场景、Initialize 并挂到 NCreature.Visuals；
///   · 递归给场景里所有 CanvasItem 换上 plague_form_cyan 着色器（只改绘制材质，
///     不碰粒子过程材质/动画/位置）；
///   · 着色器只保留亮度与 alpha、把颜色替换成青色；
///   · 能力移除时 SetActive(false)，再延迟 0.8s 释放，确保被驱散时也会消失。
/// </summary>
internal static class PlagueFormVfx
{
    private static Shader? _cyanShader;
    private static ShaderMaterial? _cyanMaterial;

    public static NDemonFormVfx? TryCreate(Creature owner)
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return null;
        try
        {
            NDemonFormVfx? vfx = NDemonFormVfx.Create(owner);
            if (vfx is null)
                return null;

            ApplyCyan(vfx);
            return vfx;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 瘟疫形态虚影创建失败: {e.Message}");
            return null;
        }
    }

    /// <summary>能力移除时调用：先走原版的 SetActive(false)，再兜底延迟释放。</summary>
    public static void Dismiss(NDemonFormVfx? vfx)
    {
        if (vfx is null || !GodotObject.IsInstanceValid(vfx))
            return;

        try
        {
            vfx.SetActive(false);
            vfx.CreateTween()
                .TweenCallback(Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(vfx) && !vfx.IsQueuedForDeletion())
                        vfx.QueueFree();
                }))
                .SetDelay(0.8f);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 瘟疫形态虚影移除失败: {e.Message}");
        }
    }

    private static void ApplyCyan(Node root)
    {
        Shader? shader = _cyanShader ??=
            GD.Load<Shader>(MainFile.ResPath + "/shaders/plague_form_cyan.gdshader");
        if (shader is null)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 瘟疫形态着色器缺失: {MainFile.ResPath}/shaders/plague_form_cyan.gdshader");
            return;
        }

        ShaderMaterial material = _cyanMaterial ??= new ShaderMaterial { Shader = shader };
        ApplyRecursive(root, material);
    }

    private static void ApplyRecursive(Node node, ShaderMaterial cyan)
    {
        if (node is CanvasItem canvas)
        {
            // 关键：火焰柱（vfx_demon_form_idle_panning_fire）必须保留原版着色器——
            // 它靠 mask/noise/erosion 把噪声贴图裁成火焰形状；直接换成纯色 shader 会
            // 露出整张矩形噪声贴图（玩家截图里的青色大方块）。这里只复制材质并把
            // 它的 LUT 渐变换成青色，形状/alpha 完全沿用原版。
            if (canvas.Material is ShaderMaterial original && IsPanningFire(original))
                TintPanningFire(canvas, original);
            else
                canvas.Material = cyan;
        }

        foreach (Node child in node.GetChildren())
            ApplyRecursive(child, cyan);
    }

    private static bool IsPanningFire(ShaderMaterial material)
    {
        if (material.ResourcePath.Contains("vfx_demon_form_idle_panning_fire", StringComparison.Ordinal))
            return true;

        string shaderPath = material.Shader?.ResourcePath ?? "";
        return shaderPath.Contains("vfx_demon_form_idle_panning_fire", StringComparison.Ordinal);
    }

    private static void TintPanningFire(CanvasItem canvas, ShaderMaterial original)
    {
        try
        {
            // 材质是 .tres 资源，可能被其它形态实例共享；必须复制后再改 LUT。
            if (original.Duplicate() is not ShaderMaterial material)
                return;

            var gradient = new Gradient
            {
                Offsets = new[] { 0.5162162f, 1f },
                Colors = new[]
                {
                    new Color(0.55f, 1f, 1f),   // 亮青
                    new Color(0.05f, 0.72f, 0.86f), // 深青/青绿
                },
            };
            var lut = new GradientTexture1D { Gradient = gradient };
            material.SetShaderParameter("lut", lut);
            canvas.Material = material;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 瘟疫形态火焰重着色失败: {e.Message}");
        }
    }
}
#endif
