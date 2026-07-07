// ClientNetworkTransform — owner-authoritative transform sync for the local
// player, so first-person movement stays responsive (the owner writes its own
// position/rotation and it replicates to everyone else). Bots use the stock
// server-authoritative NetworkTransform instead, since the server owns them.
//
// This is the interim movement model for the Phase 1 slice. Full client
// prediction + reconciliation + hitscan lag-compensation is Phase 1b; until then
// remote players may rubber-band under real latency (fine on localhost).
using Unity.Netcode.Components;
using UnityEngine;

namespace Multikill.Net
{
    [DisallowMultipleComponent]
    public class ClientNetworkTransform : NetworkTransform
    {
        // Return false => authority is the OWNER, not the server.
        protected override bool OnIsServerAuthoritative()
        {
            return false;
        }
    }
}
