namespace CloudriseReborn;

/// <summary>What a fight does to everybody all the time, beside the skills: cold and moods. And the shield a boss puts up before it falls. Which boss does so says its file, see <see cref="Choreography"/>.</summary>
sealed partial class Fight
{
    const double WarmReach = 300; // effect 13170310 of the client
    const int Melts = 20;         // buff 1879: with so much warmth nobody stays frozen
    const int FireReturns = 30_000; // a fire that went out, our own choice

    /// <summary>Called for each boss in a fight, does something twice a second.</summary>
    void Sense(Enemy e, long now)
    {
        if (e.Run is not { } run || now < run.SensesAt || run.Plan is { Cold: null, Moods: null, Wounds: [], Jail: null, Near: null, Shakes.Count: 0 } && run is { Phase.Gloom: null, Dim: false }) return;
        run.SensesAt = now + 500;
        run.Senses++;
        var there = Fighters(e).Select(pid => (Pid: pid, At: where(pid)!)).ToArray();
        if (run.Plan.Cold is { } cold) Chill(e, run, cold, there, now);
        if (run.Senses % 2 == 0) foreach (var (pid, _) in there) if (LifeOf(pid) >= 0.999) foreach (int wound in run.Plan.Wounds) if (Buffs.Has(pid, wound)) Buffs.Lose(pid, wound, 1);
        foreach (var (buff, falls) in run.Plan.Shakes)
            foreach (var (pid, at) in there) if (Buffs.Has(pid, buff) && at.Z - Floor.At(e.Map, at.X, at.Y, e.Ground.Z) > Jump) Buffs.Lose(pid, buff, falls);
        if (run.Held.Count > 0) Unlock(run);
        if (run.Senses % 2 == 0) Darken(e, run, there);
        if (run.Senses % 2 == 0 && run.Plan.Near is { Buff: > 0 } near && Friends(e).Any(o => Way(e.Npc, o.Npc.X, o.Npc.Y) <= near.Reach)) Buffs.Give(e.Npc.Uid, near.Buff, 1, 0, e.Npc.Uid);
        if (run.Plan.Moods is { } moods && run.Senses % 2 == 0) Feel(e, run, moods, there);
    }

    /// <summary>The others it fights along with, see <see cref="Choreography.Near"/>.</summary>
    Enemy[] Friends(Enemy e) => e.Run?.Plan.Near is { } near ? [.. _enemies.Values.Where(o => o != e && o.Scene == e.Scene && !o.Dead && near.Npcs.Contains(o.Npc.Tid))] : [];

    IEnumerable<long> Guilty(Enemy e) => e.Run?.Plan.Jail is { } jail ? Fighters(e).Where(pid => !e.Run.Held.ContainsKey(pid) && Buffs.Find(pid, jail.Buff)?.Stack >= jail.From) : [];

    /// <summary>Everybody with enough of the buff is locked up until somebody destroys the prison.</summary>
    void Lock(Enemy e, long life)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life || e.Run is not { Plan.Jail: { } jail } run) return;
            foreach (long pid in Guilty(e).ToArray())
            {
                if (where(pid) is not { } at || Appear(e, jail.Npc, at, true) is not { } prison) continue;
                Buffs.Remove(pid, jail.Buff);
                Bless(pid, e.Npc.Uid, [new(jail.Holds, 1, 0)]);
                run.Held[pid] = prison;
                Note(e, Environment.TickCount64, "locks somebody up");
            }
        }
    }

    void Unlock(Choreography.Run run, bool all = false)
    {
        foreach (var (pid, prison) in run.Held.ToArray())
        {
            bool open = prison.Dead || !_enemies.ContainsKey(prison.Npc.Uid);
            if (!all && !open && !_fallen.ContainsKey(pid)) continue;
            run.Held.Remove(pid);
            if (!open) Dismiss(prison);
            Buffs.Remove(pid, run.Plan.Jail!.Holds);
            Pace(pid);
        }
    }

    /// <summary>Each helper of this kind mends the boss and its friends, unless a player stands between them.</summary>
    void Mend(Enemy e, Choreography.Step step, int after)
    {
        long life = e.Life;
        _ = Later(after, () =>
        {
            lock (_lock)
            {
                if (e.Dead || e.Life != life) return;
                var there = Fighters(e, true).Select(pid => where(pid)!).ToArray();
                foreach (var h in Kind(e, step.By))
                    foreach (var o in Friends(e).Prepend(e))
                    {
                        double way = Way(h.Npc, o.Npc.X, o.Npc.Y);
                        var line = Feet(h) with { Face = Math.Atan2(o.Npc.Y - h.Npc.Y, o.Npc.X - h.Npc.X) * 180 / Math.PI };
                        if (o.Hp >= o.MaxHp || there.Any(p => Covers(line, p.X, p.Y, p.Z, 4, way, 100))) continue;
                        o.Hp = Math.Min(o.MaxHp, o.Hp + o.MaxHp * step.Mends / 100);
                        frameToViewers(o.Scene, o.Npc.Uid, World.SyncUpdate, World.Health(o.Npc.Uid, o.Hp / o.MaxHp, true));
                    }
            }
        });
    }

    /// <summary>
    /// The buff counts warmth: 100 at first, one less each second down to 50, more beside a fire or a warmer player, who loses as much. Hits take the rest, see <see cref="Cool"/>.
    /// </summary>
    void Chill(Enemy e, Choreography.Run run, Choreography.Cold cold, (long Pid, Place At)[] there, long now)
    {
        int Warmth(long pid) => Buffs.Find(pid, cold.Buff)?.Stack ?? 0;
        void Warm(long pid, int by)
        {
            if (by > 0) Buffs.Give(pid, cold.Buff, by, 0, e.Npc.Uid);
            if (Warmth(pid) >= Melts && run.Frozen.Remove(pid)) Buffs.Remove(pid, cold.Frozen);
        }
        foreach (var (pid, _) in there) if (Warmth(pid) == 0 && !run.Frozen.ContainsKey(pid)) Warm(pid, 100); // new, or raised again
        foreach (long gone in run.Frozen.Keys.Where(pid => _fallen.ContainsKey(pid)).ToArray()) run.Frozen.Remove(gone);
        if (run.Senses % 2 == 0) foreach (var (pid, _) in there) if (Warmth(pid) > 50) Buffs.Lose(pid, cold.Buff, 1);
        foreach (var (pid, at) in there)
            foreach (var (other, place) in there)
                if (Way(at, place) <= WarmReach && (Warmth(pid) - Warmth(other)) / 5 is > 0 and var some) { Buffs.Lose(pid, cold.Buff, some); Warm(other, some); }
        foreach (var fire in Kind(e, cold.Fire))
        {
            bool burns = Buffs.Has(fire.Npc.Uid, cold.Burning);
            // With its body, as for every other area: it stops 300 away from its target, so whoever stood right in a fire could have kept it burning
            if (burns && Way(fire.Npc, e.Npc.X, e.Npc.Y) <= WarmReach + Body) { PutOut(run, cold, fire, now); continue; }
            if (!burns && now >= run.Dark.GetValueOrDefault(fire.Npc.Uid)) { Buffs.Give(fire.Npc.Uid, cold.Burning, 1, 0, fire.Npc.Uid); burns = true; }
            if (burns) foreach (var (pid, at) in there) if (Way(fire.Npc, at.X, at.Y) <= WarmReach) Warm(pid, 3);
        }
    }

    static double Way(Place a, Place b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    void PutOut(Choreography.Run run, Choreography.Cold cold, Enemy fire, long now)
    {
        Buffs.Remove(fire.Npc.Uid, cold.Burning);
        run.Dark[fire.Npc.Uid] = now + FireReturns;
    }

    /// <summary>A hit takes warmth. Without any left one is frozen. Whoever has been frozen for a while does not survive another one where the plan says so.</summary>
    void Cool(Enemy e, long pid, int by, List<(long, long)> fell)
    {
        if (e.Run is not { Plan.Cold: { } cold } run) return;
        long now = Environment.TickCount64;
        if (run.Frozen.TryGetValue(pid, out long since))
        {
            if (cold.Shatters && now - since > 2500) Hurt(pid, e.Npc.Uid, statsOf(pid).Health * 20, true, 0, 0, false, fell);
            return;
        }
        if (by <= 0) return;
        Buffs.Lose(pid, cold.Buff, by);
        if (Buffs.Has(pid, cold.Buff)) return;
        run.Frozen[pid] = now;
        Buffs.Give(pid, cold.Frozen, 1, 0, e.Npc.Uid);
    }

    /// <summary>Ten seconds in full health please, five seconds wounded worry. One takes the other away before it grows.</summary>
    void Feel(Enemy e, Choreography.Run run, Choreography.Moods moods, (long Pid, Place At)[] there)
    {
        foreach (var (pid, _) in there)
        {
            bool well = LifeOf(pid) >= 1;
            var (was, seconds) = run.Felt.GetValueOrDefault(pid);
            seconds = was == well ? seconds + 1 : 1;
            if (seconds >= (well ? 10 : 5))
            {
                seconds = 0;
                var (more, less) = well ? (moods.Joy, moods.Worry) : (moods.Worry, moods.Joy);
                if (Buffs.Has(pid, less)) Buffs.Lose(pid, less, 1); else Buffs.Give(pid, more, 1, 0, e.Npc.Uid);
            }
            run.Felt[pid] = (well, seconds);
        }
    }

    /// <summary>The boss feeds on what everybody feels: two thirds of it become its own strength.</summary>
    void Drain(Enemy e, long life)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life || Buffs.IsHelpless(e.Npc.Uid) || e.Run?.Plan.Moods is not { } moods) return;
            int all = 0;
            foreach (long pid in Fighters(e))
                foreach (int mood in moods.All) if (Buffs.Find(pid, mood) is { } b) { all += b.Stack; Buffs.Remove(pid, mood); }
            if (all * 2 / 3 is > 0 and var strength) Buffs.Give(e.Npc.Uid, moods.Strength, strength, 0, e.Npc.Uid);
            Note(e, Environment.TickCount64, $"drains {all}");
        }
    }

    /// <summary>With its golden shell gone a boss can put up a shield before it falls. Returns false if it has none.</summary>
    bool Guards(Enemy e)
    {
        if (e.Run is not { Plan.Guard: { } guard } run) return false;
        long now = Environment.TickCount64;
        e.Life++; // what it has begun does not land any more
        e.SingsUntil = 0;
        e.Guard = e.MaxHp * guard.Health / 100;
        var attack = Scripted(Combat.AttacksOf(e.Npc.Tid), guard.Skill);
        Stand(e, now);
        Buffs.Give(e.Npc.Uid, guard.Buff, 1, attack.Sing, e.Npc.Uid);
        var at = Feet(e);
        frameToViewers(e.Scene, e.Npc.Uid, World.MoveCombat, World.Casting(e.Npc.Uid, at, attack.Skill, e.Aim, at));
        if (guard.Warn != "") messageToViewers(e.Scene, e.Npc.Uid, World.Warning("red", guard.Warn));
        e.NextAct = now + attack.Lasts + 200;
        run.Hold(attack.Lasts);
        Note(e, now, "puts up a shield");
        long life = e.Life, target = e.Aim;
        _ = Later(attack.Sing, () =>
        {
            lock (_lock)
            {
                if (e.Dead || e.Life != life || e.Guard <= 0) return;
                e.Guard = 0;
                Buffs.Remove(e.Npc.Uid, guard.Buff);
                e.Shell = e.MostShell;
                TellShell(e);
            }
            foreach (var hit in Combat.HitsOf(guard.Skill)?.Hits ?? [])
                _ = Later(hit.Time, () => Land(e, life, target, at, at, attack with { Strength = guard.Damage, Cools = guard.Cools }, hit, null));
        });
        return true;
    }

    /// <summary>The shield takes the damage first. Returns what is left of it.</summary>
    double AgainstGuard(Enemy e, double damage)
    {
        double part = Math.Min(e.Guard, damage);
        e.Guard -= part;
        if (e.Guard > 0) return 0;
        if (e.Run?.Plan.Guard is { } guard) Buffs.Remove(e.Npc.Uid, guard.Buff);
        Shatter(e);
        return damage - part;
    }

    /// <summary>A plant grows into an enemy unless somebody comes close in time.</summary>
    void Grows(Enemy e, Enemy plant, Choreography.Zone z, long until)
    {
        lock (_lock)
        {
            if (e.Dead || plant.Dead || !_enemies.ContainsKey(plant.Npc.Uid)) return;
            foreach (long pid in Fighters(e))
                if (where(pid) is { } at && Way(plant.Npc, at.X, at.Y) <= z.Melts)
                {
                    if (e.Run?.Frozen.ContainsKey(pid) == false) Cool(e, pid, 10, []);
                    Dismiss(plant);
                    return;
                }
            if (Environment.TickCount64 < until) { _ = Later(300, () => Grows(e, plant, z, until)); return; }
            var place = new Place(e.Map, plant.Npc.X, plant.Npc.Y, plant.Npc.Z, 0);
            Dismiss(plant);
            Appear(e, plant.Npc.Tid, place, false);
        }
    }
}
