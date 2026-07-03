// RoundManager — the state machine: Intermission -> Active -> Replay -> loop.
// Routes deaths to the mode, fires announcer callouts, owns spawns/respawns.
using System.Collections;
using UnityEngine;

public enum RoundState { Intermission, Active, Replay }

public class RoundManager : MonoBehaviour
{
    public static RoundManager Instance { get; private set; }

    public RoundState State { get; private set; }
    public float TimeLeft { get; private set; }

    private IGameMode mode;

    void Awake()
    {
        Instance = this;
        State = RoundState.Intermission;
    }

    void OnEnable() { Health.AnyDied += HandleDeath; }
    void OnDisable() { Health.AnyDied -= HandleDeath; }

    public void Begin(IGameMode gameMode)
    {
        mode = gameMode;
        StartCoroutine(Loop());
    }

    private IEnumerator Loop()
    {
        while (true)
        {
            // INTERMISSION: pick classes, free spawns
            State = RoundState.Intermission;
            RespawnAll();
            for (float t = GameConfig.IntermissionTime; t > 0f; t -= Time.deltaTime)
            {
                TimeLeft = t;
                yield return null;
            }

            // ACTIVE: fresh spawns, fresh streaks, recorder rolling
            State = RoundState.Active;
            mode.StartRound();
            RespawnAll();
            for (float t = GameConfig.RoundTime; t > 0f; t -= Time.deltaTime)
            {
                TimeLeft = t;
                yield return null;
            }
            TimeLeft = 0f;

            // REPLAY: freeze the fight, play the best streak back
            State = RoundState.Replay;
            ReplayClip clip = mode.FinishRound();
            if (clip != null)
            {
                bool done = false;
                ReplayPlayer.Instance.Play(clip, delegate { done = true; });
                float safety = Time.time + GameConfig.MaxReplayDuration + 5f;
                while (!done && Time.time < safety)
                    yield return null;
            }
            else
            {
                yield return new WaitForSeconds(3f); // nobody chained 2+ kills
            }
        }
    }

    private void HandleDeath(Combatant victim, Combatant killer)
    {
        if (victim == null) return;

        SetBodyActive(victim, false);

        if (State == RoundState.Active && mode != null)
        {
            KillResult result = mode.OnKill(killer, victim);
            if (killer != null && result != null)
            {
                // Player's streaks always call out; other players only on
                // milestone streaks (multiples of 5) to cut announcer spam.
                if (result.tierName != null && (killer.IsPlayer || result.killerStreak % 5 == 0))
                {
                    AnnouncerUI.Instance.Announce(
                        result.tierName,
                        killer.DisplayName + " — " + result.killerStreak + " streak",
                        killer.IsPlayer ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.4f, 0.3f));
                }
                if (result.bounty)
                {
                    AnnouncerUI.Instance.Announce(
                        "BOUNTY CLAIMED",
                        killer.DisplayName + " ended " + victim.DisplayName + "'s " + result.victimStreak + "-streak",
                        new Color(0.45f, 0.85f, 1f));
                }
            }
        }

        if (State != RoundState.Replay)
            StartCoroutine(RespawnAfterDelay(victim));
    }

    private IEnumerator RespawnAfterDelay(Combatant c)
    {
        yield return new WaitForSeconds(GameConfig.RespawnDelay);
        if (c == null || State == RoundState.Replay || !c.Health.IsDead) yield break;
        Spawn(c);
    }

    public void RespawnAll()
    {
        foreach (Combatant c in Combatant.All)
            Spawn(c);
    }

    public void Spawn(Combatant c)
    {
        if (c == null) return;

        CharacterController cc = c.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        c.transform.position = SpawnPoint();
        c.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        c.Health.Revive();
        c.ApplySpawnStats();
        c.Health.SetInvulnerable(GameConfig.SpawnProtectionTime);
        SetBodyActive(c, true);

        BotController bot = c.GetComponent<BotController>();
        if (bot != null) bot.OnRespawn();
    }

    private static Vector3 SpawnPoint()
    {
        float angle = Random.value * Mathf.PI * 2f;
        float r = GameConfig.ArenaRadius * 0.8f;
        return new Vector3(Mathf.Cos(angle) * r, 0.1f, Mathf.Sin(angle) * r);
    }

    private static void SetBodyActive(Combatant c, bool active)
    {
        if (c == null) return;

        foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
        {
            if (r != null) r.enabled = active;
        }
        foreach (Collider col in c.GetComponentsInChildren<Collider>())
        {
            if (col != null) col.enabled = active;
        }
        CharacterController cc = c.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = active;
    }
}
