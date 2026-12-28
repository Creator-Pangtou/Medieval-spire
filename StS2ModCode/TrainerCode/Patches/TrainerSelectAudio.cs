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
    private static AudioStream? _whip;
    internal static void PlayWhip(Node actor)
    {
        try
        {
            const string path = Trainer.ResourceRoot + "/sounds/trainer_attack.wav";
            var settings = SaveManager.Instance.SettingsSave;
            float gain = settings.VolumeMaster * settings.VolumeSfx;
            if (gain <= 0f) return;
            _whip ??= ResourceLoader.Load<AudioStream>(path);
            if (_whip == null)
            {
                GD.PushWarning($"[TrainerAudio] Missing {path}");
                return;
            }
            var player = new AudioStreamPlayer
            {
                Stream = _whip,
                VolumeDb = Mathf.Min(0f, Mathf.LinearToDb(gain) + 4f)
            };
            actor.AddChild(player);
            player.Finished += player.QueueFree;
            player.Play();
            if (!player.Playing)
            {
                player.QueueFree();
                GD.PushWarning("[TrainerAudio] Whip did not start");
                return;
            }
            GD.Print($"[TrainerAudio] whip id={player.GetInstanceId()} start=0 length={_whip.GetLength():F3} db={player.VolumeDb:F1}");
        }
        catch (System.Exception ex)
        {
            GD.PushWarning($"[TrainerAudio] Whip playback failed: {ex.Message}");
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
