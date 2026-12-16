using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.ThiefCode;
using StS2Mod.StS2ModCode;

using StS2Mod.StS2ModCode.Animation;

namespace StS2Mod.ThiefCode.Animation;

/// <summary>Spine playback with the same timing units as the card effects.</summary>
public partial class ThiefSequenceAnimator : Node
{
    public const string StateIdle = "idle";
    public const string StateAttack = "attack";
    public const string StateCast = "cast";
    public const string StateHurt = "hurt";
    public const string StateDie = "die";

    // Explicit clip lengths keep card effects and death waits independent of exported files.
    private const float DefaultFps = 24f;
    private static int FrameCount(string state) => state switch
    {
        StateIdle => 24,
        StateAttack => 29,
        StateCast => 24,
        StateHurt => 29,
        StateDie => 29,
        _ => 0
    };

    private Sprite2D? _sprite;
    private readonly CharacterPlayback _playback = new("Thief");
    private string _currentState = "";
    internal MedievalSpire.CardEffects.ThiefShade.Dash? AttackEffect { get; set; }
    private int _index;
    private double _timer;
    // Spine 待机比原序列帧长，单独计时，避免每秒重置呼吸相位。
    private const double SpineIdleDuration = 2.5;
    private double _spineIdleTime;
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

    public Texture2D FirstTexture => CharacterReference.Load("Thief");
    public static float ProbeStateDuration(string state) => FrameCount(state) / DefaultFps;
    public static ThiefSequenceAnimator? TryCreate() => CharacterReference.Available("Thief") ? new() : null;
    public void BindTo(Sprite2D sprite) => _sprite = sprite;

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
        const int contact = 9;
        if (_currentState != StateAttack || _index > contact) AttackEffect = null;
        if (AttackEffect is { } effect)
        {
            // 卡牌专属动作由特效直接指定帧，不能再次加速。
            delta = System.Math.Max(0, (effect.PoseFrame - _index) / DefaultFps - _timer);
        }
        else if (_currentState == StateAttack && _index < contact)
        {
            delta = AttackTiming.Windup(delta, _index, _timer, contact, DefaultFps);
        }

        if (_sprite == null || _currentState == "")
        {
            return;
        }

        // 复活兜底：多人局里队友把尸体治活时，引擎走的是 AnimTempRevive（自定义驱动器收不到 idle 触发），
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

        int count = FrameCount(_currentState);
        SequenceClock.Tick(
                ref _timer, delta, DefaultFps, count,
                _currentState == StateIdle, ref _index, out _finished);

        if (_finished && _currentState != StateDie)
        {
            Play(StateIdle);
            return;
        }
        double time = (_finished ? count : _index) / (double)DefaultFps
                      + (_finished ? 0 : _timer);
        if (_currentState == StateIdle)
        {
            _spineIdleTime = (_spineIdleTime + delta) % SpineIdleDuration;
            time = _spineIdleTime;
        }
        _playback.Seek(_sprite, time);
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

    public void Play(string state)
    {
        if (FrameCount(state) == 0) return;

        // 尸体只接受 die：多人局里引擎会给已死亡玩家补 Idle/Revive/Hit 等触发
        // （例如 Heal 里的 TriggerAnim("Idle")、StartReviveAnim 的 "Revive"），
        // 一切回待机就表现为「尸体站起来」。真正复活后 Entity.IsDead 为 false，不再拦截。
        if (state != StateDie && ResolveHost() is { } host && host.Entity.IsDead)
        {
            return;
        }

        if (_currentState == state && state == StateIdle)
        {
            return;
        }

        if (state != StateAttack) AttackEffect = null;
        _currentState = state;
        _index = 0;
        _timer = 0;
        _spineIdleTime = 0;
        _finished = false;
        if (_sprite != null) _playback.Start(_sprite, state, FirstTexture);
    }

    /// <summary>结算界面补播死亡，已在播放时保持当前进度。</summary>
    public void PlayDeathIfIdle()
    {
        if (_currentState == StateDie)
        {
            return;
        }

        Play(StateDie);
    }
}
