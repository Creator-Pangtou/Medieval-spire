using System;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace StS2Mod.StS2ModCode.Animation;

internal static class AttackTiming
{
    internal const float Impact = .15f;
    internal const float FastImpact = Impact * .5f;

    // 与 CreatureCmd.TriggerAnim 的普通、快速、瞬时等待一致。
    internal static float Delay => SaveManager.Instance.PrefsSave.FastMode switch
    {
        FastModeType.Fast => FastImpact,
        FastModeType.Instant => 0f,
        _ => Impact
    };

    // 仅把接触前的时间映射到原帧。跨过命中点的那一帧，剩余时间按原速收招。
    internal static double Windup(double delta, int index, double timer, int contact, double fps)
    {
        double remaining = (contact - index) / fps - timer;
        if (remaining <= 0 || delta <= 0) return delta;
        double delay = Delay;
        if (delay <= 0) return remaining + delta;
        double rate = contact / (fps * delay);
        double untilHit = remaining / rate;
        return delta + 1e-7 >= untilHit ? remaining + Math.Max(0, delta - untilHit) : delta * rate;
    }
}
