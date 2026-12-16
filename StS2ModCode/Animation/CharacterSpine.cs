using System;
using System.IO;
using Godot;
using FileAccess = Godot.FileAccess;

namespace StS2Mod.StS2ModCode.Animation;

// Spine 4.2 is supplied by the game. Only the data is embedded in the mod.
internal sealed class CharacterSpine
{
    private readonly Node2D _node;
    private readonly GodotObject _state;
    private Material? _material;
    private GodotObject? _track;
    private GodotObject? _idleTrack;
    private double _idleTime, _duration, _release;
    private readonly bool _scholar;
    private readonly bool _doctor;
    private GodotObject? _leavingIdle;
    private readonly bool _hasBreath;
    private GodotObject? _breathTrack;
    private bool _inIdle;
    private double _breathPhase;
    private bool _doctorIdle;
    private double _doctorIdleTime;
    private static readonly System.Collections.Generic.Dictionary<string, Resource> Data = new();
    private readonly Vector2 _origin;

    private static byte[] Read(string actor, string suffix)
    {
        using var stream = typeof(CharacterSpine).Assembly
            .GetManifestResourceStream("CharacterSpine." + actor + "." + suffix)
            ?? throw new InvalidDataException(suffix);
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static Resource Load(string actor)
    {
        // Native Spine file readers require paths. Keep a versioned cache separate
        // from saves and unpack the atlas page beside its descriptor.
        var id = typeof(CharacterSpine).Assembly.ManifestModule.ModuleVersionId;
        string dir = $"user://StS2ModBeta/{actor}/{id}/";
        if (DirAccess.MakeDirRecursiveAbsolute(dir) != Error.Ok)
            throw new IOException(dir);
        string prefix = dir + actor + ".";
        foreach (string ext in new[] { "atlas", "spine-json", "png" })
        {
            using var f = FileAccess.Open(prefix + ext, FileAccess.ModeFlags.Write)
                ?? throw new IOException(prefix + ext);
            f.StoreBuffer(Read(actor, ext));
        }
        var atlas = ClassDB.Instantiate("SpineAtlasResource").As<Resource>();
        var json = ClassDB.Instantiate("SpineSkeletonFileResource").As<Resource>();
        var data = ClassDB.Instantiate("SpineSkeletonDataResource").As<Resource>();
        if (atlas.Call("load_from_atlas_file", prefix + "atlas").AsInt32() != 0 ||
            json.Call("load_from_file", prefix + "spine-json").AsInt32() != 0 ||
            atlas.Call("get_textures").AsGodotArray().Count != 1)
            throw new InvalidDataException(prefix);
        data.Call("set_atlas_res", atlas);
        data.Call("set_skeleton_file_res", json);
        if (!data.Call("is_skeleton_data_loaded").AsBool() ||
            Array.Exists(new[] { "idle","attack","cast","hurt","die" }, name => data.Call("find_animation", name).AsGodotObject() == null))
            throw new InvalidDataException(actor + " animations");
        return data;
    }

    internal CharacterSpine(Sprite2D sprite, string actor, Vector2 origin)
    {
        if (!ClassDB.ClassExists("SpineSprite")) throw new NotSupportedException("SpineSprite");
        _origin = origin;
        _scholar = actor == "Scholar";
        _doctor = actor == "Doctor";
        _hasBreath = actor is "Paladin" or "Bard" or "Thief";
        if (!Data.TryGetValue(actor, out var data)) Data[actor] = data = Load(actor);
        _node = ClassDB.Instantiate("SpineSprite").As<Node2D>();
        try
        {
            _node.Visible = false;
            _node.Call("set_update_mode", 2); // manual, share the card effects clock
            _node.Call("set_skeleton_data_res", data);
            sprite.AddChild(_node);
            _state = _node.Call("get_animation_state").AsGodotObject()
                ?? throw new InvalidOperationException("SpineAnimationState");
        }
        catch
        {
            _node.QueueFree();
            throw;
        }
    }

    // The Scholar floats continuously, independently of the card's pose clock.
    internal void AdvanceIdle(double delta)
    {
        if (_idleTrack != null && double.IsFinite(delta) && delta > 0)
            _idleTime = (_idleTime + delta) % (43.0 / 24);
    }

    private GodotObject SetTrack(string state, int index) =>
        _state.Call("set_animation", state, state == "idle", index).AsGodotObject()
            ?? throw new InvalidOperationException(state);

    internal void Start(Sprite2D sprite, string state)
    {
        _state.Call("clear_tracks");
        _node.Call("get_skeleton").AsGodotObject().Call("set_to_setup_pose");
        _idleTrack = _scholar && state != "die" ? SetTrack("idle", 0) : null;
        if (_idleTrack == null) _idleTime = 0;
        _track = _idleTrack == null ? SetTrack(state, 0)
            : state == "idle" ? null : SetTrack(state, 1);
        // On the three frame-based rigs, track 1 selects only the outgoing
        // idle drawing. Track 0 controls the blend and all action timing.
        if (_hasBreath)
        {
            if (!_inIdle || !_node.Visible) _breathPhase = 0;
            _inIdle = state == "idle";
            _breathTrack = state is "attack" or "cast" or "hurt" ? SetTrack("breath", 1) : null;
        }
        // Keep the current breathing pose until the wind-up takes over.
        _leavingIdle = _doctorIdle && _node.Visible && state is ("attack" or "cast" or "hurt")
            ? SetTrack("idle", 1) : null;
        _doctorIdle = _doctor && state == "idle";
        if (_idleTrack != null && _track != null)
        {
            _duration = _track.Call("get_animation_end").AsDouble();
            _release = state switch { "attack" => .26, "cast" => .40, _ => .53 };
        }

        Seek(sprite, 0);
        _node.Visible = true;
    }

    internal void Seek(Sprite2D sprite, double seconds)
    {
        _node.Scale = new Vector2(sprite.FlipH ? -1 : 1, sprite.FlipV ? -1 : 1);
        _node.Position = sprite.Offset + _origin * _node.Scale;
        if (_material != sprite.Material)
        {
            _material = sprite.Material;
            _node.Call("set_normal_material", _material);
        }
        if (_inIdle) _breathPhase = seconds;
        // The overlay is transparent by 2.15 frames. Reset it while hidden
        // so recovery meets the first idle drawing even after a long idle.
        _breathTrack?.Call("set_track_time", seconds < .1 ? _breathPhase : 0.0);
        if (_doctorIdle) _doctorIdleTime = seconds;
        if (_leavingIdle != null)
        {
            // Finish before the first pose attachment (hurt at 3/24 s).
            const double blend = .105;
            if (seconds >= blend)
            {
                _state.Call("clear_track", 1);
                _leavingIdle = null;
                _node.Call("get_skeleton").AsGodotObject().Call("set_to_setup_pose");
            }
            else
            {
                double weight = 1 - seconds / blend;
                _leavingIdle.Call("set_track_time", _doctorIdleTime + seconds);
                _leavingIdle.Call("set_alpha", weight * weight * (3 - 2 * weight));
            }
        }
        _idleTrack?.Call("set_track_time", _idleTime);
        if (_idleTrack != null && _track != null)
        {
            // Fade only during anticipation and recovery, leaving impact timing intact.
            double t = Math.Clamp(Math.Min(seconds / .065, (_duration - seconds) / _release), 0, 1);
            _track.Call("set_alpha", t * t * (3 - 2 * t));
        }
        _track?.Call("set_track_time", seconds);
        _node.Call("update_skeleton", 0.0);
    }

    internal Vector2 BonePosition(string bone)
    {
        var transform = _node.Call("get_global_bone_transform", bone).AsTransform2D();
        return ((Sprite2D)_node.GetParent()).ToLocal(transform.Origin);
    }

    internal void Hide() => _node.Visible = false;
}
