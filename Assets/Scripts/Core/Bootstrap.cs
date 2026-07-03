// Bootstrap — builds the ENTIRE game from an empty scene: arena, cover,
// lighting, player, bots, systems, UI. Runs automatically on Play via
// RuntimeInitializeOnLoadMethod. Assembly = copy the Scripts folder, press Play.
using UnityEngine;
using UnityEngine.EventSystems;

public static class Bootstrap
{
    private static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (initialized) return;
        initialized = true;

        DisableSceneCameras();
        BuildArena();

        GameObject systems = new GameObject("MultikillSystems");
        systems.AddComponent<ReplayRecorder>();
        systems.AddComponent<ReplayPlayer>();
        RoundManager rm = systems.AddComponent<RoundManager>();
        systems.AddComponent<HUDController>();
        systems.AddComponent<AnnouncerUI>();
        systems.AddComponent<ClassSelectUI>();
        systems.AddComponent<ScoreboardUI>();
        systems.AddComponent<LeaderOutline>();

        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        BuildPlayer();
        string[] botNames = { "Riff", "Havoc", "Nyx", "Bolt", "Grim", "Vex", "Onyx", "Piper" };
        for (int i = 0; i < GameConfig.BotCount; i++)
            BuildBot("BOT " + botNames[i % botNames.Length]);

        Random.InitState(System.Environment.TickCount);
        BuildHealthPacks();

        // Swap in a different IGameMode here when gun game / rotation modes land
        rm.Begin(new MultikillMode());
        Debug.Log("[Multikill] bootstrapped — mode: Multikill");
    }

    private static void DisableSceneCameras()
    {
        foreach (Camera cam in Object.FindObjectsOfType<Camera>())
            cam.gameObject.SetActive(false); // template Main Camera etc.
    }

    private static void BuildArena()
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        float scale = GameConfig.ArenaRadius / 4f; // Plane is 10m at scale 1
        ground.transform.localScale = new Vector3(scale, 1f, scale);
        ground.GetComponent<Renderer>().material.color = new Color(0.22f, 0.23f, 0.26f);

        Random.InitState(42); // deterministic cover layout
        for (int i = 0; i < 14; i++)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Cover";
            float angle = Random.value * Mathf.PI * 2f;
            float r = Random.Range(5f, GameConfig.ArenaRadius * 0.9f);
            Vector3 size = new Vector3(Random.Range(1.5f, 4f), Random.Range(1.2f, 3f), Random.Range(1.5f, 4f));
            box.transform.localScale = size;
            box.transform.position = new Vector3(Mathf.Cos(angle) * r, size.y / 2f, Mathf.Sin(angle) * r);
            box.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            box.GetComponent<Renderer>().material.color = new Color(0.35f, 0.36f, 0.4f);
        }

        if (Object.FindObjectOfType<Light>() == null)
        {
            GameObject sun = new GameObject("Sun");
            Light l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1f;
            sun.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
        }
    }

    // Shared body: CharacterController torso (0.1–1.6m) + a separate "Head"
    // sphere above it at 1.75m, so headshot raycasts have a real hitbox.
    private static GameObject BuildBody(string name, Color color)
    {
        GameObject root = new GameObject(name);
        CharacterController cc = root.AddComponent<CharacterController>();
        cc.height = 1.5f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0f, 0.85f, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        Object.Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        body.transform.localScale = new Vector3(0.8f, 0.75f, 0.8f);
        body.GetComponent<Renderer>().material.color = color;

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head"; // CombatDirector checks this name for headshots
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.75f, 0f);
        head.transform.localScale = Vector3.one * 0.45f;
        head.GetComponent<Renderer>().material.color = color * 1.1f;

        // Bounty-leader visuals, inactive until LeaderOutline turns them on.
        // Outline shells: ZTest LEqual (4) — a red rim occluded by walls.
        // Xray shells:    ZTest Greater (5) — silhouette only where hidden by
        //                 geometry, i.e. seen THROUGH walls (streak > 10).
        Shader outline = GetOutlineShader();
        Color rim = new Color(1f, 0.12f, 0.1f, 1f);
        Color xray = new Color(1f, 0.18f, 0.14f, 0.8f);
        AddShell(body, "BodyOutline", outline, 4, 2001, rim);
        AddShell(head, "HeadOutline", outline, 4, 2001, rim);
        AddShell(body, "BodyXray", outline, 5, 4000, xray);
        AddShell(head, "HeadXray", outline, 5, 4000, xray);

        // Large streak number floating above the head (only for a 10+ leader)
        GameObject streakGo = new GameObject("StreakTag");
        streakGo.transform.SetParent(root.transform, false);
        streakGo.transform.localPosition = new Vector3(0f, 2.55f, 0f);
        TextMesh stm = streakGo.AddComponent<TextMesh>();
        stm.characterSize = 0.35f;
        stm.fontSize = 72;
        stm.fontStyle = FontStyle.Bold;
        stm.anchor = TextAnchor.MiddleCenter;
        stm.color = new Color(1f, 0.25f, 0.2f);
        Font tagFont = UIFactory.GetFont();
        if (tagFont != null)
        {
            stm.font = tagFont;
            streakGo.GetComponent<MeshRenderer>().material = tagFont.material;
        }
        streakGo.AddComponent<FaceCamera>();
        streakGo.SetActive(false);

        root.AddComponent<Health>();
        root.AddComponent<Combatant>();
        return root;
    }

    private static Shader cachedOutlineShader;
    private static Shader GetOutlineShader()
    {
        if (cachedOutlineShader == null)
            cachedOutlineShader = Shader.Find("Multikill/LeaderOutline");
        return cachedOutlineShader;
    }

    // A duplicate of source's mesh at the same transform, using the outline
    // shader with a fixed ZTest/queue/color. Starts inactive; LeaderOutline
    // toggles it via SetActive.
    private static void AddShell(GameObject source, string shellName, Shader shader,
        int zTest, int queue, Color color)
    {
        GameObject o = new GameObject(shellName);
        o.transform.SetParent(source.transform.parent, false);
        o.transform.localPosition = source.transform.localPosition;
        o.transform.localRotation = source.transform.localRotation;
        o.transform.localScale = source.transform.localScale;

        o.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        MeshRenderer mr = o.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Material m = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_ZTestMode")) m.SetFloat("_ZTestMode", zTest);
        m.renderQueue = queue;
        mr.material = m;

        o.SetActive(false);
    }

    // Scatter full-heal med kits across the arena floor, spread apart so they
    // aren't stacked on top of each other or dead-center.
    private static void BuildHealthPacks()
    {
        for (int i = 0; i < GameConfig.HealthPackCount; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float r = Random.Range(5f, GameConfig.ArenaRadius * 0.85f);
            Vector3 pos = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
            HealthPack.Create(pos);
        }
    }

    private static void BuildPlayer()
    {
        GameObject player = BuildBody("Player", new Color(0.4f, 0.7f, 1f));
        Combatant c = player.GetComponent<Combatant>();
        c.DisplayName = "YOU";
        c.IsPlayer = true;

        GameObject camGo = new GameObject("PlayerCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        camGo.AddComponent<AudioListener>();

        player.AddComponent<PlayerController>();
        player.AddComponent<PlayerWeaponInput>();
        player.transform.position = new Vector3(0f, 0.1f, -10f);
    }

    private static void BuildBot(string name)
    {
        GameObject bot = BuildBody(name, new Color(0.85f, 0.4f, 0.35f));
        Combatant c = bot.GetComponent<Combatant>();
        c.DisplayName = name;
        bot.AddComponent<BotController>();

        GameObject tagGo = new GameObject("NameTag");
        tagGo.transform.SetParent(bot.transform, false);
        tagGo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        TextMesh tm = tagGo.AddComponent<TextMesh>();
        tm.text = name;
        tm.characterSize = 0.12f;
        tm.fontSize = 48;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = Color.white;
        Font font = UIFactory.GetFont();
        if (font != null)
        {
            tm.font = font;
            tagGo.GetComponent<MeshRenderer>().material = font.material;
        }
        tagGo.AddComponent<FaceCamera>();
    }
}
