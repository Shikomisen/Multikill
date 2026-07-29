// ScoreboardUI — hold TAB to see every player's best streak this round,
// sorted high-to-low, with the current streak leader highlighted. Rows are
// pooled once and repopulated while the board is open (no per-frame allocs).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScoreboardUI : MonoBehaviour
{
    public static ScoreboardUI Instance { get; private set; }

    private const int MaxRows = 16;

    private Canvas canvas;
    private Text[] rowRank = new Text[MaxRows];
    private Text[] rowName = new Text[MaxRows];
    private Text[] rowScore = new Text[MaxRows];

    // Reused each frame so we don't allocate a new list per update
    private readonly List<Combatant> sorted = new List<Combatant>();

    void Awake()
    {
        Instance = this;
        canvas = UIFactory.CreateCanvas("Scoreboard", 20); // above the HUD (10)
        canvas.enabled = false;

        Image panel = UIFactory.CreateImage(canvas.transform, "Panel",
            new Vector2(0.3f, 0.18f), new Vector2(0.7f, 0.82f), new Color(0.05f, 0.06f, 0.08f, 0.88f));

        UIFactory.CreateText(panel.transform, "Title",
            new Vector2(0.05f, 0.9f), new Vector2(0.95f, 0.99f), 30, TextAnchor.MiddleCenter)
            .text = "SCOREBOARD — BEST STREAK";

        const float top = 0.87f;
        const float rowH = 0.052f;
        for (int i = 0; i < MaxRows; i++)
        {
            float yMax = top - i * rowH;
            float yMin = yMax - rowH;
            rowRank[i] = UIFactory.CreateText(panel.transform, "Rank" + i,
                new Vector2(0.05f, yMin), new Vector2(0.15f, yMax), 20, TextAnchor.MiddleLeft);
            rowName[i] = UIFactory.CreateText(panel.transform, "Name" + i,
                new Vector2(0.15f, yMin), new Vector2(0.62f, yMax), 20, TextAnchor.MiddleLeft);
            rowScore[i] = UIFactory.CreateText(panel.transform, "Score" + i,
                new Vector2(0.62f, yMin), new Vector2(0.95f, yMax), 20, TextAnchor.MiddleRight);
            SetRowActive(i, false);
        }
    }

    void Update()
    {
        // Only during live play — not at the menu or behind a pause/options overlay.
        bool show = Input.GetKey(KeyCode.Tab)
            && PlayerController.Instance != null && !GameMenu.BlocksGameplay;
        canvas.enabled = show;
        if (!show) return;

        sorted.Clear();
        foreach (Combatant c in Combatant.All)
            if (c != null) sorted.Add(c);
        sorted.Sort(CompareByBest);

        Combatant leader = StatsSystem.GetStreakLeader();

        for (int i = 0; i < MaxRows; i++)
        {
            if (i < sorted.Count)
            {
                Combatant c = sorted[i];
                rowRank[i].text = (i + 1) + ".";
                rowName[i].text = c.DisplayName;
                rowScore[i].text = "best " + c.BestStreak + "    now " + c.Streak;

                Color col = c == leader ? new Color(1f, 0.35f, 0.3f)   // leader = red
                    : c.IsLocalPlayer ? new Color(0.55f, 0.85f, 1f)    // you = cyan
                    : Color.white;
                rowRank[i].color = col;
                rowName[i].color = col;
                rowScore[i].color = col;
                SetRowActive(i, true);
            }
            else
            {
                SetRowActive(i, false);
            }
        }
    }

    // Best streak desc, then current streak desc, then name for a stable order
    private static int CompareByBest(Combatant a, Combatant b)
    {
        if (a.BestStreak != b.BestStreak) return b.BestStreak.CompareTo(a.BestStreak);
        if (a.Streak != b.Streak) return b.Streak.CompareTo(a.Streak);
        return string.Compare(a.DisplayName, b.DisplayName);
    }

    private void SetRowActive(int i, bool active)
    {
        rowRank[i].enabled = active;
        rowName[i].enabled = active;
        rowScore[i].enabled = active;
    }
}
