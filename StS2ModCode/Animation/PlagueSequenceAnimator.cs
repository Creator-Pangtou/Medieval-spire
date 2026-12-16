using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace StS2Mod.StS2ModCode.Animation;

/// <summary>
/// 立绘序列帧动画驱动器（非 Spine 路线）。
///
/// 素材目录约定（放帧即生效，缺帧自动回退）：
///   res://StS2Mod/animations/plague_doctor/&lt;状态&gt;/frame_000.png, frame_001.png, …
/// （2026-12-08 起与其他角色同构：不再有 male/female 子目录。）
/// 状态集与游戏状态对应：idle(循环) / attack / cast / hurt / die(播完停留末帧) / relaxed(循环，可选)。
///
/// 实现要点：**不替换引擎/工厂生成的 %Visuals(Sprite2D) 节点**，而是绑定它并逐帧改
/// <see cref="Sprite2D.Texture"/>（避免破坏 % 唯一名解析与引擎侧的节点引用；
/// 视觉缩放/定位仍由 CreateCustomVisuals 既有的 %Visuals 管线处理）。
/// 状态时机由 <see cref="CreatureAnimationTriggerPatch"/> 广播驱动。
/// </summary>
public partial class PlagueSequenceAnimator : Node
{
    public const string StateIdle = "idle";
    public const string StateAttack = "attack";
    public const string StateCast = "cast";
    public const string StateHurt = "hurt";
    public const string StateDie = "die";
    public const string StateRelaxed = "relaxed";

    /// <summary>默认播放帧率（素材规范 12fps）。</summary>
    private const float DefaultFps = 12f;

    /// <summary>
    /// 按状态覆写的帧率（未列出的状态用 <see cref="DefaultFps"/>）。
    /// 2026-12-08 新一套素材（960×720，die 为 1280×720）：idle 43 / attack 32 / cast 48 / hurt 32 / die 32 帧。
    /// idle 43 帧 → 24fps ≈ 1.79s（循环）；
    /// attack 32 帧 → 24fps ≈ 1.33s；
    /// cast 48 帧 → 24fps ≈ 2.0s；
    /// hurt 32 帧 → 24fps ≈ 1.33s；
    /// die 32 帧 → 24fps ≈ 1.33s，末帧为倒地静止姿势。
    /// </summary>
    private static readonly Dictionary<string, float> StateFpsOverride = new()
    {
        [StateIdle] = 24f,
        [StateAttack] = 24f,
        [StateCast] = 24f,
        [StateHurt] = 24f,
        [StateDie] = 24f,
    };

    private static float FpsOf(string state) =>
        StateFpsOverride.TryGetValue(state, out var fps) ? fps : DefaultFps;

    /// <summary>探测某状态素材的时长（秒）= 帧数 ÷ 该状态帧率；无素材返回 0。</summary>
    public static float ProbeStateDuration(string state)
    {
        string baseDir = FrameBaseDir;
        int n = 0;
        while (n < 999 && ResourceLoader.Exists(string.Format(FrameTemplate, baseDir, state, n)))
        {
            n++;
        }

        return n > 0 ? n / FpsOf(state) : 0f;
    }

    /// <summary>帧文件名字模板：frame_000.png 起连续编号。</summary>
    private const string FrameTemplate = "{0}/{1}/frame_{2:D3}.png";

    /// <summary>循环状态集合（其余播放一次；die 播完停留末帧）。</summary>
    private static readonly HashSet<string> LoopingStates = new() { StateIdle, StateRelaxed };

    /// <summary>探测顺序（优先 idle，其次与游戏状态机同序）。</summary>
    private static readonly string[] ProbeOrder =
        { StateIdle, StateAttack, StateCast, StateHurt, StateDie, StateRelaxed };

    private Sprite2D? _sprite;
    private readonly Dictionary<string, Texture2D[]> _frames = new();
    private string _currentState = "";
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

    /// <summary>序列帧素材目录（与其他角色同构：animations/plague_doctor/&lt;状态&gt;；旧的 male/female 变体已移除）。</summary>
    private static string FrameBaseDir => $"{MainFile.ResPath}/animations/plague_doctor";

    /// <summary>首帧贴图（优先 idle）：供 NodeFactory 生成 NCreatureVisuals 用。</summary>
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

    /// <summary>
    /// 探测素材目录并加载全部帧；任何状态都没有帧时返回 null（调用方回退静态立绘）。
    /// 逐帧探测（ResourceLoader.Exists）而不枚举目录，与 StringExtensions 的路径探测习惯一致。
    /// </summary>
    public static PlagueSequenceAnimator? TryCreate()
    {
        string baseDir = FrameBaseDir;
        var animator = new PlagueSequenceAnimator();
        foreach (var state in ProbeOrder)
        {
            var list = new List<Texture2D>();
            for (int i = 0; i < 999; i++)
            {
                if (!ResourceLoader.Exists(string.Format(FrameTemplate, baseDir, state, i)))
                {
                    break;
                }

                if (ResourceLoader.Load<Texture2D>(string.Format(FrameTemplate, baseDir, state, i)) is { } tex)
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

        MainFile.Logger.Info($"[StS2Mod] 序列帧素材已发现: {string.Join(", ", summary)}");
        return animator;
    }

    /// <summary>绑定工厂生成的 %Visuals(Sprite2D)：接管其贴图并按帧播放。</summary>
    public void BindTo(Sprite2D sprite)
    {
        _sprite = sprite;
    }

    /// <summary>引擎触发字面值 → 本驱动器状态名（字面值经反射核实自 CreatureAnimator 静态常量）。</summary>
    public static string? CanonicalizeTrigger(string trigger) => trigger switch
    {
        "Idle" => StateIdle,
        "Attack" => StateAttack,
        "Cast" => StateCast,
        "Dead" => StateDie,
        "Hit" => StateHurt,
        "Revive" => StateIdle,   // 复活暂无素材，先回待机
        // 能力牌：本体里 PowerUp 与 Cast 共用同一个动画状态（Ironclad 的
        // AddAnyState("PowerUp", animState2) 与 AddAnyState("Cast", animState2) 是同一个 state），
        // 所以这里也映射到 cast——否则 19 张能力牌打出时角色保持 idle，等于没有动作。
        "PowerUp" => StateCast,
        _ => null,               // 其余触发（summonTrigger/heavyAttack 等）无对应素材：忽略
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
    /// 切换到指定状态。
    /// 循环状态重复请求不打断；单次状态重复请求会重头播放（连击/连挨打时表现正确）。
    /// **缺素材的状态：忽略请求、保持当前动画**——不再回退 idle。
    /// （实测教训：施法途中引擎会补发 Hit 触发；若 Hit 无素材时回退 idle，会把正在播的 cast 顶掉，
    /// 表现为"施法没播/被打断"。素材做好前让它安静忽略即可。）
    /// </summary>
    public void Play(string state)
    {
        //该状态暂无素材：忽略请求、保持当前动画。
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

        _currentState = state;
        _index = 0;
        _timer = 0;
        _finished = false;
        if (_sprite != null)
        {
            _sprite.Texture = arr[0];
        }
    }

    /// <summary>
    /// 供**结算界面**调用：让这份视觉播死亡动画。
    ///
    /// 背景：结算界面（死亡 / 放弃）在"不在战斗、不在商店、不在篝火"时会现场
    /// <c>CreateVisuals()</c> 造一份角色视觉摆到屏幕中间，然后靠
    /// <c>NCreatureVisuals.SpineAnimation.SetAnimation("die", loop: false)</c> 播死亡——
    /// 本角色是**非 Spine**（序列帧），`SpineAnimationAccess._sprite` 是 null，
    /// 那句 SetAnimation **静默 no-op**，角色就干站着不动。
    /// 由 <see cref="GameOverDeathAnimPatch"/> 在引擎那句之后再补一脚。
    ///
    /// 已经在播 die 就**不重头播**：<see cref="Play"/> 对非循环状态是重头播的，
    /// 而战斗里死亡那一路视觉早就播完 die 了，无脑再播一次会看到"尸体又死一遍"。
    /// </summary>
    public void PlayDeathIfIdle()
    {
        if (_currentState == StateDie)
        {
            return;
        }

        Play(StateDie);
    }
}
