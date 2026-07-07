// HealthPack — a floating med-kit pickup that fully heals the first living
// combatant to touch it, then goes dormant and respawns after a cooldown.
// NetBootstrap scatters GameConfig.HealthPackCount of these at deterministic
// positions on every peer. Pickups are decided on the SERVER only; the server
// tells clients (by pack index) to go dormant so availability stays in sync.
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class HealthPack : MonoBehaviour
{
    // Index-addressable registry so the server can sync a specific pack's pickup
    // to clients. Packs are built in the same order on every peer, so indices match.
    private static readonly List<HealthPack> registry = new List<HealthPack>();

    private int index;
    private Renderer[] renderers;
    private Collider trigger;
    private Transform kit;
    private bool available = true;
    private float spinPhase;

    // Factory: spawns a pack at ground level and returns the component.
    public static HealthPack Create(Vector3 groundPos, int index)
    {
        GameObject root = new GameObject("HealthPack");
        root.transform.position = groundPos;

        // Green cube "kit" that hovers and spins above the ground
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Kit";
        Object.Destroy(visual.GetComponent<Collider>());
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = Vector3.one * 0.6f;
        visual.GetComponent<Renderer>().material.color = new Color(0.25f, 0.9f, 0.4f);

        // White bar accent so it reads as a med kit, not just a cube
        GameObject accent = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(accent.GetComponent<Collider>());
        accent.transform.SetParent(visual.transform, false);
        accent.transform.localScale = new Vector3(1.15f, 0.35f, 0.35f);
        accent.GetComponent<Renderer>().material.color = Color.white;

        // Pickup volume — CharacterControllers fire OnTriggerStay against it
        SphereCollider sc = root.AddComponent<SphereCollider>();
        sc.radius = 1.1f;
        sc.isTrigger = true;

        HealthPack hp = root.AddComponent<HealthPack>();
        hp.index = index;
        while (registry.Count <= index) registry.Add(null);
        registry[index] = hp;
        return hp;
    }

    // Client-side: server told us this pack was picked up — go dormant + respawn.
    public static void SetAvailableByIndex(int index, bool available)
    {
        if (index < 0 || index >= registry.Count) return;
        HealthPack hp = registry[index];
        if (hp == null) return;
        if (!available) hp.StartCoroutine(hp.Cooldown());
    }

    void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        trigger = GetComponent<Collider>();
        kit = transform.childCount > 0 ? transform.GetChild(0) : null;
        spinPhase = Random.value * 360f;
    }

    void Update()
    {
        if (kit == null) return;
        float t = Time.time * 1.5f + spinPhase;
        kit.localPosition = new Vector3(0f, 1.0f + Mathf.Sin(t) * 0.15f, 0f);
        kit.localRotation = Quaternion.Euler(0f, Time.time * 60f + spinPhase, 0f);
    }

    // Stay (not Enter) so a pack that respawns under a standing player still gets
    // picked up. Server-only: only the referee decides pickups (Health.Heal is
    // server-authoritative anyway); clients are told via RoundManager.
    void OnTriggerStay(Collider other)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
        if (!available) return;
        Combatant c = other.transform.root.GetComponent<Combatant>();
        if (c == null || c.Health == null || c.Health.IsDead) return;
        if (c.Health.Current >= c.Health.Max) return;

        c.Health.Heal(c.Health.Max); // full heal
        if (RoundManager.Instance != null) RoundManager.Instance.ServerPackPicked(index);
        StartCoroutine(Cooldown());
    }

    private IEnumerator Cooldown()
    {
        SetAvailable(false);
        yield return new WaitForSeconds(GameConfig.HealthPackRespawn);
        SetAvailable(true);
    }

    private void SetAvailable(bool value)
    {
        available = value;
        foreach (Renderer r in renderers)
            if (r != null) r.enabled = value;
        if (trigger != null) trigger.enabled = value;
    }
}
