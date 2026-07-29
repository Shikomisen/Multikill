// ReplayRecorder — server-side. Samples every living combatant (position + yaw +
// last-shot pitch) at 15 Hz into a buffer that spans the whole round. When a streak
// ends (or at round end) it snapshots the ENTIRE streak — from its first kill (plus a
// short pre-roll) — if it beats the round's best, along with each killing bullet's path.
using System.Collections.Generic;
using UnityEngine;

public class ReplaySample
{
    public int id;
    public Vector3 pos;
    public float yaw;   // body yaw = horizontal aim, degrees
    public float pitch; // camera pitch (Euler X) for the POV cam, degrees
}

public class ReplayFrame
{
    public float t;
    public List<ReplaySample> samples = new List<ReplaySample>();
}

// One killing blow: the exact bullet path (shooter eye → impact) so the replay can
// draw a fancy tracer arriving on the target at the kill moment.
public class ReplayKillShot
{
    public float t;
    public Vector3 from;   // shooter eye / muzzle
    public Vector3 to;     // impact point on the victim
    public bool headshot;
}

public class ReplayClip
{
    public int ownerId;
    public string ownerName;
    public int streak;
    public float duration;
    public List<ReplayFrame> frames;
    public List<float> killTimes;        // = killShots[i].t, for the speed ramp/announcer
    public List<ReplayKillShot> killShots;
    public Dictionary<int, string> names;
}

public class ReplayRecorder : MonoBehaviour
{
    public static ReplayRecorder Instance { get; private set; }

    private class ReplayKill
    {
        public float t;
        public int killerId;
        public Vector3 from;
        public Vector3 to;
        public bool headshot;
    }

    private class BestClip
    {
        public int ownerId;
        public string ownerName;
        public int streak;
        public List<ReplayFrame> frames;
        public List<ReplayKillShot> killShots;
        public Dictionary<int, string> names;
    }

    private readonly List<ReplayFrame> frames = new List<ReplayFrame>();
    private readonly List<ReplayKill> kills = new List<ReplayKill>();
    private readonly Dictionary<int, string> nameCache = new Dictionary<int, string>();
    // Latest camera pitch per combatant, derived from the direction of their last shot
    // (updated server-side in Combatant.ServerFire). Aim is thus exact at every kill.
    private readonly Dictionary<int, float> lastPitch = new Dictionary<int, float>();
    private bool recording;
    private float acc;
    private BestClip best;

    void Awake() { Instance = this; }

    // Server calls this on each shot; we store the pitch (Euler X) that reproduces the
    // shot direction, so the POV cam looks exactly where the player was aiming.
    public void NoteAimPitch(int id, Vector3 dir)
    {
        dir = dir.normalized;
        lastPitch[id] = -Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
    }

    public void StartRecording()
    {
        frames.Clear();
        kills.Clear();
        nameCache.Clear();
        lastPitch.Clear();
        best = null;
        acc = 0f;
        recording = true;
    }

    public void StopRecording() { recording = false; }

    void Update()
    {
        if (!recording) return;
        acc += Time.deltaTime;
        float interval = 1f / ReplayConfig.SampleRate;
        if (acc < interval) return;
        acc = 0f;

        ReplayFrame f = new ReplayFrame { t = Time.time };
        foreach (Combatant c in Combatant.All)
        {
            if (c.Health.IsDead) continue;
            float pitch;
            if (!lastPitch.TryGetValue(c.Id, out pitch)) pitch = 0f;
            f.samples.Add(new ReplaySample
            {
                id = c.Id,
                pos = c.transform.position,
                yaw = c.transform.eulerAngles.y,
                pitch = pitch,
            });
            nameCache[c.Id] = c.DisplayName;
        }
        frames.Add(f);

        int maxFrames = Mathf.CeilToInt(ReplayConfig.BufferSeconds * ReplayConfig.SampleRate);
        while (frames.Count > maxFrames) frames.RemoveAt(0);
        float cutoff = Time.time - ReplayConfig.BufferSeconds;
        while (kills.Count > 0 && kills[0].t < cutoff) kills.RemoveAt(0);
    }

    // Server records the killing bullet's path the instant a shot is fatal (from
    // CombatDirector), so the replay can draw a fancy tracer arriving on the target.
    public void RecordKillShot(int killerId, Vector3 from, Vector3 to, bool headshot)
    {
        kills.Add(new ReplayKill { t = Time.time, killerId = killerId, from = from, to = to, headshot = headshot });
    }

    // Called the instant a life ends. Snapshots the clip if this streak beats the
    // round's best — spanning the ENTIRE streak (from its first kill, plus a short
    // pre-roll) so nothing is cut off. Frame objects are immutable after creation, so
    // copying references is safe against the ring buffer.
    public void ConsiderStreakEnd(Combatant c, int streak)
    {
        if (streak < 2) return; // a 1-kill "streak" isn't a highlight
        if (best != null && streak <= best.streak) return;

        // The streak is the owner's last `streak` kills; start the clip at the first of
        // them (minus a lead-in) so the whole run is shown, not just a trailing window.
        List<ReplayKill> ownerKills = new List<ReplayKill>();
        foreach (ReplayKill k in kills)
            if (k.killerId == c.Id) ownerKills.Add(k);
        ownerKills.Sort((a, b) => a.t.CompareTo(b.t));

        float clipStart;
        if (streak > 0 && ownerKills.Count >= streak)
            clipStart = ownerKills[ownerKills.Count - streak].t - ReplayConfig.PreRoll;
        else if (ownerKills.Count > 0)
            clipStart = ownerKills[0].t - ReplayConfig.PreRoll;
        else
            clipStart = Time.time - ReplayConfig.ClipSeconds;

        List<ReplayFrame> fcopy = new List<ReplayFrame>();
        foreach (ReplayFrame f in frames)
            if (f.t >= clipStart) fcopy.Add(f);
        if (fcopy.Count < 2) return;

        List<ReplayKillShot> killShots = new List<ReplayKillShot>();
        foreach (ReplayKill k in kills)
            if (k.killerId == c.Id && k.t >= clipStart)
                killShots.Add(new ReplayKillShot { t = k.t, from = k.from, to = k.to, headshot = k.headshot });
        killShots.Sort((a, b) => a.t.CompareTo(b.t));

        Dictionary<int, string> names = new Dictionary<int, string>();
        foreach (ReplayFrame f in fcopy)
            foreach (ReplaySample s in f.samples)
                if (!names.ContainsKey(s.id))
                    names[s.id] = nameCache.ContainsKey(s.id) ? nameCache[s.id] : "?";

        best = new BestClip
        {
            ownerId = c.Id,
            ownerName = c.DisplayName,
            streak = streak,
            frames = fcopy,
            killShots = killShots,
            names = names,
        };
    }

    // Rebase all times to 0 and hand back a self-contained clip
    public ReplayClip Finalize()
    {
        if (best == null || best.frames.Count < 2) return null;
        float t0 = best.frames[0].t;

        List<ReplayFrame> outFrames = new List<ReplayFrame>();
        foreach (ReplayFrame f in best.frames)
            outFrames.Add(new ReplayFrame { t = f.t - t0, samples = f.samples });

        // Rebase kill times to the clip start; positions are world-space (no rebase).
        List<ReplayKillShot> outShots = new List<ReplayKillShot>();
        List<float> killTimes = new List<float>();
        foreach (ReplayKillShot ks in best.killShots)
        {
            float rt = Mathf.Max(0f, ks.t - t0);
            outShots.Add(new ReplayKillShot { t = rt, from = ks.from, to = ks.to, headshot = ks.headshot });
            killTimes.Add(rt);
        }

        return new ReplayClip
        {
            ownerId = best.ownerId,
            ownerName = best.ownerName,
            streak = best.streak,
            duration = outFrames[outFrames.Count - 1].t,
            frames = outFrames,
            killTimes = killTimes,
            killShots = outShots,
            names = best.names,
        };
    }
}
