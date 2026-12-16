using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.StS2ModCode.Animation;
using StS2Mod.StS2ModCode;

namespace StS2Mod.BardCode.Animation;

/// <summary>
/// 立绘序列帧动画驱动器（非 Spine 路线）。
///
/// 素材目录约定（放帧即生效，缺帧自动回退）：
///   res://StS2Mod/animations/bard/&lt;状态&gt;/frame_000.png, frame_001.png, …
/// 状态集与游戏状态对应：idle(循环) / attack / cast / hurt / die(播完停留末帧)。
///
/// 实现要点：**不替换引擎/工厂生成的 %Visuals(Sprite2D) 节点**，而是绑定它并逐帧改
/// <see cref="Sprite2D.Texture"/>（避免破坏 % 唯一名解析与引擎侧的节点引用；
/// 视觉缩放/定位仍由 CreateCustomVisuals 既有的 %Visuals 管线处理）。
/// 状态时机由 <see cref="StS2Mod.StS2ModCode.Animation.CreatureAnimationTriggerPatch"/> 广播驱动
/// （合并后全模组只保留瘟疫医生那份补丁类，吟游的驱动器改指它）。
///
/// 画布/比例差异补偿（吟游诗人素材特有，见下方两张覆写表）：
///   idle/attack/cast/hurt 四态共用 720×960 画布、地面线实测一致（差 ≤2px），
///   切帧时**完全不动** %Visuals 的位置与缩放；
///   die 是单独一版 1280×720 横画布分镜，人物像素比例约为前四态的 0.73
///   （站姿高 665 vs 922、头宽 117 vs 158、像素面积比 0.56），
///   因此 die 需要「脚底锚点 + 缩放」两项补偿，否则死亡时角色会缩一圈。
/// </summary>
public partial class BardSequenceAnimator : Node
{
    public const string StateIdle = "idle";
    public const string StateAttack = "attack";
    public const string StateCast = "cast";
    public const string StateHurt = "hurt";
    public const string StateDie = "die";

    /// <summary>素材根目录（res://StS2Mod/animations/bard）。</summary>
    private static string BaseDir => $"{MainFile.ResPath}/animations/bard";

    /// <summary>帧文件名字模板：frame_000.png 起连续编号（0 基，与切片脚本输出一致）。</summary>
    private const string FrameTemplate = "{0}/{1}/frame_{2:D3}.png";

    /// <summary>默认播放帧率（素材规范 24fps）。</summary>
    private const float DefaultFps = 24f;

    /// <summary>
    /// 按状态覆写的帧率（未列出的状态用 <see cref="DefaultFps"/>）。
    /// 源素材就是 24fps 生成的，五态先全按 24 播；留表便于后续微调手感：
    ///   idle 24 帧 ≈ 1.00s 循环（觉得循环顿可在素材侧插一张首尾混合帧）；
    ///   attack / cast 各 25 帧 ≈ 1.04s；hurt 26 帧 ≈ 1.08s；
    ///   die 49 帧 ≈ 2.04s（开头约 0.3s 是站姿起手，觉得拖沓可提到 30fps ≈ 1.63s）。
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

    /// <summary>循环状态集合（其余播放一次；die 播完停留末帧）。</summary>
    private static readonly HashSet<string> LoopingStates = new() { StateIdle };

    /// <summary>
    /// 探测顺序（**idle 必须排第一**：CreateCustomVisuals 的缩放与脚底锚点基准取的是
    /// <see cref="FirstTexture"/>，即这里第一个有帧的状态的首帧——idle 首帧站姿高 926px ↔ 站高 250px。
    /// 顺序若变，attack 那种"顶部被光晕顶到画布边"的首帧会把基准算歪）。
    /// </summary>
    private static readonly string[] ProbeOrder =
        { StateIdle, StateAttack, StateCast, StateHurt, StateDie };

    /// <summary>
    /// 各状态「脚底锚点」覆写（该状态自身画布的像素坐标：脚底中点）。
    /// 只有**画布尺寸与参考状态不同**的状态才需要；同画布的四个状态直接沿用
    /// CreateCustomVisuals 算好的位置（地面线实测一致，误差 ≤2px = 0.5 世界像素）。
    /// die 画布 1280×720：站立帧 frame_000 实测脚底中点 (351, 692)（α&gt;0 口径，与 GetUsedRect 同）。
    /// 美术重渲后站位有变就改这里；重渲成同画布同比例则整条删掉。
    /// </summary>
    private static readonly Dictionary<string, Vector2> StateAnchorOverride = new()
    {
        [StateDie] = new Vector2(351f, 692f),
    };

    /// <summary>
    /// 各状态的像素比例补偿（1 = 与参考状态同比例）。仅 die 需要：
    /// die 是单独一版分镜，人物比 idle 小一圈——站姿高 922/665（1.39）、
    /// 像素面积比开方（1.33）、头宽 158/117（1.36），取中值 1.36。
    /// 不补偿的话死亡时角色会缩约 26%。游戏里看着偏大/偏小就在 1.30~1.45 之间微调。
    /// </summary>
    private static readonly Dictionary<string, float> StateScaleOverride = new()
    {
        [StateDie] = 1.36f,
    };

    private Sprite2D? _sprite;
    private readonly Dictionary<string, Texture2D[]> _frames = new();
    private Vector2 _basePos;      // 参考状态的位置（CreateCustomVisuals 按 idle 首帧算好的脚底锚定）
    private Vector2 _baseScale;    // 参考状态的缩放
    private Vector2 _refTexSize;   // 参考状态的画布尺寸（= 工厂建 %Visuals 时用的那张贴图的尺寸）
    private bool _baseCaptured;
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

    /// <summary>
    /// 探测素材目录并加载全部帧；任何状态都没有帧时返回 null（调用方回退静态立绘）。
    /// 逐帧探测（ResourceLoader.Exists）而不枚举目录，与 StringExtensions 的路径探测习惯一致。
    /// </summary>
    public static BardSequenceAnimator? TryCreate()
    {
        var animator = new BardSequenceAnimator();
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
        //此刻还没切过帧，贴图必为参考状态首帧（工厂按 FirstTexture 建出来的）。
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
        "Revive" => StateIdle,   // 复活暂无素材，先回待机
        // 能力牌：本体里 PowerUp 与 Cast 共用同一个动画状态，所以这里也映射到 cast——
        // 否则 19 张能力牌打出时角色保持 idle，等于没有动作。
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
        //只响应自己的宿主生物（驱动器挂在 NCreature 子树内）。
        if (_sprite == null || !_sprite.IsInsideTree() || !creature.IsAncestorOf(this))
        {
            return;
        }

        Play(state);
    }

    /// <summary>
    /// 切换到指定状态。
    /// 循环状态重复请求不打断；单次状态重复请求会重头播放（连击/连挨打时表现正确）。
    /// **缺素材的状态：忽略请求、保持当前动画**——不回退 idle。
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
        ApplyStateTransform(state);   //先摆好位置/缩放，再换贴图（同一帧内不会出现"新帧旧比例"）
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
    /// 由 <see cref="StS2Mod.StS2ModCode.Animation.GameOverDeathAnimPatch"/> 在引擎那句之后再补一脚。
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

    /// <summary>
    /// 按状态设置 %Visuals 的位置与缩放。
    /// 同画布且比例 1 的状态（idle/attack/cast/hurt）：**恢复基准值后原样不动**，
    /// 沿用 CreateCustomVisuals 的脚底锚定结果（也避开 attack 首帧因顶部光晕被顶到画布边
    /// 而算出的假水平偏移）；
    /// 异画布/带比例的状态（die）：把该状态的脚底锚点摆到与参考状态同一个世界点（节点原点），
    /// 并按比例缩放。
    ///
    /// 推导：CreateCustomVisuals 的公式是 basePos = −relAnchor × scale
    /// （relAnchor = 脚底锚点 − 画布中心；Sprite2D 默认 centered=true 即"画布中心落在节点原点"），
    /// 要让本状态的脚底锚点也落在节点原点 ⇒ Position = −relState × baseScale × f。
    /// f=1 时该式退化为 basePos，与引擎侧完全一致。
    ///
    /// **朝向（务必保留）**：写 Scale 时必须把当前 <c>Scale.X</c> 的**符号**带上——
    /// 引擎的"转身"是 `SurroundedPower` 直接给 %Visuals.Scale.X 乘 -1（帝皇蟹遭遇战），
    /// 本方法一重写就把转身抹平。
    ///
    /// ⚠️ **翻转时锚点偏移的 X 也要跟着翻**（2026-10-12 修，盗贼那边玩家实测：面向左时
    /// cast 动画期间人物先向右偏、播完才回中间）。原因：引擎翻的是**本节点自己**的 Scale.X，
    /// 而 Scale 的镜像轴是**节点原点**——绘制内容整体绕原点镜像，但 <c>Position</c> 是父空间的值、
    /// **不被自身 Scale 影响**。于是锚点的横向偏移 <c>rel.X</c> 镜像后跑到了对面：
    /// 正确值是 <c>+rel.X</c>，写 <c>-rel.X</c> 会偏 **2×|rel.X|×scale**（本角色 die 是异画布+锚点补偿，
    /// 所以它最明显；同画布状态 rel 本来就≈0，看不出来）。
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
        //朝向：引擎的"转身"就是给 %Visuals.Scale.X 乘 -1（SurroundedPower.FaceDirection → FlipScale），
        //**符号即朝向**；本方法每次切状态都要重写 Scale，重写时不带符号就会把转身抹平
        //（帝皇蟹战斗里的表现：打出牌的瞬间转过去，动画一播完回 idle 就弹回来）。
        //基准缩放存的是模（见 CaptureBase），符号只从当前实时值取，引擎翻几次这里就跟几次。
        float facing = _sprite.Scale.X < 0f ? -1f : 1f;
        var scale = new Vector2(_baseScale.X * f * facing, _baseScale.Y * f);
        if (arr[0].GetSize() == _refTexSize && Mathf.IsEqualApprox(f, 1f))
        {
            //同画布同比例：必须**恢复**基准值（die 改过之后再回 idle/复活才不会带着 die 的变换）。
            _sprite.Position = _basePos;
            _sprite.Scale = scale;
            return;
        }

        if (!StateAnchorOverride.TryGetValue(state, out var anchor))
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 状态 {state} 画布 {arr[0].GetSize()} 与参考画布 {_refTexSize} 不同，" +
                "但没有 StateAnchorOverride 锚点 → 不做补偿（位置/大小可能不对）");
            return;
        }

        Vector2 rel = anchor - arr[0].GetSize() / 2f;
        _sprite.Scale = scale;

        //⚠️ 镜像轴是**节点原点**：面向左时绘制内容绕原点镜像，锚点偏移的 X 也要跟着翻
        //（否则横向偏 2×|rel.X|×scale，见方法注释；Y 不受水平翻转影响）。
        var relOffset = new Vector2(-rel.X * facing, -rel.Y);
        _sprite.Position = relOffset * _baseScale.X * f;
    }

    /// <summary>
    /// 懒捕捉 %Visuals 的基准位置/缩放（= CreateCustomVisuals 按 idle 首帧算出的脚底锚定结果）。
    /// 懒捕捉而不是在 BindTo 里抓：首次切帧发生在 _Ready（CreateCustomVisuals 早已跑完），
    /// 这样即使将来绑定顺序被改动也拿得到最终值；真出了偏差日志会立刻显形（反推锚点对不上切片报告）。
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
        //存**模**：Scale.X 的负号是引擎的朝向（见 ApplyStateTransform），不是基准的一部分。
        //（这样即使某场战斗里引擎在我们第一次切帧前就翻了向，基准也不会被污染成负的。）
        _baseScale = _sprite.Scale.Abs();
        _refTexSize = _sprite.Texture?.GetSize() ?? _refTexSize;
        _baseCaptured = true;

        //反推参考状态的脚底锚点（画布像素）：basePos = −relAnchor × scale ⇒ 锚点 = −basePos / scale + 画布中心。
        //该值应与切片报告里 idle 首帧的 (cx 413, 地面线 952) 一致。
        var anchor = -_basePos / _baseScale.X + _refTexSize / 2f;
        MainFile.Logger.Info(
            $"[{MainFile.ModId}] 驱动器已绑定 %Visuals：基准位置 {_basePos} 缩放 {_baseScale.X:F4} " +
            $"参考画布 {_refTexSize} 反推脚底锚点 {anchor}");
    }
}
