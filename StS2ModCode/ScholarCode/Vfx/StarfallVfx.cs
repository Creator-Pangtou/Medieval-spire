using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ScholarCode.Vfx;

internal static class StarfallVfx
{
    private const int Fps = 30, Frames = 36;
    private const float Impact = 14f / Fps;
    private const float FastImpact = 0.25f;
    private const string Folder = MainFile.ResPath + "/images/vfx/starfall/";
    private const string Sound = MainFile.ResPath + "/sounds/starfall.wav";
    private static string Path(int i) => $"{Folder}meteor_{i:D2}.png";

    // 首发沿用原攻击的等待时长。后续波次只等到主陨星落地，余焰自行消散。
    public static async Task RainAsync(IEnumerable<Creature> targets, float? attackDelay = null)
    {
        float normal = Math.Min(Impact, attackDelay ?? Impact);
        float fast = Math.Min(FastImpact, (attackDelay ?? 0.5f) * 0.5f);
        if (attackDelay is float delay && delay > normal)
            await Cmd.CustomScaledWait(0f, delay - normal);

        Node2D? wave = null;
        try
        {
            if (global::MedievalSpire.CardEffects.Bootstrap.Enabled && NCombatRoom.Instance?.CombatVfxContainer is { } container)
            {
                float wait = SaveManager.Instance.PrefsSave.FastMode switch
                {
                    FastModeType.Instant => 0f,
                    FastModeType.Fast => fast,
                    _ => normal
                };
                var anchors = new List<Vector2>();
                foreach (Creature target in targets)
                    if (target.IsAlive && target.GetCreatureNode() is { } node)
                        anchors.Add(node.GetBottomOfHitbox());

                if (anchors.Count > 0)
                {
                    wave = new Node2D { Name = "ScholarStarfall", ZIndex = 3 };
                    container.AddChildSafely(wave);
                    if (wave.IsInsideTree()) Start(wave, anchors, Impact - wait);
                    else wave.QueueFree();
                }
            }
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(wave)) wave!.QueueFree();
            MainFile.Logger.Warn($"[Starfall] 特效加载失败 {e.Message}");
        }
        // 等待不依赖本地节点或音频是否存在，所有客户端走同一条伤害路径。
        await Cmd.CustomScaledWait(fast, normal);
    }

    private static void Start(Node2D wave, List<Vector2> anchors, float start)
    {
        float scale = anchors.Count switch { 1 => 1.65f, 2 => 1.36f, _ => 1.12f };
        var sprites = new List<Sprite2D>(anchors.Count);
        foreach (Vector2 anchor in anchors)
        {
            var sprite = new Sprite2D
            {
                Centered = false,
                Offset = new Vector2(-398, -550),
                Scale = Vector2.One * scale
            };
            wave.AddChild(sprite);
            sprite.GlobalPosition = anchor;
            sprites.Add(sprite);
        }

        // 同一波共用一张当前帧纹理和一条音轨，避免多目标放大音量。
        int last = -1;
        void Frame(float time)
        {
            int index = (int)(time * Fps + 0.0001f);
            if (index == last) return;
            last = index;
            Texture2D? image = index < Frames ? ResourceLoader.Load<Texture2D>(Path(index)) : null;
            foreach (Sprite2D sprite in sprites) sprite.Texture = image;
        }
        Frame(start);
        var sound = ResourceLoader.Load<AudioStream>(Sound);
        if (sound != null)
        {
            var audio = new AudioStreamPlayer { Stream = sound, Bus = "SFX", VolumeDb = -4f };
            wave.AddChild(audio);
            audio.Play(start);
        }

        const float duration = (float)Frames / Fps;
        Tween tween = wave.CreateTween();
        tween.TweenMethod(Callable.From<float>(Frame), start, duration, duration - start);
        tween.TweenInterval(Math.Max(0.05, (sound?.GetLength() ?? 0) - duration + 0.05));
        tween.TweenCallback(Callable.From(wave.QueueFree));
    }
}
