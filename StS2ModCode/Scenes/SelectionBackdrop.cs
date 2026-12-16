using System;
using Godot;

namespace StS2Mod.StS2ModCode.Scenes;

public partial class SelectionBackdrop : TextureRect
{
    private Node2D? _actor;

    public override void _Ready()
    {
        if (Texture == null || !ClassDB.ClassExists("SpineSprite")) return;
        try
        {
            string prefix = Texture.ResourcePath.GetBaseName();
            var atlas = ClassDB.Instantiate("SpineAtlasResource").As<Resource>();
            var file = ClassDB.Instantiate("SpineSkeletonFileResource").As<Resource>();
            var data = ClassDB.Instantiate("SpineSkeletonDataResource").As<Resource>();
            if (atlas.Call("load_from_atlas_file", prefix + ".atlas").AsInt32() != 0 ||
                file.Call("load_from_file", prefix + ".spine-json").AsInt32() != 0)
                throw new InvalidOperationException("Failed to load selection rig");
            data.Call("set_atlas_res", atlas);
            data.Call("set_skeleton_file_res", file);
            if (!data.Call("is_skeleton_data_loaded").AsBool() ||
                data.Call("find_animation", "animation").AsGodotObject() == null)
                throw new InvalidOperationException("Missing selection animation");

            _actor = ClassDB.Instantiate("SpineSprite").As<Node2D>();
            _actor.Name = "SpineSprite";
            _actor.Call("set_skeleton_data_res", data);
            AddChild(_actor);
            var state = _actor.Call("get_animation_state").AsGodotObject();
            if (state?.Call("set_animation", "animation", true, 0).AsGodotObject() == null)
                throw new InvalidOperationException("Cannot start selection animation");
            _actor.Call("update_skeleton", 0.0);
            if (prefix.EndsWith("/scholar/background", StringComparison.Ordinal))
                _actor.AddChild(new ScholarSky { Scale = Texture.GetSize() / new Vector2(1000, 562) });
            ClipContents = true;
            Fit();
            Resized += Fit;
            // Keep the original texture for layout and as a fallback on builds without Spine.
            SelfModulate = Colors.Transparent;
        }
        catch (Exception ex)
        {
            _actor?.QueueFree();
            _actor = null;
            GD.PushWarning($"Selection background {Texture.ResourcePath}: {ex.Message}");
        }
    }

    private void Fit()
    {
        if (_actor == null || Size.X <= 0 || Size.Y <= 0) return;
        var dims = Texture.GetSize();
        float scale = Mathf.Max(Size.X / dims.X, Size.Y / dims.Y);
        _actor.Scale = Vector2.One * scale;
        _actor.Position = (Size - dims * scale) * .5f;
    }
}
