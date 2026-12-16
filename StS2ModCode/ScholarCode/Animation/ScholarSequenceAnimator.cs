using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

using StS2Mod.StS2ModCode.Animation;
using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Animation;

/// <summary>Spine playback with the same timing units as the card effects.</summary>
public partial class ScholarSequenceAnimator : Node
{
    public const string StateIdle = "idle";
    public const string StateAttack = "attack";
    public const string StateCast = "cast";
    public const string StateHurt = "hurt";
    public const string StateDie = "die";

    // Explicit clip lengths keep card effects and death waits independent of exported files.
    private const float DefaultFps = 24f;
    private static float FpsOf(string state) => state == StateAttack ? 48f : DefaultFps;
    private static int FrameCount(string state) => state switch
    {
        StateIdle => 43,
        StateAttack => 48,
        StateCast => 42,
        StateHurt => 48,
        StateDie => 48,
        _ => 0
    };

    private Sprite2D? _sprite;
    internal Vector2? OrbPosition() => _playback.BonePosition("orbit");
    private readonly CharacterPlayback _playback = new("Scholar");
    private string _currentState = "";
    private int _index;
    internal int? AttackFrame => _currentState == StateAttack ? _index : null;
    internal int? CastFrame => _currentState == StateCast ? _index : null;
    internal uint CastSerial { get; private set; }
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

    public Texture2D FirstTexture => CharacterReference.Load("Scholar");
    public static float ProbeStateDuration(string state) => FrameCount(state) / FpsOf(state);
    public static ScholarSequenceAnimator? TryCreate() => CharacterReference.Available("Scholar") ? new() : null;
    public void BindTo(Sprite2D sprite) => _sprite = sprite;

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
        _playback.AdvanceIdle(delta);
        const int contact = 17; // 法杖闪光，从 0 计数。
        if (_currentState == StateAttack && _index < contact)
            delta = AttackTiming.Windup(delta, _index, _timer, contact, FpsOf(StateAttack));

        SequenceClock.Tick(
                ref _timer, delta, FpsOf(_currentState), count,
                _currentState == StateIdle, ref _index, out _finished);

        if (_finished && _currentState != StateDie)
        {
            Play(StateIdle);
            return;
        }
        double time = (_finished ? count : _index) / (double)FpsOf(_currentState);
        _playback.Seek(_sprite, time + (_finished ? 0 : _timer));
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

    public void Play(string state)
    {
        if (FrameCount(state) == 0) return;

        // 尸体只接受 die：多人局里引擎会给已死亡玩家补 Idle/Revive/Hit 等触发，
        // 一切回待机就表现为「尸体站起来」。真正复活后 Entity.IsDead 为 false，不再拦截。
        if (state != StateDie && ResolveHost() is { } host && host.Entity.IsDead)
        {
            return;
        }

        if (_currentState == state && state == StateIdle)
        {
            return;
        }

        _currentState = state;
        if (state == StateCast) CastSerial++;
        _index = 0;
        _timer = 0;
        _finished = false;
        if (_sprite != null) _playback.Start(_sprite, state, FirstTexture);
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
}
