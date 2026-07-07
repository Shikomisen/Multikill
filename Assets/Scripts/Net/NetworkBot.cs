// NetworkBot — an AI filler combatant. Server-owned and server-authoritative:
// BotController runs only on the server, and the stock NetworkTransform replicates
// the result to clients. Attach to the NetBot prefab (NetworkObject + Combatant +
// Health + NetworkTransform). RoundManager spawns these and assigns the name.
using UnityEngine;

public class NetworkBot : NetActor
{
    protected override Color BodyColor { get { return new Color(0.85f, 0.4f, 0.35f); } }
    protected override bool OwnerAuthoritativeTransform { get { return false; } } // server-auth

    private TextMesh nameTag;

    protected override void OnActorSpawned()
    {
        Bootstrap.BuildNameTag(gameObject, combatant.DisplayName);
        Transform t = transform.Find("NameTag");
        if (t != null) nameTag = t.GetComponent<TextMesh>();

        if (IsServer)
        {
            combatant.IsHuman = false;
            gameObject.AddComponent<BotController>(); // AI runs on the server only
        }
    }

    protected override void Update()
    {
        base.Update();
        if (nameTag != null) nameTag.text = combatant.DisplayName;
    }
}
