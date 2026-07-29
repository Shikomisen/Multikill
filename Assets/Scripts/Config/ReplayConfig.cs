// ReplayConfig — recorder + speed-ramp tuning. Camera values in meters.
public static class ReplayConfig
{
    // Recorder
    public const float SampleRate = 15f;     // world snapshots per second
    public const float BufferSeconds = 320f; // buffer the whole round so an ENTIRE streak fits
    public const float ClipSeconds = 30f;    // fallback window if the streak's kills aren't found
    public const float PreRoll = 1.5f;       // seconds of lead-in before the streak's first kill

    // Speed ramp (playback rate as a function of proximity to a kill)
    public const float FastRate = 3.0f;      // dead time plays at 3x
    public const float SlowRate = 0.4f;      // kills play at 0.4x
    public const float SlowWindow = 0.75f;   // +/- seconds around a kill held at SlowRate
    public const float BlendTime = 0.6f;     // seconds of smoothstep easing between rates

    // Spectator camera (legacy chase-cam values, kept for reference)
    public const float CameraDistance = 7f;
    public const float CameraHeight = 4f;

    // First-person POV camera (the killcam view)
    public const float EyeHeight = 1.6f;     // camera height above the ghost's feet

    // Fancy killing-bullet tracer (driven by recording-time so it crawls during slow-mo)
    public const float BulletVirtualDur = 0.38f; // recording-seconds for the bullet to reach the target
    public const float BulletImpactDur = 0.22f;  // recording-seconds the impact burst lingers

    // Highlight gating + network transfer
    public const int MinStreakForReplay = 2; // below this there's no multikill to show
    public const int ChunkFrames = 20;       // frames per network chunk when broadcasting

    // Phase name for a streak, per the dev guide's heat ladder (0/5/10/15/20).
    public static string PhaseName(int streak)
    {
        if (streak >= 20) return "GODLIKE";
        if (streak >= 15) return "UNSTOPPABLE";
        if (streak >= 10) return "BLAZING";
        if (streak >= 5) return "HEATING UP";
        return "MULTIKILL";
    }

    // Escalating chain-kill callout for the Nth kill (1-based) in the replay.
    public static string KillCallout(int killNumber)
    {
        switch (killNumber)
        {
            case 1: return "FIRST BLOOD";
            case 2: return "DOUBLE KILL";
            case 3: return "TRIPLE KILL";
            case 4: return "MULTIKILL";
            case 5: return "MEGA KILL";
            case 6: return "MONSTER KILL";
            case 7: return "LUDICROUS KILL";
            default: return "M-M-M-MONSTER KILL";
        }
    }
}
