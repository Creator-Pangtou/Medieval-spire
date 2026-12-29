using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.StS2ModCode;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Vfx;

/// <summary>
/// 暗影形态的常驻特效：角色背后一个**更大的上半身黑影**，轮廓带一圈白色描边。
///
/// 影子用的是角色自己的实时立绘（SubViewport 捕获后放大 <see cref="ShadowScale"/> 倍），
/// shader 把腰带以下淡出，只留头/肩/胸，并沿轮廓外侧画白线。
///
/// 坐标系：拷贝画面以**脚底**为锚（脚底在 UV y≈0.88）；裁剪线随
/// <c>Visuals.GlobalScale</c>（遭遇战镜头缩放 0.75~1）换算，保证始终切在腰带附近。
///
/// ⚠️ 锚点必须用 <c>Visuals.GlobalPosition</c>（= 脚底，见原版巨石影子的用法），
/// **不能**用 <c>VfxSpawnPosition</c>——那是 %CenterPos，在胸口上方 0.6×站高处，
/// 会把整块拷贝区域抬起来。
/// </summary>
public partial class ShadowFormVfx : Node2D
{
    /// <summary>拷贝到的世界范围（脚底以上 0.88×Box.Y，以下 0.12×Box.Y）。</summary>
    private static readonly Vector2 Box = new(400f, 435f);

    /// <summary>黑影相对角色的放大倍数（“更大的影子”）。</summary>
    private const float ShadowScale = 1.35f;

    /// <summary>上半身的裁剪线：脚底以上多少世界像素（站高 250 时 ≈ 腰带）。随场景缩放一起乘。</summary>
    private const float WaistAboveFeet = 118f;

    // 避开 EnsembleEcho（12/13/14/19）与 SilentFX（15~18）的 visibility layer 位。
    private static readonly uint[] Bits = { 1u << 11, 1u << 10, 1u << 9, 1u << 8 };
    private static readonly bool[] BitsTaken = new bool[4];

    private NCreature? _node;
    private CanvasItem? _body;
    private Shader? _shader;
    private SubViewport? _copy;
    private Sprite2D? _clone;
    private ShaderMaterial? _cloneMat;
    private uint _bit;

    private readonly List<CanvasItem> _marked = new();
    private bool _layersRestored;
    private bool _disposed;
    private bool _stopping;
    private float _alpha;
    private float _pulse;
    private float _time;

    public static ShadowFormVfx? TryCreate(ShadowFormPower power)
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return null;
        try
        {
            Creature? owner = power.Owner;
            if (owner is null)
                return null;

            NCreature? node = owner.GetCreatureNode();
            if (node is null || !GodotObject.IsInstanceValid(node))
                return null;

            if (NCombatRoom.Instance?.BackCombatVfxContainer is not { } parent)
                return null;

            Shader? shader = GD.Load<Shader>(MainFile.ResPath + "/shaders/shadow_form_clone.gdshader");
            if (shader is null)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 暗影形态着色器缺失");
                return null;
            }

            uint bit = AllocateBit();
            if (bit == 0)
                return null;

            var fx = new ShadowFormVfx
            {
                Name = "StS2Mod_ShadowForm",
                _node = node,
                _shader = shader,
                _bit = bit,
            };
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
            MainFile.Logger.Warn($"[{MainFile.ModId}] 暗影形态特效创建失败: {e.Message}");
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
            MainFile.Logger.Warn($"[{MainFile.ModId}] 暗影形态特效初始化失败: {e.Message}");
            DisposeFx();
        }
    }

    private void Build()
    {
        if (_node is null || !GodotObject.IsInstanceValid(_node) || _shader is null)
        {
            DisposeFx();
            return;
        }

        CanvasItem? body = _node.Body as CanvasItem;
        if (body is null || !GodotObject.IsInstanceValid(body) || !body.IsInsideTree())
            body = _node.Visuals as CanvasItem;
        if (body is null || !GodotObject.IsInstanceValid(body) || !body.IsInsideTree())
        {
            DisposeFx();
            return;
        }
        _body = body;

        MarkSubtree(_body);
        for (Node? p = _body.GetParent(); p is not null; p = p.GetParent())
        {
            if (p is CanvasItem ci)
                Mark(ci);
        }

        Viewport? world = _body.GetViewport();
        if (world is null)
        {
            DisposeFx();
            return;
        }

        _copy = new SubViewport
        {
            Name = "StS2Mod_ShadowCopy",
            TransparentBg = true,
            Disable3D = true,
            GuiDisableInput = true,
            Size = new Vector2I((int)(Box.X * 0.5f), (int)(Box.Y * 0.5f)),
            CanvasCullMask = _bit,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        _copy.World2D = world.World2D;
        AddChild(_copy);

        _cloneMat = new ShaderMaterial { Shader = _shader };
        _cloneMat.SetShaderParameter("pulse", 0f);
        ApplyBodyCut(1f);

        _clone = new Sprite2D
        {
            Name = "ShadowClone",
            Texture = _copy.GetTexture(),
            Centered = false,
            Scale = new Vector2(2f * ShadowScale, 2f * ShadowScale),
            Material = _cloneMat,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            Modulate = new Color(1f, 1f, 1f, 0f),
            Position = new Vector2(-Box.X * 0.5f * ShadowScale,
                                   -Box.Y * 0.88f * ShadowScale),
            ZIndex = 0,
        };
        AddChild(_clone);
    }

    public override void _Process(double delta)
    {
        if (_disposed)
            return;

        if (_node is null || !GodotObject.IsInstanceValid(_node)
            || _body is null || !GodotObject.IsInstanceValid(_body)
            || _copy is null || !GodotObject.IsInstanceValid(_copy)
            || _clone is null || !GodotObject.IsInstanceValid(_clone)
            || !IsInsideTree())
        {
            DisposeFx();
            return;
        }

        try
        {
            float dt = (float)delta;
            _time += dt;

            // 脚底位置：Visuals 根节点原点就是脚底（原版角色的站位基准）。
            Vector2 feet = _node.Visuals.GlobalPosition;
            GlobalPosition = feet;

            Vector2 origin = feet - new Vector2(Box.X * 0.5f, Box.Y * 0.88f);
            _copy.CanvasTransform = new Transform2D(
                new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), -origin * 0.5f);

            // 裁剪线跟随场景镜头缩放（遭遇战 0.75~1），始终切在腰带附近。
            float q = 1f;
            Vector2 gs = _node.Visuals.GlobalScale;
            float qx = Mathf.Abs(gs.X);
            float qy = Mathf.Abs(gs.Y);
            if (qx > 0.05f) q = qx;
            else if (qy > 0.05f) q = qy;
            ApplyBodyCut(q);

            float sway = Mathf.Sin(_time * 0.9f) * 3f;
            _clone.Position = new Vector2(
                -Box.X * 0.5f * ShadowScale + sway,
                -Box.Y * 0.88f * ShadowScale);
            float breathe = 1f + Mathf.Sin(_time * 1.1f) * 0.01f;
            _clone.Scale = new Vector2(
                2f * ShadowScale * breathe,
                2f * ShadowScale * breathe);

            _pulse = Mathf.MoveToward(_pulse, 0f, dt * 2.2f);
            _alpha = Mathf.MoveToward(_alpha, _stopping ? 0f : 1f, dt * 2.5f);
            _clone.Modulate = new Color(1f, 1f, 1f, _alpha);
            _cloneMat?.SetShaderParameter("pulse", _pulse);

            if (_stopping && _alpha < 0.02f)
                DisposeFx();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 暗影形态特效更新失败: {e.Message}");
            DisposeFx();
        }
    }

    /// <summary>
    /// 把裁剪线的世界位置换算成拷贝画面 UV：
    /// uv = (脚底在拷贝里的位置 − 腰带高度×q) ÷ Box.Y。
    /// <paramref name="q"/> 是场景/队伍的整体缩放（角色站高 = 250×q）。
    /// </summary>
    private void ApplyBodyCut(float q)
    {
        if (_cloneMat is null)
            return;
        float feetV = Box.Y * 0.88f;
        _cloneMat.SetShaderParameter("body_cut", (feetV - WaistAboveFeet * q) / Box.Y);
    }

    /// <summary>暗影形态回合结束时给敌人上弱点时调用：白色描边亮一下。</summary>
    public void Pulse()
    {
        _pulse = 1f;
    }

    /// <summary>能力移除时调用：淡出后自毁。</summary>
    public void Stop()
    {
        _stopping = true;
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
                item.VisibilityLayer &= ~_bit;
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
