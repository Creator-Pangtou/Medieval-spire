using System;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Combat;
using TrainerMod.Content;

namespace TrainerMod.UI;

/// <summary>Share immutable Spine resources, never the animation state of a pet.</summary>
internal static class CombatVisuals
{
    private static readonly System.Collections.Generic.Dictionary<string, Resource> Cache = new();
    private static Resource LoadData(string id)
    {
        string path = $"{Trainer.ResourceRoot}/{id}/{id}";
        Resource Create(string name) => (Resource)ClassDB.Instantiate(name).AsGodotObject();
        var atlas = Create("SpineAtlasResource");
        var file = Create("SpineSkeletonFileResource");
        if (atlas.Call("load_from_atlas_file", path + ".atlas").AsInt32() != 0 ||
            file.Call("load_from_file", path + ".spine-json").AsInt32() != 0)
            throw new InvalidOperationException("Cannot load Spine atlas or skeleton");
        var data = Create("SpineSkeletonDataResource");
        data.Call("set_atlas_res", atlas);
        data.Call("set_skeleton_file_res", file);
        if (!data.Call("is_skeleton_data_loaded").AsBool())
            throw new InvalidOperationException("Spine skeleton did not initialize");
        foreach (string clip in new[] { "idle_loop", "attack", "cast", "hurt", id is "trainer" or "trainer_beast" ? Trainer.DeathClip : "death" })
            if (data.Call("find_animation", clip).AsGodotObject() == null)
                throw new InvalidOperationException("Missing Spine animation " + clip);
        return data;
    }

    internal static Resource Skeleton(string id)
    {
        if (!Cache.TryGetValue(id, out var data)) Cache[id] = data = LoadData(id);
        return data;
    }

    internal static NCreatureVisuals? Create(string id, float scale, float width, float height, float offsetY = 0)
    {
        NCreatureVisuals? visuals = null;
        try
        {
            var data = Skeleton(id);
            if (id == "trainer" && MedievalSpire.CardEffects.Bootstrap.Enabled)
                MedievalSpire.CardEffects.Trainer.PrimalArt.Ready();
            visuals = new NCreatureVisuals { Name = id + "Visuals" };
            void Add(Node child, string name)
            {
                child.Name = name;
                visuals.AddChild(child);
                child.Owner = visuals;
                child.UniqueNameInOwner = true;
            }
            Add(new Control { MouseFilter = Control.MouseFilterEnum.Ignore }, "FormVfx");
            var sprite = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject();
            Add(sprite, "Visuals");
            sprite.Call("set_skeleton_data_res", data);
            // Scale only the art, leaving the command UI alone.
            sprite.Scale = Vector2.One * scale;
            sprite.Position = new Vector2(0, offsetY);
            Add(new Control {
                Position = new Vector2(-width / 2, -height), Size = new Vector2(width, height),
                MouseFilter = Control.MouseFilterEnum.Ignore
            }, "Bounds");
            Add(new Marker2D { Position = new Vector2(0, -height / 2) }, "CenterPos");
            Add(new Marker2D { Position = new Vector2(0, -height - 66) }, "IntentPos");
            Add(new Marker2D { Position = new Vector2(width / 3, -height * 0.85f) }, "TalkPos");
            return visuals;
        }
        catch (Exception ex)
        {
            visuals?.Free();
            Log.Warn($"[TrainerMod] {id} art unavailable, using fallback: {ex}", 2);
            return null;
        }
    }
}
