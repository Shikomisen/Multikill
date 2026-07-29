// GameSettings — the single store for player-tunable options, persisted to
// PlayerPrefs and applied to the running game. Loaded once at boot (NetBootstrap)
// and mutated by OptionsUI. Gameplay reads the live fields directly (PlayerController
// reads MouseSensitivity / InvertY / Fov each frame), so a change takes effect
// immediately without any event plumbing.
using UnityEngine;

public static class GameSettings
{
    // ---- live values (defaults chosen to match the old hard-coded behaviour) ----
    public static string PlayerName = "Player";   // shown to others; flows to the lobby
    public static float MasterVolume = 0.8f;      // 0..1  -> AudioListener.volume
    public static float MouseSensitivity = 2.2f;  // look multiplier (old constant was 2.2)
    public static bool InvertY = false;
    public static float Fov = 90f;                // vertical FOV, degrees
    public static bool Fullscreen = true;
    public static bool VSync = true;
    public static int ResolutionIndex = -1;       // index into Resolutions; -1 = leave native

    // Distinct display resolutions, widest→narrowest, cached once (Screen.resolutions
    // repeats entries per refresh rate). Empty-safe.
    private static Resolution[] resolutions;
    public static Resolution[] Resolutions
    {
        get
        {
            if (resolutions == null) BuildResolutionList();
            return resolutions;
        }
    }

    private const string P = "mk_";

    public static void Load()
    {
        PlayerName = PlayerPrefs.GetString(P + "name", PlayerName);
        MasterVolume = PlayerPrefs.GetFloat(P + "vol", MasterVolume);
        MouseSensitivity = PlayerPrefs.GetFloat(P + "sens", MouseSensitivity);
        InvertY = PlayerPrefs.GetInt(P + "invy", InvertY ? 1 : 0) == 1;
        Fov = PlayerPrefs.GetFloat(P + "fov", Fov);
        Fullscreen = PlayerPrefs.GetInt(P + "fs", Fullscreen ? 1 : 0) == 1;
        VSync = PlayerPrefs.GetInt(P + "vsync", VSync ? 1 : 0) == 1;
        ResolutionIndex = PlayerPrefs.GetInt(P + "res", ResolutionIndex);
        Apply();
    }

    public static void Save()
    {
        PlayerPrefs.SetString(P + "name", PlayerName);
        PlayerPrefs.SetFloat(P + "vol", MasterVolume);
        PlayerPrefs.SetFloat(P + "sens", MouseSensitivity);
        PlayerPrefs.SetInt(P + "invy", InvertY ? 1 : 0);
        PlayerPrefs.SetFloat(P + "fov", Fov);
        PlayerPrefs.SetInt(P + "fs", Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt(P + "vsync", VSync ? 1 : 0);
        PlayerPrefs.SetInt(P + "res", ResolutionIndex);
        PlayerPrefs.Save();
    }

    // Push the values that own real engine state (audio, vsync, window). FOV and look
    // settings are read live by PlayerController, so they need no push here beyond a
    // camera nudge for the active local player.
    public static void Apply()
    {
        AudioListener.volume = Mathf.Clamp01(MasterVolume);
        QualitySettings.vSyncCount = VSync ? 1 : 0;

        FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Resolution[] res = Resolutions;
        if (ResolutionIndex >= 0 && ResolutionIndex < res.Length)
        {
            Resolution r = res[ResolutionIndex];
            Screen.SetResolution(r.width, r.height, mode);
        }
        else if (Screen.fullScreenMode != mode)
        {
            Screen.fullScreenMode = mode;
        }

        if (PlayerController.Instance != null) PlayerController.Instance.ApplyFov();
    }

    private static void BuildResolutionList()
    {
        var list = new System.Collections.Generic.List<Resolution>();
        var seen = new System.Collections.Generic.HashSet<long>();
        foreach (Resolution r in Screen.resolutions)
        {
            long key = ((long)r.width << 20) | (uint)r.height; // dedupe on w×h, ignore refresh rate
            if (seen.Add(key)) list.Add(r);
        }
        if (list.Count == 0) list.Add(Screen.currentResolution); // editor / headless fallback
        list.Sort((a, b) => a.width != b.width ? b.width.CompareTo(a.width) : b.height.CompareTo(a.height));
        resolutions = list.ToArray();
    }

    // A safe display name: trimmed, non-empty, and short enough to fit the networked
    // FixedString32Bytes (≤29 UTF-8 bytes; we cap at 28 for headroom).
    public static string SanitizedName()
    {
        string n = (PlayerName ?? "").Trim();
        if (n.Length == 0) n = "Player";
        while (System.Text.Encoding.UTF8.GetByteCount(n) > 28 && n.Length > 0)
            n = n.Substring(0, n.Length - 1);
        return n;
    }

    // Current resolution as a display string, or "Native" when not overriding.
    public static string ResolutionLabel()
    {
        Resolution[] res = Resolutions;
        if (ResolutionIndex < 0 || ResolutionIndex >= res.Length) return "Native";
        Resolution r = res[ResolutionIndex];
        return r.width + " × " + r.height;
    }
}
