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

public enum RoundState { Matchmaking, Intermission, Active, Replay }

public class RoundManager : NetworkBehaviour
{
    public static RoundManager Instance { get; private set; }

    // Prefab (assigned in the inspector on the NetGame object) the server spawns
    // AI bots from to fill the lobby. Set GameConfig.FillWithBots = false for pure
    // human PVP (no backfill).
    public GameObject botPrefab;

    private readonly NetworkVariable<int> netState = new NetworkVariable<int>((int)RoundState.Matchmaking);
    private readonly NetworkVariable<float> netTimeLeft = new NetworkVariable<float>(0f);
    // Humans currently in the lobby — replicated so the queue UI reads the same
    // count on host and clients. Set by the server from the connected client list.
    private readonly NetworkVariable<int> netHumanCount = new NetworkVariable<int>(0);

    public RoundState State { get { return (RoundState)netState.Value; } }
    public float TimeLeft { get { return netTimeLeft.Value; } }
    public int HumanCount { get { return netHumanCount.Value; } }
    public int TargetSize { get { return GameConfig.MatchSize; } }

    private IGameMode mode;

    private static readonly string[] BotNames =
        { "Riff", "Havoc", "Nyx", "Bolt", "Grim", "Vex", "Onyx", "Piper" };

    void Awake()
    {
        Instance = this; // set on every peer so client UI can read State/TimeLeft
    }

    public override void OnNetworkSpawn()
    {
        Instance = this; // re-establish after a leave→rejoin (Awake only runs once)
        if (!IsServer) return;

        Health.AnyDied += HandleDeath;         // kill logic runs server-side only

        // Track the lobby population for the matchmaking queue. Bots are NOT spawned
        // up front any more — the queue phase in Loop() fills the lobby to MatchSize
        // once the deadline hits (or once enough humans have joined).
        NetworkManager.OnClientConnectedCallback += OnLobbyChanged;
        NetworkManager.OnClientDisconnectCallback += OnLobbyChanged;
        RefreshHumanCount();

        mode = new MultikillMode();
        StartCoroutine(Loop());
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            Health.AnyDied -= HandleDeath;
            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnLobbyChanged;
                NetworkManager.OnClientDisconnectCallback -= OnLobbyChanged;
            }
            StopAllCoroutines(); // kill Loop/respawn so a re-host starts clean
        }
        if (Instance == this) Instance = null;
    }

    // Out-of-bounds safety net (server-authoritative). The perimeter walls should keep
    // everyone in, but if anyone falls through the world or ends up far outside, yank
    // them back to a spawn point rather than letting them fall forever.
    void Update()
    {
        if (!IsServer) return;
        for (int i = Combatant.All.Count - 1; i >= 0; i--)
        {
            Combatant c = Combatant.All[i];
            if (c == null || c.Health.IsDead) continue;
            Vector3 p = c.transform.position;
            if (p.y < GameConfig.KillPlaneY
                || Mathf.Abs(p.x) > GameConfig.ArenaRadius * 2f
                || Mathf.Abs(p.z) > GameConfig.ArenaRadius * 2f)
            {
                Spawn(c);
            }
        }
    }

    // Each connected client is one human (its NetworkPlayer auto-spawns via NGO's
    // Default Player Prefab). On disconnect NGO removes the client before firing the
    // callback, so recomputing from the live list stays correct either way.
    private void OnLobbyChanged(ulong clientId) { RefreshHumanCount(); }

    private void RefreshHumanCount()
    {
        if (IsServer && NetworkManager != null)
            netHumanCount.Value = NetworkManager.ConnectedClients.Count;
    }

    private void SpawnBots(int count)
    {
        if (botPrefab == null) return;
        for (int i = 0; i < count; i++)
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
        // MATCHMAKING (once per session): wait for humans to queue, then fill the
        // remaining slots with bots at the deadline so the match always starts full.
        yield return Matchmake();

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

            // Round over — build the best-multikill highlight and show it to everyone.
            ReplayClip clip = mode.FinishRound();
            if (clip != null && clip.streak >= ReplayConfig.MinStreakForReplay && clip.frames.Count >= 2)
                yield return PlayReplayPhase(clip);
            else
                yield return new WaitForSeconds(2f); // no highlight this round
        }
    }

    // The unskippable, server-timed Replay phase. The server streams the clip to every
    // client (chunked) and plays it locally; all peers stay in Replay for the clip's
    // real (speed-ramped) duration, so everyone watches the same POV highlight in sync.
    private IEnumerator PlayReplayPhase(ReplayClip clip)
    {
        netState.Value = (int)RoundState.Replay;

        float real = Mathf.Min(
            ReplayWarp.RealDuration(0f, clip.duration, clip.killTimes),
            GameConfig.MaxReplayDuration);

        // Stream to clients: header, then byte chunks (a few per frame to be gentle on
        // the send queue), then a play signal.
        byte[] data = ReplayClipCodec.Serialize(clip);
        ReplayBeginClientRpc(data.Length);
        const int chunk = 1024;
        int sent = 0;
        for (int off = 0; off < data.Length; off += chunk)
        {
            int len = Mathf.Min(chunk, data.Length - off);
            byte[] slice = new byte[len];
            System.Array.Copy(data, off, slice, 0, len);
            ReplayChunkClientRpc(slice);
            if (++sent % 4 == 0) yield return null;
        }
        ReplayPlayClientRpc();

        // Host is server+client: play directly from the local clip.
        if (ReplayPlayer.Instance != null) ReplayPlayer.Instance.Play(clip, null);

        for (float t = real + 0.5f; t > 0f; t -= Time.deltaTime)
        {
            netTimeLeft.Value = t;
            yield return null;
        }
        netTimeLeft.Value = 0f; // leaving Replay → every peer's ReplayPlayer finishes
    }

    // ---- clip stream (server -> clients); the host skips these and plays locally ----
    private byte[] replayBuffer;
    private int replayReceived;

    [ClientRpc]
    private void ReplayBeginClientRpc(int totalBytes)
    {
        if (IsServer) return;
        replayBuffer = new byte[totalBytes];
        replayReceived = 0;
    }

    [ClientRpc]
    private void ReplayChunkClientRpc(byte[] chunk)
    {
        if (IsServer || replayBuffer == null) return;
        System.Array.Copy(chunk, 0, replayBuffer, replayReceived, chunk.Length);
        replayReceived += chunk.Length;
    }

    [ClientRpc]
    private void ReplayPlayClientRpc()
    {
        if (IsServer) return;
        if (replayBuffer == null || replayReceived < replayBuffer.Length) return;
        ReplayClip clip = ReplayClipCodec.Deserialize(replayBuffer);
        replayBuffer = null;
        if (ReplayPlayer.Instance != null) ReplayPlayer.Instance.Play(clip, null);
    }

    // The matchmaking queue. Counts down QueueDeadline while humans trickle in; ends
    // early if the lobby fills with humans. When it ends, bots backfill every empty
    // slot up to MatchSize (fill-once — later human joins simply add to the roster).
    private IEnumerator Matchmake()
    {
        netState.Value = (int)RoundState.Matchmaking;
        RespawnAll(); // place the humans already present so they idle in the arena

        for (float t = GameConfig.QueueDeadline; t > 0f; t -= Time.deltaTime)
        {
            RefreshHumanCount();
            netTimeLeft.Value = t;
            if (netHumanCount.Value >= GameConfig.MatchSize) break; // lobby full early
            yield return null;
        }
        netTimeLeft.Value = 0f;
        RefreshHumanCount();

        int humans = netHumanCount.Value;
        int botsToFill = GameConfig.FillWithBots ? Mathf.Max(0, GameConfig.MatchSize - humans) : 0;
        SpawnBots(botsToFill);

        Announce(
            "MATCH STARTING",
            botsToFill > 0
                ? humans + " in queue — filled " + botsToFill + " slot" + (botsToFill == 1 ? "" : "s") + " with bots"
                : humans + " players — lobby full",
            new Color(0.45f, 0.85f, 1f),
            AnnounceSound.Soft);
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
                        killer.IsHuman ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.4f, 0.3f),
                        AnnounceSound.Streak);
                }
                if (result.bounty)
                {
                    Announce(
                        "BOUNTY CLAIMED",
                        killer.DisplayName + " ended " + victim.DisplayName + "'s " + result.victimStreak + "-streak",
                        new Color(0.45f, 0.85f, 1f),
                        AnnounceSound.Bounty);
                }
            }
        }

        if (State != RoundState.Replay)
            StartCoroutine(RespawnAfterDelay(victim));
    }

    // Show a callout locally (host) and on every client, with a matching stinger.
    private void Announce(string title, string sub, Color color, AnnounceSound sound)
    {
        if (AnnouncerUI.Instance != null) AnnouncerUI.Instance.Announce(title, sub, color, sound);
        AnnounceClientRpc(title, sub, color, (byte)sound);
    }

    [ClientRpc]
    private void AnnounceClientRpc(string title, string sub, Color color, byte sound)
    {
        if (IsServer) return; // host already displayed it
        if (AnnouncerUI.Instance != null)
            AnnouncerUI.Instance.Announce(title, sub, color, (AnnounceSound)sound);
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
