// ClassSelectUI — three buttons during Intermission; B toggles the panel
// mid-round (swap applies on next spawn, and the cursor frees up to click).
using UnityEngine;
using UnityEngine.UI;

public class ClassSelectUI : MonoBehaviour
{
    public static bool PanelOpen { get; private set; }

    private Canvas canvas;
    private bool manualToggle;

    void Awake()
    {
        canvas = UIFactory.CreateCanvas("MultikillClassSelect", 15);

        Text hint = UIFactory.CreateText(canvas.transform, "Hint",
            new Vector2(0.2f, 0.31f), new Vector2(0.8f, 0.36f), 22, TextAnchor.MiddleCenter);
        hint.text = "PICK A CLASS (applies on next spawn) — press B to toggle this panel";

        string[] ids = ClassConfig.Ids;
        float width = 0.16f;
        float gap = 0.02f;
        float startX = 0.5f - (ids.Length * width + (ids.Length - 1) * gap) / 2f;

        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i];
            float x = startX + i * (width + gap);
            Image bg = UIFactory.CreateImage(canvas.transform, "Btn_" + id,
                new Vector2(x, 0.2f), new Vector2(x + width, 0.3f),
                new Color(0.16f, 0.16f, 0.2f, 0.95f));
            Button btn = bg.gameObject.AddComponent<Button>();
            Text label = UIFactory.CreateText(bg.transform, "Label",
                Vector2.zero, Vector2.one, 26, TextAnchor.MiddleCenter);
            label.text = ClassConfig.Get(id).displayName;
            string captured = id;
            btn.onClick.AddListener(delegate { Pick(captured); });
        }
    }

    private void Pick(string id)
    {
        PlayerController pc = PlayerController.Instance;
        if (pc == null) return;
        Combatant c = pc.GetComponent<Combatant>();
        c.PendingClassId = id;
        AnnouncerUI.Instance.Announce(
            ClassConfig.Get(id).displayName.ToUpper(),
            "class locked for next spawn",
            new Color(0.7f, 0.6f, 1f));
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.B))
            manualToggle = !manualToggle;

        RoundManager rm = RoundManager.Instance;
        bool show = rm != null &&
            (rm.State == RoundState.Intermission ||
             (manualToggle && rm.State == RoundState.Active));
        canvas.enabled = show;
        PanelOpen = show && rm != null && rm.State == RoundState.Active;
    }
}
