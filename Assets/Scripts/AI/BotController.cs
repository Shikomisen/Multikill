// BotController — deliberately simple brains: chase the nearest enemy, hold
// an ideal range band for the current weapon, strafe on a sine, shoot when
// there's line of sight with a little human aim error. Bots pick a random
// class and weapon each life, so every archetype shows up in a round.
using UnityEngine;

public class BotController : MonoBehaviour
{
    private CharacterController cc;
    private Combatant me;
    private Combatant target;
    private float yVel;
    private float retargetAt;
    private float strafePhase;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        me = GetComponent<Combatant>();
        strafePhase = Random.value * 10f;
    }

    public void OnRespawn()
    {
        me.PendingClassId = ClassConfig.Ids[Random.Range(0, ClassConfig.Ids.Length)];
        WeaponDef w = WeaponConfig.RandomWeapon();
        if (w != null) me.Equip(w.id);
        target = null;
    }

    void Update()
    {
        RoundManager rm = RoundManager.Instance;
        if (rm == null || rm.State != RoundState.Active) return;
        if (me.Health.IsDead || !cc.enabled) return;

        if (target == null || target.Health.IsDead || Time.time > retargetAt)
        {
            target = FindNearest();
            retargetAt = Time.time + 2f;
        }

        Vector3 move = Vector3.zero;
        if (target != null)
        {
            Vector3 toTarget = target.transform.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist > 0.5f)
            {
                Vector3 fwd = toTarget.normalized;
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(fwd), 8f * Time.deltaTime);

                float ideal = Mathf.Min(me.Weapon.falloffStart * 0.8f, 20f);
                if (dist > ideal + 3f) move += fwd;
                else if (dist < ideal - 3f) move -= fwd;
                move += transform.right * Mathf.Sin(Time.time * 1.5f + strafePhase) * 0.7f;
            }
            TryShoot(dist);
        }

        move = Vector3.ClampMagnitude(move, 1f) * me.MoveSpeed;
        if (cc.isGrounded) yVel = -1f;
        else yVel -= 15f * Time.deltaTime;
        move.y = yVel;
        cc.Move(move * Time.deltaTime);
    }

    private void TryShoot(float dist)
    {
        if (me.Weapon == null || dist > me.Weapon.maxRange) return;
        Vector3 myHead = transform.position + Vector3.up * 1.6f;
        Vector3 targetChest = target.transform.position + Vector3.up * 1.2f;
        Vector3 dir = (targetChest - myHead).normalized;

        // Line of sight: first non-self hit must be the target
        RaycastHit[] hits = Physics.RaycastAll(myHead, dir, me.Weapon.maxRange);
        System.Array.Sort(hits, delegate(RaycastHit a, RaycastHit b) { return a.distance.CompareTo(b.distance); });
        foreach (RaycastHit h in hits)
        {
            if (h.transform.root == transform.root) continue;
            if (h.transform.root != target.transform.root) return; // blocked
            break;
        }

        // Bots aren't aimbots: accurate shots keep a little jitter; the rest
        // (1 - BotAccuracy of them) are thrown wide enough to miss the hitbox.
        float err = Random.value < GameConfig.BotAccuracy ? 2f : 14f;
        dir = Quaternion.Euler(Random.Range(-err, err), Random.Range(-err, err), 0f) * dir;
        me.TryFire(myHead, dir);
    }

    private Combatant FindNearest()
    {
        Combatant nearest = null;
        float bestDist = float.MaxValue;
        foreach (Combatant c in Combatant.All)
        {
            if (c == me || c.Health.IsDead) continue;
            float d = (c.transform.position - transform.position).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                nearest = c;
            }
        }
        return nearest;
    }
}
