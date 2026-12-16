using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Animation;

namespace StS2Mod.PaladinCode.Animation;

/// <summary>
/// 圣骑士立绘序列帧驱动器（非 Spine 路线）。照吟游诗人的 BardSequenceAnimator 移植。
///
/// 素材目录约定（放帧即生效，缺帧自动回退）：
///   res://StS2Mod/animations/paladin/&lt;状态&gt;/frame_000.png, frame_001.png, …
/// 状态集与游戏状态对应：idle(循环) / attack / cast / hurt / die(播完停留末帧)。
/// **当前只有 idle 一段素材**：其余状态没帧时 Play 直接忽略请求、保持当前动画，
/// 所以 idle 同时充当"默认动画"——攻击/施法/受击/死亡都会继续播待机，
/// 等美术补齐对应目录下的帧就自动生效，不需要改代码。
///
/// 实现要点：**不替换**引擎/工厂生成的 %Visuals(Sprite2D) 节点，而是绑定它并逐帧改
/// Sprite2D.Texture；位置/缩放仍由 CreateCustomVisuals 的脚底锚定管线负责。
/// 状态时机由 CreatureAnimationTriggerPatch 广播驱动。
/// </summary>
public partial class PaladinSequenceAnimator : Node
{
    public const string StateIdle = "idle";
    public const string StateAttack = "attack";
    public const string StateCast = "cast";
    public const string StateHurt = "hurt";
    public const string StateDie = "die";

    /// <summary>素材根目录（res://StS2Mod/animations/paladin）。</summary>
    private static string BaseDir => $"{MainFile.ResPath}/animations/paladin";

    /// <summary>帧文件名字模板：frame_000.png 起连续编号（0 基，与切片脚本输出一致）。</summary>
    private const string FrameTemplate = "{0}/{1}/frame_{2:D3}.png";

    /// <summary>默认播放帧率（素材规范 24fps）。idle 41 帧 ≈ 1.71s 循环。</summary>
    private const float DefaultFps = 24f;

    private static readonly Dictionary<string, float> StateFpsOverride = new()
    {
        [StateIdle] = 24f,
    };

    private static float FpsOf(string state) =>
        StateFpsOverride.TryGetValue(state, out var fps) ? fps : DefaultFps;

    /// <summary>循环状态集合（其余播放一次；die 播完停留末帧）。</summary>
    private static readonly HashSet<string> LoopingStates = new() { StateIdle };

    /// <summary>
    /// 探测顺序（**idle 必须排第一**：CreateCustomVisuals 的缩放与脚底锚点基准取的是
    /// FirstTexture，即这里第一个有帧的状态的首帧）。
    /// </summary>
    private static readonly string[] ProbeOrder =
        { StateIdle, StateAttack, StateCast, StateHurt, StateDie };

    /// <summary>
    /// 各状态「脚底锚点」覆写（该状态自身画布的像素坐标：脚底中点）。
    /// 有覆写的状态**一律**走锚点对齐（哪怕画布与待机相同）——不同批次素材的地面线
    /// 会差十几像素，用待机的基准变换会让角色在状态切换瞬间上下跳。
    ///
    /// 2026-11-10 素材换成 960×720（die 是 1280×720）后实测的首帧锚点；
    /// 比例经叠图验证与待机一致（f=1，不需要缩放补偿）。
    /// 数值来自 arts/make_sequence_frames.py 的跨状态核对报告 + α>0 首帧 bbox。
    /// </summary>
    private static readonly Dictionary<string, Vector2> StateAnchorOverride = new()
    {
        [StateAttack] = new Vector2(463f, 708f),
        [StateCast] = new Vector2(447f, 708f),
        [StateHurt] = new Vector2(462f, 705f),
        [StateDie] = new Vector2(645f, 700f),
    };

    /// <summary>
    /// 各状态的像素比例补偿（1 = 与参考状态同比例）。
    /// 2026-11-10 作者反馈：四段动画播放时会「突然变小」——实测是四段素材的人物比待机小
    /// 约 3~9%（首帧站姿高 661/644/660/682 vs 待机 703）。**优先按待机大小对齐**：
    /// f = 703 / 该状态首帧站姿高。
    /// </summary>
    private static readonly Dictionary<string, float> StateScaleOverride = new()
    {
        [StateAttack] = 1.064f,
        [StateCast] = 1.092f,
        [StateHurt] = 1.065f,
        [StateDie] = 1.031f,
    };

    private Sprite2D? _sprite;
    private readonly Dictionary<string, Texture2D[]> _frames = new();
    private Vector2 _basePos;
    private Vector2 _baseScale;
    private Vector2 _refTexSize;
    private bool _baseCaptured;
    private string _currentState = "";
    internal MedievalSpire.CardEffects.PaladinRadiance.Strike? AttackEffect { get; set; }
    private int _index;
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

    /// <summary>探测某状态素材的时长（秒）= 帧数 ÷ 该状态帧率；无素材返回 0（供 DeathAnimTime 用）。</summary>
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
    public static PaladinSequenceAnimator? TryCreate()
    {
        var animator = new PaladinSequenceAnimator();
        foreach (var state in ProbeOrder)
        {
            var list = new List<Texture2D>();
            for (int i = 0; i < 999; i++)
            {
                if (!ResourceLoader.Exists(string.Format(FrameTemplate, BaseDir, state, i)))
                {
                    break;
                }

                if (ResourceLoader.Load<Texture2D>(string.Format(FrameTemplate, BaseDir, state, i)) is { } tex)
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

        MainFile.Logger.Info($"[{MainFile.ModId}] 序列帧素材已发现: {string.Join(", ", summary)}");
        return animator;
    }

    /// <summary>绑定工厂生成的 %Visuals(Sprite2D)：接管其贴图并按帧播放。</summary>
    public void BindTo(Sprite2D sprite)
    {
        _sprite = sprite;
        // 此刻还没切过帧，贴图必为参考状态首帧（工厂按 FirstTexture 建出来的）。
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
        // 只有当前攻击绑定了专属特效时，才对齐挥击帧。
        if (AttackEffect is { } effect)
        {
            if (_currentState != StateAttack || _index > 11) AttackEffect = null;
            else delta = System.Math.Max(0, (effect.PoseFrame - _index) / 24.0 - _timer);
        }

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
        if (_sprite == null || !_sprite.IsInsideTree() || !creature.IsAncestorOf(this))
        {
            return;
        }

        Play(state);
    }

    /// <summary>
    /// 切换到指定状态。循环状态重复请求不打断；单次状态重复请求会重头播放。
    /// **缺素材的状态：忽略请求、保持当前动画**——所以只有 idle 时，它天然就是默认动画；
    /// 后续补齐 attack/cast/hurt/die 的帧后自动生效。
    /// </summary>
    public void Play(string state)
    {
        if (!_frames.TryGetValue(state, out var arr) || arr.Length == 0)
        {
            return;
        }

        // 尸体只接受 die：多人局里引擎会给已死亡玩家补 Idle/Revive/Hit 等触发
        // （例如 Heal 里的 TriggerAnim("Idle")、StartReviveAnim 的 "Revive"），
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

        if (state != StateAttack) AttackEffect = null;
        _currentState = state;
        _index = 0;
        _timer = 0;
        _finished = false;
        ApplyStateTransform(state);
        if (_sprite != null)
        {
            _sprite.Texture = arr[0];
            if (state != StateIdle)
            {
                MainFile.Logger.Info(
                    $"[{MainFile.ModId}] 动画切换 → {state}（sprite pos={_sprite.Position} scale={_sprite.Scale} " +
                    $"insideTree={_sprite.IsInsideTree()}）");
            }
        }
    }

    /// <summary>诊断用：当前状态与帧号（日志排查用）。</summary>
    public string DiagnosticState => $"{_currentState}#{_index}/{(_frames.TryGetValue(_currentState, out var f) ? f.Length : 0)}";

    /// <summary>诊断用：精灵节点的完整状态（贴图、可见性、坐标、父链）。</summary>
    public string DiagnosticSprite
    {
        get
        {
            if (_sprite == null)
            {
                return "sprite=null";
            }

            var tex = _sprite.Texture;
            var parent = _sprite.GetParent();
            return $"tex={(tex?.ResourcePath ?? "<null>")} texSize={(tex?.GetSize().ToString() ?? "-")} " +
                   $"visible={_sprite.Visible} modulate={_sprite.Modulate} " +
                   $"localPos={_sprite.Position} globalPos={_sprite.GlobalPosition} scale={_sprite.Scale} " +
                   $"z={_sprite.ZIndex} parent={(parent?.Name.ToString() ?? "null")} " +
                   $"parentVisible={((parent as CanvasItem)?.Visible.ToString() ?? "-")}";
        }
    }

    /// <summary>供结算界面调用：让这份视觉播死亡动画（没 die 素材时 no-op，保持待机）。</summary>
    public void PlayDeathIfIdle()
    {
        MainFile.Logger.Info(
            $"[{MainFile.ModId}] PlayDeathIfIdle 被调用（当前状态 {_currentState}，sprite {(_sprite is null ? "null" : _sprite.IsInsideTree().ToString())}）");
        if (_currentState == StateDie)
        {
            return;
        }

        Play(StateDie);
        MainFile.Logger.Info($"[{MainFile.ModId}] 死亡动画已开始（新状态 {_currentState}）");
    }

    /// <summary>
    /// 过渡残影：把当前帧按当前变换再画一份（与 %Visuals 重叠），0.12s 渐隐。
    /// 只在"一次性状态 → 待机"时调用，用来软化两个姿态之间的硬切。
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
            // 黑化任务线的调色材质跟着残影走，否则残影会闪一帧原色（见 PaladinDarkVisuals）。
            Material = _sprite.Material,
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
    /// 按状态设置 %Visuals 的位置与缩放（同画布状态恢复基准值；异画布状态按锚点/比例补偿）。
    /// 写 Scale 时保留 X 符号——引擎的"转身"就是翻 Scale.X 的符号。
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

        // 有锚点覆写就一律按锚点对齐（同画布状态也走这里，保证地面线一致、切换不位移）。
        if (StateAnchorOverride.TryGetValue(state, out var anchor))
        {
            Vector2 rel = anchor - arr[0].GetSize() / 2f;
            _sprite.Scale = scale;
            var relOffset = new Vector2(-rel.X * facing, -rel.Y);
            _sprite.Position = relOffset * _baseScale.X * f;
            return;
        }

        if (arr[0].GetSize() == _refTexSize && Mathf.IsEqualApprox(f, 1f))
        {
            _sprite.Position = _basePos;
            _sprite.Scale = scale;
            return;
        }

        MainFile.Logger.Warn(
            $"[{MainFile.ModId}] 状态 {state} 画布 {arr[0].GetSize()} 与参考画布 {_refTexSize} 不同，" +
            "但没有 StateAnchorOverride 锚点 → 不做补偿（位置/大小可能不对）");
    }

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
        _baseScale = new Vector2(Mathf.Abs(_sprite.Scale.X), Mathf.Abs(_sprite.Scale.Y));
        _baseCaptured = true;
    }
}
