using System;
using System.IO;
using Godot;

namespace MedievalSpire.CardEffects.Trainer;

internal sealed class PrimalArt
{
    internal const float Switch = .46f;
    internal const float Normal = 1.12f, Fast = .68f;
    static float Ramp(float a,float b,float x)
    {
        float u = Math.Clamp((x-a)/(b-a),0,1);
        return u*u*(3-2*u);
    }
    internal static float BodyAlpha(float t) => 1-Ramp(.30f,.36f,t)+Ramp(.575f,.627f,t);

    // Decode once when creating trainer visuals, never once per frame or per player.
    static ImageTexture? spirit, flame, shadow;
    static ImageTexture Load(string name, int size)
    {
        using var data = typeof(PrimalArt).Assembly.GetManifestResourceStream(
            $"MedievalSpire.CardEffects.{name}.png") ?? throw new FileNotFoundException(name);
        var bytes = new byte[data.Length];
        data.ReadExactly(bytes);
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.GetWidth() != size || image.GetHeight() != size)
            throw new InvalidDataException(name);
        return ImageTexture.CreateFromImage(image);
    }

    internal static bool Ready()
    {
        try
        {
            spirit ??= Load("PrimalSpirit", 6 * 384);
            shadow ??= Load("PrimalShadow", 6 * 320);
            flame ??= Load("PrimalFlame", 8 * 336);
            return true;
        }
        catch (Exception e)
        {
            GD.PushWarning("[PrimalForm] " + e.Message);
            return false;
        }
    }

    // Foot-anchored in-between poses. Keep one opaque silhouette across the Spine swap.
    internal static void Pose(Node2D layer, float time)
    {
        if (time <= .18f || time >= .74f) return;
        int frame = (int)MathF.Round((time - .18f) * 35 / .56f);
        float opacity = Ramp(.18f,.30f,time) * (1-Ramp(.63f,.74f,time));
        var source = new Rect2(frame % 6 * 320, frame / 6 * 320, 320, 320);
        layer.DrawTextureRectRegion(shadow!, new Rect2(-160,-309,320,320), source, new Color(1,1,1,opacity));
    }

    readonly Node2D target;
    readonly bool isFront;
    readonly ImageTexture texture;
    readonly int columns, cell;
    readonly Rect2 bounds;
    readonly float duration;

    internal PrimalArt(Node2D layer, bool behind)
    {
        isFront = !behind;
        target = layer;
        target.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        target.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        texture = behind ? spirit! : flame!;
        columns = behind ? 6 : 8;
        cell = texture.GetWidth() / columns;
        bounds = behind ? new Rect2(-280,-486,560,560) : new Rect2(-330,-463,660,660);
        duration = behind ? .65f : 1f;
    }

    internal void Paint(float time)
    {
        if (time <= 0 || time >= duration) return;
        float frame = time / duration * (columns * columns - 1);
        int index = (int)frame;
        float mix = frame - index;
        float gain = isFront ? 1 - .56f * Ramp(.205f,.41f,time) * (1-Ramp(.49f,.625f,time)) : 1;
        Draw(index, gain * (1 - mix));
        Draw(index + 1, gain * mix);
    }

    void Draw(int index, float weight)
    {
        if (weight <= 0) return;
        var source = new Rect2(index % columns * cell, index / columns * cell, cell, cell);
        target.DrawTextureRectRegion(texture, bounds, source, new Color(weight, weight, weight, 1));
    }
}
