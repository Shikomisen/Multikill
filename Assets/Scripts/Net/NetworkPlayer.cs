// NetworkPlayer — a connected human. The server tags it human and names it; the
// OWNER gets the first-person camera + input (and becomes PlayerController.Instance
// on its own machine). Everyone else sees a body with a floating name tag so
// opponents are identifiable. Attach to the NetPlayer prefab (the Default Player
// Prefab), which also carries NetworkObject + Combatant + Health + ClientNetworkTransform.
using UnityEngine;

public class NetworkPlayer : NetActor
{
    protected override Color BodyColor { get { return new Color(0.4f, 0.7f, 1f); } }
    protected override bool OwnerAuthoritativeTransform { get { return true; } }

    private TextMesh nameTag;

    protected override void OnActorSpawned()
    {
        if (IsServer)
        {
            combatant.IsHuman = true;
            combatant.DisplayName = "Player " + OwnerClientId;
        }

        if (IsOwner)
        {
            // First-person camera + audio + input live only on the local player.
            GameObject camGo = new GameObject("PlayerCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            camGo.AddComponent<AudioListener>();

            gameObject.AddComponent<PlayerController>();
            gameObject.AddComponent<PlayerWeaponInput>();

            // Send the name chosen on the main menu; the server overwrites its default
            // "Player N" with it, and it replicates to everyone (name tags, scoreboard).
            combatant.RequestName(GameSettings.SanitizedName());
        }
        else
        {
            // Remote player: name tag (text refreshed in Update once the name syncs).
            Bootstrap.BuildNameTag(gameObject, combatant.DisplayName);
            Transform t = transform.Find("NameTag");
            if (t != null) nameTag = t.GetComponent<TextMesh>();
        }
    }

    protected override void Update()
    {
        base.Update();
        if (nameTag != null) nameTag.text = combatant.DisplayName;
    }
}
