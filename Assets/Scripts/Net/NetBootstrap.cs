// NetBootstrap — the per-peer entry point, replacing the old single-player
// Bootstrap.Init. Runs on every peer (host and clients) after scene load and
// builds only the things that are safe/needed locally: the deterministic arena,
// the client-side UI/FX systems, the health packs, and the Host/Join menu.
//
// It does NOT build players or bots — those are networked objects the SERVER
// spawns (players auto-spawn per connection via NGO's Default Player Prefab; bots
// are spawned by RoundManager). Authoritative round flow lives on the in-scene
// "NetGame" NetworkObject (RoundManager), which only does work on the server.
using UnityEngine;

namespace Multikill.Net
{
    public static class NetBootstrap
    {
        private static bool initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (initialized) return;
            initialized = true;

            Bootstrap.DisableSceneCameras();
            Bootstrap.BuildArena();
            Bootstrap.BuildHealthPacks();

            // Client-side UI + FX systems (pure MonoBehaviours, one per peer). The
            // authoritative RoundManager is the in-scene NetGame object, not here.
            GameObject systems = new GameObject("MultikillSystems");
            systems.AddComponent<HUDController>();
            systems.AddComponent<AnnouncerUI>();
            systems.AddComponent<ClassSelectUI>();
            systems.AddComponent<ScoreboardUI>();
            systems.AddComponent<LeaderOutline>();
            systems.AddComponent<ConnectUI>();
            systems.AddComponent<LagCompensation>(); // records history on the server

            Bootstrap.EnsureEventSystem();

            Random.InitState(System.Environment.TickCount);
            Debug.Log("[Multikill] NetBootstrap ready — click HOST or JOIN.");
        }
    }
}
