// Combatant — shared identity + weapon state for player and bots alike, now
// server-authoritative. Firing, ammo, reload and heat are decided on the server;
// clients send a fire *request* and read replicated state. Identity/streak/ammo
// live in NetworkVariables exposed through the same property names the rest of
// the game already uses, so read sites are unchanged.
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class Combatant : NetworkBehaviour
{
    public static readonly List<Combatant> All = new List<Combatant>();
    private static int nextId = 1;

    public int Id { get; private set; }

    // ---- replicated identity / progression (server-write, everyone-read) ----
    private readonly NetworkVariable<FixedString32Bytes> netName = new NetworkVariable<FixedString32Bytes>("?");
    private readonly NetworkVariable<FixedString32Bytes> netClassId = new NetworkVariable<FixedString32Bytes>(GameConfig.DefaultClass);
    private readonly NetworkVariable<bool> netIsHuman = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<int> netStacks = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> netStreak = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> netBestStreak = new NetworkVariable<int>(0);

    // ---- replicated weapon state ----
    private readonly NetworkVariable<FixedString32Bytes> netWeaponId = new NetworkVariable<FixedString32Bytes>("");
    private readonly NetworkVariable<int> netAmmo = new NetworkVariable<int>(0);
    private readonly NetworkVariable<bool> netReloading = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<float> netHeat = new NetworkVariable<float>(0f);
    private readonly NetworkVariable<bool> netOverheated = new NetworkVariable<bool>(false);

    // Identity — settable only on the server (NGO throws if a client writes).
    public string DisplayName
    {
        get { return netName.Value.ToString(); }
        set { if (IsServer) netName.Value = new FixedString32Bytes(value); }
    }
    public bool IsHuman
    {
        get { return netIsHuman.Value; }
        set { if (IsServer) netIsHuman.Value = value; }
    }
    // True only for THIS peer's own human avatar (drives local HUD / scoreboard
    // highlight / leader-outline suppression). Bots are server-owned but not human.
    public bool IsLocalPlayer { get { return IsSpawned && IsOwner && IsHuman; } }

    public string ClassId
    {
        get { return netClassId.Value.ToString(); }
        set { if (IsServer) netClassId.Value = new FixedString32Bytes(value); }
    }
    public string PendingClassId = null;   // server-side; applied on next spawn
    public int Stacks
    {
        get { return netStacks.Value; }
        set { if (IsServer) netStacks.Value = value; }
    }
    public int Streak
    {
        get { return netStreak.Value; }
        set { if (IsServer) netStreak.Value = value; }
    }
    public int BestStreak
    {
        get { return netBestStreak.Value; }
        set { if (IsServer) netBestStreak.Value = value; }
    }

    public WeaponDef Weapon { get { return WeaponConfig.Get(netWeaponId.Value.ToString()); } }
    public int Ammo { get { return netAmmo.Value; } }
    public Health Health { get; private set; }

    // ---- server-only timers ----
    private float lastFire = -999f;
    private float reloadingUntil;
    private int reloadToken;
    private float heat;
    private float heatAt;
    private float overheatedUntil;

    void Awake()
    {
        Id = nextId++;
        Health = GetComponent<Health>();
    }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
            Equip(GameConfig.DefaultWeapon); // name/human/class set by the spawning actor
    }

    public ClassDef ClassDef { get { return ClassConfig.Get(ClassId); } }

    public float DamageMult
    {
        get { ClassDef c = ClassDef; return c.baseDamageMult + c.perKillDamageMultAdd * Stacks; }
    }

    // Multiplier on reload TIME (lower = faster), floored per class
    public float ReloadMult
    {
        get { ClassDef c = ClassDef; return Mathf.Max(c.reloadMultFloor, 1f + c.perKillReloadMultAdd * Stacks); }
    }

    public float MoveSpeed
    {
        get { ClassDef c = ClassDef; return c.baseWalkSpeed + c.perKillWalkSpeedAdd * Stacks; }
    }

    public bool IsReloading { get { return netReloading.Value; } }
    public bool IsOverheated { get { return netOverheated.Value; } }
    public float CurrentHeat { get { return netHeat.Value; } }

    // Server-side lazy heat cooling + overheat expiry, mirrored to the netvars.
    void Update()
    {
        if (!IsServer) return;
        WeaponDef w = Weapon;
        if (w != null && w.overheat)
        {
            float now = Time.time;
            heat = Mathf.Max(0f, heat - w.coolPerSecond * (now - heatAt));
            heatAt = now;
            if (netHeat.Value != heat) netHeat.Value = heat;
            bool over = now < overheatedUntil;
            if (netOverheated.Value != over) netOverheated.Value = over;
        }
    }

    // ---- equip / reload: client asks, server acts ----

    public void RequestEquip(string weaponId)
    {
        if (IsServer) Equip(weaponId);
        else if (IsOwner) EquipServerRpc(weaponId);
    }

    [ServerRpc]
    private void EquipServerRpc(string weaponId) { Equip(weaponId); }

    public void Equip(string weaponId)
    {
        if (!IsServer) return;
        WeaponDef def = WeaponConfig.Get(weaponId);
        if (def == null) return;
        netWeaponId.Value = new FixedString32Bytes(def.id);
        netAmmo.Value = def.magSize;
        reloadingUntil = 0f;
        reloadToken++;
        netReloading.Value = false;
        heat = 0f;
        heatAt = Time.time;
        overheatedUntil = 0f;
        netHeat.Value = 0f;
        netOverheated.Value = false;
    }

    public void RequestReload()
    {
        if (IsServer) TryReload();
        else if (IsOwner) ReloadServerRpc();
    }

    [ServerRpc]
    private void ReloadServerRpc() { TryReload(); }

    public void TryReload()
    {
        if (!IsServer) return;
        WeaponDef w = Weapon;
        if (w == null || w.overheat) return;
        if (Time.time < reloadingUntil || Ammo >= w.magSize || Health.IsDead) return;

        // Speed Demon's buff lives here: reload time scales by the class multiplier
        float duration = w.reloadTime * ReloadMult;
        reloadingUntil = Time.time + duration;
        netReloading.Value = true;
        reloadToken++;
        StartCoroutine(ReloadRoutine(reloadToken, duration, w));
    }

    private IEnumerator ReloadRoutine(int token, float duration, WeaponDef def)
    {
        yield return new WaitForSeconds(duration);
        if (token == reloadToken && Weapon == def && !Health.IsDead)
        {
            netAmmo.Value = def.magSize;
            reloadingUntil = 0f;
            netReloading.Value = false;
        }
    }

    // ---- firing: client asks, server resolves ----

    public void TryFire(Vector3 origin, Vector3 dir)
    {
        double now = NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time : 0.0;
        if (IsServer)
        {
            // Host humans see remotes interpolated in the past, so rewind for them;
            // bots act on current server state, so no rewind.
            double rt = IsHuman ? now - GameConfig.LagCompInterpDelay : now;
            ServerFire(origin, dir, rt);
        }
        else if (IsOwner)
        {
            // Remote client: fire at what it currently sees (its render-time).
            FireServerRpc(origin, dir, now - GameConfig.LagCompInterpDelay);
        }
    }

    [ServerRpc]
    private void FireServerRpc(Vector3 origin, Vector3 dir, double renderTime)
    {
        // Light anti-cheat: shots must originate near the player's head.
        Vector3 head = transform.position + Vector3.up * 1.6f;
        if ((origin - head).sqrMagnitude > 9f) origin = head;
        ServerFire(origin, dir, renderTime);
    }

    // The authoritative version of the old TryFire: all gates, then resolution.
    private void ServerFire(Vector3 origin, Vector3 dir, double renderTime)
    {
        if (!IsServer) return;
        WeaponDef w = Weapon;
        if (w == null || Health.IsDead) return;
        float now = Time.time;
        if (now - lastFire < w.fireInterval) return;
        if (Time.time < reloadingUntil) return;

        if (w.overheat)
        {
            heat = Mathf.Max(0f, heat - w.coolPerSecond * (now - heatAt));
            heatAt = now;
            if (now < overheatedUntil) return;
            heat += w.heatPerShot;
            if (heat >= 1f)
            {
                heat = 1f;
                overheatedUntil = now + w.lockoutTime;
                netOverheated.Value = true;
            }
            netHeat.Value = heat;
        }
        else
        {
            if (Ammo <= 0)
            {
                TryReload(); // auto-reload on dry fire
                return;
            }
            netAmmo.Value = Ammo - 1;
        }
        lastFire = now;
        if (ReplayRecorder.Instance != null) ReplayRecorder.Instance.NoteAimPitch(Id, dir);
        CombatDirector.FireHitscan(this, origin, dir, w, renderTime);
    }

    // ---- display name: client asks, server sets (validated + length-clamped) ----
    public void RequestName(string name)
    {
        if (IsServer) ApplyName(name);
        else if (IsOwner) SetNameServerRpc(name);
    }

    [ServerRpc]
    private void SetNameServerRpc(string name) { ApplyName(name); }

    private void ApplyName(string name)
    {
        if (!IsServer || string.IsNullOrWhiteSpace(name)) return;
        string n = name.Trim();
        // Clamp to the FixedString32Bytes capacity (≤29 bytes) — the sender is untrusted.
        while (System.Text.Encoding.UTF8.GetByteCount(n) > 28 && n.Length > 0)
            n = n.Substring(0, n.Length - 1);
        if (n.Length > 0) netName.Value = new FixedString32Bytes(n);
    }

    // ---- class select: client asks, server records ----
    public void RequestClass(string classId)
    {
        if (IsServer) PendingClassId = classId;
        else if (IsOwner) SetClassServerRpc(classId);
    }

    [ServerRpc]
    private void SetClassServerRpc(string classId) { PendingClassId = classId; }

    public void ResetLifeState()
    {
        if (!IsServer) return;
        netStreak.Value = 0;
        netStacks.Value = 0;
    }

    // Fresh life: pending class swap applies, base stats set, mag refilled
    public void ApplySpawnStats()
    {
        if (!IsServer) return;
        if (!string.IsNullOrEmpty(PendingClassId))
        {
            ClassId = PendingClassId;
            PendingClassId = null;
        }
        Health.SetMax(ClassDef.baseHealth, true);
        string wid = netWeaponId.Value.ToString();
        Equip(string.IsNullOrEmpty(wid) ? GameConfig.DefaultWeapon : wid);
    }

    // ---- FX relays (server -> all clients) ----

    public void ServerSpawnTracer(Vector3 from, Vector3 to, Color color)
    {
        if (IsServer) SpawnTracerClientRpc(from, to, color);
    }

    [ClientRpc]
    private void SpawnTracerClientRpc(Vector3 from, Vector3 to, Color color)
    {
        Tracer.Spawn(from, to, color);
    }

    public void ServerNotifyHit(Combatant target, bool headshot)
    {
        if (!IsServer) return;
        NetworkObjectReference targetRef = target != null
            ? new NetworkObjectReference(target.NetworkObject)
            : default;
        NotifyHitClientRpc(targetRef, target != null, headshot);
    }

    [ClientRpc]
    private void NotifyHitClientRpc(NetworkObjectReference targetRef, bool hasTarget, bool headshot)
    {
        Combatant target = null;
        if (hasTarget && targetRef.TryGet(out NetworkObject obj))
            target = obj.GetComponent<Combatant>();
        CombatDirector.RaiseHit(this, target, headshot);
    }
}
