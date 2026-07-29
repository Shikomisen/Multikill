// CombatDirector — the one place shots resolve. Spread, raycast, falloff,
// headshots, damage. Now runs SERVER-SIDE ONLY (called from Combatant.ServerFire):
// the server is the referee for every hit. Visible feedback — the tracer and the
// shooter's hit marker — is pushed to all clients through the shooter's RPCs, so
// what players see matches what the server decided.
using System;
using UnityEngine;

public static class CombatDirector
{
    // shooter, target, wasHeadshot — raised on CLIENTS (via Combatant's hit RPC)
    // so the local HUD can draw a hit marker for its own shots.
    public static event Action<Combatant, Combatant, bool> Hit;

    // Called on clients by Combatant.NotifyHitClientRpc.
    public static void RaiseHit(Combatant shooter, Combatant target, bool headshot)
    {
        if (Hit != null) Hit(shooter, target, headshot);
    }

    // Server-authoritative. shooter is a networked Combatant; FX are relayed to
    // clients through it. renderTime is the shooter's view-time, used to rewind
    // targets for lag compensation before the raycast.
    public static void FireHitscan(Combatant shooter, Vector3 origin, Vector3 dir, WeaponDef w, double renderTime)
    {
        dir = dir.normalized;

        // Spread applied at resolution so nobody gets laser-accurate MG fire
        if (w.spreadDeg > 0f)
        {
            float rx = (UnityEngine.Random.value - 0.5f) * 2f * w.spreadDeg;
            float ry = (UnityEngine.Random.value - 0.5f) * 2f * w.spreadDeg;
            dir = Quaternion.LookRotation(dir) * Quaternion.Euler(rx, ry, 0f) * Vector3.forward;
        }

        // Rewind targets to where the shooter saw them, so the raycast tests the
        // world the shooter was actually looking at. Restored immediately after.
        LagCompensation lag = LagCompensation.Instance;
        if (lag != null) lag.Rewind(renderTime, shooter);

        try
        {
            Vector3 hitPos = origin + dir * w.maxRange;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, w.maxRange);
            Array.Sort(hits, delegate(RaycastHit a, RaycastHit b) { return a.distance.CompareTo(b.distance); });

            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.root == shooter.transform.root) continue; // never hit yourself
                hitPos = hit.point;

                Combatant target = hit.transform.root.GetComponent<Combatant>();
                if (target != null && !target.Health.IsDead)
                {
                    float dist = hit.distance;
                    float falloff = 1f;
                    if (dist > w.falloffStart)
                    {
                        float a = Mathf.Clamp01((dist - w.falloffStart) / Mathf.Max(1f, w.maxRange - w.falloffStart));
                        falloff = Mathf.Lerp(1f, w.minDamagePct, a);
                    }
                    float dmg = w.damage * falloff * shooter.DamageMult;
                    bool isHead = hit.collider.gameObject.name == "Head";
                    if (isHead)
                        dmg *= GameConfig.HeadshotMultiplier; // global 1.5x on every weapon

                    // If this shot is fatal, record its exact path for the replay's fancy
                    // killing tracer (before TakeDamage, whose death event snapshots the clip).
                    if (ReplayRecorder.Instance != null && !target.Health.Invulnerable
                        && dmg >= target.Health.Current)
                        ReplayRecorder.Instance.RecordKillShot(shooter.Id, origin, hitPos, isHead);

                    target.Health.TakeDamage(dmg, shooter);
                    shooter.ServerNotifyHit(target, isHead); // hit marker on the shooter's client
                }
                break; // first non-self hit stops the ray
            }

            shooter.ServerSpawnTracer(origin, hitPos, w.tracerColor); // tracer on every client
        }
        finally
        {
            if (lag != null) lag.Restore(); // always restore, even if something throws
        }
    }
}
