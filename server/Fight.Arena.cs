namespace CloudriseReborn;

/// <summary>
/// The fight with a boss of a dungeon. Everybody near him takes part as soon as it begins, and stays in the fight until it is over, whatever he does meanwhile. Until then
/// nobody runs out of it, and whoever falls only gets up with the help of the others. Told by a player who knows the original. Its walls were put up by scripts of the
/// server that nobody has, so here the place is a circle around where the boss stands.
/// </summary>
sealed partial class Fight
{
    const double Arena = 5500, Storey = 1200; // a little less than the leash of a boss
    readonly Dictionary<long, Place> _within = []; // the last place of a player inside
    readonly Dictionary<long, long> _fenced = [];
    long _gathered;

    /// <summary>The bosses who fight on this copy of a dungeon. Called with the lock held.</summary>
    IEnumerable<Enemy> BossesFighting(int scene) => _enemies.Values.Where(e => e.Npc.Boss && !e.Dead && e.Scene == scene && e.Scene != e.Map && e.CalledBy == 0 && !e.Npc.Dummy && e.Attackers.Count > 0);

    /// <summary>Whether somebody still fights a boss there. Whoever has fallen has to wait for them.</summary>
    public bool IsBattle(int scene) { lock (_lock) return BossesFighting(scene).Any(e => Fighters(e).Length > 0); }

    /// <summary>Whether something is still after a player. As long as it is, he is in a fight.</summary>
    bool Pursued(long pid) => where(pid) is { } at && _enemies.Values.Any(e => !e.Dead && e.Scene == at.Scene && e.Aim != 0 && e.Attackers.Contains(pid) && Way(e.Home, at.X, at.Y) <= LeashOf(e));

    /// <summary>Once a second everybody who is near a boss that fights is drawn into it.</summary>
    void Gather(long now)
    {
        if (now - _gathered < 1000) return;
        _gathered = now;
        foreach (var boss in _enemies.Values.Where(e => e.Npc.Boss && !e.Dead && e.Scene != e.Map && e.CalledBy == 0 && !e.Npc.Dummy && e.Attackers.Count > 0).ToArray())
            foreach (long pid in playersOn(boss.Scene))
                if (!_fallen.ContainsKey(pid) && !boss.Attackers.Contains(pid) && now >= _spared.GetValueOrDefault(pid) && where(pid) is { } at && at.Scene == boss.Scene
                    && Way(boss.Home, at.X, at.Y) <= Arena && Math.Abs(at.Z - boss.Home.Z) < Storey) Engage(boss, pid);
        // What everybody carries in this fight, such as a button to struggle free, only reached whoever had struck first
        foreach (var e in _enemies.Values.Where(e => !e.Dead && e.Run is { Handed.Count: > 0 }).ToArray())
            foreach (int buff in e.Run!.Handed.ToArray())
                foreach (long pid in Fighters(e).ToArray())
                    if (Buffs.Find(pid, buff) is null) Hand(e, pid, buff, 0);
    }

    /// <summary>Whoever runs out of the fight is set back to where he was inside. Called with the lock held.</summary>
    void Fence(long pid, Place at)
    {
        if (at.Scene == at.Map || _fallen.ContainsKey(pid)) { _within.Remove(pid); return; }
        var boss = BossesFighting(at.Scene).FirstOrDefault(e => e.Attackers.Contains(pid));
        if (boss is null) { _within.Remove(pid); return; }
        if (Way(boss.Home, at.X, at.Y) <= Arena) { _within[pid] = at; return; }
        long now = Environment.TickCount64;
        if (!_within.TryGetValue(pid, out var back) || back.Scene != at.Scene || now < _fenced.GetValueOrDefault(pid)) return;
        _fenced[pid] = now + 500;
        Carry(pid, back.X, back.Y, back.Z, 2000);
    }
}
