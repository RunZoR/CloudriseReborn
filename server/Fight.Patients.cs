namespace CloudriseReborn;

/// <summary>
/// Somebody to practise healing on, see Game.Partner.cs. Nobody plays him, so he stays in the fight for good and does not recover by himself. Some time after he has been healed he has little health again, and he
/// carries something a healer can drive out.
/// </summary>
sealed partial class Fight
{
    const int Curse = 1034110; // a state of the client that lasts ten seconds, does nothing and can be driven out
    const int WellFor = 12_000, RidFor = 8_000;
    sealed class Patient { public double Low; public long Since, Rid; }
    readonly Dictionary<long, Patient> _patients = [];

    /// <summary>From now on he needs a healer. Low: the share of his health that is left.</summary>
    public void Ail(long pid, double low)
    {
        lock (_lock)
        {
            _patients[pid] = new() { Low = low };
            Weaken(pid, low);
            Endow(pid, Curse, 1, int.MaxValue / 2);
        }
    }

    /// <summary>He is gone, and nothing of him is left.</summary>
    public void Dismiss(long pid)
    {
        lock (_lock)
        {
            if (!_patients.Remove(pid)) return;
            _players.Remove(pid);
            _fallen.Remove(pid);
            _spared.Remove(pid);
            _perks.Remove(pid);
            Buffs.Clear(pid);
            _stage?.Leave(pid);
        }
    }

    void Weaken(long pid, double low)
    {
        if (where(pid) is not { } at) return;
        Fighting(pid, Environment.TickCount64).Part = low;
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, low, true));
    }

    /// <summary>Once a second. Called with the lock held.</summary>
    void WatchPatients(long now)
    {
        foreach (var (pid, p) in _patients)
        {
            if (where(pid) is null || _fallen.ContainsKey(pid)) continue;
            double part = Fighting(pid, now).Part;
            if (part <= p.Low + 0.01) p.Since = 0;
            else if (p.Since == 0) p.Since = now;
            else if (now - p.Since > WellFor) { p.Since = 0; Weaken(pid, p.Low); }
            if (Buffs.Has(pid, Curse)) p.Rid = 0;
            else if (p.Rid == 0) p.Rid = now;
            else if (now - p.Rid > RidFor) { p.Rid = 0; Endow(pid, Curse, 1, int.MaxValue / 2); }
        }
    }
}
