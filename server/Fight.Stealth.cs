namespace CloudriseReborn;

/// <summary>
/// Stealth: a lasting effect of a buff (12) that hides its owner. The clients do the most of it by property 20 (modules/hide): friends see a shade, for everybody else he is gone and no
/// longer their target. Enemies do not notice somebody who hides. What ends it stands in the programs of the buffs: an attack of one's own, for buff 1060001 also a step.
/// </summary>
sealed partial class Fight
{
    readonly HashSet<long> _hidden = [];
    /// <summary>Those that end by themselves where the programs are not there to do it.</summary>
    static readonly int[] EndedByAttack = [1060001, 1060097];

    public bool IsHidden(long pid) { lock (_lock) return _hidden.Contains(pid); }

    /// <summary>Tells everybody when a player hides or shows himself again.</summary>
    void Conceal(long pid)
    {
        bool now = Buffs.Any(pid, Buffs.Stealth);
        if (now ? !_hidden.Add(pid) : !_hidden.Remove(pid)) return;
        if (where(pid) is { } at) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Stealth(pid, now));
        _stage?.Changes(pid, 20, now ? 0L : 1L, now ? 1L : 0L);
    }

    /// <summary>An attack without a program shows whoever makes it.</summary>
    void Reveal(long pid)
    {
        if (_stage is not null || !_hidden.Contains(pid)) return;
        foreach (int b in EndedByAttack) Buffs.Remove(pid, b);
        Pace(pid);
    }

    /// <summary>All enemies let go of a player (ClearThreatList). Whether they may is up to the program that asks for it: not while somebody else on the copy still fights a boss.</summary>
    void LoseSightOf(long pid)
    {
        foreach (var e in _enemies.Values)
        {
            if (!e.Attackers.Remove(pid)) continue;
            e.Threat.Remove(pid);
            if (e.Provoked.By == pid) e.Provoked = default;
        }
    }
}
