// IGameMode — the mode interface. A future gun-game or rotating-weapon mode
// is a new class with this shape, swapped in at the bottom of Bootstrap.
public interface IGameMode
{
    string Name { get; }
    void StartRound();
    KillResult OnKill(Combatant killer, Combatant victim);
    ReplayClip FinishRound();
}

public class MultikillMode : IGameMode
{
    public string Name { get { return "Multikill"; } }

    // Replay is single-player only; online, NetBootstrap builds no ReplayRecorder,
    // so every call here is null-guarded and simply no-ops in multiplayer.
    public void StartRound()
    {
        StatsSystem.ResetRound();
        if (ReplayRecorder.Instance != null)
            ReplayRecorder.Instance.StartRecording();
    }

    public KillResult OnKill(Combatant killer, Combatant victim)
    {
        // Snapshot the victim's streak BEFORE it resets — this is the moment
        // a potential best-of-round clip is decided.
        if (ReplayRecorder.Instance != null && victim != null)
            ReplayRecorder.Instance.ConsiderStreakEnd(victim, victim.Streak);

        KillResult result = StatsSystem.OnKill(killer, victim);

        if (ReplayRecorder.Instance != null && killer != null && killer != victim)
            ReplayRecorder.Instance.RecordKill(killer);
        return result;
    }

    public ReplayClip FinishRound()
    {
        if (ReplayRecorder.Instance == null) return null;

        // Streaks still alive at the buzzer count too
        foreach (Combatant c in Combatant.All)
            if (!c.Health.IsDead)
                ReplayRecorder.Instance.ConsiderStreakEnd(c, c.Streak);

        ReplayRecorder.Instance.StopRecording();
        return ReplayRecorder.Instance.Finalize();
    }
}
