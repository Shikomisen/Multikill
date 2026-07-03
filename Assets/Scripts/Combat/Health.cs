// Health — hp, death, spawn protection. Deaths broadcast through a single
// static event that the RoundManager routes to the game mode.
using System;
using System.Collections;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float Max { get; private set; }
    public float Current { get; private set; }
    public bool IsDead { get; private set; }
    public bool Invulnerable { get; private set; }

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

    void Awake()
    {
        Max = 100f;
        Current = 100f;
    }

    public void SetMax(float max, bool refill)
    {
        Max = max;
        Current = refill ? max : Mathf.Min(Current, max);
    }

    public void Heal(float amount)
    {
        if (IsDead) return;
        float before = Current;
        Current = Mathf.Min(Max, Current + amount);
        float healed = Current - before;
        if (healed > 0f && AnyHealed != null) AnyHealed(Owner, healed);
    }

    public void Revive()
    {
        IsDead = false;
        Current = Max;
    }

    public void SetInvulnerable(float duration)
    {
        StopAllCoroutines();
        StartCoroutine(InvulnRoutine(duration));
    }

    private IEnumerator InvulnRoutine(float duration)
    {
        Invulnerable = true;
        yield return new WaitForSeconds(duration);
        Invulnerable = false;
    }

    public void TakeDamage(float amount, Combatant attacker)
    {
        if (IsDead || Invulnerable) return;
        Current -= amount;
        if (AnyDamaged != null) AnyDamaged(Owner, amount);
        if (Current <= 0f)
        {
            Current = 0f;
            IsDead = true;
            if (AnyDied != null) AnyDied(Owner, attacker);
        }
    }
}
