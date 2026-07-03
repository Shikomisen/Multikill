// ReplayConfig — recorder + speed-ramp tuning. Camera values in meters.
public static class ReplayConfig
{
    // Recorder
    public const float SampleRate = 15f;     // world snapshots per second
    public const float BufferSeconds = 35f;  // rolling ring buffer length
    public const float ClipSeconds = 30f;    // trailing window kept when a best streak ends

    // Speed ramp (playback rate as a function of proximity to a kill)
    public const float FastRate = 3.0f;      // dead time plays at 3x
    public const float SlowRate = 0.4f;      // kills play at 0.4x
    public const float SlowWindow = 0.75f;   // +/- seconds around a kill held at SlowRate
    public const float BlendTime = 0.6f;     // seconds of smoothstep easing between rates

    // Spectator camera
    public const float CameraDistance = 7f;
    public const float CameraHeight = 4f;
}
