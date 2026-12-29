using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Vfx;

/// <summary>
/// 天神形态的常驻金翼：挂在角色背后，金色 ↔ 暗淡由 DivineFormPower 本回合剩余名额驱动。
///
/// · RemainingUsesThisTurn &gt; 0 → lit=1 金色 + 轻微流光；
/// · 名额耗尽 → lit 平滑降到 0，翅膀去饱和、压暗、降低 alpha；
/// · BeforeSideTurnStart 清零名额 → 下一回合自动回到金色；
/// · power 移除/战斗结束 → 淡出释放。
///
/// 每个客户端各自创建（AfterApplied 在所有端执行），状态由确定性的计数决定，纯视觉。
/// </summary>
public partial class DivineWingsVfx : Node2D
{
    private const float WingsScale = 0.58f;
    private const float GoldLerpSpeed = 5f;
    private static readonly Vector2 AnchorOffset = new(0f, -145f);

    private DivineFormPower? _power;
    private NCreature? _node;
    private Texture2D? _texture;
    private Shader? _shader;
    private Sprite2D? _sprite;
    private ShaderMaterial? _material;
    private GpuParticles2D? _ring;

    private float _lit = 1f;
    private float _alpha;
    private float _time;
    private bool _stopping;
    private bool _disposed;

    public static DivineWingsVfx? TryCreate(DivineFormPower power)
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

            Texture2D? texture = GD.Load<Texture2D>(MainFile.ResPath + "/images/vfx/divine_wings.png");
            Shader? shader = GD.Load<Shader>(MainFile.ResPath + "/shaders/divine_wings.gdshader");
            if (texture is null || shader is null)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 天神形态翅膀资源缺失");
                return null;
            }

            var fx = new DivineWingsVfx
            {
                Name = "StS2Mod_DivineWings",
                _power = power,
                _node = node,
                _texture = texture,
                _shader = shader,
            };
            parent.AddChildSafely(fx);
            return fx;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 天神形态翅膀创建失败: {e.Message}");
            return null;
        }
    }

    public override void _Ready()
    {
        try
        {
            if (_texture is null || _shader is null)
            {
                QueueFree();
                return;
            }

            _material = new ShaderMaterial { Shader = _shader };
            _material.SetShaderParameter("lit", 1f);

            _sprite = new Sprite2D
            {
                Name = "DivineWings",
                Texture = _texture,
                Centered = true,
                Scale = new Vector2(WingsScale, WingsScale),
                Material = _material,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                Modulate = new Color(1f, 1f, 1f, 0f),
            };
            AddChild(_sprite);

            BuildRing();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 天神形态翅膀初始化失败: {e.Message}");
            QueueFree();
        }
    }

    /// <summary>
    /// 群蛇形态同款的环状光芒：原版 vfx_scream_ring_polar 粒子环，染成金色，
    /// 放在金翼后面（ZIndex -1），参数照群蛇形态（5 个粒子 / 4.5s / 1.1 缩放）。
    /// </summary>
    private void BuildRing()
    {
        try
        {
            PackedScene? scene = GD.Load<PackedScene>("res://scenes/vfx/scream/vfx_scream_ring_polar.tscn");
            if (scene is null)
                return;

            GpuParticles2D? ring = scene.Instantiate<GpuParticles2D>();
            if (ring is null)
                return;

            ring.Name = "DivineRing";
            ring.Emitting = true;
            ring.OneShot = false;
            ring.Amount = 5;
            ring.Lifetime = 4.5f;
            ring.LocalCoords = true;
            // 金翼很大；环必须画在翅膀前面，否则会被完全盖住（仍在角色背后的 BackCombatVfx 容器里）。
            ring.ZIndex = 1;
            ring.Scale = new Vector2(1.5f, 1.5f);
            ring.SelfModulate = new Color(1f, 0.84f, 0.42f, 0.9f);
            ring.ProcessMaterial = BuildRingMaterial();

            _ring = ring;
            AddChild(ring);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 天神形态光环创建失败: {e.Message}");
        }
    }

    private static ParticleProcessMaterial BuildRingMaterial()
    {
        var material = new ParticleProcessMaterial
        {
            ParticleFlagDisableZ = true,
            AngleMin = 0.0000107f,
            AngleMax = 360f,
            Gravity = Vector3.Zero,
            ScaleMin = 1.1f,
            ScaleMax = 1.1f,
        };

        // 群蛇形态 vfx_scream_ring_polar 的粒子参数：先快速放大、再淡出。
        var alpha = new Curve();
        alpha.AddPoint(new Vector2(0f, 1f), 0f, 0f);
        alpha.AddPoint(new Vector2(0.00001f, 1f), -3.56434f, -3.56434f);
        alpha.AddPoint(new Vector2(0.501292f, 0f), 0f, 0f);
        material.AlphaCurve = new CurveTexture { Curve = alpha };

        var scale = new Curve();
        scale.AddPoint(new Vector2(0f, 0.25144f), 0f, 2.55137f);
        scale.AddPoint(new Vector2(1f, 1f), 0f, 0f);
        material.ScaleCurve = new CurveTexture { Curve = scale };

        return material;
    }

    public override void _Process(double delta)
    {
        if (_disposed)
            return;

        if (_node is null || !GodotObject.IsInstanceValid(_node)
            || _sprite is null || !GodotObject.IsInstanceValid(_sprite)
            || _material is null || !IsInsideTree())
        {
            _disposed = true;
            QueueFree();
            return;
        }

        try
        {
            float dt = (float)delta;
            _time += dt;

            GlobalPosition = _node.VfxSpawnPosition + AnchorOffset;

            // 本回合还有名额 → 金色；名额耗尽 → 暗淡。用平滑过渡避免硬切。
            bool gold = _power?.HasUsesThisTurn ?? false;
            _lit = Mathf.MoveToward(_lit, gold ? 1f : 0f, dt * GoldLerpSpeed);
            _material.SetShaderParameter("lit", _lit);

            _alpha = Mathf.MoveToward(_alpha, _stopping ? 0f : 1f, dt * 2.5f);
            _sprite.Modulate = new Color(1f, 1f, 1f, _alpha);

            if (_ring is { } ring && GodotObject.IsInstanceValid(ring))
            {
                Color goldRing = new(1f, 0.84f, 0.42f);
                Color dimRing = new(0.42f, 0.34f, 0.18f);
                Color ringColor = goldRing.Lerp(dimRing, 1f - _lit);
                ringColor.A = 0.9f * _alpha * (0.5f + 0.5f * _lit);
                ring.SelfModulate = ringColor;
            }

            float breathe = 1f + Mathf.Sin(_time * 1.6f) * 0.012f;
            _sprite.Scale = new Vector2(WingsScale * breathe, WingsScale * breathe);
            _sprite.Rotation = Mathf.Sin(_time * 1.4f) * 0.012f;

            if (_stopping && _alpha < 0.02f)
            {
                _disposed = true;
                QueueFree();
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 天神形态翅膀更新失败: {e.Message}");
            _disposed = true;
            QueueFree();
        }
    }

    /// <summary>能力移除时调用：淡出后自毁。</summary>
    public void Stop()
    {
        _stopping = true;
    }
}
