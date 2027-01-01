namespace CloudriseReborn;

/// <summary>
/// Whom an enemy goes for, and how the clients hear of it (modules/threatlist). They show it as a list in percent of the first one, paint names and bars of those
/// who fight the player, and warn whoever is about to draw an enemy to itself. What damage and healing count follows the client's own formula (closure 37 of
/// combat/compute_result_system), a taunt the program of its buff. A tank makes four times as much (passive 2), without the programs five times.
/// </summary>
sealed partial class Fight
{
    const int ThreatAll = 743, ThreatEntry = 248, ThreatNews = 111;
    const double OfTank = 5, OfHealing = 0.5, Least = 0.1;
    const double Overtake = 1.1; // others need this much more than the one it goes for
    const int NewsEvery = 1000;
    readonly Dictionary<long, HashSet<long>> _foes = []; // the enemies on the own list of each player, as its client knows it

    bool IsTank(long pid) => AllyOf(pid) is { } ally ? ally.Tank : _people.GetValueOrDefault(pid) is { } p && Combat.RoleOf(p.Vocation, p.Mastery) == Combat.Tank;

    /// <summary>The enemy likes the player less for what one effect has done. Called with the lock held.</summary>
    void Menace(Enemy e, long pid, double amount, (double Rate, double Own) of)
    {
        double threat = amount * Math.Max(Least, of.Rate);
        threat *= Math.Max(Least, 1 + Buffs.Sum(pid, Buffs.ThreatShare)) * Math.Max(Least, 1 + Buffs.Sum(pid, "prop_combat_threat_mul_rat")); // healers a quarter less
        if (IsTank(pid)) threat = threat * (Buffs.Sum(pid, Buffs.TanksThreat) is > 0 and var more ? 1 + more : OfTank) + (of.Own > 0 ? MightOf(pid).Attack * Mastered(statsOf(pid)) * of.Own : 0);
        e.Threat[pid] = e.Threat.GetValueOrDefault(pid) + threat;
    }

    /// <summary>Somebody heals a player who is fighting: the enemies of both notice it, and share the threat.</summary>
    void Soothe(long from, long whom, double healed, (double, double) of)
    {
        if (where(from) is not { } at || _fallen.ContainsKey(from)) return;
        var angry = _enemies.Values.Where(e => !e.Dead && e.Scene == at.Scene && (e.Attackers.Contains(whom) || e.Attackers.Contains(from))).ToArray();
        foreach (var e in angry)
        {
            if (e.Attackers.Contains(from)) Fighting(from, Environment.TickCount64); else Engage(e, from);
            Menace(e, from, healed * OfHealing / angry.Length, of);
        }
    }

    /// <summary>A taunt: the enemy turns to the player, who has more threat than anybody else from now on.</summary>
    void Provoke(Enemy e, long pid, int lasts)
    {
        if (e.Dead || _fallen.ContainsKey(pid) || where(pid)?.Scene != e.Scene) return;
        if (!e.Attackers.Contains(pid)) Engage(e, pid);
        var stats = statsOf(pid);
        double top = e.Threat.Values.DefaultIfEmpty().Max();
        e.Threat[pid] = Math.Max(e.Threat.GetValueOrDefault(pid), top + stats.Attack * Mastered(stats));
        e.Provoked = (pid, Environment.TickCount64 + Math.Clamp(lasts, 1000, 10_000));
        TurnTo(e, pid);
    }

    /// <summary>Only for the self-test.</summary>
    internal void Taunt(long uid, long pid, int lasts) { lock (_lock) Provoke(_enemies[uid], pid, lasts); }

    /// <summary>Whom it goes for: the one its programs let it hunt or who has taunted it, then the one with the most threat, then the nearest. Nobody who has run too far away.</summary>
    (long Pid, Place At, double Way) Foremost(Enemy e, long now)
    {
        long taunt = e.Attackers.Contains(e.Locked) ? e.Locked : now < e.Provoked.Until ? e.Provoked.By : 0;
        return e.Attackers.Select(pid => (Pid: pid, At: where(pid))).Where(t => t.At is { } at && at.Scene == e.Scene && Within(e, at))
            .Select(t => (t.Pid, At: t.At!, Way: Way(e.Npc, t.At!.X, t.At.Y))).OrderByDescending(t => Here(e, t.At)).ThenByDescending(t => t.Pid == taunt)
            .ThenByDescending(t => e.Threat.GetValueOrDefault(t.Pid) * (t.Pid == e.Aim ? Overtake : 1)).ThenBy(t => t.Way).FirstOrDefault();
    }

    /// <summary>
    /// Tells the clients what has changed. The client counts on hearing of nobody twice, neither coming nor going, so <see cref="Enemy.Listed"/> is what it knows.
    /// Everybody in sight gets the list of the enemy, and each player its own list of those who fight it.
    /// </summary>
    void TellThreat(Enemy e, long now)
    {
        long uid = e.Npc.Uid;
        long Of(long pid) => Math.Max(1, (long)Math.Min(e.Threat.GetValueOrDefault(pid), long.MaxValue / 2));
        var here = e.Attackers.Where(pid => where(pid)?.Scene == e.Scene).ToHashSet();
        foreach (long pid in e.Listed.Keys.Where(pid => !here.Contains(pid)).ToArray())
        {
            e.Listed.Remove(pid);
            messageToViewers(e.Scene, uid, [ThreatEntry, uid, pid, null]);
            if (_foes.GetValueOrDefault(pid)?.Remove(uid) == true && where(pid)?.Scene == e.Scene) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(ThreatEntry, pid, uid, null));
        }
        foreach (long pid in here.Where(pid => !e.Listed.ContainsKey(pid)))
        {
            e.Listed[pid] = Of(pid);
            messageToViewers(e.Scene, uid, [ThreatEntry, uid, pid, e.Listed[pid]]);
            if (!_foes.TryGetValue(pid, out var foes)) _foes[pid] = foes = [];
            if (foes.Add(uid)) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(ThreatEntry, pid, uid, 1));
        }
        if (now - e.ListedAt < NewsEvery) return;
        var news = new LuaTable();
        foreach (long pid in here) if (Of(pid) is var threat && threat != e.Listed[pid]) news.Set(pid, e.Listed[pid] = threat);
        if (news.Hash.Count == 0) return;
        e.ListedAt = now;
        messageToViewers(e.Scene, uid, [ThreatNews, uid, news]);
    }

    /// <summary>The whole list of an enemy, for a player who has just come.</summary>
    static byte[]? ThreatsOf(Enemy e)
    {
        if (e.Listed.Count == 0) return null;
        var all = new LuaTable();
        foreach (var (pid, threat) in e.Listed) all.Set(pid, threat);
        return Pickle.Pack(ThreatAll, e.Npc.Uid, all);
    }

    /// <summary>The fight is over for this enemy, and the clients hear it at once.</summary>
    void Calmed(Enemy e) { if (!e.Dead) Restore(e); e.Calm(); TellThreat(e, Environment.TickCount64); }
}
