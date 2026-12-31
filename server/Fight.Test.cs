namespace CloudriseReborn;

sealed partial class Fight
{
    // Practice posts cannot be thrown. Supply just the target recorded by the opening effect.
    internal void SetThrownTargetForTest(long pid, long target) { lock (_lock) _stage!.Of(pid)!.Remember("Combat.Vocation.qwTgUpTargetUID", target); }
    internal bool HasThrownForTest(long pid) { lock (_lock) return _stage!.Of(pid)!.Note("Combat.Vocation.qwTgUpTargetUID") is long and > 0; }
    internal int StackForTest(long uid, int tid) { lock (_lock) return Buffs.Find(uid, tid)?.Stack ?? 0; }
    internal void DentForTest(Enemy e, double by) { lock (_lock) Dent(e, by); }
    internal void LoseForTest(Enemy e, long pid, double damage) { lock (_lock) Lose(e, pid, damage, false, 0, 0, false, []); }
    internal void BreakForTest(Enemy e, long by = 0) { lock (_lock) Break(e, by); }
    internal double HarderForTest(Enemy e, Choreography.Zone z, long pid) { lock (_lock) return Harder(e, z, pid); }
    /// <summary>How hard a blow of this strength would hit an enemy.</summary>
    internal double BlowForTest(Enemy e, long pid, double mean) { lock (_lock) return Blow(e, pid, Stats.Bare, mean, true).Damage; }
    internal double AttackForTest(long uid) { lock (_lock) return Buffs.AttackOf(uid); }
    internal bool HasBuffForTest(long uid, int tid) { lock (_lock) return Buffs.Has(uid, tid); }
    internal bool HasMarkerForTest(long pid) { lock (_lock) return _stage!.Of(pid)!.Things.Any(d => d.Tid == 1030011 && d.Spot.X == 2000 && d.Spot.Y == 0); }

    internal void InterruptForTest(long pid) { lock (_lock) _stage!.Interrupt(pid); }

    internal double ProbeFlight(long pid, double speed, double x, double y, double z, Lua.Table? offsets = null)
    {
        lock (_lock)
        {
            var row = new Lua.Table { ["fly_speed"] = speed, ["fly_gfx_params"] = offsets };
            return new Stage.EffectAct(_stage!, _stage!.Of(pid)!, 0, row, null, new(x, y, z), null, null).FlightTime();
        }
    }

    internal double ProbeCast(long pid, double ms, bool ignore = false)
    {
        lock (_lock) return _stage!.ProbeCast(pid, ms, ignore);
    }

    sealed partial class Stage
    {
        public double ProbeCast(long pid, double ms, bool ignore)
        {
            var owner = Player(pid);
            var row = new Lua.Table { ["cast_time"] = ms, ["ignore_cast_acc"] = ignore };
            var act = new SkillAct(this, owner, 0, row, 0, owner.Spot, new());
            Safely("cast test", () => { act.Begin(); act.Finish(3); });
            return Lua.Real(row["cast_time"]);
        }
    }

    /// <summary>After how many milliseconds ordinary enemies stand there again. A test that plays the whole story does not wait for them.</summary>
    internal int EnemiesReturn = ReturnTime;

    /// <summary>A living enemy of one of these kinds. Only for the self-test, like the rest here.</summary>
    internal Enemy? Find(int scene, int[] tids) { lock (_lock) return _enemies.Values.FirstOrDefault(e => e.Scene == scene && !e.Dead && tids.Contains(e.Npc.Tid)); }

    /// <summary>As if this player had scratched the enemy.</summary>
    internal void Provoke(Enemy e, long pid) { lock (_lock) if (!e.Dead) { e.Attackers.Add(pid); Fighting(pid, Environment.TickCount64); } }

    /// <summary>An enemy strikes a player this hard.</summary>
    internal void HurtForTest(long pid, long from, double damage) { lock (_lock) Hurt(pid, from, damage, true, 0, 0, false, _fell); }

    /// <summary>A buff from somebody else, as its effect would give it.</summary>
    internal bool Bestow(long owner, long from, int buff) { lock (_lock) { Bless(owner, from, [new(buff, 1, 0)]); return Buffs.Has(owner, buff); } }
    internal void Strip(long owner, int buff) { lock (_lock) { Buffs.Remove(owner, buff); if (!_enemies.ContainsKey(owner)) Pace(owner); } }

    /// <summary>An enemy hits a player. Returns how much of its health the player has left.</summary>
    internal double Smite(long pid, long from, int through = 0) { lock (_lock) { Hurt(pid, from, 100, true, 1, 1, false, [], through); return LifeOf(pid); } }

    /// <summary>Nobody fights this player any more, and it is calm at once.</summary>
    internal void Appease(long pid) { lock (_lock) { foreach (var e in _enemies.Values) if (e.Attackers.Remove(pid)) e.Threat.Remove(pid); _players.Remove(pid); } }

    /// <summary>Ends enemies of a map at once, as if these players had fought them. Only for the self-test.</summary>
    internal int Finish(int scene, Func<Enemy, bool> which, params long[] by)
    {
        var died = new List<(Enemy Enemy, long[] By)>();
        lock (_lock)
            foreach (var e in _enemies.Values.Where(e => e.Scene == scene && !e.Dead && which(e)).ToArray())
            {
                e.Hp = 0;
                SendAway(e);
                died.Add((e, by));
            }
        Bury(died);
        return died.Count;
    }
}
