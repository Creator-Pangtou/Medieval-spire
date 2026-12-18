using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Animation;

namespace StS2Mod.PaladinCode.Animation;

/// <summary>Spine playback with the same timing units as the card effects.</summary>
public partial class PaladinSequenceAnimator : Node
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
        StateIdle => 41,
        StateAttack => 24,
        StateCast => 32,
        StateHurt => 32,
        StateDie => 48,
        _ => 0
    };

    private Sprite2D? _sprite;
    internal Vector2? HammerPosition() => _playback.BonePosition("hammer");
    private readonly CharacterPlayback _playback = new("Paladin");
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

    public Texture2D FirstTexture => CharacterReference.Load("Paladin");
    public static float ProbeStateDuration(string state) => FrameCount(state) / DefaultFps;
    public static PaladinSequenceAnimator? TryCreate() => CharacterReference.Available("Paladin") ? new() : null;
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
        // 只有当前攻击绑定了专属特效时，才对齐挥击帧。
        const int contact = 11;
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
        double time = (_finished ? count : _index) / (double)DefaultFps;
        _playback.Seek(_sprite, time + (_finished ? 0 : _timer));
    }

    private void OnTriggerFired(NCreature creature, string state)
    {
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
        _finished = false;
        if (_sprite != null) _playback.Start(_sprite, state, FirstTexture);
    }

    /// <summary>诊断用：当前状态与帧号（日志排查用）。</summary>
    public string DiagnosticState => $"{_currentState}#{_index}/{FrameCount(_currentState)}";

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
}
