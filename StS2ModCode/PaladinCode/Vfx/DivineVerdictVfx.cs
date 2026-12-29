using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MedievalSpire.CardEffects.PaladinRadiance;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Animation;

namespace StS2Mod.PaladinCode.Vfx;

/// <summary>敌方光锤，落点与天堂之拳共用目标特效挂点。目标死亡后仍可播完余辉。</summary>
internal static class DivineVerdictVfx
{
    public const float Impact = AttackTiming.Impact;
    private const float SoundImpact = .51f;
    private const string Sound = MainFile.ResPath + "/sounds/divine_verdict.wav";

    public static bool TryPlay(Creature target)
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return false;
        Node2D? root = null;
        try
        {
            if (NCombatRoom.Instance?.CombatVfxContainer is not { } container ||
                target.GetCreatureNode() is not { } node ||
                Strike.HammerArt == null || Strike.Radiance == null) return false;

            var sound = ResourceLoader.Load<AudioStream>(Sound);
            var strike = new Strike(false, false);
            root = strike.Ink;
            root.Name = "DivineVerdict";
            root.ZIndex = 3;
            // 只降低命中光圈的亮度，不影响子节点的光锤和拖尾。
            root.SelfModulate = new Color(1, 1, 1, .56f);
            container.AddChildSafely(root);
            if (!root.IsInsideTree()) { root.QueueFree(); return false; }
            root.GlobalPosition = node.VfxSpawnPosition;

            float delay = AttackTiming.Delay;
            var hammer = new LightHammer(root, Strike.HammerArt, Strike.Radiance, delay);
            float elapsed = 0;
            root.Draw += () =>
            {
                if (elapsed >= delay) strike.Burst(Vector2.Zero, elapsed - delay);
            };
            void DrawFrame(float seconds)
            {
                elapsed = seconds;
                hammer.Update(seconds);
                root.QueueRedraw();
            }
            DrawFrame(0);
            // 跳过钟声前奏，使原音轨的重拍随锤头命中，保留音高和余响。
            float offset = SoundImpact - delay;
            if (sound != null)
            {
                var audio = new AudioStreamPlayer { Stream = sound, Bus = "SFX", VolumeDb = -3f };
                root.AddChild(audio);
                audio.Play(offset);
            }
            float duration = delay + .33f;
            Tween tween = root.CreateTween();
            tween.TweenMethod(Callable.From<float>(DrawFrame), 0f, duration, duration);
            tween.TweenInterval(Math.Max(.05, (sound?.GetLength() ?? 0) - offset - duration));
            tween.TweenCallback(Callable.From(root.QueueFree));
            return true;
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(root)) root!.QueueFree();
            MainFile.Logger.Warn($"[DivineVerdict] 使用默认命中特效 {e.Message}");
            return false;
        }
    }
}
