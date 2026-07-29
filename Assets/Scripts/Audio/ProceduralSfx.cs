// ProceduralSfx — synthesizes short SFX in code (no audio assets required), matching
// the game's all-procedural approach. Used for the announcer stingers and the headshot
// cue; the body-hit marker stays the recorded clip in Resources. Clips are built once,
// lazily, and cached. Everything plays through AudioSources, so it obeys the master
// volume (AudioListener.volume) set in Options.
using UnityEngine;

public static class ProceduralSfx
{
    private const int SampleRate = 44100;

    private static AudioClip headshot, announceSoft, announceStreak, announceBounty;
    private static AudioClip kill, death, spawn, lowHealth;

    public static AudioClip Headshot { get { return headshot != null ? headshot : (headshot = BuildHeadshot()); } }
    public static AudioClip AnnounceSoft { get { return announceSoft != null ? announceSoft : (announceSoft = BuildAnnounce(0)); } }
    public static AudioClip AnnounceStreak { get { return announceStreak != null ? announceStreak : (announceStreak = BuildAnnounce(1)); } }
    public static AudioClip AnnounceBounty { get { return announceBounty != null ? announceBounty : (announceBounty = BuildAnnounce(2)); } }
    public static AudioClip Kill { get { return kill != null ? kill : (kill = BuildKill()); } }
    public static AudioClip Death { get { return death != null ? death : (death = BuildDeath()); } }
    public static AudioClip Spawn { get { return spawn != null ? spawn : (spawn = BuildSpawn()); } }
    public static AudioClip LowHealth { get { return lowHealth != null ? lowHealth : (lowHealth = BuildLowHealth()); } }

    // Bright, snappy two-blip "ding" that reads as a crit/headshot.
    private static AudioClip BuildHeadshot()
    {
        int n = (int)(SampleRate * 0.14f);
        float[] buf = new float[n];
        AddTone(buf, 0.00f, 0.06f, 1600f, 0.5f, 42f);
        AddTone(buf, 0.045f, 0.09f, 2400f, 0.5f, 34f);
        Normalize(buf, 0.8f);
        return Make("mk_headshot", buf);
    }

    // Announcer stinger. tier 0 = soft callout, 1 = streak, 2 = bounty (bigger/brighter).
    private static AudioClip BuildAnnounce(int tier)
    {
        float dur = tier == 2 ? 0.55f : 0.42f;
        int n = (int)(SampleRate * dur);
        float[] buf = new float[n];

        if (tier == 0)
        {
            // Gentle mid two-tone.
            AddTone(buf, 0f, 0.35f, 520f, 0.40f, 7f);
            AddTone(buf, 0f, 0.35f, 780f, 0.20f, 7f);
        }
        else if (tier == 1)
        {
            // Rising fifth + octave shimmer.
            AddTone(buf, 0.00f, 0.30f, 440f, 0.40f, 8f);
            AddTone(buf, 0.08f, 0.32f, 660f, 0.35f, 7f);
            AddTone(buf, 0.16f, 0.30f, 880f, 0.28f, 7f);
        }
        else
        {
            // Full major chord with a high lift.
            AddTone(buf, 0.00f, 0.50f, 523f, 0.35f, 5f); // C5
            AddTone(buf, 0.00f, 0.50f, 659f, 0.30f, 5f); // E5
            AddTone(buf, 0.00f, 0.50f, 784f, 0.30f, 5f); // G5
            AddTone(buf, 0.12f, 0.42f, 1046f, 0.25f, 6f); // C6
        }

        Normalize(buf, 0.85f);
        return Make("mk_announce" + tier, buf);
    }

    // Rewarding "you got a kill" — a crisp two-note pop upward.
    private static AudioClip BuildKill()
    {
        int n = (int)(SampleRate * 0.18f);
        float[] buf = new float[n];
        AddTone(buf, 0.00f, 0.07f, 700f, 0.5f, 30f);
        AddTone(buf, 0.06f, 0.10f, 1050f, 0.5f, 24f);
        Normalize(buf, 0.8f);
        return Make("mk_kill", buf);
    }

    // "You died" — a somber falling womp (two descending layers).
    private static AudioClip BuildDeath()
    {
        int n = (int)(SampleRate * 0.6f);
        float[] buf = new float[n];
        AddSweep(buf, 0f, 0.5f, 420f, 110f, 0.55f, 4f);
        AddSweep(buf, 0f, 0.5f, 210f, 70f, 0.30f, 4f);
        Normalize(buf, 0.85f);
        return Make("mk_death", buf);
    }

    // Respawn — a gentle rising blip with a little sparkle.
    private static AudioClip BuildSpawn()
    {
        int n = (int)(SampleRate * 0.3f);
        float[] buf = new float[n];
        AddSweep(buf, 0f, 0.22f, 360f, 720f, 0.4f, 9f);
        AddTone(buf, 0.14f, 0.10f, 1080f, 0.18f, 20f);
        Normalize(buf, 0.75f);
        return Make("mk_spawn", buf);
    }

    // Low-health heartbeat — a low "lub-dub" thud pair.
    private static AudioClip BuildLowHealth()
    {
        int n = (int)(SampleRate * 0.32f);
        float[] buf = new float[n];
        AddTone(buf, 0.00f, 0.12f, 95f, 0.8f, 28f);
        AddTone(buf, 0.10f, 0.14f, 72f, 0.7f, 26f);
        Normalize(buf, 0.9f);
        return Make("mk_lowhp", buf);
    }

    // Additively mix a sine tone with a short linear attack + exponential decay.
    private static void AddTone(float[] buf, float startSec, float durSec, float freq, float amp, float decay)
    {
        int start = (int)(startSec * SampleRate);
        int len = (int)(durSec * SampleRate);
        float attack = 0.005f * SampleRate; // ~5 ms
        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if (idx < 0 || idx >= buf.Length) continue;
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-decay * t);
            if (i < attack) env *= i / attack;
            buf[idx] += Mathf.Sin(2f * Mathf.PI * freq * t) * amp * env;
        }
    }

    // Like AddTone but glides frequency f0→f1 across the tone (phase-continuous), for
    // rising/falling swoops.
    private static void AddSweep(float[] buf, float startSec, float durSec, float f0, float f1, float amp, float decay)
    {
        int start = (int)(startSec * SampleRate);
        int len = (int)(durSec * SampleRate);
        float attack = 0.005f * SampleRate;
        double phase = 0.0;
        for (int i = 0; i < len; i++)
        {
            float freq = Mathf.Lerp(f0, f1, i / (float)len);
            phase += 2.0 * Mathf.PI * freq / SampleRate;
            int idx = start + i;
            if (idx < 0 || idx >= buf.Length) continue;
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-decay * t);
            if (i < attack) env *= i / attack;
            buf[idx] += (float)System.Math.Sin(phase) * amp * env;
        }
    }

    private static void Normalize(float[] buf, float peak)
    {
        float max = 0f;
        for (int i = 0; i < buf.Length; i++) max = Mathf.Max(max, Mathf.Abs(buf[i]));
        if (max < 1e-4f) return;
        float g = peak / max;
        for (int i = 0; i < buf.Length; i++) buf[i] = Mathf.Clamp(buf[i] * g, -1f, 1f);
    }

    private static AudioClip Make(string name, float[] buf)
    {
        AudioClip clip = AudioClip.Create(name, buf.Length, 1, SampleRate, false);
        clip.SetData(buf, 0);
        return clip;
    }
}
