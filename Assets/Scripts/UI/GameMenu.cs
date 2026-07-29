// GameMenu — a tiny shared coordinator for the front-end/pause/options overlays so
// they don't fight each other, plus MenuStyle: a cached IMGUI theme (dark panels,
// hover buttons, the game font) shared by all three menu screens. The menus are
// IMGUI for the same reason ConnectUI is — zero scene wiring, self-contained, and
// they draw over whatever camera is active (menu backdrop or the live game).
using UnityEngine;

public static class GameMenu
{
    // True while the front-end (title) screen owns the view — i.e. not in a session.
    public static bool MainMenuOpen = true;
    // True while the in-game pause overlay is up (match keeps running — online pause
    // is a LOCAL overlay, it does not freeze the server).
    public static bool PauseOpen;
    // True while the options overlay is up (can sit over either the main or pause menu).
    public static bool OptionsOpen;

    // Freeze local look/move/fire while an in-game overlay is up.
    public static bool BlocksGameplay { get { return PauseOpen || OptionsOpen; } }
}

// Cached IMGUI styling. Call Init() at the top of each OnGUI (cheap after the first
// call) and Begin()/End() to enter a 1920×1080 virtual coordinate space that scales
// to the real screen so the menus look identical at any resolution.
public static class MenuStyle
{
    public const float VW = 1920f;
    public const float VH = 1080f;

    public static GUIStyle Title, Heading, Button, Label, Value, Small, Field;
    private static Texture2D panelTex, btnTex, btnHoverTex, dimTex;
    private static bool ready;

    public static Texture2D PanelTex { get { return panelTex; } }
    public static Texture2D DimTex { get { return dimTex; } }

    public static void Init()
    {
        if (ready) return;
        Font font = UIFactory.GetFont();

        panelTex = Solid(new Color(0.07f, 0.08f, 0.11f, 0.97f));
        btnTex = Solid(new Color(0.15f, 0.16f, 0.22f, 1f));
        btnHoverTex = Solid(new Color(0.24f, 0.42f, 0.72f, 1f));
        dimTex = Solid(new Color(0f, 0f, 0f, 0.65f));

        Title = new GUIStyle { font = font, fontSize = 96, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        Title.normal.textColor = new Color(1f, 0.85f, 0.3f);

        Heading = new GUIStyle { font = font, fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        Heading.normal.textColor = Color.white;

        Button = new GUIStyle { font = font, fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        Button.normal.background = btnTex; Button.normal.textColor = new Color(0.9f, 0.92f, 0.97f);
        Button.hover.background = btnHoverTex; Button.hover.textColor = Color.white;
        Button.active.background = btnHoverTex; Button.active.textColor = Color.white;
        Button.focused.background = btnTex; Button.focused.textColor = Color.white;

        Label = new GUIStyle { font = font, fontSize = 26, alignment = TextAnchor.MiddleLeft };
        Label.normal.textColor = new Color(0.82f, 0.86f, 0.94f);

        Value = new GUIStyle { font = font, fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        Value.normal.textColor = Color.white;

        Small = new GUIStyle { font = font, fontSize = 20, alignment = TextAnchor.MiddleCenter };
        Small.normal.textColor = new Color(0.6f, 0.65f, 0.75f);

        Field = new GUIStyle { font = font, fontSize = 26, alignment = TextAnchor.MiddleLeft };
        Field.normal.background = btnTex; Field.normal.textColor = Color.white;
        Field.focused.background = btnTex; Field.focused.textColor = Color.white;
        Field.hover.background = btnTex; Field.hover.textColor = Color.white;
        Field.padding = new RectOffset(16, 16, 0, 0);

        ready = true;
    }

    // Enter virtual 1920×1080 space (letterbox-free uniform scale by height).
    public static void Begin()
    {
        float scale = Screen.height / VH;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
    }

    public static void End()
    {
        GUI.matrix = Matrix4x4.identity;
    }

    // Full-screen dim behind a menu, drawn in virtual space (covers the real screen
    // regardless of aspect because we over-size it).
    public static void DrawDim()
    {
        GUI.DrawTexture(new Rect(-VW, -VH, VW * 3f, VH * 3f), dimTex);
    }

    public static void DrawPanel(Rect r)
    {
        GUI.DrawTexture(r, panelTex);
    }

    private static Texture2D Solid(Color c)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
