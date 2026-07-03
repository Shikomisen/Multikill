// StatsSystem — streaks, buff stacks, bounty, tier detection. The single
// authority for what a kill is worth. Mirrors the Roblox StatsService.
using UnityEngine;

public class KillResult
{
    public string tierName;
    public bool bounty;
    public int victimStreak;
    public int killerStreak;
}

public static class StatsSystem
{
    // Called on every death. killer may be null (no credit).
    public static KillResult OnKill(Combatant killer, Combatant victim)
    {
        KillResult result = new KillResult();
        result.victimStreak = victim != null ? victim.Streak : 0;

        // Was the victim the current streak leader? Snapshot before anything mutates.
        bool victimWasLeader = victim != null && IsStreakLeader(victim);

        if (killer != null && killer != victim && !killer.Health.IsDead)
        {
            killer.Streak++;
            killer.BestStreak = Mathf.Max(killer.BestStreak, killer.Streak);
            ClassDef def = killer.ClassDef;
            killer.Stacks = Mathf.Min(def.maxStacks, killer.Stacks + 1);

            // Bounty: ending a big streak pays out extra
            if (victim != null && result.victimStreak >= GameConfig.BountyThreshold)
            {
                result.bounty = true;
                // Jackpot for ending the leader's 10+ streak: 5 stacks instead of the usual 2
                int bonus = (victimWasLeader && result.victimStreak > GameConfig.LeaderBountyThreshold)
                    ? GameConfig.LeaderBountyStacks : GameConfig.BountyBonusStacks;
                killer.Stacks = Mathf.Min(def.maxStacks, killer.Stacks + bonus);
            }

            // Live buffs applied immediately (Tank health growth, heals)
            if (def.perKillMaxHealth > 0f)
                killer.Health.SetMax(def.baseHealth + def.perKillMaxHealth * killer.Stacks, false);
            if (def.healOnKill > 0f)
                killer.Health.Heal(def.healOnKill);
            // Global kill-heal: every kill restores a % of the killer's max HP
            if (GameConfig.KillHealPct > 0f)
                killer.Health.Heal(killer.Health.Max * GameConfig.KillHealPct);
            if (result.bounty && GameConfig.BountyFullHeal)
                killer.Health.Heal(killer.Health.Max);
            // Speed/damage/reload buffs are computed properties on Combatant —
            // they read Stacks live, nothing to push.

            // Tier callout fires when the streak lands exactly on a rung
            foreach (StreakTier tier in StreakConfig.Tiers)
            {
                if (killer.Streak == tier.killCount)
                {
                    result.tierName = tier.name;
                    break;
                }
            }
            result.killerStreak = killer.Streak;
        }

        // Victim's life ends: streak and buffs reset
        if (victim != null) victim.ResetLifeState();
        return result;
    }

    public static void ResetRound()
    {
        foreach (Combatant c in Combatant.All)
        {
            c.ResetLifeState();
            c.BestStreak = 0;   // scoreboard is per-round
        }
    }

    // The living combatant with the highest current streak (null if nobody has one).
    public static Combatant GetStreakLeader()
    {
        Combatant leader = null;
        foreach (Combatant c in Combatant.All)
        {
            if (c == null || c.Health.IsDead || c.Streak <= 0) continue;
            if (leader == null || c.Streak > leader.Streak) leader = c;
        }
        return leader;
    }

    // True if c holds (or ties) the top streak among living opponents. Unlike
    // GetStreakLeader this does NOT exclude c for being dead, so it stays valid
    // when called on a victim who was just killed (they're already flagged dead).
    public static bool IsStreakLeader(Combatant c)
    {
        if (c == null || c.Streak <= 0) return false;
        foreach (Combatant other in Combatant.All)
        {
            if (other == c || other == null || other.Health.IsDead) continue;
            if (other.Streak > c.Streak) return false;
        }
        return true;
    }
}
