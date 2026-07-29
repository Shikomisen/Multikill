// PauseMenuUI — the in-game ESC overlay. Because this is an online game the pause is
// a LOCAL overlay only: the match keeps running on the server, your avatar just stands
// still (PlayerController freezes look/move while GameMenu.BlocksGameplay). RESUME
// closes it, OPTIONS opens the shared overlay, LEAVE TO MENU shuts the session down and
// returns to the title screen, QUIT exits.
using Unity.Netcode;
using UnityEngine;

public class PauseMenuUI : MonoBehaviour
{
    private static bool InGame
    {
        get
        {
            NetworkManager nm = NetworkManager.Singleton;
            return nm != null && (nm.IsClient || nm.IsServer) && PlayerController.Instance != null;
        }
    }

    void Update()
    {
        if (!InGame)
        {
            GameMenu.PauseOpen = false; // never leave the overlay up outside a session
            return;
        }
        if (GameMenu.OptionsOpen) return; // options owns ESC while it's open

        if (Input.GetKeyDown(KeyCode.Escape))
            GameMenu.PauseOpen = !GameMenu.PauseOpen;
    }

    void OnGUI()
    {
        if (!GameMenu.PauseOpen || GameMenu.OptionsOpen) return;

        MenuStyle.Init();
        MenuStyle.Begin();
        MenuStyle.DrawDim();

        float cx = MenuStyle.VW / 2f;
        GUI.Label(new Rect(cx - 500f, 210f, 1000f, 80f), "PAUSED", MenuStyle.Heading);

        const float bw = 480f, bh = 78f, gap = 20f;
        float y = 360f;

        if (Btn(cx - bw / 2f, y, bw, bh, "RESUME")) GameMenu.PauseOpen = false;
        y += bh + gap;
        if (Btn(cx - bw / 2f, y, bw, bh, "OPTIONS")) GameMenu.OptionsOpen = true;
        y += bh + gap;
        if (Btn(cx - bw / 2f, y, bw, bh, "LEAVE TO MENU")) Leave();
        y += bh + gap;
        if (Btn(cx - bw / 2f, y, bw, bh, "QUIT")) Quit();

        GUI.Label(new Rect(cx - 500f, y + bh + 24f, 1000f, 34f),
            "The match keeps running while you're paused.", MenuStyle.Small);

        MenuStyle.End();
    }

    private static bool Btn(float x, float y, float w, float h, string label)
    {
        return GUI.Button(new Rect(x, y, w, h), label, MenuStyle.Button);
    }

    private static void Leave()
    {
        GameMenu.PauseOpen = false;
        GameMenu.OptionsOpen = false;
        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer))
            NetworkManager.Singleton.Shutdown(); // -> not connected -> MainMenuUI shows again
    }

    private static void Quit()
    {
        Application.Quit(); // no-op in the editor; exits a real build
    }
}
