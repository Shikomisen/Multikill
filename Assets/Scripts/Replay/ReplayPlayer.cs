// ReplayPlayer — the crown jewel. Plays the best-streak clip through the streak
// owner's OWN EYES (first-person POV): 3x through dead time, 0.4x slow-mo with a
// white flash + escalating announcer callout on every kill, so a flick headshot reads
// as epic. Runs on every peer from the server-broadcast clip; the server-driven Replay
// state keeps it synced and unskippable. Presentation follows the dev guide (phase-name
// title, earned-heat glow, center kept clear, callouts ≤1.2s).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ReplayPlayer : MonoBehaviour
{
    public static ReplayPlayer Instance { get; private set; }

    private bool playing;
    private ReplayClip clip;
    private Dictionary<int, ReplaySample>[] frameDicts;
    private Dictionary<int, Transform> ghosts;
    private Transform ghostRoot;
    private Camera replayCam;
    private GameObject playerCamGo;
    private Canvas overlay;
    private Text speedText;
    private Image flash;
    private Image heatVignette; // ember edge-glow that scales with the streak (Law of Color)
    private float vt;          // virtual (recording) time
    private float elapsedReal;
    private int frameIdx;
    private int killPtr;
    private Vector3 lastOwnerPos;
    private float lastOwnerYaw;
    private float lastOwnerPitch;
    private float heat;        // streak / 20, clamped
    private readonly List<Renderer> hiddenLive = new List<Renderer>(); // live bodies hidden during replay
    private Action onDone;

    // Fancy killing-bullet tracers (one per kill), driven by recording-time so they
    // crawl toward the target during the slow-mo around each kill.
    private class Bullet
    {
        public ReplayKillShot shot;
        public GameObject go;
        public LineRenderer line;
        public Transform core;
        public Renderer coreRenderer;
    }
    private readonly List<Bullet> bullets = new List<Bullet>();
    private Transform bulletRoot;
    private Material bulletMat;

    void Awake() { Instance = this; }

    public void Play(ReplayClip newClip, Action doneCallback)
    {
        if (playing || newClip == null || newClip.frames.Count < 2)
        {
            if (doneCallback != null) doneCallback();
            return;
        }
        clip = newClip;
        onDone = doneCallback;

        // Pre-index samples per frame for O(1) lookup during playback
        frameDicts = new Dictionary<int, ReplaySample>[clip.frames.Count];
        for (int i = 0; i < clip.frames.Count; i++)
        {
            Dictionary<int, ReplaySample> d = new Dictionary<int, ReplaySample>();
            foreach (ReplaySample s in clip.frames[i].samples)
                d[s.id] = s;
            frameDicts[i] = d;
        }

        // Take over rendering
        if (HUDController.Instance != null) HUDController.Instance.SetVisible(false);
        PlayerController pc = PlayerController.Instance;
        if (pc != null && pc.Cam != null)
        {
            playerCamGo = pc.Cam.gameObject;
            playerCamGo.SetActive(false);
        }

        GameObject camGo = new GameObject("ReplayCamera");
        camGo.tag = "MainCamera";
        replayCam = camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();

        // Hide the live (now frozen) combatant bodies so only the replay ghosts show.
        hiddenLive.Clear();
        foreach (Combatant c in Combatant.All)
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
                if (r != null && r.enabled) { r.enabled = false; hiddenLive.Add(r); }

        BuildGhosts();
        BuildBullets();
        BuildOverlay();

        vt = 0f;
        elapsedReal = 0f;
        frameIdx = 0;
        killPtr = 0;
        lastOwnerPos = Vector3.up * 5f;
        lastOwnerYaw = 0f;
        lastOwnerPitch = 0f;
        heat = Mathf.Clamp01(clip.streak / 20f); // dev guide: heat = streak / 20
        playing = true;
    }

    private void BuildGhosts()
    {
        ghostRoot = new GameObject("ReplayGhosts").transform;
        ghosts = new Dictionary<int, Transform>();
        foreach (KeyValuePair<int, string> kv in clip.names)
        {
            bool isOwner = kv.Key == clip.ownerId;
            Color color = isOwner ? new Color(1f, 0.75f, 0.15f) : new Color(0.55f, 0.6f, 0.7f);

            GameObject root = new GameObject("Ghost_" + kv.Value);
            root.transform.SetParent(ghostRoot, false);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            body.transform.localScale = new Vector3(0.8f, 0.75f, 0.8f);
            body.GetComponent<Renderer>().material.color = color;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            head.transform.localScale = Vector3.one * 0.45f;
            head.GetComponent<Renderer>().material.color = color;

            GameObject tagGo = new GameObject("NameTag");
            tagGo.transform.SetParent(root.transform, false);
            tagGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            TextMesh tm = tagGo.AddComponent<TextMesh>();
            tm.text = kv.Value + (isOwner ? " *" : "");
            tm.characterSize = 0.14f;
            tm.fontSize = 48;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = color;
            Font font = UIFactory.GetFont();
            if (font != null)
            {
                tm.font = font;
                tagGo.GetComponent<MeshRenderer>().material = font.material;
            }
            tagGo.AddComponent<FaceCamera>();

            root.SetActive(false);
            ghosts[kv.Key] = root.transform;
        }
    }

    private void BuildOverlay()
    {
        overlay = UIFactory.CreateCanvas("ReplayOverlay", 30);

        // Earned-heat glow first, so it sits behind the text (Law of Color: the bigger
        // the streak, the hotter the frame edges — never over the center).
        Color hot = HeatColor(heat);
        heatVignette = UIFactory.CreateImage(overlay.transform, "HeatGlow",
            Vector2.zero, Vector2.one, new Color(hot.r, hot.g, hot.b, 0f));
        heatVignette.raycastTarget = false;
        heatVignette.sprite = BuildVignetteSprite();

        // Title in the top band (center stays clear), tinted by heat, with phase name.
        Text title = UIFactory.CreateText(overlay.transform, "Title",
            new Vector2(0.05f, 0.9f), new Vector2(0.95f, 0.97f), 44, TextAnchor.MiddleCenter);
        title.text = "TOP MULTIKILL — " + clip.ownerName + " · " + clip.streak
            + " STREAK · " + ReplayConfig.PhaseName(clip.streak);
        title.color = HeatColor(Mathf.Max(0.35f, heat));

        speedText = UIFactory.CreateText(overlay.transform, "Speed",
            new Vector2(0.8f, 0.05f), new Vector2(0.97f, 0.1f), 30, TextAnchor.MiddleRight);

        flash = UIFactory.CreateImage(overlay.transform, "Flash",
            Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f));
        flash.raycastTarget = false;
    }

    // One glowing bullet per kill: a LineRenderer trail + a bright core sphere, inactive
    // until playback nears its kill. Same unlit shader as the live Tracer (build-safe).
    private void BuildBullets()
    {
        bullets.Clear();
        bulletRoot = new GameObject("ReplayBullets").transform;
        if (bulletMat == null) bulletMat = new Material(Shader.Find("Sprites/Default"));
        if (clip.killShots == null) return;

        foreach (ReplayKillShot ks in clip.killShots)
        {
            GameObject go = new GameObject("KillBullet");
            go.transform.SetParent(bulletRoot, false);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = bulletMat;
            lr.numCapVertices = 3;
            lr.positionCount = 2;
            lr.startWidth = 0.03f; // faint tail at the muzzle
            lr.endWidth = 0.13f;   // fat glowing head
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(go.transform, false);
            core.transform.localScale = Vector3.one * 0.18f;
            Renderer cr = core.GetComponent<Renderer>();
            cr.material = new Material(bulletMat); // own material so cores fade independently
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            go.SetActive(false);
            bullets.Add(new Bullet { shot = ks, go = go, line = lr, core = core.transform, coreRenderer = cr });
        }
    }

    // Drive each bullet from recording-time so it moves in the same slow-mo as the
    // action: it launches BulletVirtualDur before the kill and arrives exactly on it,
    // then bursts. During the 0.4x kill window this reads as a slow, emphasized shot.
    private void UpdateBullets()
    {
        if (bullets.Count == 0) return;
        Color heatCol = HeatColor(heat);
        float impactFrac = ReplayConfig.BulletImpactDur / ReplayConfig.BulletVirtualDur;

        foreach (Bullet b in bullets)
        {
            float start = b.shot.t - ReplayConfig.BulletVirtualDur; // arrive at shot.t
            float p = (vt - start) / ReplayConfig.BulletVirtualDur;  // 0..1 travel, >1 impact

            if (p < 0f || p > 1f + impactFrac)
            {
                if (b.go.activeSelf) b.go.SetActive(false);
                continue;
            }
            if (!b.go.activeSelf) b.go.SetActive(true);

            Color tip = b.shot.headshot ? new Color(1f, 0.95f, 0.55f) : Color.white;

            if (p <= 1f)
            {
                Vector3 cur = Vector3.Lerp(b.shot.from, b.shot.to, p);
                b.line.enabled = true;
                b.line.SetPosition(0, b.shot.from);
                b.line.SetPosition(1, cur);
                b.line.startColor = new Color(heatCol.r, heatCol.g, heatCol.b, 0.1f);
                b.line.endColor = tip;
                b.core.gameObject.SetActive(true);
                b.core.position = cur;
                b.core.localScale = Vector3.one * (b.shot.headshot ? 0.22f : 0.18f);
                b.coreRenderer.material.color = tip;
            }
            else
            {
                // Impact burst on the target: expand + fade the core, drop the trail.
                float ip = Mathf.Clamp01((p - 1f) / impactFrac);
                b.line.enabled = false;
                b.core.gameObject.SetActive(true);
                b.core.position = b.shot.to;
                b.core.localScale = Vector3.one * Mathf.Lerp(0.25f, 1.1f, ip) * (b.shot.headshot ? 1.4f : 1f);
                Color burst = b.shot.headshot ? new Color(1f, 0.8f, 0.25f) : heatCol;
                burst.a = 1f - ip;
                b.coreRenderer.material.color = burst;
            }
        }
    }

    // Cold steel-blue → ember → gold as heat climbs (streak/20).
    private static Color HeatColor(float h)
    {
        h = Mathf.Clamp01(h);
        Color cold = new Color(0.5f, 0.6f, 0.75f);
        Color mid = new Color(1f, 0.35f, 0.12f);   // ember
        Color hot = new Color(1f, 0.8f, 0.25f);    // flame tip
        return h < 0.5f ? Color.Lerp(cold, mid, h / 0.5f) : Color.Lerp(mid, hot, (h - 0.5f) / 0.5f);
    }

    // A radial sprite: clear center, opaque edges — for the heat edge-glow.
    private static Sprite BuildVignetteSprite()
    {
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxD = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / maxD;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.5f) / 0.5f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    void Update()
    {
        if (!playing) return;
        float dt = Time.deltaTime;

        // Server owns the clock: when it ends the Replay phase, every peer stops together
        // (unskippable + synced). The grace guards a start-of-replay state-replication race.
        if (elapsedReal > 0.5f && RoundManager.Instance != null
            && RoundManager.Instance.State != RoundState.Replay)
        {
            Finish();
            return;
        }

        // THE SPEED RAMP: advance recording time at a kill-proximity-driven rate
        float rate = ReplayWarp.RateAt(vt, clip.killTimes);
        vt += dt * rate;
        elapsedReal += dt;
        speedText.text = "> " + rate.ToString("0.0") + "x";

        // Fade the kill flash
        Color fc = flash.color;
        if (fc.a > 0f)
        {
            fc.a = Mathf.Max(0f, fc.a - dt * 2f);
            flash.color = fc;
        }

        // Earned-heat glow breathes on the frame edges (never the center).
        if (heatVignette != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            Color hv = heatVignette.color;
            hv.a = heat * (0.18f + pulse * 0.14f);
            heatVignette.color = hv;
        }

        UpdateBullets();

        if (vt >= clip.duration || elapsedReal > GameConfig.MaxReplayDuration)
        {
            Finish();
            return;
        }

        // Kill crossed: white flash + escalating announcer callout (a stamp, ≤1.2s).
        while (killPtr < clip.killTimes.Count && vt >= clip.killTimes[killPtr])
        {
            killPtr++;
            Color c = flash.color;
            c.a = 0.5f;
            flash.color = c;
            if (AnnouncerUI.Instance != null)
                AnnouncerUI.Instance.Announce(
                    ReplayConfig.KillCallout(killPtr),
                    clip.ownerName,
                    HeatColor(Mathf.Clamp01((float)killPtr / Mathf.Max(1, clip.streak))),
                    killPtr >= 4 ? AnnounceSound.Bounty : AnnounceSound.Streak);
        }

        // Locate surrounding samples and interpolate
        List<ReplayFrame> frames = clip.frames;
        while (frameIdx + 1 < frames.Count && frames[frameIdx + 1].t <= vt)
            frameIdx++;
        int i2 = Mathf.Min(frameIdx + 1, frames.Count - 1);
        ReplayFrame f1 = frames[frameIdx];
        ReplayFrame f2 = frames[i2];
        Dictionary<int, ReplaySample> d1 = frameDicts[frameIdx];
        Dictionary<int, ReplaySample> d2 = frameDicts[i2];
        float span = Mathf.Max(0.001f, f2.t - f1.t);
        float alpha = Mathf.Clamp01((vt - f1.t) / span);

        foreach (KeyValuePair<int, Transform> kv in ghosts)
        {
            ReplaySample a;
            ReplaySample b;
            bool hasA = d1.TryGetValue(kv.Key, out a);
            bool hasB = d2.TryGetValue(kv.Key, out b);
            bool isOwner = kv.Key == clip.ownerId;
            if (hasA || hasB)
            {
                Vector3 pos;
                float yaw, pitch;
                if (hasA && hasB)
                {
                    pos = Vector3.Lerp(a.pos, b.pos, alpha);
                    yaw = Mathf.LerpAngle(a.yaw, b.yaw, alpha);
                    pitch = Mathf.LerpAngle(a.pitch, b.pitch, alpha);
                }
                else if (hasA) { pos = a.pos; yaw = a.yaw; pitch = a.pitch; }
                else { pos = b.pos; yaw = b.yaw; pitch = b.pitch; }

                if (isOwner)
                {
                    // First-person: track the owner's eye/aim but don't render their body.
                    lastOwnerPos = pos;
                    lastOwnerYaw = yaw;
                    lastOwnerPitch = pitch;
                    kv.Value.gameObject.SetActive(false);
                }
                else
                {
                    kv.Value.gameObject.SetActive(true);
                    kv.Value.position = pos;
                    kv.Value.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
            else
            {
                kv.Value.gameObject.SetActive(false); // not alive at this moment
            }
        }

        // First-person POV: sit in the owner's eyes, looking exactly where they aimed.
        replayCam.transform.position = lastOwnerPos + Vector3.up * ReplayConfig.EyeHeight;
        replayCam.transform.rotation = Quaternion.Euler(lastOwnerPitch, lastOwnerYaw, 0f);
    }

    private void Finish()
    {
        playing = false;
        if (ghostRoot != null) Destroy(ghostRoot.gameObject);
        if (bulletRoot != null) Destroy(bulletRoot.gameObject);
        bullets.Clear();
        if (overlay != null) Destroy(overlay.gameObject);
        if (replayCam != null) Destroy(replayCam.gameObject);
        if (playerCamGo != null) playerCamGo.SetActive(true);

        // Restore the live bodies we hid (NetActor resumes managing them from here).
        foreach (Renderer r in hiddenLive) if (r != null) r.enabled = true;
        hiddenLive.Clear();

        if (HUDController.Instance != null) HUDController.Instance.SetVisible(true);
        Action cb = onDone;
        onDone = null;
        if (cb != null) cb();
    }
}
