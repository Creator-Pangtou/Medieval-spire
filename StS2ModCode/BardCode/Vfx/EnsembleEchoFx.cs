using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Context;          // LocalContext
using MegaCrit.Sts2.Core.Entities.Creatures; // Creature
using MegaCrit.Sts2.Core.Helpers;           // AddChildSafely
using MegaCrit.Sts2.Core.Nodes.Combat;      // NCreature / GetCreatureNode
using MegaCrit.Sts2.Core.Nodes.Rooms;       // NCombatRoom
using StS2Mod.StS2ModCode;                  // MainFile

namespace StS2Mod.BardCode.Vfx;

/// <summary>
/// 合奏形态（BardEnsemblePower）的左右双虚影：左侧金色、右侧绿色。
///
/// 思路借鉴 SilentFX 的 AfterimageFx（只借鉴做法，不复制它的代码/素材）：
///   · 用 SubViewport + 专用 VisibilityLayer 位，把角色**当前立绘**单独渲染成一张纹理；
///   · 在角色背后容器里放两张 Sprite2D，套 ensemble_echo 着色器，只取拷贝的 alpha
///     做轮廓/侵蚀，叠扫描线和轻微闪烁，分别染成金色与绿色；
///   · 两张虚影与角色的水平间距固定为 30px —— 与 SilentFX AfterimageFx 的
///     `afterimage.gap` 默认值（参考图里第一道影子的间距）一致。
///
/// 纯视觉，不产生命令/随机数；只在本地玩家自己的角色上创建，不参与联机确定性。
/// </summary>
public partial class EnsembleEchoFx : Node2D
{
    /// <summary>与角色的水平间距（px）。= SilentFX afterimage.gap 默认值，也就是参考图第一道影子的间距。</summary>
    private const float Gap = 30f;

    /// <summary>
    /// 专用 visibility layer 位池（SilentFX 用 15~18；这里用 19/14/13/12）。
    /// 每个生效实例独占一位，避免“旧实例淡出时把新实例的捕获位一起清掉”。
    /// </summary>
    private static readonly uint[] Bits = { 1u << 19, 1u << 14, 1u << 13, 1u << 12 };
    private static readonly bool[] BitsTaken = new bool[4];

    /// <summary>参考本体的安全身体盒（宽/高），再按 AfterimageFx 的倍率扩成拷贝区域。</summary>
    private static readonly Vector2 BodySize = new(200f, 300f);
    private static readonly Vector2 Box = new(BodySize.X * 2f, BodySize.Y * 1.45f);

    private static readonly Color GoldTint = new("ffd76a");
    private static readonly Color GreenTint = new("7dffb0");
    private const float EchoAlpha = 0.42f;

    private Creature? _creature;
    private NCreature? _node;
    private CanvasItem? _body;
    private SubViewport? _copy;
    private Sprite2D? _gold;
    private Sprite2D? _green;
    private ShaderMaterial? _goldMat;
    private ShaderMaterial? _greenMat;

    private readonly List<CanvasItem> _marked = new();
    private uint _bit;
    private bool _layersRestored;
    private bool _disposed;
    private bool _stopping;
    private float _alpha;
    private float _target = EchoAlpha;
    private float _time;

    /// <summary>由 BardEnsemblePower.AfterApplied 调用；非本地玩家/战斗外/节点未就绪时返回 null。</summary>
    public static EnsembleEchoFx? TryCreate(Creature creature)
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return null;
        try
        {
            if (creature.Player is null || !LocalContext.IsMe(creature.Player))
                return null;

            NCreature? node = creature.GetCreatureNode();
            if (node is null || !GodotObject.IsInstanceValid(node))
                return null;

            if (NCombatRoom.Instance?.BackCombatVfxContainer is not { } parent)
                return null;

            uint bit = AllocateBit();
            if (bit == 0)
                return null;

            var fx = new EnsembleEchoFx { _creature = creature, _node = node, _bit = bit };
            try
            {
                parent.AddChildSafely(fx);
            }
            catch
            {
                ReleaseBit(bit);
                throw;
            }
            return fx;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 合奏虚影创建失败: {e.Message}");
            return null;
        }
    }

    public override void _Ready()
    {
        try
        {
            Build();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 合奏虚影初始化失败: {e.Message}");
            DisposeFx();
        }
    }

    private void Build()
    {
        if (_node is null || !GodotObject.IsInstanceValid(_node))
        {
            DisposeFx();
            return;
        }

        // NCreature.Body 是当前身体（Spine 或我们序列帧驱动器的 Sprite2D）；拿不到时退回 Visuals 容器。
        CanvasItem? body = _node.Body;
        if (body is null || !GodotObject.IsInstanceValid(body) || !body.IsInsideTree())
            body = _node.Visuals as CanvasItem;
        if (body is null || !GodotObject.IsInstanceValid(body) || !body.IsInsideTree())
        {
            DisposeFx();
            return;
        }

        _body = body;

        // 角色视觉子树 + 所有祖先打上专用 layer 位；SubViewport 只渲染带这一位的节点。
        MarkSubtree(_body);
        for (Node? p = _body.GetParent(); p is not null; p = p.GetParent())
        {
            if (p is CanvasItem ci)
                Mark(ci);
        }

        Viewport? worldViewport = _body.GetViewport();
        if (worldViewport is null)
        {
            DisposeFx();
            return;
        }

        _copy = new SubViewport
        {
            Name = "StS2Mod_EnsembleCopy",
            TransparentBg = true,
            Disable3D = true,
            GuiDisableInput = true,
            Size = new Vector2I((int)(Box.X * 0.5f), (int)(Box.Y * 0.5f)),
            CanvasCullMask = _bit,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        _copy.World2D = worldViewport.World2D;
        AddChild(_copy);

        Shader? shader = GD.Load<Shader>(MainFile.ResPath + "/shaders/ensemble_echo.gdshader");
        if (shader is null)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 合奏虚影着色器缺失: {MainFile.ResPath}/shaders/ensemble_echo.gdshader");
            DisposeFx();
            return;
        }

        _gold = MakeEcho(shader, GoldTint, 0f, out _goldMat);
        _green = MakeEcho(shader, GreenTint, 1.7f, out _greenMat);
        _alpha = 0f;
    }

    private Sprite2D MakeEcho(Shader shader, Color tint, float shift, out ShaderMaterial material)
    {
        material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("tint", tint);
        material.SetShaderParameter("alpha", 0f);
        material.SetShaderParameter("shift", shift);
        material.SetShaderParameter("edge_px", 3f);

        var sprite = new Sprite2D
        {
            Texture = _copy?.GetTexture(),
            Centered = false,
            Scale = new Vector2(2f, 2f),
            Material = material,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            Name = shift > 0f ? "EnsembleEchoGreen" : "EnsembleEchoGold",
        };
        AddChild(sprite);
        return sprite;
    }

    private void MarkSubtree(Node n)
    {
        if (n is CanvasItem ci)
            Mark(ci);
        foreach (Node child in n.GetChildren())
            MarkSubtree(child);
    }

    private void Mark(CanvasItem item)
    {
        if (_marked.Contains(item))
            return;
        _marked.Add(item);
        item.VisibilityLayer |= _bit;
    }

    private static uint AllocateBit()
    {
        for (int i = 0; i < Bits.Length; i++)
        {
            if (BitsTaken[i])
                continue;
            BitsTaken[i] = true;
            return Bits[i];
        }
        return 0;
    }

    private static void ReleaseBit(uint bit)
    {
        int i = Array.IndexOf(Bits, bit);
        if (i >= 0)
            BitsTaken[i] = false;
    }

    public override void _Process(double delta)
    {
        if (_disposed)
            return;

        if (_creature is null || _creature.IsDead)
        {
            DisposeFx();
            return;
        }

        if (_node is null || !GodotObject.IsInstanceValid(_node)
            || _body is null || !GodotObject.IsInstanceValid(_body)
            || _copy is null || !GodotObject.IsInstanceValid(_copy)
            || !IsInsideTree())
        {
            DisposeFx();
            return;
        }

        try
        {
            float dt = (float)delta;
            _time += dt;

            Vector2 feet = _node.VfxSpawnPosition;
            GlobalPosition = feet;

            Vector2 origin = feet - new Vector2(Box.X * 0.5f, Box.Y * 0.88f);
            _copy.CanvasTransform = new Transform2D(
                new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), -origin * 0.5f);

            // 基础间距 ±Gap（30px，参考图第一道影子），再叠一点轻微摆动。
            float sway = Mathf.Sin(_time * 2.2f) * 6f;
            if (_gold is { } gold && GodotObject.IsInstanceValid(gold))
                gold.Position = new Vector2(-Box.X * 0.5f - Gap + sway, -Box.Y * 0.88f);
            if (_green is { } green && GodotObject.IsInstanceValid(green))
                green.Position = new Vector2(-Box.X * 0.5f + Gap - sway, -Box.Y * 0.88f);

            _alpha = Mathf.MoveToward(_alpha, _target, dt * 2.2f);
            _goldMat?.SetShaderParameter("alpha", _alpha);
            _greenMat?.SetShaderParameter("alpha", _alpha);

            if (_stopping && _alpha < 0.02f)
                DisposeFx();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 合奏虚影更新失败: {e.Message}");
            DisposeFx();
        }
    }

    /// <summary>能力移除时调用：淡出后自毁。能力/房间已经拆掉时由 _ExitTree 兜底还原 layer。</summary>
    public void Stop()
    {
        _stopping = true;
        _target = 0f;
    }

    private void DisposeFx()
    {
        if (_disposed)
            return;
        _disposed = true;
        RestoreLayers();
        if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion())
            QueueFree();
    }

    private void RestoreLayers()
    {
        if (_layersRestored)
            return;
        _layersRestored = true;
        foreach (CanvasItem item in _marked)
        {
            if (GodotObject.IsInstanceValid(item))
                item.VisibilityLayer &= ~_bit; // 只清自己的位，保留其它模组/系统位
        }
        _marked.Clear();

        if (_bit != 0)
        {
            ReleaseBit(_bit);
            _bit = 0;
        }
    }

    public override void _ExitTree()
    {
        RestoreLayers();
        base._ExitTree();
    }
}
