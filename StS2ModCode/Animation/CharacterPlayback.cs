using Godot;
using System;

namespace StS2Mod.StS2ModCode.Animation;

// One static layout reference per actor. The thief effect uses a separate alpha atlas.
internal static class CharacterReference
{
    private static readonly System.Collections.Generic.Dictionary<string, Texture2D> Textures = new();

    internal static bool Available(string name)
    {
        try { Load(name); return true; }
        catch (Exception error)
        {
            GD.PushWarning($"[Medieval Spire] {name} layout unavailable: {error.Message}");
            return false;
        }
    }

    internal static Texture2D Load(string name)
    {
        if (Textures.TryGetValue(name, out var texture) && GodotObject.IsInstanceValid(texture))
            return texture;
        using var stream = typeof(CharacterReference).Assembly.GetManifestResourceStream($"CharacterReference.{name}.png")
            ?? throw new System.IO.InvalidDataException(name);
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok)
            throw new System.IO.InvalidDataException(name);
        return Textures[name] = ImageTexture.CreateFromImage(image);
    }
}

/// <summary>One Spine player per creature. Use the same local space as the idle sprite.</summary>
internal sealed class CharacterPlayback(string actor)
{
    private CharacterSpine? _rig;
    private bool _disabled;
    private bool _active;
    private Color _originalTint;
    internal Vector2? BonePosition(string bone) => _active ? _rig?.BonePosition(bone) : null;
    internal void AdvanceIdle(double delta) => _rig?.AdvanceIdle(delta);

    internal bool Start(Sprite2D sprite, string state, Texture2D idle)
    {
        if (_active) sprite.SelfModulate = _originalTint;
        _active = false;
        if (_disabled)
        {
            _rig?.Hide();
            return false;
        }
        try
        {
            if (_rig is null)
            {
                using var image = idle.GetImage();
                Rect2I bounds = image.GetUsedRect();
                Vector2 center = new(bounds.Position.X + bounds.Size.X * .5f,
                    bounds.End.Y - bounds.Size.Y * .5f);
                if (sprite.Centered) center -= idle.GetSize() * .5f;
                _rig = new CharacterSpine(sprite, actor, center);
            }
            _rig.Start(sprite, state);
            // Keep the sprite rect for targeting, disguise and UI. SelfModulate
            // hides only the idle reference texture, leaving Spine children visible.
            sprite.Texture = idle;
            _originalTint = sprite.SelfModulate;
            sprite.SelfModulate = new Color(_originalTint, 0f);
            _active = true;
            return true;
        }
        catch (Exception ex)
        {
            Disable(sprite, ex);
            return false;
        }
    }

    internal bool Seek(Sprite2D sprite, double time)
    {
        if (!_active) return false;
        try
        {
            _rig!.Seek(sprite, time);
            return true;
        }
        catch (Exception ex)
        {
            Disable(sprite, ex);
            return false;
        }
    }

    private void Disable(Sprite2D sprite, Exception ex)
    {
        if (_active) sprite.SelfModulate = _originalTint;
        _active = false;
        _disabled = true;
        _rig?.Hide();
        GD.PushWarning($"[Medieval Spire] {actor} Spine unavailable, using static reference: {ex.Message}");
    }
}
