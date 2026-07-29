// Health — hp, death, spawn protection. Now server-authoritative: hp/dead/invuln
// live in NetworkVariables the server writes and everyone reads. The public
// getters keep the same shape (Current/Max/IsDead/Invulnerable) so the rest of
// the game reads them unchanged. All mutation happens on the server; clients get
// damage/heal feedback mirrored via ClientRpc so their HUD flashes still fire.
using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class Health : NetworkBehaviour
{
    // Server-write / everyone-read (NGO defaults).
    private readonly NetworkVariable<float> netMax = new NetworkVariable<float>(100f);
    private readonly NetworkVariable<float> netCurrent = new NetworkVariable<float>(100f);
    private readonly NetworkVariable<bool> netDead = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<bool> netInvuln = new NetworkVariable<bool>(false);

    public float Max { get { return netMax.Value; } }
    public float Current { get { return netCurrent.Value; } }
    public bool IsDead { get { return netDead.Value; } }
    public bool Invulnerable { get { return netInvuln.Value; } }

    // victim, killer (killer may be null)
    public static event Action<Combatant, Combatant> AnyDied;
    // combatant, amount actually applied — drive HUD flashes / feedback
    public static event Action<Combatant, float> AnyDamaged;
    public static event Action<Combatant, float> AnyHealed;

    private Combatant combatant;

    private Combatant Owner
    {
        get
        {
            if (combatant == null) combatant = GetComponent<Combatant>();
            return combatant;
        }
    }

    // ---- server-authoritative mutation ----

    public void SetMax(float max, bool refill)
    {
        if (!IsServer) return;
        netMax.Value = max;
        netCurrent.Value = refill ? max : Mathf.Min(netCurrent.Value, max);
    }

    public void Heal(float amount)
    {
        if (!IsServer || IsDead) return;
        float before = netCurrent.Value;
        netCurrent.Value = Mathf.Min(netMax.Value, before + amount);
        float healed = netCurrent.Value - before;
        if (healed > 0f)
        {
            if (AnyHealed != null) AnyHealed(Owner, healed);   // host-local feedback
            HealedClientRpc(healed);                            // remote clients
        }
    }

    public void Revive()
    {
        if (!IsServer) return;
        netDead.Value = false;
        netCurrent.Value = netMax.Value;
    }

    public void SetInvulnerable(float duration)
    {
        if (!IsServer) return;
        StopAllCoroutines();
        StartCoroutine(InvulnRoutine(duration));
    }

    private IEnumerator InvulnRoutine(float duration)
    {
        netInvuln.Value = true;
        yield return new WaitForSeconds(duration);
        netInvuln.Value = false;
    }

    public void TakeDamage(float amount, Combatant attacker)
    {
        if (!IsServer || IsDead || Invulnerable) return;
        netCurrent.Value -= amount;
        if (AnyDamaged != null) AnyDamaged(Owner, amount);      // host-local feedback
        DamagedClientRpc(amount);                                // remote clients
        if (netCurrent.Value <= 0f)
        {
            netCurrent.Value = 0f;
            netDead.Value = true;
            if (AnyDied != null) AnyDied(Owner, attacker);       // server-side kill logic + host feedback
            NetworkObjectReference killerRef = attacker != null
                ? new NetworkObjectReference(attacker.NetworkObject) : default;
            DiedClientRpc(killerRef, attacker != null);          // mirror to clients for kill/death cues
        }
    }

    // Mirror death to non-host clients so each peer can fire local kill/death feedback
    // (the server already fired AnyDied on its path). RoundManager's kill logic is
    // guarded by IsServer, so this never runs gameplay logic on clients.
    [ClientRpc]
    private void DiedClientRpc(NetworkObjectReference killerRef, bool hasKiller)
    {
        if (IsServer) return;
        Combatant killer = null;
        if (hasKiller && killerRef.TryGet(out NetworkObject obj))
            killer = obj.GetComponent<Combatant>();
        if (AnyDied != null) AnyDied(Owner, killer);
    }

    // Mirror feedback to non-host clients so the victim's own HUD flashes. Host
    // already fired the event locally on the server path, so it skips here.
    [ClientRpc]
    private void DamagedClientRpc(float amount)
    {
        if (IsServer) return;
        if (AnyDamaged != null) AnyDamaged(Owner, amount);
    }

    [ClientRpc]
    private void HealedClientRpc(float amount)
    {
        if (IsServer) return;
        if (AnyHealed != null) AnyHealed(Owner, amount);
    }
}
