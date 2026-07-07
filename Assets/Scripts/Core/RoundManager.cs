// RoundManager — the server-authoritative round state machine. Lives on the
// in-scene "NetGame" NetworkObject. Only the server runs the loop, spawns bots,
// resolves kills and drives respawns; State/TimeLeft replicate to clients (which
// read them for HUD/gating). Announcer callouts are pushed to clients via RPC.
//
// The single-player Replay phase is disabled online (no ReplayRecorder is built
// by NetBootstrap), so the loop is Intermission -> Active -> repeat.
using System.Collections;
using Unity.Netcode;
using UnityEngine;

public enum RoundState { Intermission, Active, Replay }

public class RoundManager : NetworkBehaviour
{
    public static RoundManager Instance { get; private set; }

    // Prefab (assigned in the inspector on the NetGame object) the server spawns
    // AI bots from. Leave BotCount at 0 for pure human PVP.
    public GameObject botPrefab;

    private readonly NetworkVariable<int> netState = new NetworkVariable<int>((int)RoundState.Intermission);
    private readonly NetworkVariable<float> netTimeLeft = new NetworkVariable<float>(0f);

    public RoundState State { get { return (RoundState)netState.Value; } }
    public float TimeLeft { get { return netTimeLeft.Value; } }

    private IGameMode mode;

    private static readonly string[] BotNames =
        { "Riff", "Havoc", "Nyx", "Bolt", "Grim", "Vex", "Onyx", "Piper" };

    void Awake()
    {
        Instance = this; // set on every peer so client UI can read State/TimeLeft
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;

        Health.AnyDied += HandleDeath;         // kill logic runs server-side only
        SpawnBots();
        mode = new MultikillMode();
        StartCoroutine(Loop());
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer) Health.AnyDied -= HandleDeath;
        if (Instance == this) Instance = null;
    }

    private void SpawnBots()
    {
        if (botPrefab == null) return;
        for (int i = 0; i < GameConfig.BotCount; i++)
        {
            GameObject go = Instantiate(botPrefab);
            NetworkObject no = go.GetComponent<NetworkObject>();
            no.Spawn(true);
            Combatant c = go.GetComponent<Combatant>();
            if (c != null) c.DisplayName = "BOT " + BotNames[i % BotNames.Length];
        }
    }

    private IEnumerator Loop()
    {
        while (true)
        {
            // INTERMISSION: pick classes, free spawns
            netState.Value = (int)RoundState.Intermission;
            RespawnAll();
            for (float t = GameConfig.IntermissionTime; t > 0f; t -= Time.deltaTime)
            {
                netTimeLeft.Value = t;
                yield return null;
            }

            // ACTIVE: fresh spawns, fresh streaks
            netState.Value = (int)RoundState.Active;
            mode.StartRound();
            RespawnAll();
            for (float t = GameConfig.RoundTime; t > 0f; t -= Time.deltaTime)
            {
                netTimeLeft.Value = t;
                yield return null;
            }
            netTimeLeft.Value = 0f;

            // Round over. (Replay is single-player only; skip it online.)
            mode.FinishRound();
            yield return new WaitForSeconds(3f);
        }
    }

    private void HandleDeath(Combatant victim, Combatant killer)
    {
        if (!IsServer || victim == null) return;

        if (State == RoundState.Active && mode != null)
        {
            KillResult result = mode.OnKill(killer, victim);
            if (killer != null && result != null)
            {
                // Human streaks always call out; bots only on milestone (multiples
                // of 5) streaks to cut announcer spam.
                if (result.tierName != null && (killer.IsHuman || result.killerStreak % 5 == 0))
                {
                    Announce(
                        result.tierName,
                        killer.DisplayName + " — " + result.killerStreak + " streak",
                        killer.IsHuman ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.4f, 0.3f));
                }
                if (result.bounty)
                {
                    Announce(
                        "BOUNTY CLAIMED",
                        killer.DisplayName + " ended " + victim.DisplayName + "'s " + result.victimStreak + "-streak",
                        new Color(0.45f, 0.85f, 1f));
                }
            }
        }

        if (State != RoundState.Replay)
            StartCoroutine(RespawnAfterDelay(victim));
    }

    // Show a callout locally (host) and on every client.
    private void Announce(string title, string sub, Color color)
    {
        if (AnnouncerUI.Instance != null) AnnouncerUI.Instance.Announce(title, sub, color);
        AnnounceClientRpc(title, sub, color);
    }

    [ClientRpc]
    private void AnnounceClientRpc(string title, string sub, Color color)
    {
        if (IsServer) return; // host already displayed it
        if (AnnouncerUI.Instance != null) AnnouncerUI.Instance.Announce(title, sub, color);
    }

    private IEnumerator RespawnAfterDelay(Combatant c)
    {
        yield return new WaitForSeconds(GameConfig.RespawnDelay);
        if (c == null || State == RoundState.Replay || !c.Health.IsDead) yield break;
        Spawn(c);
    }

    public void RespawnAll()
    {
        if (!IsServer) return;
        foreach (Combatant c in Combatant.All)
            Spawn(c);
    }

    // Server-authoritative spawn: revive + stats + spawn protection, then teleport
    // via the actor (owner-authoritative players move themselves via RPC). Body
    // visibility follows Health.IsDead on every peer, so no manual show is needed.
    public void Spawn(Combatant c)
    {
        if (!IsServer || c == null) return;

        c.Health.Revive();
        c.ApplySpawnStats();
        c.Health.SetInvulnerable(GameConfig.SpawnProtectionTime);

        NetActor actor = c.GetComponent<NetActor>();
        if (actor != null)
            actor.ServerTeleport(SpawnPoint(), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

        BotController bot = c.GetComponent<BotController>();
        if (bot != null) bot.OnRespawn();
    }

    private static Vector3 SpawnPoint()
    {
        float angle = Random.value * Mathf.PI * 2f;
        float r = GameConfig.ArenaRadius * 0.8f;
        return new Vector3(Mathf.Cos(angle) * r, 0.1f, Mathf.Sin(angle) * r);
    }

    // ---- health pack pickup sync (server -> clients) ----
    public void ServerPackPicked(int index)
    {
        if (IsServer) PackPickedClientRpc(index);
    }

    [ClientRpc]
    private void PackPickedClientRpc(int index)
    {
        if (IsServer) return;
        HealthPack.SetAvailableByIndex(index, false);
    }
}
