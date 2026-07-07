// NetActor — shared behaviour for a networked body (player or bot). On spawn it
// builds the visual body (reusing Bootstrap so player/bot/single-player all look
// identical), drives death visibility from the replicated Health.IsDead on EVERY
// peer, and handles server-driven respawn teleports. Subclasses add the bits that
// differ: a player owns its camera/input; a bot runs server-side AI.
//
// Movement note: the CharacterController stays enabled on all peers (it is also
// the torso hitbox, so the server can resolve body shots for remote players).
// Only the movement authority actually calls cc.Move — the player's owner runs
// PlayerController, the bot's server runs BotController — so nobody else drives it.
using Unity.Netcode;
using UnityEngine;

public abstract class NetActor : NetworkBehaviour
{
    protected Combatant combatant;
    protected Health health;
    protected CharacterController cc;

    private bool built;
    private bool lastAlive = true;

    protected abstract Color BodyColor { get; }
    // Player transforms are owner-authoritative (ClientNetworkTransform); bots are
    // server-authoritative (stock NetworkTransform). Governs who applies teleports.
    protected virtual bool OwnerAuthoritativeTransform { get { return false; } }

    public override void OnNetworkSpawn()
    {
        combatant = GetComponent<Combatant>();
        health = GetComponent<Health>();
        Bootstrap.BuildBodyVisuals(gameObject, BodyColor);
        cc = GetComponent<CharacterController>();
        built = true;

        OnActorSpawned();

        // Place this actor for the current round (covers late joiners too).
        if (IsServer && RoundManager.Instance != null)
            RoundManager.Instance.Spawn(combatant);
    }

    protected virtual void OnActorSpawned() { }

    protected virtual void Update()
    {
        if (!built) return;
        bool alive = health != null && !health.IsDead;
        if (alive != lastAlive)
        {
            SetBodyActive(alive);
            lastAlive = alive;
        }
    }

    // Show/hide renderers + colliders (incl. the CharacterController, which is a
    // Collider) with life state. Inactive outline shells are skipped, so
    // LeaderOutline keeps sole control of them.
    private void SetBodyActive(bool active)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (r != null) r.enabled = active;
        foreach (Collider col in GetComponentsInChildren<Collider>())
            if (col != null) col.enabled = active;
    }

    // Server asks the object to respawn at a point. For an owner-authoritative
    // player the owning client must move itself, so we RPC it; otherwise the
    // server (which has authority) applies it directly.
    public void ServerTeleport(Vector3 pos, Quaternion rot)
    {
        if (!IsServer) return;
        if (!OwnerAuthoritativeTransform || IsOwner) ApplyTeleport(pos, rot);
        else ApplyTeleportClientRpc(pos, rot);
    }

    [ClientRpc]
    private void ApplyTeleportClientRpc(Vector3 pos, Quaternion rot)
    {
        if (!IsOwner) return;
        ApplyTeleport(pos, rot);
    }

    private void ApplyTeleport(Vector3 pos, Quaternion rot)
    {
        if (cc != null) cc.enabled = false;   // CharacterController resists direct writes
        transform.position = pos;
        transform.rotation = rot;
        if (cc != null && (health == null || !health.IsDead)) cc.enabled = true;
    }
}
