namespace CloudriseReborn;

/// <summary>Posts to practise on: they never fall and never fight back, and afterwards they tell what each player has done to them.</summary>
sealed partial class Fight
{
    public sealed record Practice(double Damage, int Hits, int Critical, long From, long To)
    {
        /// <summary>From the first hit to the last. A single one counts as a second.</summary>
        public double Seconds => Math.Max(1, (To - From) / 1000.0);
        public override string ToString() => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{Damage / Seconds:N0} damage per second. {Damage:N0} in {Seconds:0.0} seconds, {Hits} hits, {100.0 * Critical / Math.Max(1, Hits):0}% critical");
    }

    /// <summary>A player has finished practising, and what came of it.</summary>
    public event Action<long, Practice>? Practised;

    /// <summary>The post is whole again before it would fall. Returns the damage, which stays below its health.</summary>
    static double Count(Enemy e, long pid, double damage, bool critical)
    {
        long now = Environment.TickCount64;
        damage = Math.Min(damage, e.MaxHp - 1);
        if (e.Hp <= damage) e.Hp = e.MaxHp;
        e.Practised[pid] = e.Practised.TryGetValue(pid, out var p) ? p with { Damage = p.Damage + damage, Hits = p.Hits + 1, Critical = p.Critical + (critical ? 1 : 0), To = now } : new(damage, 1, critical ? 1 : 0, now, now);
        return damage;
    }

    /// <summary>Nothing happens until everybody has stopped.</summary>
    void Endure(Enemy e, long now)
    {
        foreach (var (pid, p) in e.Practised.Where(p => now - p.Value.To > Calm).ToArray())
        {
            e.Practised.Remove(pid);
            Practised?.Invoke(pid, p);
        }
        if (e.Practised.Count > 0) return;
        // A mark or a curse somebody has just put on it stays until it runs out, some skills hurt only at its end or need it for the next one.
        if (Buffs.AllOf(e.Npc.Uid).Any(b => b.Time > 0 && !_enemies.ContainsKey(b.From))) return;
        Calmed(e);
        Buffs.Clear(e.Npc.Uid);
        TurnTo(e, 0);
        e.Hp = e.MaxHp;
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, 1, false));
    }

    /// <summary>Everything that was put there while the server runs goes. Returns how many.</summary>
    public int TakeAway(int scene)
    {
        lock (_lock)
        {
            var put = _enemies.Values.Where(e => e.Scene == scene && e.CalledBy == 0 && Combat.IsCreated(e.Npc.Uid)).ToArray();
            foreach (var e in put) { SendAway(e); _stage?.Leave(e.Npc.Uid); Dismiss(e); }
            return put.Length;
        }
    }
}
