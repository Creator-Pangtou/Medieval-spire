using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Vfx;

/// <summary>只负责敌方落剑与钟声。使用房间坐标，目标死亡后仍可播完余辉。</summary>
internal static class DivineVerdictVfx
{
    public const float Impact = 0.51f;
    private const int Fps = 30, Frames = 36;
    private const string Folder = MainFile.ResPath + "/images/vfx/divine_verdict/";
    private const string Sound = MainFile.ResPath + "/sounds/divine_verdict.wav";
    private static string Path(int frame) => $"{Folder}verdict_{frame:D2}.png";

    public static bool TryPlay(Creature target)
    {
        Sprite2D? sprite = null;
        try
        {
            if (NCombatRoom.Instance?.CombatVfxContainer is not { } container ||
                target.GetCreatureNode() is not { } node) return false;

            // CreatureCmd.TriggerAnim 在快速模式最多等待 0.25 秒。跳过前奏，不改变音高。
            float start = SaveManager.Instance.PrefsSave.FastMode switch
            {
                FastModeType.Fast => Impact - 0.25f,
                FastModeType.Instant => Impact,
                _ => 0f
            };
            for (int i = (int)(start * Fps); i < Frames; i++)
                if (!ResourceLoader.Exists(Path(i))) return false;

            var sound = ResourceLoader.Load<AudioStream>(Sound);
            var anchor = node.GetBottomOfHitbox();
            sprite = new Sprite2D
            {
                Name = "DivineVerdict",
                Centered = false,
                Offset = new Vector2(-512, -952), // 1024×1200，保留剑柄上方与冲击波下方的透明留白。
                ZIndex = 3
            };
            container.AddChildSafely(sprite);
            if (!sprite.IsInsideTree()) { sprite.QueueFree(); return false; }
            sprite.GlobalPosition = anchor;

            int last = -1;
            void DrawFrame(float seconds)
            {
                int frame = (int)(seconds * Fps);
                if (last == frame) return;
                last = frame;
                // 只持有当前纹理，避免每次出牌常驻 169 MiB 的全套贴图。
                sprite.Texture = frame < Frames ? ResourceLoader.Load<Texture2D>(Path(frame)) : null;
            }
            DrawFrame(start);
            if (sprite.Texture == null) { sprite.QueueFree(); return false; }
            if (sound != null)
            {
                var audio = new AudioStreamPlayer { Stream = sound, Bus = "SFX", VolumeDb = -3f };
                sprite.AddChild(audio);
                audio.Play(start);
            }
            const float duration = (float)Frames / Fps;
            Tween tween = sprite.CreateTween();
            tween.TweenMethod(Callable.From<float>(DrawFrame), start, duration, duration - start);
            // 画面结束后保留钟声混响。切换房间时节点和 Tween 一起销毁。
            tween.TweenInterval(Math.Max(0.05, (sound?.GetLength() ?? 0) - duration + 0.05));
            tween.TweenCallback(Callable.From(sprite.QueueFree));
            return true;
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(sprite)) sprite!.QueueFree();
            MainFile.Logger.Warn($"[DivineVerdict] 使用默认命中特效 {e.Message}");
            return false;
        }
    }
}
