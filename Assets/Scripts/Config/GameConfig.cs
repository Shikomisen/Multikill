// GameConfig — global tuning knobs. Same numbers as the Roblox build,
// distances converted from studs to meters (~1/3).
public static class GameConfig
{
    // Round flow
    public const float IntermissionTime = 10f;    // class-select lobby between rounds
    public const float RoundTime = 300f;          // 5 minute rounds (set to 60 while testing)
    public const float RespawnDelay = 3f;
    public const float SpawnProtectionTime = 2f;

    // Bounty / comeback mechanic
    public const int BountyThreshold = 5;         // victim streak >= this makes them a bounty
    public const int BountyBonusStacks = 2;
    public const bool BountyFullHeal = true;

    // Leader bounty: ending the streak leader's rampage pays out big
    public const int LeaderBountyThreshold = 10;  // leader streak > this triggers the jackpot
    public const int LeaderBountyStacks = 5;      // stacks awarded for claiming that bounty

    // Replay
    public const float MaxReplayDuration = 120f;  // generous safety cap so a whole streak plays

    // Arena / bots
    public const float ArenaRadius = 30f;         // meters
    public const float WallHeight = 8f;           // perimeter wall height (un-jumpable)
    public const float KillPlaneY = -5f;          // below this = out of bounds -> respawn
    public const float BotAccuracy = 0.5f;        // fraction of bot shots aimed true (rest are thrown wide)

    // Matchmaking / lobby fill
    public const int MatchSize = 8;               // target combatants per lobby (humans + bots)
    public const float QueueDeadline = 30f;       // seconds the queue waits for humans before it fills
    public const bool FillWithBots = true;        // false = pure-human lobby (no backfill)

    // Health packs
    public const int HealthPackCount = 6;         // scattered across the arena
    public const float HealthPackRespawn = 15f;   // seconds a pack stays dormant after pickup

    // Combat tuning
    public const float HeadshotMultiplier = 1.5f; // global headshot damage bonus
    public const float KillHealPct = 0.2f;        // every kill restores 20% of the killer's max HP

    // Netcode: how far in the past a shooter sees remote players (their
    // interpolation delay). The server rewinds targets by this + network delay
    // for lag-compensated hit detection. Tune to match NetworkTransform interp.
    public const float LagCompInterpDelay = 0.1f; // seconds (~100 ms)

    public const string DefaultClass = "Tank";
    public const string DefaultWeapon = "DMR";
}
