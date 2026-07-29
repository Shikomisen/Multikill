// HUDController — timer, multikill counter, class/stacks, ammo or heat,
// health bar, crosshair. Polls state each frame; nothing to wire up.
using UnityEngine;
using UnityEngine.UI;

public class HUDController : MonoBehaviour
{
    public static HUDController Instance { get; private set; }

    private Canvas canvas;
    private Text timerText;
    private Text streakText;
    private Text buffText;
    private Text classText;
    private Text ammoText;
    private Text respawnText;
    private Text healthText;
    private Image healthFill;
    private RectTransform healthFillRt;

    // Feedback effects
    private Image damageFlash;   // red full-screen tint when the player is hit
    private Image healFlash;     // green full-screen tint when the player heals
    private Image lowHealthVignette; // pulsing red edge vignette while critically low
    private Image[] hitMarkerParts;
    private float dmgLevel, healLevel, hitLevel; // 0..1, decay each frame
    private AudioSource sfx;
    private AudioClip hitClip;

    // Local-player audio state (spawn detection + heartbeat pacing)
    private bool wasDeadLocal = true;   // starts dead so the first spawn plays a cue
    private float lowHpBeatTimer;

    private const float FlashDecay = 0.5f;  // seconds for a screen flash to fade
    private const float HitDecay = 0.25f;   // seconds for the hit marker to fade
    private const float LowHealthPct = 0.3f;   // fraction of max HP that triggers the warning
    private const float LowHealthBeat = 0.85f; // seconds between heartbeats

    void Awake()
    {
        Instance = this;
        canvas = UIFactory.CreateCanvas("MultikillHUD", 10);

        // Full-screen flashes first, so they render BEHIND all the readouts
        damageFlash = UIFactory.CreateImage(canvas.transform, "DamageFlash",
            Vector2.zero, Vector2.one, new Color(0.8f, 0.05f, 0.05f, 0f));
        damageFlash.raycastTarget = false;
        healFlash = UIFactory.CreateImage(canvas.transform, "HealFlash",
            Vector2.zero, Vector2.one, new Color(0.15f, 0.85f, 0.3f, 0f));
        healFlash.raycastTarget = false;

        // Low-health vignette: a radial texture (clear center, red edges) that pulses.
        lowHealthVignette = UIFactory.CreateImage(canvas.transform, "LowHealthVignette",
            Vector2.zero, Vector2.one, new Color(0.85f, 0.05f, 0.05f, 0f));
        lowHealthVignette.raycastTarget = false;
        lowHealthVignette.sprite = BuildVignetteSprite();

        timerText = UIFactory.CreateText(canvas.transform, "Timer",
            new Vector2(0.3f, 0.93f), new Vector2(0.7f, 0.99f), 40, TextAnchor.MiddleCenter);
        streakText = UIFactory.CreateText(canvas.transform, "Streak",
            new Vector2(0.3f, 0.87f), new Vector2(0.7f, 0.92f), 32, TextAnchor.MiddleCenter);
        buffText = UIFactory.CreateText(canvas.transform, "Buffs",
            new Vector2(0.15f, 0.835f), new Vector2(0.85f, 0.87f), 18, TextAnchor.MiddleCenter);
        buffText.color = new Color(0.7f, 0.85f, 1f);
        classText = UIFactory.CreateText(canvas.transform, "Class",
            new Vector2(0.02f, 0.02f), new Vector2(0.3f, 0.07f), 26, TextAnchor.MiddleLeft);
        ammoText = UIFactory.CreateText(canvas.transform, "Ammo",
            new Vector2(0.7f, 0.02f), new Vector2(0.98f, 0.07f), 26, TextAnchor.MiddleRight);
        respawnText = UIFactory.CreateText(canvas.transform, "Respawn",
            new Vector2(0.3f, 0.45f), new Vector2(0.7f, 0.55f), 40, TextAnchor.MiddleCenter);

        Image barBg = UIFactory.CreateImage(canvas.transform, "HealthBg",
            new Vector2(0.38f, 0.085f), new Vector2(0.62f, 0.105f), new Color(0.1f, 0.1f, 0.1f, 0.8f));
        healthFill = UIFactory.CreateImage(barBg.transform, "HealthFill",
            Vector2.zero, Vector2.one, new Color(0.35f, 0.85f, 0.45f));
        healthFillRt = healthFill.rectTransform;

        // HP readout (e.g. 75 / 150) centered over the bar
        healthText = UIFactory.CreateText(canvas.transform, "HealthText",
            new Vector2(0.38f, 0.075f), new Vector2(0.62f, 0.11f), 18, TextAnchor.MiddleCenter);
        healthText.raycastTarget = false;

        Image crosshair = UIFactory.CreateImage(canvas.transform, "Crosshair",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(1f, 0.92f, 0.2f)); // yellow dot
        crosshair.rectTransform.sizeDelta = new Vector2(5f, 5f);
        crosshair.raycastTarget = false;

        BuildHitMarker();

        // Hit marker SFX (2D so it plays at full volume regardless of position)
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
        hitClip = Resources.Load<AudioClip>("Voicy_Hitmarker Sound");
        if (hitClip == null)
            Debug.LogWarning("[Multikill] Hit marker clip not found at Resources/Voicy_Hitmarker Sound");
    }

    // Four diagonal ticks around the center forming a classic hit marker.
    private void BuildHitMarker()
    {
        Vector2[] offsets = { new Vector2(8, 8), new Vector2(-8, 8), new Vector2(8, -8), new Vector2(-8, -8) };
        float[] angles = { 45f, -45f, -45f, 45f };
        hitMarkerParts = new Image[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            Image tick = UIFactory.CreateImage(canvas.transform, "HitMarker" + i,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(1f, 1f, 1f, 0f));
            RectTransform rt = tick.rectTransform;
            rt.sizeDelta = new Vector2(12f, 3f);
            rt.anchoredPosition = offsets[i];
            rt.localEulerAngles = new Vector3(0f, 0f, angles[i]);
            tick.raycastTarget = false;
            hitMarkerParts[i] = tick;
        }
    }

    // A radial vignette sprite: transparent in the middle, opaque toward the edges, so
    // the low-health warning reads as a red border rather than a full-screen wash.
    private static Sprite BuildVignetteSprite()
    {
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxD = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / maxD; // 0 center .. ~1.4 corner
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.55f) / 0.45f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    public void SetVisible(bool visible)
    {
        canvas.enabled = visible;
    }

    void OnEnable()
    {
        Health.AnyDamaged += OnAnyDamaged;
        Health.AnyHealed += OnAnyHealed;
        Health.AnyDied += OnAnyDied;
        CombatDirector.Hit += OnHit;
    }

    void OnDisable()
    {
        Health.AnyDamaged -= OnAnyDamaged;
        Health.AnyHealed -= OnAnyHealed;
        Health.AnyDied -= OnAnyDied;
        CombatDirector.Hit -= OnHit;
    }

    // Kill/death cues for the local player. AnyDied is mirrored to clients, so this
    // fires on the right peer: the killer hears a kill chime, the victim a death womp.
    private void OnAnyDied(Combatant victim, Combatant killer)
    {
        if (victim != null && victim.IsLocalPlayer)
            sfx.PlayOneShot(ProceduralSfx.Death);
        else if (killer != null && killer.IsLocalPlayer && killer != victim)
            sfx.PlayOneShot(ProceduralSfx.Kill);
    }

    private void OnAnyDamaged(Combatant c, float amount)
    {
        if (c != null && c.IsLocalPlayer) dmgLevel = 1f; // red flash on the local player
    }

    private void OnAnyHealed(Combatant c, float amount)
    {
        if (c != null && c.IsLocalPlayer) healLevel = 1f; // green flash on the local player
    }

    private void OnHit(Combatant shooter, Combatant target, bool headshot)
    {
        if (shooter == null || !shooter.IsLocalPlayer) return;
        hitLevel = 1f;
        // Headshots get a distinct bright ding; body hits use the recorded marker clip.
        AudioClip clip = headshot ? ProceduralSfx.Headshot : hitClip;
        if (clip != null) sfx.PlayOneShot(clip);
    }

    // Fade the feedback effects every frame, independent of the polling below.
    private void UpdateEffects()
    {
        float dt = Time.deltaTime;
        dmgLevel = Mathf.Max(0f, dmgLevel - dt / FlashDecay);
        healLevel = Mathf.Max(0f, healLevel - dt / FlashDecay);
        hitLevel = Mathf.Max(0f, hitLevel - dt / HitDecay);

        damageFlash.color = new Color(0.8f, 0.05f, 0.05f, dmgLevel * 0.45f);
        healFlash.color = new Color(0.15f, 0.85f, 0.3f, healLevel * 0.35f);

        Color hc = new Color(1f, 1f, 1f, hitLevel);
        for (int i = 0; i < hitMarkerParts.Length; i++)
            hitMarkerParts[i].color = hc;
    }

    void Update()
    {
        // Hide the whole HUD (crosshair, bars, timer) at the main menu and while a
        // pause/options overlay is up — it should only show during live play.
        PlayerController pc = PlayerController.Instance;
        bool replaying = RoundManager.Instance != null && RoundManager.Instance.State == RoundState.Replay;
        bool inGame = pc != null && !GameMenu.BlocksGameplay && !replaying;
        canvas.enabled = inGame;
        if (!inGame) return;

        UpdateEffects();

        RoundManager rm = RoundManager.Instance;
        if (rm == null) return;
        Combatant c = pc.GetComponent<Combatant>();
        if (c == null) return;

        int m = Mathf.FloorToInt(rm.TimeLeft / 60f);
        int s = Mathf.FloorToInt(rm.TimeLeft % 60f);
        timerText.text = rm.State.ToString().ToUpper() + "   " + m + ":" + s.ToString("00");

        streakText.text = "MULTIKILL  " + c.Streak;
        streakText.color = c.Streak >= GameConfig.BountyThreshold
            ? new Color(1f, 0.67f, 0.16f) : Color.white;

        // Class buff milestones beside the streak, e.g. "5k: DMG 1.4x   10k: DMG 1.8x"
        ClassDef cd = c.ClassDef;
        buffText.text = "5k: " + ClassConfig.BuffSummary(cd, 5)
            + "     10k: " + ClassConfig.BuffSummary(cd, 10);

        classText.text = c.ClassDef.displayName + "   +" + c.Stacks;

        if (c.Weapon != null)
        {
            if (c.Weapon.overheat)
            {
                int pct = Mathf.RoundToInt(c.CurrentHeat * 100f);
                ammoText.text = c.IsOverheated
                    ? c.Weapon.displayName + "  OVERHEATED"
                    : c.Weapon.displayName + "  HEAT " + pct + "%";
                ammoText.color = c.IsOverheated ? new Color(1f, 0.3f, 0.25f) : Color.white;
            }
            else
            {
                ammoText.text = c.IsReloading
                    ? c.Weapon.displayName + "  RELOADING..."
                    : c.Weapon.displayName + "  " + c.Ammo + " / " + c.Weapon.magSize;
                ammoText.color = Color.white;
            }
        }

        float hpPct = c.Health.Max > 0f ? Mathf.Clamp01(c.Health.Current / c.Health.Max) : 0f;
        healthFillRt.anchorMax = new Vector2(hpPct, 1f);
        healthFill.color = hpPct > 0.5f ? new Color(0.35f, 0.85f, 0.45f)
            : hpPct > 0.25f ? new Color(0.95f, 0.8f, 0.25f)
            : new Color(0.95f, 0.3f, 0.25f);
        healthText.text = Mathf.CeilToInt(c.Health.Current) + " / " + Mathf.CeilToInt(c.Health.Max);

        respawnText.text = (c.Health.IsDead && rm.State == RoundState.Active)
            ? "RESPAWNING..." : "";

        UpdateLifeCues(c, hpPct);
    }

    // Spawn cue (on the dead→alive transition) and the low-health warning (pulsing
    // vignette + heartbeat) — all driven from the local player's replicated state.
    private void UpdateLifeCues(Combatant c, float hpPct)
    {
        bool dead = c.Health.IsDead;
        if (wasDeadLocal && !dead) sfx.PlayOneShot(ProceduralSfx.Spawn);
        wasDeadLocal = dead;

        bool low = !dead && hpPct > 0f && hpPct < LowHealthPct;
        if (low)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f); // 0..1
            lowHealthVignette.color = new Color(0.85f, 0.05f, 0.05f, 0.15f + pulse * 0.35f);

            lowHpBeatTimer -= Time.deltaTime;
            if (lowHpBeatTimer <= 0f)
            {
                sfx.PlayOneShot(ProceduralSfx.LowHealth);
                lowHpBeatTimer = LowHealthBeat;
            }
        }
        else
        {
            lowHealthVignette.color = new Color(0.85f, 0.05f, 0.05f, 0f);
            lowHpBeatTimer = 0f; // beat immediately next time HP drops low
        }
    }
}
