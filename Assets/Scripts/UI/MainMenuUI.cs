// MainMenuUI — the front-end / title screen. Shown whenever we're NOT in a session.
// PLAY starts a quick-match listen-server (the matchmaking queue then fills it with
// bots); JOIN GAME connects to a host by IP; OPTIONS opens the shared options overlay;
// QUIT exits. It also owns a slow-orbiting backdrop camera so the title sits over the
// arena instead of a blank screen (the arena is built by NetBootstrap at boot, but no
// camera exists until a player spawns).
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public class MainMenuUI : MonoBehaviour
{
    private const ushort Port = 7777;

    private string joinAddress = "127.0.0.1";
    private bool joinExpanded;

    private GameObject menuCamGo;
    private float orbitAngle;

    private static bool Connected
    {
        get
        {
            NetworkManager nm = NetworkManager.Singleton;
            return nm != null && (nm.IsClient || nm.IsServer);
        }
    }

    void Update()
    {
        bool connected = Connected;
        GameMenu.MainMenuOpen = !connected;

        if (!connected)
        {
            EnsureMenuCamera(true);

            // Slowly orbit the arena for a live backdrop.
            orbitAngle += Time.unscaledDeltaTime * 5f;
            float rad = orbitAngle * Mathf.Deg2Rad;
            float dist = GameConfig.ArenaRadius * 1.15f;
            menuCamGo.transform.position = new Vector3(Mathf.Cos(rad) * dist, 14f, Mathf.Sin(rad) * dist);
            menuCamGo.transform.LookAt(new Vector3(0f, 2f, 0f));

            // Own the cursor while the title is up (unless options is drawing over us).
            if (!GameMenu.OptionsOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
        else
        {
            EnsureMenuCamera(false); // hand the view to the player's own camera
        }
    }

    void OnGUI()
    {
        if (GameMenu.OptionsOpen) return; // options overlay draws instead
        if (Connected) return;

        MenuStyle.Init();
        MenuStyle.Begin();

        float cx = MenuStyle.VW / 2f;
        GUI.Label(new Rect(cx - 700f, 110f, 1400f, 140f), "MULTIKILL", MenuStyle.Title);
        GUI.Label(new Rect(cx - 700f, 258f, 1400f, 38f), "ARENA FPS — MATCHMADE", MenuStyle.Small);

        const float bw = 520f, bh = 76f, gap = 18f;

        // Player name entry — always visible on the front screen; flows to the lobby.
        GUI.Label(new Rect(cx - bw / 2f, 320f, bw, 28f), "PLAYER NAME", MenuStyle.Small);
        GameSettings.PlayerName = GUI.TextField(new Rect(cx - bw / 2f, 352f, bw, 60f),
            GameSettings.PlayerName, 16, MenuStyle.Field);

        float y = 470f;
        if (!joinExpanded)
        {
            if (Btn(cx - bw / 2f, y, bw, bh, "PLAY  (QUICK MATCH)")) StartQuickMatch();
            y += bh + gap;
            if (Btn(cx - bw / 2f, y, bw, bh, "JOIN GAME")) joinExpanded = true;
            y += bh + gap;
            if (Btn(cx - bw / 2f, y, bw, bh, "OPTIONS")) GameMenu.OptionsOpen = true;
            y += bh + gap;
            if (Btn(cx - bw / 2f, y, bw, bh, "QUIT")) Quit();
        }
        else
        {
            GUI.Label(new Rect(cx - bw / 2f, y - 40f, bw, 32f), "HOST IP ADDRESS", MenuStyle.Small);
            joinAddress = GUI.TextField(new Rect(cx - bw / 2f, y, bw, bh), joinAddress, MenuStyle.Field);
            y += bh + gap;
            if (Btn(cx - bw / 2f, y, bw, bh, "CONNECT")) JoinByIp();
            y += bh + gap;
            if (Btn(cx - bw / 2f, y, bw, bh, "BACK")) joinExpanded = false;
        }

        GUI.Label(new Rect(cx - 300f, MenuStyle.VH - 58f, 600f, 34f), "v0.0.1", MenuStyle.Small);
        MenuStyle.End();
    }

    private static bool Btn(float x, float y, float w, float h, string label)
    {
        return GUI.Button(new Rect(x, y, w, h), label, MenuStyle.Button);
    }

    // ---- connection ----

    private void StartQuickMatch()
    {
        GameSettings.Save(); // persist the chosen name before entering the match
        SetConnectionData("0.0.0.0");
        NetworkManager.Singleton.StartHost();
    }

    private void JoinByIp()
    {
        GameSettings.Save();
        SetConnectionData(string.IsNullOrWhiteSpace(joinAddress) ? "127.0.0.1" : joinAddress.Trim());
        NetworkManager.Singleton.StartClient();
    }

    private static void SetConnectionData(string address)
    {
        UnityTransport utp = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (utp != null) utp.SetConnectionData(address, Port);
    }

    private static void Quit()
    {
        Application.Quit(); // no-op in the editor; exits a real build
    }

    // ---- backdrop camera ----

    private void EnsureMenuCamera(bool active)
    {
        if (active)
        {
            if (menuCamGo == null)
            {
                menuCamGo = new GameObject("MenuCamera");
                Camera cam = menuCamGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.05f;
                cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
                menuCamGo.AddComponent<AudioListener>(); // the only listener until a player spawns
            }
            if (!menuCamGo.activeSelf) menuCamGo.SetActive(true);
        }
        else if (menuCamGo != null && menuCamGo.activeSelf)
        {
            menuCamGo.SetActive(false); // player's camera + AudioListener take over
        }
    }
}
