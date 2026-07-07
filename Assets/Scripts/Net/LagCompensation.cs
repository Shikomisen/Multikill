// LagCompensation — server-side hit rewind. A shooter fires at where they SEE
// targets, which (because of interpolation + network delay) is slightly in the
// past. Without compensation the server would test the shot against targets'
// newer positions and "I clearly hit them" shots would miss. So the server keeps
// a short history of every combatant's transform and, when resolving a shot,
// rewinds all OTHER combatants to the shooter's render-time, raycasts, then
// restores. Server-only; harmless/idle on clients.
//
// Works with the current owner-authoritative movement and stays valid after the
// planned server-authoritative movement rewrite (history is of server positions).
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class LagCompensation : MonoBehaviour
{
    public static LagCompensation Instance { get; private set; }

    private const double MaxRewind = 1.0; // seconds of history retained

    private struct Snap { public double t; public Vector3 pos; public Quaternion rot; }
    private struct RestoreEntry { public Transform tr; public Vector3 pos; public Quaternion rot; }

    private readonly Dictionary<Combatant, List<Snap>> histories = new Dictionary<Combatant, List<Snap>>();
    private readonly List<RestoreEntry> restoreList = new List<RestoreEntry>();

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    private static bool ServerActive
    {
        get { return NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer; }
    }

    // Record after all movement for the frame has resolved.
    void LateUpdate()
    {
        if (!ServerActive) return;
        double now = NetworkManager.Singleton.ServerTime.Time;

        foreach (Combatant c in Combatant.All)
        {
            if (c == null) continue;
            List<Snap> h;
            if (!histories.TryGetValue(c, out h))
            {
                h = new List<Snap>();
                histories[c] = h;
            }
            h.Add(new Snap { t = now, pos = c.transform.position, rot = c.transform.rotation });
            while (h.Count > 0 && now - h[0].t > MaxRewind) h.RemoveAt(0);
        }
    }

    // Move every other live combatant to where it was at renderTime, sync the
    // physics scene, and remember originals. Pair every call with Restore().
    public void Rewind(double renderTime, Combatant shooter)
    {
        if (!ServerActive) return;
        restoreList.Clear();

        double now = NetworkManager.Singleton.ServerTime.Time;
        if (renderTime > now) renderTime = now;
        double oldest = now - MaxRewind;
        if (renderTime < oldest) renderTime = oldest;

        foreach (KeyValuePair<Combatant, List<Snap>> kv in histories)
        {
            Combatant c = kv.Key;
            if (c == null || c == shooter) continue;
            if (c.Health != null && c.Health.IsDead) continue;

            Snap s;
            if (!Sample(kv.Value, renderTime, out s)) continue;

            restoreList.Add(new RestoreEntry { tr = c.transform, pos = c.transform.position, rot = c.transform.rotation });
            c.transform.position = s.pos;
            c.transform.rotation = s.rot;
        }

        if (restoreList.Count > 0) Physics.SyncTransforms();
    }

    public void Restore()
    {
        if (restoreList.Count == 0) return;
        for (int i = 0; i < restoreList.Count; i++)
        {
            RestoreEntry r = restoreList[i];
            if (r.tr == null) continue;
            r.tr.position = r.pos;
            r.tr.rotation = r.rot;
        }
        restoreList.Clear();
        Physics.SyncTransforms();
    }

    // Interpolate the combatant's transform at time t from its snapshot history.
    private static bool Sample(List<Snap> s, double t, out Snap result)
    {
        result = default(Snap);
        if (s.Count == 0) return false;
        if (t <= s[0].t) { result = s[0]; return true; }
        if (t >= s[s.Count - 1].t) { result = s[s.Count - 1]; return true; }

        for (int i = 0; i < s.Count - 1; i++)
        {
            if (t >= s[i].t && t <= s[i + 1].t)
            {
                double span = s[i + 1].t - s[i].t;
                float f = span > 0.0 ? (float)((t - s[i].t) / span) : 0f;
                result = new Snap
                {
                    t = t,
                    pos = Vector3.Lerp(s[i].pos, s[i + 1].pos, f),
                    rot = Quaternion.Slerp(s[i].rot, s[i + 1].rot, f)
                };
                return true;
            }
        }
        result = s[s.Count - 1];
        return true;
    }
}
