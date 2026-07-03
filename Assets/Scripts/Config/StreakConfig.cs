// StreakConfig — the announcer ladder. SWAP THESE NAMES FREELY: everything
// marked PLACEHOLDER is meant to be replaced. Drop AudioClips into the clip
// field later (assign via a small loader or Resources) — text always shows.
public class StreakTier
{
    public int killCount;
    public string name;
}

public static class StreakConfig
{
    public static readonly StreakTier[] Tiers = new StreakTier[]
    {
        new StreakTier { killCount = 2,  name = "DOUBLE KILL" },
        new StreakTier { killCount = 3,  name = "TRIPLE KILL" },
        new StreakTier { killCount = 4,  name = "OVERKILL" },      // PLACEHOLDER
        new StreakTier { killCount = 5,  name = "RAMPAGE" },       // PLACEHOLDER
        new StreakTier { killCount = 7,  name = "UNSTOPPABLE" },   // PLACEHOLDER
        new StreakTier { killCount = 10, name = "DECIMATOR" },     // PLACEHOLDER
        new StreakTier { killCount = 15, name = "CATACLYSM" },     // PLACEHOLDER
        new StreakTier { killCount = 20, name = "KILLAMANJARO" },
        new StreakTier { killCount = 25, name = "BEYOND MORTAL" }, // PLACEHOLDER
    };
}
