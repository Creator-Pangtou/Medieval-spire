using System;

namespace StS2Mod.StS2ModCode.Animation;

/// <summary>五个角色共用的序列帧时钟。卡顿后直接定位到目标帧，避免对同一帧反复上传纹理。</summary>
internal static class SequenceClock
{
    internal static bool Tick(ref double timer, double delta, double fps, int length,
        bool loop, ref int index, out bool finished)
    {
        finished = false;
        if (length <= 0 || fps <= 0 || !double.IsFinite(fps) || !double.IsFinite(delta)) return false;
        timer += delta;
        double frame = 1.0 / fps;
        if (timer < frame) return false;
        double next = index + Math.Floor(timer / frame);
        timer %= frame;
        finished = !loop && next >= length;
        index = finished ? length - 1 : (int)(next % length);
        return true;
    }
}
