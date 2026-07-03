// ReplayRecorder — samples every living combatant (position + yaw only) at
// 15 Hz into a 35s rolling ring buffer. The trailing 30s is snapshotted the
// moment a streak-holder's life ends, if it beats the round's current best.
using System.Collections.Generic;
using UnityEngine;

public class ReplaySample
{
    public int id;
    public Vector3 pos;
    public float yaw; // degrees
}

public class ReplayFrame
{
    public float t;
    public List<ReplaySample> samples = new List<ReplaySample>();
}

public class ReplayClip
{
    public int ownerId;
    public string ownerName;
    public int streak;
    public float duration;
    public List<ReplayFrame> frames;
    public List<float> killTimes;
    public Dictionary<int, string> names;
}

public class ReplayRecorder : MonoBehaviour
{
    public static ReplayRecorder Instance { get; private set; }

    private class ReplayKill { public float t; public int killerId; }

    private class BestClip
    {
        public int ownerId;
        public string ownerName;
        public int streak;
        public List<ReplayFrame> frames;
        public List<float> killTimes;
        public Dictionary<int, string> names;
    }

    private readonly List<ReplayFrame> frames = new List<ReplayFrame>();
    private readonly List<ReplayKill> kills = new List<ReplayKill>();
    private readonly Dictionary<int, string> nameCache = new Dictionary<int, string>();
    private bool recording;
    private float acc;
    private BestClip best;

    void Awake() { Instance = this; }

    public void StartRecording()
    {
        frames.Clear();
        kills.Clear();
        nameCache.Clear();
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
            f.samples.Add(new ReplaySample
            {
                id = c.Id,
                pos = c.transform.position,
                yaw = c.transform.eulerAngles.y,
            });
            nameCache[c.Id] = c.DisplayName;
        }
        frames.Add(f);

        int maxFrames = Mathf.CeilToInt(ReplayConfig.BufferSeconds * ReplayConfig.SampleRate);
        while (frames.Count > maxFrames) frames.RemoveAt(0);
        float cutoff = Time.time - ReplayConfig.BufferSeconds;
        while (kills.Count > 0 && kills[0].t < cutoff) kills.RemoveAt(0);
    }

    public void RecordKill(Combatant killer)
    {
        kills.Add(new ReplayKill { t = Time.time, killerId = killer.Id });
    }

    // Called the instant a life ends. Snapshots the trailing clip if this
    // streak beats the round's best. Frame objects are immutable after
    // creation, so copying references is safe against the ring buffer.
    public void ConsiderStreakEnd(Combatant c, int streak)
    {
        if (streak < 2) return; // a 1-kill "streak" isn't a highlight
        if (best != null && streak <= best.streak) return;

        float clipStart = Time.time - ReplayConfig.ClipSeconds;
        List<ReplayFrame> fcopy = new List<ReplayFrame>();
        foreach (ReplayFrame f in frames)
            if (f.t >= clipStart) fcopy.Add(f);
        if (fcopy.Count < 2) return;

        List<float> killTimes = new List<float>();
        foreach (ReplayKill k in kills)
            if (k.killerId == c.Id && k.t >= clipStart) killTimes.Add(k.t);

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
            killTimes = killTimes,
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

        List<float> killTimes = new List<float>();
        foreach (float kt in best.killTimes)
            killTimes.Add(Mathf.Max(0f, kt - t0));
        killTimes.Sort();

        return new ReplayClip
        {
            ownerId = best.ownerId,
            ownerName = best.ownerName,
            streak = best.streak,
            duration = outFrames[outFrames.Count - 1].t,
            frames = outFrames,
            killTimes = killTimes,
            names = best.names,
        };
    }
}
