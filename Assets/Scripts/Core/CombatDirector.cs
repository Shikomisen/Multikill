// CombatDirector — the one place shots resolve. Spread, raycast, falloff,
// headshots, damage. Everything (player and bots) fires through here, so a
// future netcode layer wraps exactly one entry point.
using System;
using UnityEngine;

public static class CombatDirector
{
    // shooter, target, wasHeadshot — fired whenever a shot damages a live target
    public static event Action<Combatant, Combatant, bool> Hit;

    public static void FireHitscan(Combatant shooter, Vector3 origin, Vector3 dir, WeaponDef w)
    {
        dir = dir.normalized;

        // Spread applied at resolution so nobody gets laser-accurate MG fire
        if (w.spreadDeg > 0f)
        {
            float rx = (UnityEngine.Random.value - 0.5f) * 2f * w.spreadDeg;
            float ry = (UnityEngine.Random.value - 0.5f) * 2f * w.spreadDeg;
            dir = Quaternion.LookRotation(dir) * Quaternion.Euler(rx, ry, 0f) * Vector3.forward;
        }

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
                target.Health.TakeDamage(dmg, shooter);
                if (Hit != null) Hit(shooter, target, isHead);
            }
            break; // first non-self hit stops the ray
        }

        Tracer.Spawn(origin, hitPos, w.tracerColor);
    }
}
