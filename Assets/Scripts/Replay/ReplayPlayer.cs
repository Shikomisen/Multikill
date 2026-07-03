// ReplayPlayer — the crown jewel. Plays the best-streak clip on ghost rigs
// with a speed-ramped chase cam: 3x through dead time, 0.4x slow-mo with a
// white flash on every kill, gold ghost + star for the streak owner.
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
    private float vt;          // virtual (recording) time
    private float elapsedReal;
    private int frameIdx;
    private int killPtr;
    private Vector3 lastOwnerPos;
    private float lastOwnerYaw;
    private Action onDone;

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
        HUDController.Instance.SetVisible(false);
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

        BuildGhosts();
        BuildOverlay();

        vt = 0f;
        elapsedReal = 0f;
        frameIdx = 0;
        killPtr = 0;
        lastOwnerPos = Vector3.up * 5f;
        lastOwnerYaw = 0f;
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
        Text title = UIFactory.CreateText(overlay.transform, "Title",
            new Vector2(0.05f, 0.9f), new Vector2(0.95f, 0.97f), 44, TextAnchor.MiddleCenter);
        title.text = "ROUND REPLAY — " + clip.ownerName + "'s " + clip.streak + "-KILL STREAK";
        title.color = new Color(1f, 0.75f, 0.15f);

        speedText = UIFactory.CreateText(overlay.transform, "Speed",
            new Vector2(0.8f, 0.05f), new Vector2(0.97f, 0.1f), 30, TextAnchor.MiddleRight);

        flash = UIFactory.CreateImage(overlay.transform, "Flash",
            Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f));
        flash.raycastTarget = false;
    }

    void Update()
    {
        if (!playing) return;
        float dt = Time.deltaTime;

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

        if (vt >= clip.duration || elapsedReal > GameConfig.MaxReplayDuration)
        {
            Finish();
            return;
        }

        // White flash when playback crosses a kill timestamp
        while (killPtr < clip.killTimes.Count && vt >= clip.killTimes[killPtr])
        {
            killPtr++;
            Color c = flash.color;
            c.a = 0.5f;
            flash.color = c;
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
            if (hasA || hasB)
            {
                Vector3 pos;
                float yaw;
                if (hasA && hasB)
                {
                    pos = Vector3.Lerp(a.pos, b.pos, alpha);
                    yaw = Mathf.LerpAngle(a.yaw, b.yaw, alpha);
                }
                else if (hasA) { pos = a.pos; yaw = a.yaw; }
                else { pos = b.pos; yaw = b.yaw; }

                kv.Value.gameObject.SetActive(true);
                kv.Value.position = pos;
                kv.Value.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (kv.Key == clip.ownerId)
                {
                    lastOwnerPos = pos;
                    lastOwnerYaw = yaw;
                }
            }
            else
            {
                kv.Value.gameObject.SetActive(false); // not alive at this moment
            }
        }

        // Chase cam behind the streak owner
        Quaternion ownerRot = Quaternion.Euler(0f, lastOwnerYaw, 0f);
        Vector3 camPos = lastOwnerPos
            + ownerRot * Vector3.back * ReplayConfig.CameraDistance
            + Vector3.up * ReplayConfig.CameraHeight;
        replayCam.transform.position = camPos;
        replayCam.transform.rotation = Quaternion.LookRotation((lastOwnerPos + Vector3.up * 1.2f) - camPos);
    }

    private void Finish()
    {
        playing = false;
        if (ghostRoot != null) Destroy(ghostRoot.gameObject);
        if (overlay != null) Destroy(overlay.gameObject);
        if (replayCam != null) Destroy(replayCam.gameObject);
        if (playerCamGo != null) playerCamGo.SetActive(true);
        HUDController.Instance.SetVisible(true);
        Action cb = onDone;
        onDone = null;
        if (cb != null) cb();
    }
}
