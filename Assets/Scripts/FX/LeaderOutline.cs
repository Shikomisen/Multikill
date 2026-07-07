// LeaderOutline — drives the bounty visuals on whichever living combatant holds
// the top killstreak. Every body is pre-built with inactive outline/xray shells
// and a streak tag (see Bootstrap.BuildBody); this component just activates the
// right ones:
//   * streak >= 1  : red outline (occluded by walls)
//   * streak >  10 : outline is also visible THROUGH walls + big streak number
// Shells are toggled via GameObject.SetActive so RoundManager.SetBodyActive
// (which force-enables renderers on respawn) can't switch them on by accident.
using UnityEngine;

public class LeaderOutline : MonoBehaviour
{
    private Combatant current;

    void Update()
    {
        Combatant leader = null;
        RoundManager rm = RoundManager.Instance;
        if (rm != null && rm.State == RoundState.Active)
            leader = StatsSystem.GetStreakLeader();

        if (leader != current)
        {
            if (current != null) SetVisuals(current, false, false, 0);
            current = leader;
        }

        if (current != null)
        {
            bool seeThrough = current.Streak > GameConfig.LeaderBountyThreshold;
            SetVisuals(current, true, seeThrough, current.Streak);
        }
    }

    void OnDisable()
    {
        if (current != null) SetVisuals(current, false, false, 0);
        current = null;
    }

    private static void SetVisuals(Combatant c, bool outlineOn, bool seeThrough, int streak)
    {
        if (c == null) return;

        // Never render the LOCAL player's own leader visuals: their first-person
        // camera sits INSIDE the inflated outline shell, so the inverted-hull
        // back-face would fill the whole screen red. Remote players still show it.
        if (c.IsLocalPlayer) { outlineOn = false; seeThrough = false; }

        foreach (Transform t in c.GetComponentsInChildren<Transform>(true))
        {
            switch (t.name)
            {
                case "BodyOutline":
                case "HeadOutline":
                    t.gameObject.SetActive(outlineOn);
                    break;
                case "BodyXray":
                case "HeadXray":
                    t.gameObject.SetActive(seeThrough);
                    break;
                case "StreakTag":
                    t.gameObject.SetActive(seeThrough);
                    if (seeThrough)
                    {
                        TextMesh tm = t.GetComponent<TextMesh>();
                        if (tm != null) tm.text = streak.ToString();
                    }
                    break;
            }
        }
    }
}
