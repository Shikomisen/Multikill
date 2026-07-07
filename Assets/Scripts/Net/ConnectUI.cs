// ConnectUI — the start menu. Host starts a listen-server (you play + others
// join); Join connects to a host by IP. Deliberately IMGUI so it needs zero
// scene wiring and disappears once a session is live. Transport is Unity
// Transport for now; the Steam transport swaps in behind this later without
// touching this screen.
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Multikill.Net
{
    public class ConnectUI : MonoBehaviour
    {
        private string joinAddress = "127.0.0.1";
        private const ushort Port = 7777;

        void OnGUI()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            // Once we're connected/hosting, this menu is done.
            if (nm.IsClient || nm.IsServer) return;

            const float w = 300f, h = 190f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUILayout.BeginArea(new Rect(x, y, w, h), GUI.skin.box);
            GUILayout.Label("MULTIKILL — ONLINE (Phase 1)");
            GUILayout.Space(6f);

            if (GUILayout.Button("HOST  (play + let others join)", GUILayout.Height(36f)))
            {
                SetPort(Port, "0.0.0.0");
                nm.StartHost();
            }

            GUILayout.Space(10f);
            GUILayout.Label("Join a host by IP:");
            joinAddress = GUILayout.TextField(joinAddress);
            if (GUILayout.Button("JOIN", GUILayout.Height(30f)))
            {
                SetPort(Port, joinAddress);
                nm.StartClient();
            }

            GUILayout.EndArea();
        }

        private static void SetPort(ushort port, string address)
        {
            UnityTransport utp = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (utp != null) utp.SetConnectionData(address, port);
        }
    }
}
