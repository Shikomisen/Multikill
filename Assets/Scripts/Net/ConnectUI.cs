// ConnectUI — now only the in-match matchmaking queue panel. The Host/Join front end
// moved to MainMenuUI; this shows the live lobby count, queue countdown and the
// bot-fill notice while RoundManager is in the Matchmaking state. Reads replicated
// state so it renders identically on host and every client.
using Unity.Netcode;
using UnityEngine;

namespace Multikill.Net
{
    public class ConnectUI : MonoBehaviour
    {
        void OnGUI()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !(nm.IsClient || nm.IsServer)) return;
            if (GameMenu.BlocksGameplay) return; // hidden behind a pause/options overlay

            RoundManager rm = RoundManager.Instance;
            if (rm == null || rm.State != RoundState.Matchmaking) return;

            MenuStyle.Init();
            MenuStyle.Begin();

            float cx = MenuStyle.VW / 2f;
            const float pw = 620f, ph = 200f;
            Rect panel = new Rect(cx - pw / 2f, 110f, pw, ph);
            MenuStyle.DrawPanel(panel);

            GUI.Label(new Rect(panel.x, panel.y + 20f, pw, 48f), "MATCHMAKING", MenuStyle.Heading);
            GUI.Label(new Rect(panel.x, panel.y + 82f, pw, 40f),
                rm.HumanCount + " / " + rm.TargetSize + " players", MenuStyle.Value);

            int secs = Mathf.CeilToInt(rm.TimeLeft);
            int fill = Mathf.Max(0, rm.TargetSize - rm.HumanCount);
            string status = secs > 0
                ? "Match starts in " + secs + "s"
                : (fill > 0 ? "Filling " + fill + " slot" + (fill == 1 ? "" : "s") + " with bots…" : "Starting…");
            GUI.Label(new Rect(panel.x, panel.y + 132f, pw, 36f), status, MenuStyle.Small);

            MenuStyle.End();
        }
    }
}
