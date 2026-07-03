// ReplayWarp — the speed-ramp math. Playback rate is a pure function of
// recording-time proximity to the nearest kill: fast through dead time,
// slow-mo in a window around each kill, smoothstep-eased between.
using System.Collections.Generic;
using UnityEngine;

public static class ReplayWarp
{
    public static float RateAt(float t, List<float> killTimes)
    {
        float nearest = float.MaxValue;
        for (int i = 0; i < killTimes.Count; i++)
            nearest = Mathf.Min(nearest, Mathf.Abs(t - killTimes[i]));

        float w = ReplayConfig.SlowWindow;
        float b = ReplayConfig.BlendTime;
        if (nearest <= w) return ReplayConfig.SlowRate;
        if (nearest >= w + b) return ReplayConfig.FastRate;
        float alpha = Mathf.SmoothStep(0f, 1f, (nearest - w) / b);
        return Mathf.Lerp(ReplayConfig.SlowRate, ReplayConfig.FastRate, alpha);
    }

    public static float RealDuration(float clipStart, float clipEnd, List<float> killTimes)
    {
        float total = 0f;
        float t = clipStart;
        const float step = 1f / 30f;
        while (t < clipEnd)
        {
            total += step / RateAt(t, killTimes);
            t += step;
        }
        return total;
    }
}
