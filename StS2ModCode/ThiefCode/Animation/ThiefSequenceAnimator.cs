using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.ThiefCode;
using StS2Mod.StS2ModCode;

using StS2Mod.StS2ModCode.Animation;

namespace StS2Mod.ThiefCode.Animation;

/// <summary>
/// 立绘序列帧动画驱动器（非 Spine 路线）。
///
/// 素材目录约定（放帧即生效，缺帧自动回退）：
///   res://StS2Mod/animations/thief/&lt;状态&gt;/frame_000.png, frame_001.png, …
/// 状态集与游戏状态对应：idle(循环) / attack / cast / hurt / die(播完停留末帧)。
///
/// 实现要点：**不替换引擎/工厂生成的 %Visuals(Sprite2D) 节点**，而是绑定它并逐帧改
/// <see cref="Sprite2D.Texture"/>（避免破坏 % 唯一名解析与引擎侧的节点引用；
/// 视觉缩放/定位仍由 CreateCustomVisuals 既有的 %Visuals 管线处理）。
/// 状态时机由 <see cref="CreatureAnimationTriggerPatch"/> 广播驱动
/// （本类与那份补丁都是 ThiefMod 树自带的副本，合并进主模组时补丁删掉、改指主树那份）。
///
/// 比例/构图补偿（见下方两张覆写表）：
///   盗贼五态**共用 1280×720 画布**，但**构图与比例并不一致**——五张 spritesheet 是分批生成的，
///   idle 那一批把人物画得明显小一圈。实测（frame_000 口径，量法见本文件末尾的脚本）：
///
///     状态     本体高(px)  与 idle 比   脚底   本体中心 x
///     idle      648       1.000       698    632.0    ← 基准，不补偿
///     attack    666       0.973       699    632.0    （水平位置与 idle 完全一致）
///     cast      597       1.085       688    284.0    （整批画在画布左侧）
///     hurt      676       0.959       697    636.0
///     die       646       1.003       676    267.5    （同样在画布左侧）
///
///   不补偿的表现（玩家实测反馈）：**idle↔attack / idle↔hurt 切换时角色忽大忽小、有跳变感**
///   ——攻击/受击比待机高 3~4%。cast / die 另外还会横向弹出去 130+ 世界像素。
///
///   ⚠️ 量这张表时踩过三个坑，重算前先读：
///   ① **别用包围盒中心当锚点**。attack / cast / hurt 的脚下有一条**横向的地面涂抹**（细长、
///      约 8~18px 高，attack 那条还是深锈色、拖得很长）。它和人物**是连通的**，所以
///      `GetUsedRect` 乃至连通域包围盒都会被它拽偏：attack 首帧包围盒 cx 619.5，
///      而人物本体中心其实是 632.0（**和 idle 一模一样**）。
///      正解：用**列剖面**定主体列范围（列像素数 ≥ 最大列的 20%）——细长涂抹的列计数很低，
///      会被自然排除。
///   ② **别用包围盒底边当脚底**。同一条涂抹把 attack 的底边从 699 拉到 707、die 从 676 拉到 677。
///      正解：在**主体列范围内**看行像素数，取那条**平台段**（行计数恒等于主体列宽的那几行）
///      的起点。
///   ③ 更早还踩过：拿**边界内缩**（`a[20:-20]`）当"去杂边"——那会把脚一起剪掉，于是所有状态的
///      脚底都被钳到同一个值，看起来"对齐得很好"，**实际问题被掩盖了**（attack/hurt 的跳变
///      就是这么漏过去的）。要剔的是**细长的涂抹**，用**计数阈值**，不要用**位置内缩**。
/// </summary>
public partial class ThiefSequenceAnimator : Node
{
    public const string StateIdle = "idle";
    public const string StateAttack = "attack";
    public const string StateCast = "cast";
    public const string StateHurt = "hurt";
    public const string StateDie = "die";

    /// <summary>素材根目录（res://StS2Mod/animations/thief）。</summary>
    private static string BaseDir => $"{MainFile.ResPath}/animations/thief";

    /// <summary>帧文件名字模板：frame_000.png 起连续编号（0 基，与切片脚本输出一致）。</summary>
    private const string FrameTemplate = "{0}/{1}/frame_{2:D3}.png";

    /// <summary>默认播放帧率（素材规范 24fps）。</summary>
    private const float DefaultFps = 24f;

    /// <summary>
    /// 按状态覆写的帧率（未列出的状态用 <see cref="DefaultFps"/>）。
    /// 源素材就是 24fps 生成的，五态先全按 24 播；留表便于后续微调手感：
    ///   idle 24 帧 ≈ 1.00s 循环（觉得循环顿可在素材侧插一张首尾混合帧）；
    ///   attack 29 帧 ≈ 1.21s；cast 24 帧 ≈ 1.00s；hurt 29 帧 ≈ 1.21s；die 29 帧 ≈ 1.21s。
    ///   die 若觉得"倒得太快"，把 [StateDie] 降到 20 左右 ≈ 1.45s。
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
    /// <see cref="FirstTexture"/>，即这里第一个有帧的状态的首帧——idle 首帧 used rect 高 673px ↔ 站高 250px。
    /// 顺序若变，attack 那种"顶部被光晕顶到画布边"的首帧会把基准算歪）。
    /// </summary>
    private static readonly string[] ProbeOrder =
        { StateIdle, StateAttack, StateCast, StateHurt, StateDie };

    /// <summary>
    /// 各状态「脚底锚点」覆写（该状态自身画布的像素坐标：脚底中点 = used rect 底边中点）。
    ///
    /// ⚠️ 这里**只列需要补偿的状态**，而且列进来的状态**必须同时给一个 ≠1 的 StateScaleOverride**
    /// ——`ApplyStateTransform` 对「同画布且 f≈1」直接沿用 idle 基准位置、根本不看本表。
    ///
    /// 数值 = （列剖面量出的**本体中心 x** + 9.0, **本体脚底** + 2.0）。
    /// 那个 (+9.0, +2.0) 是口径差：idle 的基准位置 `_basePos` 由 CreateCustomVisuals 按
    /// **原始 α&gt;0 包围盒**的脚底中点算出（cx 641.0 脚底 700），而本表用的是上面那张表的
    /// 本体口径（idle 本体 cx 632.0 脚底 698）——两者差 (9.0, 2.0)px，加回它就与基准同口径。
    ///
    /// **只列需要补偿的状态**；idle 不在表里（它就是基准）。
    /// 美术重渲后站位有变就重跑末尾脚本抄新值；重渲成与 idle 同构图则整条删掉。
    /// </summary>
    private static readonly Dictionary<string, Vector2> StateAnchorOverride = new()
    {
        [StateAttack] = new Vector2(641f, 701f),
        [StateCast]   = new Vector2(293f, 690f),
        [StateHurt]   = new Vector2(645f, 699f),
        [StateDie]    = new Vector2(277f, 678f),
    };

    /// <summary>
    /// 各状态的像素比例补偿（1 = 与参考状态同比例）。
    ///
    /// 数值 = idle 本体高 ÷ 本状态本体高（都是 frame_000 的本体口径，见表）。
    /// 用这个口径是因为 <c>_baseScale</c> 本身就是按 idle 首帧的高度算出来的，相除才自洽。
    ///
    /// 注意 `f` **只影响大小、不影响站位**——锚点公式 `Position = -rel × baseScale × f`
    /// 让锚点恒落在节点原点，与 f 取值无关。所以**位置由锚点表决定、大小由本表决定**，
    /// 游戏里看着偏大/偏小直接改这里即可。
    /// </summary>
    private static readonly Dictionary<string, float> StateScaleOverride = new()
    {
        [StateAttack] = 0.9730f,   // 648/666：攻击比待机高约 2.8%
        [StateCast]   = 1.0854f,   // 648/597：施法比待机矮约 8.5%
        [StateHurt]   = 0.9586f,   // 648/676：受击比待机高约 4.3%（玩家反馈里最明显的一处）
        [StateDie]    = 1.0031f,   // 648/646：几乎同比例
    };

    /* ─────────────── 两张表怎么重算（美术重渲后照这个来）───────────────
     * 切片脚本给不了这两个数：make_sequence_frames.py 的跨状态核对**只在"异画布"时才打印
     * 锚点/缩放建议**，盗贼五态同画布，所以它一个字都不提示（cast 偏了 350+px 也不报）。
     *
     * 在 e:/myprogram/tmod/ThiefMod 下跑这一段（**用连通域 + 列剖面，不要用位置内缩**，
     * 原因见类注释的三个坑）：
     *
     *   python - <<'EOF'
     *   from PIL import Image; import numpy as np; from scipy import ndimage
     *   def m(p):
     *       a = np.array(Image.open(p).getchannel('A')) > 16
     *       lab, n = ndimage.label(a, structure=np.ones((3,3),int))
     *       sizes = ndimage.sum(a, lab, range(1,n+1))
     *       m = lab == (int(np.argmax(sizes))+1)          # 最大连通域 = 人物本体
     *       cols = m.sum(axis=0)
     *       ci = np.where(cols >= cols.max()*0.20)[0]     # 主体列：细长地面涂抹的列计数很低
     *       x0, x1 = int(ci.min()), int(ci.max())
     *       r = m[:, x0:x1+1].sum(axis=1)                 # 只在主体列内看行
     *       ri = np.where(r >= 5)[0]
     *       y0, y1 = int(ri.min()), int(ri.max())
     *       # 脚底：找底部那条“行计数恒等于主体列宽”的平台段，取它的起点
     *       w = x1-x0+1; y = y1
     *       while y > y0 and r[y-1] > w*0.9: y -= 1
     *       return x0,x1,y0,y,y1
     *   for st in ['idle','attack','cast','hurt','die']:
     *       x0,x1,y0,feet,raw = m(f'ThiefMod/animations/thief/{st}/frame_000.png')
     *       print(f'{st:7s} cx {(x0+x1)/2:7.1f}  脚底 {feet:3d}  本体高 {feet-y0+1:4d}  (包围盒底 {raw})')
     *   EOF
     *
     * 判读（以 idle 为基准，换算常量 (+9.0, +2.0)）：
     *   · StateAnchorOverride[st] = (本体 cx + 9.0, 本体脚底 + 2.0)；
     *   · StateScaleOverride[st]  = idle 本体高 ÷ 本状态本体高；
     *   · **按“本体高”判断要不要补偿**（差 3% 以上就该写），不要按包围盒——包围盒会被
     *     地面涂抹和贴边杂边带偏。
     *   · idle 不写（它是基准）；其余**每个状态都要同时写进两张表**
     *     （早返回已解耦，写锚点不再需要非 1 的缩放值，但两表通常都需要）。
     * --------------------------------------------------------------------- */

    private Sprite2D? _sprite;
    private readonly Dictionary<string, Texture2D[]> _frames = new();
    private Vector2 _basePos;      // 参考状态的位置（CreateCustomVisuals 按 idle 首帧算好的脚底锚定）
    private Vector2 _baseScale;    // 参考状态的缩放
    private Vector2 _refTexSize;   // 参考状态的画布尺寸（= 工厂建 %Visuals 时用的那张贴图的尺寸）
    private bool _baseCaptured;
    private string _currentState = "";
    internal MedievalSpire.CardEffects.ThiefShade.Dash? AttackEffect { get; set; }
    internal Texture2D[]? AttackFrames => _frames.TryGetValue(StateAttack, out var frames) ? frames : null;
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
    public static ThiefSequenceAnimator? TryCreate()
    {
        var animator = new ThiefSequenceAnimator();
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
        // 否则能力牌打出时角色保持 idle，等于没有动作。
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
        // 只有当前攻击绑定了专属特效时，才对齐挥击帧。
        if (AttackEffect is { } effect)
        {
            if (_currentState != StateAttack || _index > 9) AttackEffect = null;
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

        if (state != StateAttack) AttackEffect = null;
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
    /// ⚠️ **翻转时锚点偏移的 X 也要跟着翻**（2026-10-12 修，玩家实测：帝皇蟹里面向左时，
    /// cast 动画期间人物先向右偏、播完才回中间）。原因：引擎翻的是**本节点自己**的 Scale.X，
    /// 而 Scale 的镜像轴是**节点原点**——绘制内容（画布中心在原点）整体绕原点镜像，
    /// 但 <c>Position</c> 是父空间的值、**不被自身 Scale 影响**。于是脚底锚点的横向偏移
    /// `rel.X` 在镜像后跑到了对面：正确值应是 <c>+rel.X</c>，写 <c>-rel.X</c> 会偏
    /// **2×|rel.X|×scale**。cast 帧画在画布左侧（rel.X 最大）所以它最明显，die 同理。
    /// （Y 不受水平翻转影响，不用翻。）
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
        // 需要锚点补偿的状态一律走下面那条路——**不要靠 f != 1 来分流**。
        // （早先照抄吟游的写法是「同画布且 f≈1 ⇒ 直接沿用 idle 基准」，于是"想补偿就必须给个
        //   非 1 的缩放"成了隐含前提；本角色 die 的 f 是 1.0031，一旦美术重渲成正好 1.0，
        //   锚点就会**静默失效**。这里把两件事解耦。）
        if (arr[0].GetSize() == _refTexSize
            && Mathf.IsEqualApprox(f, 1f)
            && !StateAnchorOverride.ContainsKey(state))
        {
            //与 idle 同画布、同比例、且无需锚点补偿：**恢复**基准值
            //（其它状态改过之后再回 idle/复活才不会带着它们的变换）。
            _sprite.Position = _basePos;
            _sprite.Scale = scale;
            return;
        }

        if (!StateAnchorOverride.TryGetValue(state, out var anchor))
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 状态 {state} 需要补偿（画布 {arr[0].GetSize()} / 比例 {f:F4}），" +
                "但 StateAnchorOverride 里没有它的锚点 → 不做补偿（位置/大小可能不对）");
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
