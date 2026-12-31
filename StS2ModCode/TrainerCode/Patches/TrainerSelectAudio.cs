using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Saves;
using TrainerMod.Content;

namespace TrainerMod.Patches;

[HarmonyPatch(typeof(NAudioManager), nameof(NAudioManager.PlayOneShot),
    new[] { typeof(string), typeof(Dictionary<string, float>), typeof(float) })]
[HarmonyPriority(Priority.First)]
internal static class TrainerSelectAudio
{
    // 每段独享播放进度，共用只读音频资源。连击不截断前一段，也不等待音效结束。
    private static AudioStream? _whip, _roar, _boulder;
    internal static void PlayWhip(Node actor) => PlayAttackSound(actor, ref _whip, "trainer_attack.wav", 0f);

    // The wave starts at 19.5% of 1.17s / 0.74s. Skip only the quiet lead-in in fast mode.
    internal static void PlayRoar(Node actor, bool fast) =>
        PlayAttackSound(actor, ref _roar, "trainer_roar.wav", fast ? .084f : 0f);

    // The boulder hits on frame 8/35, 66 ms earlier at fast speed.
    internal static void PlayBoulder(Node actor, bool fast) =>
        PlayAttackSound(actor, ref _boulder, "trainer_boulder.wav", fast ? .066f : 0f);

    private static void PlayAttackSound(Node actor, ref AudioStream? stream, string file, float start)
    {
        AudioStreamPlayer? player = null;
        try
        {
            string path = Trainer.ResourceRoot + "/sounds/" + file;
            var settings = SaveManager.Instance.SettingsSave;
            float gain = settings.VolumeMaster * settings.VolumeSfx;
            if (gain <= 0f) return;
            stream ??= ResourceLoader.Load<AudioStream>(path);
            if (stream == null)
            {
                GD.PushWarning($"[TrainerAudio] Missing {path}");
                return;
            }
            player = new AudioStreamPlayer
            {
                Stream = stream,
                VolumeDb = Mathf.Min(0f, Mathf.LinearToDb(gain) + 4f)
            };
            actor.AddChild(player);
            player.Finished += player.QueueFree;
            player.Play(start);
            if (!player.Playing)
            {
                player.QueueFree();
                GD.PushWarning($"[TrainerAudio] {file} did not start");
            }
        }
        catch (System.Exception ex)
        {
            if (GodotObject.IsInstanceValid(player)) player!.QueueFree();
            GD.PushWarning($"[TrainerAudio] {file} playback failed: {ex.Message}");
        }
    }

    private static bool Prefix(NAudioManager __instance, string path, float volume)
    {
        // 已由攻击动画播放，避免重复触发。
        if (path == Trainer.AttackEvent) return false;
        if (path != Trainer.SelectEvent && path != Trainer.TransitionEvent) return true;

        // Reuse one player so confirming immediately cuts off the whistle's echo.
        const string name = "TrainerCharacterSfx";
        bool selecting = path == Trainer.SelectEvent;
        string file = selecting ? "trainer_select.wav" : "trainer_transition.wav";
        var stream = ResourceLoader.Load<AudioStream>(Trainer.ResourceRoot + "/sounds/" + file);
        if (stream == null) return false;
        var player = __instance.GetNodeOrNull<AudioStreamPlayer>(name);
        if (player == null)
        {
            player = new AudioStreamPlayer { Name = name, MaxPolyphony = 1 };
            __instance.AddChild(player);
        }

        // The game applies its squared volume sliders in FMOD, outside Godot's mixer.
        var settings = SaveManager.Instance.SettingsSave;
        float gain = settings.VolumeMaster * settings.VolumeSfx;
        player.Stop();
        if (gain > 0 && volume > 0)
        {
            player.Stream = stream;
            float db = Mathf.LinearToDb(volume * gain * gain);
            // Leave peak headroom for both the whistle and the wolf growl.
            player.VolumeDb = selecting ? Mathf.Min(db + 9f, 6.5f) : Mathf.Min(db + 6f, 0f);
            player.Play();
        }
        return false;
    }
}
