using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

using StS2Mod.StS2ModCode.Animation;
using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Animation;

/// <summary>
/// 学者立绘序列帧驱动器（非 Spine 路线）——照主模组 Paladin/Bard 的驱动器移植。
///
/// 素材目录约定（放帧即生效，缺帧自动回退）：
///   res://StS2Mod/animations/scholar/&lt;状态&gt;/frame_000.png, frame_001.png, …
/// 状态集与游戏状态对应：idle(循环) / attack / cast / hurt / die(播完停留末帧)。
/// 当前素材：idle 43 帧、attack 48 帧、hurt 48 帧（均 960×720）；
/// 播放帧率 idle/hurt 24fps、**attack 48fps**（1s）；
/// cast/die 没帧时 <see cref="Play"/> 直接忽略请求、保持当前动画，等美术补帧自动生效。
///
/// 实现要点：**不替换**引擎/工厂生成的 %Visuals(Sprite2D) 节点，而是绑定它并逐帧改
/// <see cref="Sprite2D.Texture"/>；位置/缩放仍由 <see cref="Character.Scholar.CreateCustomVisuals"/>
/// 的脚底锚定管线负责（用 idle 首帧贴图的 α 包围盒量）。
/// 状态时机由 <see cref="CreatureAnimationTriggerPatch"/> 广播驱动。
///
/// ## 画布/比例差异补偿
/// 三态同画布 960×720，但 attack 素材**整体小一圈**（首帧站姿高 631 vs idle 720，
/// 头宽 63 vs 71，像素面积比开方 1.146 → 取 1.141），地面线也高 12px（708 vs 720）。
/// 所以 attack 需要「脚底锚点 + 比例」两项补偿，否则攻击时会突然缩小、下沉。
/// hurt 与 idle 同比例同地面线（误差 ≤3px），直接沿用基准。
///
/// ⚠️ 学者的基准位置里带 <c>FloatLiftPx</c>（浮空抬升 45px），
/// 所以本驱动器**不照抄** Bard/Paladin 的"绝对锚点定位"公式，而是
/// 以 <c>_basePos</c> 为基准做**增量**补偿——抬升量不会被切状态时抹掉。
/// </summary>
public partial class ScholarSequenceAnimator : Node
{
    public const string StateIdle = "idle";
    public const string StateAttack = "attack";
    public const string StateCast = "cast";
    public const string StateHurt = "hurt";
    public const string StateDie = "die";

    /// <summary>素材根目录（res://StS2Mod/animations/scholar）。</summary>
    private static string BaseDir => $"{MainFile.ResPath}/animations/scholar";

    /// <summary>帧文件名字模板：frame_000.png 起连续编号（0 基，与切片脚本输出一致）。</summary>
    private const string FrameTemplate = "{0}/{1}/frame_{2:D3}.png";

    /// <summary>默认播放帧率：素材规范 24fps。</summary>
    private const float DefaultFps = 24f;

    /// <summary>
    /// 按状态覆写的帧率（未列出的状态用 <see cref="DefaultFps"/>）。
    /// attack 48 帧按 48fps 播放，与学者法术特效同步。
    /// idle 43 帧 @24 ≈ 1.79s 循环，hurt 48 帧 @24 = 2s。
    /// </summary>
    private static readonly Dictionary<string, float> StateFpsOverride = new()
    {
        [StateAttack] = 48f,
    };

    private static float FpsOf(string state) =>
        StateFpsOverride.TryGetValue(state, out var fps) ? fps : DefaultFps;

    /// <summary>循环状态集合（其余播放一次；die 播完停留末帧）。</summary>
    private static readonly HashSet<string> LoopingStates = new() { StateIdle };

    /// <summary>
    /// 探测顺序（**idle 必须排第一**：CreateCustomVisuals 的缩放与脚底锚点基准取的是
    /// <see cref="FirstTexture"/>，即这里第一个有帧的状态的首帧）。
    /// </summary>
    private static readonly string[] ProbeOrder =
        { StateIdle, StateAttack, StateCast, StateHurt, StateDie };

    /// <summary>
    /// idle 首帧的脚底锚点（α&gt;0 / GetUsedRect 口径，画布 960×720）。
    /// 与 CreateCustomVisuals 反解出来的基准一致；增量补偿以它为参考。
    /// </summary>
    private static readonly Vector2 IdleAnchor = new(479f, 720f);

    /// <summary>
    /// 各状态「脚底锚点」覆写（该状态自身画布的像素坐标：脚底中点，α&gt;0 口径）。
    /// attack 首帧实测 (489.5, 708)——地面线比 idle 高 12px，不补偿会整体下沉。
    /// die 首帧实测 (644, 720)（画布 1280×720，`make_sequence_frames.py` 切片的「脚底锚点」行）。
    /// 后续补 cast 素材时按切片报告补录。
    /// </summary>
    private static readonly Dictionary<string, Vector2> StateAnchorOverride = new()
    {
        [StateAttack] = new Vector2(489.5f, 708f),
        [StateDie] = new Vector2(644f, 720f),
    };

    /// <summary>
    /// 各状态的像素比例补偿（1 = 与参考状态同比例）。
    /// attack：站姿高 720/631 = 1.141、像素面积比开方 1.146、头宽 71/63 = 1.127，
    /// 取中值 **1.141**（素材比 idle 小约 12%）。
    /// hurt 三口径都≈1.00，不补偿。
    /// die：站高 1.01 / 面积 1.00 / 头宽 0.95 → 取 **0.99**（切片报告建议值）。
    /// </summary>
    private static readonly Dictionary<string, float> StateScaleOverride = new()
    {
        [StateAttack] = 1.141f,
        [StateDie] = 0.99f,
    };

    private Sprite2D? _sprite;
    private readonly Dictionary<string, Texture2D[]> _frames = new();
    private Vector2 _basePos;      // 参考状态的位置（CreateCustomVisuals 按 idle 首帧算好的脚底锚定 + 浮空抬升）
    private Vector2 _baseScale;    // 参考状态的缩放模
    private Vector2 _refTexSize;   // 参考状态的画布尺寸
    private bool _baseCaptured;
    private string _currentState = "";
    private int _index;
    internal int? AttackFrame => _currentState == StateAttack ? _index : null;
    private double _timer;
    private bool _finished;

    /// <summary>宿主 NCreature（懒解析；结算界面把 visuals 搬离 NCreature 后为 null）。</summary>
    private NCreature? _host;

    private NCreature? ResolveHost()
    {
        if (_host != null && GodotObject.IsInstanceValid(_host) && _host.IsAncestorOf(this))
        {
            return _host;
        }

        Node? node = GetParent();
        while (node != null)
        {
            if (node is NCreature creature)
            {
                _host = creature;
                return creature;
            }

            node = node.GetParent();
        }

        _host = null;
        return null;
    }

    /// <summary>首帧贴图（优先 idle）：供 NodeFactory 生成 NCreatureVisuals、并作缩放/锚点基准。</summary>
    public Texture2D? FirstTexture
    {
        get
        {
            foreach (var state in ProbeOrder)
            {
                if (_frames.TryGetValue(state, out var arr) && arr.Length > 0)
                {
                    return arr[0];
                }
            }

            return null;
        }
    }

    /// <summary>探测某状态素材的时长（秒）= 帧数 ÷ 帧率；无素材返回 0（供 DeathAnimTime 用）。</summary>
    public static float ProbeStateDuration(string state)
    {
        int n = 0;
        while (n < 999 && ResourceLoader.Exists(string.Format(FrameTemplate, BaseDir, state, n)))
        {
            n++;
        }

        return n > 0 ? n / FpsOf(state) : 0f;
    }

    /// <summary>探测素材目录并加载全部帧；任何状态都没有帧时返回 null（调用方回退静态立绘）。</summary>
    public static ScholarSequenceAnimator? TryCreate()
    {
        var animator = new ScholarSequenceAnimator();
        foreach (var state in ProbeOrder)
        {
            var list = new List<Texture2D>();
            for (int i = 0; i < 999; i++)
            {
                string path = string.Format(FrameTemplate, BaseDir, state, i);
                if (!ResourceLoader.Exists(path))
                {
                    break;
                }

                if (ResourceLoader.Load<Texture2D>(path) is { } tex)
                {
                    list.Add(tex);
                }
            }

            if (list.Count > 0)
            {
                animator._frames[state] = list.ToArray();
            }
        }

        if (animator._frames.Count == 0)
        {
            return null;
        }

        var summary = new List<string>();
        foreach (var (state, arr) in animator._frames)
        {
            summary.Add($"{state}×{arr.Length}");
        }

        MainFile.Logger.Info($"[{MainFile.ModId}] 序列帧素材已发现: {string.Join(", ", summary)} @ {DefaultFps}fps");
        return animator;
    }

    /// <summary>绑定工厂生成的 %Visuals(Sprite2D)：接管其贴图并按帧播放。</summary>
    public void BindTo(Sprite2D sprite)
    {
        _sprite = sprite;
        _refTexSize = sprite.Texture?.GetSize() ?? Vector2.Zero;
    }

    /// <summary>引擎触发字面值 → 本驱动器状态名（字面值经反射核实自 CreatureAnimator 静态常量）。</summary>
    public static string? CanonicalizeTrigger(string trigger) => trigger switch
    {
        "Idle" => StateIdle,
        "Attack" => StateAttack,
        "Cast" => StateCast,
        "Dead" => StateDie,
        "Hit" => StateHurt,
        "Revive" => StateIdle,
        "PowerUp" => StateCast,
        _ => null,
    };

    public override void _Ready()
    {
        CreatureAnimationTriggerPatch.TriggerFired += OnTriggerFired;
        Play(StateIdle);
    }

    public override void _ExitTree()
    {
        CreatureAnimationTriggerPatch.TriggerFired -= OnTriggerFired;
    }

    public override void _Process(double delta)
    {
        if (_sprite == null || _currentState == "")
        {
            return;
        }

        // 复活兜底：多人局里队友把尸体治活时，引擎走的是 AnimTempRevive（非 Spine 收不到 idle 触发），
        // 这里发现生物不再死亡就自动回待机，避免复活后一直躺尸。
        if (_currentState == StateDie && ResolveHost() is { } host && !host.Entity.IsDead)
        {
            Play(StateIdle);
            return;
        }

        if (_finished)
        {
            return;
        }

        if (!_frames.TryGetValue(_currentState, out var arr) ||
            !global::StS2Mod.StS2ModCode.Animation.SequenceClock.Tick(
                ref _timer, delta, FpsOf(_currentState), arr.Length,
                LoopingStates.Contains(_currentState), ref _index, out _finished))
            return;

        if (_finished && _currentState != StateDie)
        {
            Play(StateIdle);
            return;
        }
        if (_sprite != null)
        {
            _sprite.Texture = arr[_index];
        }
    }

    private void OnTriggerFired(NCreature creature, string state)
    {
        // 只响应自己的宿主生物（驱动器挂在 NCreature 子树内）。
        if (_sprite == null || !_sprite.IsInsideTree() || !creature.IsAncestorOf(this))
        {
            return;
        }

        Play(state);
    }

    /// <summary>
    /// 切换到指定状态。循环状态重复请求不打断；单次状态重复请求会重头播放。
    /// **缺素材的状态：忽略请求、保持当前动画**——不回退 idle
    /// （施法途中引擎会补发 Hit 触发；若 Hit 无素材时回退 idle，会把正在播的 cast 顶掉）。
    /// </summary>
    public void Play(string state)
    {
        // 该状态暂无素材：忽略请求、保持当前动画。
        if (!_frames.TryGetValue(state, out var arr) || arr.Length == 0)
        {
            return;
        }

        // 尸体只接受 die：多人局里引擎会给已死亡玩家补 Idle/Revive/Hit 等触发，
        // 一切回待机就表现为「尸体站起来」。真正复活后 Entity.IsDead 为 false，不再拦截。
        if (state != StateDie && ResolveHost() is { } host && host.Entity.IsDead)
        {
            return;
        }

        if (_currentState == state && LoopingStates.Contains(state))
        {
            return;
        }

        // 一次性状态（攻击/施法/受击）播完回待机时，用一张渐隐残影做过渡——
        // 动作末帧和待机首帧姿态差异大，直接硬切会有"跳回来"的突兀感。
        if (state == StateIdle && _currentState is StateAttack or StateCast or StateHurt)
        {
            SpawnCrossfadeGhost();
        }

        _currentState = state;
        _index = 0;
        _timer = 0;
        _finished = false;
        ApplyStateTransform(state);
        if (_sprite != null)
        {
            _sprite.Texture = arr[0];
        }
    }

    /// <summary>供结算界面调用：让这份视觉播死亡动画（没 die 素材时 no-op，保持待机）。</summary>
    public void PlayDeathIfIdle()
    {
        if (_currentState == StateDie)
        {
            return;
        }

        Play(StateDie);
    }

    /// <summary>
    /// 按状态设置 %Visuals 的位置与缩放（**增量**口径，保留 CreateCustomVisuals 的浮空抬升）。
    ///
    /// 推导：CreateCustomVisuals 把参考状态（idle 首帧）的脚底中点 (479,720) 摆到
    /// `<c>_basePos</c>`（还带一个固定抬升）。本状态要让自己的脚底锚点落在**同一个世界点**，
    /// 且按 f 缩放：
    ///   desired = −relState×facing×f×baseScale
    ///   basePos = −relIdle×baseScale（未翻转时的基准）
    ///   Δ = desired − basePos = (−relState.X×facing×f + relIdle.X, −relState.Y×f + relIdle.Y)×baseScale
    /// 注意镜像轴是**节点原点**：面向左时绘制内容绕原点镜像，锚点偏移的 X 要乘 facing
    /// （照 Bard/Paladin 的同款修正）。Y 不受水平翻转影响。
    /// </summary>
    private void ApplyStateTransform(string state)
    {
        if (_sprite is null || !_frames.TryGetValue(state, out var arr) || arr.Length == 0)
        {
            return;
        }

        CaptureBase();
        if (!_baseCaptured)
        {
            return;
        }

        float f = StateScaleOverride.TryGetValue(state, out var s) ? s : 1f;
        float facing = _sprite.Scale.X < 0f ? -1f : 1f;
        var scale = new Vector2(_baseScale.X * f * facing, _baseScale.Y * f);

        // 同画布 + 同比例（idle / hurt）：恢复基准值即可（也避开首帧光晕贴边造成的假偏移）。
        if (arr[0].GetSize() == _refTexSize && Mathf.IsEqualApprox(f, 1f))
        {
            _sprite.Position = _basePos;
            _sprite.Scale = scale;
            return;
        }

        if (!StateAnchorOverride.TryGetValue(state, out var anchor))
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 状态 {state} 画布/比例与参考不同，但没有锚点覆写 → 不做补偿");
            _sprite.Scale = scale;
            return;
        }

        Vector2 size = arr[0].GetSize();
        Vector2 relState = anchor - size / 2f;
        Vector2 relIdle = IdleAnchor - _refTexSize / 2f;

        var delta = new Vector2(
            (-relState.X * facing * f + relIdle.X) * _baseScale.X,
            (-relState.Y * f + relIdle.Y) * _baseScale.Y);

        _sprite.Scale = scale;
        _sprite.Position = _basePos + delta;
    }

    /// <summary>
    /// 过渡残影：把当前帧按当前变换再画一份（与 %Visuals 重叠），0.12s 渐隐。
    /// 残影挂在 %Visuals 的父节点（NCreatureVisuals）上，随主 Sprite 一起被场景回收。
    /// </summary>
    private void SpawnCrossfadeGhost()
    {
        if (_sprite?.Texture is not { } tex || _sprite.GetParent() is not { } parent)
        {
            return;
        }

        var ghost = new Sprite2D
        {
            Texture = tex,
            Centered = _sprite.Centered,
            Offset = _sprite.Offset,
            Position = _sprite.Position,
            Scale = _sprite.Scale,
            Modulate = _sprite.Modulate,
            ZIndex = _sprite.ZIndex + 1,
        };
        parent.AddChild(ghost);
        Tween tween = ghost.CreateTween();
        tween.TweenProperty(ghost, "modulate:a", 0f, 0.12);
        tween.TweenCallback(Callable.From(() => ghost.QueueFree()));
    }

    /// <summary>
    /// 懒捕捉 %Visuals 的基准位置/缩放（= CreateCustomVisuals 按 idle 首帧算出的脚底锚定 + 浮空抬升）。
    /// 懒捕捉而不是在 BindTo 里抓：首次切帧发生在 _Ready（CreateCustomVisuals 早已跑完）。
    /// </summary>
    private void CaptureBase()
    {
        if (_baseCaptured || _sprite is null)
        {
            return;
        }

        if (Mathf.IsZeroApprox(_sprite.Scale.X))
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] %Visuals 缩放为 0（绑定早于 CreateCustomVisuals 的缩放计算？）——本轮不补偿");
            return;
        }

        _basePos = _sprite.Position;
        // 存模：Scale.X 的负号是引擎的朝向，不是基准的一部分。
        _baseScale = _sprite.Scale.Abs();
        _refTexSize = _sprite.Texture?.GetSize() ?? _refTexSize;
        _baseCaptured = true;

        MainFile.Logger.Info(
            $"[{MainFile.ModId}] 序列帧驱动器已绑定 %Visuals：基准位置 {_basePos} 缩放 {_baseScale.X:F4} 参考画布 {_refTexSize}");
    }
}
