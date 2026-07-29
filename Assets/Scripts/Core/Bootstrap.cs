// Bootstrap — reusable builders for the arena and combatant bodies. Originally
// this ran the WHOLE game on Play; with online multiplayer the entry point is
// NetBootstrap, and the server spawns networked players/bots. These builders are
// still the single source of truth for how the arena and a body are constructed,
// now called per-peer (arena/visuals are deterministic and safe to build locally)
// while Health/Combatant/NetworkObject live on the spawned prefab.
using UnityEngine;
using UnityEngine.EventSystems;

public static class Bootstrap
{
    public static void DisableSceneCameras()
    {
        foreach (Camera cam in Object.FindObjectsOfType<Camera>())
            cam.gameObject.SetActive(false); // template Main Camera etc.
    }

    public static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    public static void BuildArena()
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        float scale = GameConfig.ArenaRadius / 4f; // Plane is 10m at scale 1
        ground.transform.localScale = new Vector3(scale, 1f, scale);
        ground.GetComponent<Renderer>().material.color = new Color(0.22f, 0.23f, 0.26f);

        Random.InitState(42); // deterministic cover layout — identical on every peer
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

        BuildWalls();
    }

    // A square perimeter of solid walls at ±ArenaRadius that encloses the play area so
    // nobody can walk or fall off. Built per-peer like the rest of the arena (local
    // colliders + visuals): owner-authoritative players collide against their own copy,
    // and the server's copy blocks the bots. A separate kill-plane in RoundManager is
    // the safety net for anything that still slips through.
    private static void BuildWalls()
    {
        float r = GameConfig.ArenaRadius;
        float h = GameConfig.WallHeight;
        const float t = 1f;              // wall thickness
        float span = 2f * r + 2f * t;    // overlap the corners so there are no gaps
        Color wallColor = new Color(0.28f, 0.29f, 0.34f);

        AddWall(new Vector3(r, h / 2f, 0f), new Vector3(t, h, span), wallColor);   // +X
        AddWall(new Vector3(-r, h / 2f, 0f), new Vector3(t, h, span), wallColor);  // -X
        AddWall(new Vector3(0f, h / 2f, r), new Vector3(span, h, t), wallColor);   // +Z
        AddWall(new Vector3(0f, h / 2f, -r), new Vector3(span, h, t), wallColor);  // -Z
    }

    private static void AddWall(Vector3 pos, Vector3 size, Color color)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube); // Cube brings a BoxCollider
        wall.name = "Wall";
        wall.transform.position = pos;
        wall.transform.localScale = size;
        wall.GetComponent<Renderer>().material.color = color;
    }

    // Build the visual body onto an EXISTING GameObject (a spawned network prefab
    // root that already carries NetworkObject + Combatant + Health). Adds a
    // CharacterController torso (0.1–1.6m) + a separate "Head" sphere at 1.75m so
    // headshot raycasts have a real hitbox, plus the inactive leader-outline shells
    // and streak tag. Safe to call on every peer — visuals aren't networked, they
    // just parent under the networked root and follow it.
    public static void BuildBodyVisuals(GameObject root, Color color)
    {
        CharacterController cc = root.GetComponent<CharacterController>();
        if (cc == null) cc = root.AddComponent<CharacterController>();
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
    }

    // Floating name tag over a combatant's head (used for bots; the local player
    // reads "YOU" and doesn't need one).
    public static void BuildNameTag(GameObject root, string name)
    {
        GameObject tagGo = new GameObject("NameTag");
        tagGo.transform.SetParent(root.transform, false);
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

    // Scatter full-heal med kits across the arena floor. Deterministic positions
    // (seeded) so every peer builds them in the same place; healing itself is
    // server-authoritative (Health.Heal no-ops off the server) and pickup
    // availability is synced by RoundManager.
    public static void BuildHealthPacks()
    {
        Random.InitState(1337); // deterministic pack layout across peers
        for (int i = 0; i < GameConfig.HealthPackCount; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float r = Random.Range(5f, GameConfig.ArenaRadius * 0.85f);
            Vector3 pos = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
            HealthPack.Create(pos, i);
        }
    }
}
