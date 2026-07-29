// OptionsUI — the shared settings overlay, opened from the main menu OR the pause
// menu (it just draws whenever GameMenu.OptionsOpen is set). Each setting is a
// "< value >" stepper row — no sliders/toggles to wire up, uniform and robust.
// Changes apply live; BACK (or ESC) saves to PlayerPrefs. Because it can sit over the
// pause menu, closing it simply falls back to whatever was underneath.
using UnityEngine;

public class OptionsUI : MonoBehaviour
{
    void Update()
    {
        if (GameMenu.OptionsOpen && Input.GetKeyDown(KeyCode.Escape))
            Close();
    }

    void OnGUI()
    {
        if (!GameMenu.OptionsOpen) return;

        MenuStyle.Init();
        MenuStyle.Begin();
        MenuStyle.DrawDim();

        float cx = MenuStyle.VW / 2f;
        const float pw = 980f, ph = 780f;
        Rect panel = new Rect(cx - pw / 2f, (MenuStyle.VH - ph) / 2f, pw, ph);
        MenuStyle.DrawPanel(panel);
        GUI.Label(new Rect(panel.x, panel.y + 26f, pw, 60f), "OPTIONS", MenuStyle.Heading);

        const float rowH = 66f, gap = 10f;
        float y = panel.y + 130f;

        int d = Row(cx, y, "Master Volume", Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%");
        if (d != 0) { GameSettings.MasterVolume = Mathf.Clamp01(GameSettings.MasterVolume + d * 0.05f); GameSettings.Apply(); }
        y += rowH + gap;

        d = Row(cx, y, "Mouse Sensitivity", GameSettings.MouseSensitivity.ToString("0.00"));
        if (d != 0) GameSettings.MouseSensitivity = Mathf.Clamp(GameSettings.MouseSensitivity + d * 0.25f, 0.25f, 8f);
        y += rowH + gap;

        d = Row(cx, y, "Invert Look Y", GameSettings.InvertY ? "ON" : "OFF");
        if (d != 0) GameSettings.InvertY = !GameSettings.InvertY;
        y += rowH + gap;

        d = Row(cx, y, "Field of View", Mathf.RoundToInt(GameSettings.Fov).ToString());
        if (d != 0) { GameSettings.Fov = Mathf.Clamp(GameSettings.Fov + d * 5f, 60f, 110f); GameSettings.Apply(); }
        y += rowH + gap;

        d = Row(cx, y, "Fullscreen", GameSettings.Fullscreen ? "ON" : "OFF");
        if (d != 0) { GameSettings.Fullscreen = !GameSettings.Fullscreen; GameSettings.Apply(); }
        y += rowH + gap;

        d = Row(cx, y, "V-Sync", GameSettings.VSync ? "ON" : "OFF");
        if (d != 0) { GameSettings.VSync = !GameSettings.VSync; GameSettings.Apply(); }
        y += rowH + gap;

        Resolution[] res = GameSettings.Resolutions;
        if (res.Length > 1)
        {
            d = Row(cx, y, "Resolution", GameSettings.ResolutionLabel());
            if (d != 0)
            {
                int idx = GameSettings.ResolutionIndex < 0 ? NearestResolutionIndex() : GameSettings.ResolutionIndex;
                GameSettings.ResolutionIndex = Mathf.Clamp(idx + d, 0, res.Length - 1);
                GameSettings.Apply();
            }
            y += rowH + gap;
        }

        const float bw = 360f, bh = 72f;
        if (GUI.Button(new Rect(cx - bw / 2f, panel.y + ph - bh - 34f, bw, bh), "BACK", MenuStyle.Button))
            Close();

        MenuStyle.End();
    }

    // One "label ....... < value >" row. Returns -1 / 0 / +1 from the arrow buttons.
    private static int Row(float cx, float y, string label, string value)
    {
        const float rowH = 66f;
        GUI.Label(new Rect(cx - 440f, y, 400f, rowH), label, MenuStyle.Label);
        GUI.Label(new Rect(cx + 80f, y, 220f, rowH), value, MenuStyle.Value);

        int d = 0;
        if (GUI.Button(new Rect(cx + 20f, y + 8f, 52f, rowH - 16f), "<", MenuStyle.Button)) d = -1;
        if (GUI.Button(new Rect(cx + 308f, y + 8f, 52f, rowH - 16f), ">", MenuStyle.Button)) d = 1;
        return d;
    }

    private static int NearestResolutionIndex()
    {
        Resolution[] res = GameSettings.Resolutions;
        for (int i = 0; i < res.Length; i++)
            if (res[i].width == Screen.width && res[i].height == Screen.height) return i;
        return 0;
    }

    private static void Close()
    {
        GameSettings.Save();
        GameMenu.OptionsOpen = false;
    }
}
