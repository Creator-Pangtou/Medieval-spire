using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace StS2Mod.StS2ModCode.Vfx;

internal static class NeedleVolleyVfx
{
    private const float Flight = .078f, FastFlight = .045f;
    private static readonly float[] Heights = { -.28f, .54f, -.78f, .08f, .82f, -.51f, .33f, -.05f };

    // One cue at launch, regardless of the number of waves.
    internal static void PlaySound()
    {
        if (!global::MedievalSpire.CardEffects.Bootstrap.Enabled) return;
        try { SfxCmd.Play("event:/sfx/characters/silent/silent_dagger_spray"); }
        catch (Exception e) { MainFile.Logger.Warn($"[ThousandNeedles] {e.Message}"); }
    }

    public static async Task FireAsync(Creature caster, IReadOnlyList<Creature> targets, int wave)
    {
        Node2D? layer = null;
        try
        {
            if (global::MedievalSpire.CardEffects.Bootstrap.Enabled && NCombatRoom.Instance?.CombatVfxContainer is { } container && caster.GetCreatureNode() is { } source)
            {
                var mode = SaveManager.Instance.PrefsSave.FastMode;
                float flight = mode == FastModeType.Normal ? Flight : FastFlight;
                layer = new Node2D { Name = "NeedleVolley", ZIndex = 3 };
                container.AddChildSafely(layer);
                if (!layer.IsInsideTree()) layer.QueueFree();
                else
                {
                    var hits = new List<Vector2>();
                    foreach (var target in targets)
                        if (target.IsAlive && target.GetCreatureNode() is { } node)
                            hits.Add(layer.ToLocal(node.VfxSpawnPosition));

                    if (hits.Count == 0) layer.QueueFree();
                    else
                    {
                        float origin = layer.ToLocal(source.VfxSpawnPosition).X;
                        // 瞬时模式仅错开画面，不延迟伤害。
                        float time = mode == FastModeType.Instant ? -wave * .025f : 0;
                        layer.Draw += () => DrawWave(layer, origin, hits, wave, time, flight);
                        var tween = layer.CreateTween();
                        tween.TweenMethod(Callable.From<float>(t => { time = t; layer.QueueRedraw(); }),
                            time, flight + .16f, flight + .16f - time);
                        tween.TweenCallback(Callable.From(layer.QueueFree));
                    }
                }
            }
        }
        catch (Exception e)
        {
            if (GodotObject.IsInstanceValid(layer)) layer!.QueueFree();
            MainFile.Logger.Warn($"[ThousandNeedles] {e.Message}");
        }
        await Cmd.CustomScaledWait(FastFlight, Flight);
    }

    // 同匕首雨：发射固定向右，命中闪光独立定位。只剩左侧敌人时也保留向右的齐射。
    private static void DrawWave(Node2D layer, float origin, List<Vector2> hits, int wave, float t, float flight)
    {
        if (t < 0) return;
        int rightCount = 0;
        foreach (var point in hits)
            if (point.X > origin) rightCount++;
        for (int i = 0; i < hits.Count; i++)
        {
            var hit = hits[i];
            float aimX = rightCount == 0 ? origin + 810 : hit.X;
            float distance = aimX - origin;
            float start = Math.Min(70, distance * .2f);
            float span = distance - start;
            float y = hit.Y + Heights[(wave + i * 3) % Heights.Length] * 73;
            void Stroke(float a, float b, float c, float d, float width, Color color)
            {
                layer.DrawLine(new Vector2(aimX + a, y + b),
                    new Vector2(aimX + c, y + d), color, width, true);
            }

            bool launch = rightCount == 0 ? i == 0 : distance > 0;
            int count = launch ? Math.Clamp(4 - rightCount, 1, 3) : 0;
            for (int j = 0; j < count; j++)
            {
                float p = t / flight - j * .16f;
                if (p <= 0 || p >= 1.65f || span * p < 16) continue;
                float tip = (p - 1) * span;
                float h = j == 0 ? 0 : (j == 1 ? 35 : -46) * (wave % 2 == 0 ? 1 : -1);
                float alpha = Math.Clamp((1.65f - p) * 2, 0, 1) / (1 + j * .68f);
                float len = Math.Min(114, span * p);
                float tail = tip - len;
                float end = Math.Max(-span, tail - 380);
                Stroke(end, h, tip, h, 9, new Color(.34f,.77f,1,.075f * alpha));
                Stroke(end, h, tip, h, 1.5f, new Color(.63f,.9f,1,.34f * alpha));
                Stroke((end+tail)*.5f, h, tip, h, 3, new Color(.53f,.85f,1,.25f * alpha));
                Stroke(tail, h+1, tip-4, h+1, 6, new Color(.09f,.17f,.26f,.92f * alpha));
                Stroke(tail, h, tip-15, h, 4.5f, new Color(.77f,.88f,.98f,alpha));
                Stroke(tail, h-1, tip, h-1, 2.3f, new Color(1,1,1,alpha));
                if (j == 0 && len > 60)
                {
                    float gleam = tip - 20 - 32 * p;
                    Stroke(gleam-14,h,gleam+14,h,9,new Color(.72f,.94f,1,.28f*alpha));
                    Stroke(gleam-3,h+8,gleam+3,h-9,1.6f,new Color(1,1,1,alpha));
                }
                Stroke(tail+6, h, tail+14, h, 1, new Color(.16f,.29f,.4f,alpha));
            }

            float u = (t-flight)/.16f;
            if (u < 0 || u >= 1) continue;
            aimX = hit.X;
            float fade = (1-u)*(1-u);
            Stroke(-45*fade,0,108*fade,0,10*fade,new Color(.44f,.84f,1,.24f*fade));
            Stroke(-66*fade,0,136*fade,0,5*fade,new Color(1,1,1,fade));
            Stroke(-13*fade,46*fade,13*fade,-46*fade,3,new Color(.89f,1,1,fade));
            for (int k = 0; k < 7; k++)
            {
                float angle = (k-3)*.37f + .18f*MathF.Sin(wave*7+i+k);
                float x = MathF.Cos(angle), dy = MathF.Sin(angle);
                float r = (1-fade)*(94 + (k*43+wave*17)%96);
                float tip = r + (14+k*4)*fade;
                Stroke(x*r,dy*r,x*tip,dy*tip,2.7f,new Color(.74f,.95f,1,1-u));
            }
        }
    }
}
