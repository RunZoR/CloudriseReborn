namespace CloudriseReborn;

sealed partial class Fight
{
    internal void InterruptForTest(long pid) { lock (_lock) _stage!.Interrupt(pid); }

    internal Action<int>? FlightStartedForTest { get; set; }

    internal double? ActiveCastTime(long pid) { lock (_lock) return _stage?.Of(pid)?.Using?.Number("cast_time"); }

    /// <summary>How long something flies to this place.</summary>
    internal double ProbeFlight(long pid, double speed, double x, double y, double z, Lua.Table? offsets = null)
    {
        lock (_lock)
        {
            var row = new Lua.Table { ["fly_speed"] = speed, ["fly_gfx_params"] = offsets };
            return new Stage.EffectAct(_stage!, _stage!.Of(pid)!, 0, row, null, new(x, y, z), null, null).FlightTime();
        }
    }

    /// <summary>After how many milliseconds ordinary enemies stand there again. A test that plays the whole story does not wait for them.</summary>
    internal int EnemiesReturn = ReturnTime;

    /// <summary>A living enemy of one of these kinds. Only for the self-test, like the rest here.</summary>
    internal Enemy? Find(int scene, int[] tids) { lock (_lock) return _enemies.Values.FirstOrDefault(e => e.Scene == scene && !e.Dead && tids.Contains(e.Npc.Tid)); }

    /// <summary>As if this player had scratched the enemy.</summary>
    internal void Provoke(Enemy e, long pid) { lock (_lock) if (!e.Dead) { e.Attackers.Add(pid); Fighting(pid, Environment.TickCount64); } }

    /// <summary>Wears the golden shell of an enemy down.</summary>
    internal void DentForTest(Enemy e, double by) { lock (_lock) Dent(e, by); }
    internal void LoseForTest(Enemy e, long pid, double damage) { lock (_lock) Lose(e, pid, damage, false, 0, 0, false, []); }
    internal void BreakForTest(Enemy e, long by = 0) { lock (_lock) Break(e, by); }
    /// <summary>What is left of a hit that goes through any armour.</summary>
    internal double BlowForTest(Enemy e, long pid, double mean) { lock (_lock) return Blow(e, MightOf(pid), mean, new(1), by: pid).Damage; }

    /// <summary>Nobody fights this player any more, and it is calm at once.</summary>
    internal void Appease(long pid) { lock (_lock) { foreach (var e in _enemies.Values) if (e.Attackers.Remove(pid)) e.Threat.Remove(pid); _players.Remove(pid); } }

    /// <summary>A blow that takes so much of a player, by an enemy.</summary>
    internal void StrikeForTest(long pid, long from, double damage)
    {
        lock (_lock) Hurt(pid, from, damage * 3, false, 0, 0, false, _fell); // three times as much, armour takes its part
        Settle();
    }

    /// <summary>What a row says for somebody at the moment, with all that his passives and buffs change.</summary>
    internal double NumberForTest(long who, string kind, int id, string name) { lock (_lock) return Lua.Number(_stage?.Row(who, kind, id)?[name]) is { } n ? Lua.Real(n) : double.NaN; }

    /// <summary>How much of his health a player has left.</summary>
    internal double LifeOfTest(long pid) { lock (_lock) return _fallen.ContainsKey(pid) ? 0 : _players.TryGetValue(pid, out var p) ? p.Part : 1; }

    /// <summary>So much of his health a player has from now on.</summary>
    internal void LifeForTest(long pid, double part) { lock (_lock) if (_players.TryGetValue(pid, out var p)) p.Part = part; }

    internal int HeartsForTest(int scene) { lock (_lock) return HeartsOn(scene); }
    /// <summary>So many stacks of a buff at once, from somebody.</summary>
    internal void GiveForTest(long who, int buff, long from, int stacks) { lock (_lock) Buffs.Give(who, buff, stacks, 0, from); }

    /// <summary>Posts to practise on cannot be thrown. This supplies just the target the opening effect would have noted.</summary>
    internal bool HasBuffForTest(long uid, int tid) { lock (_lock) return Buffs.Has(uid, tid); }
    internal int StacksForTest(long uid, int tid) { lock (_lock) return Buffs.Find(uid, tid)?.Stack ?? 0; }
    internal bool HasThingForTest(long uid, int tid) { lock (_lock) return _stage!.Of(uid)!.Things.Any(d => d.Tid == tid && !d.Over); }
    /// <summary>A blow that takes a share of the health, with all that follows from it.</summary>
    internal void BlowForTest(long pid, Enemy e, double share)
    {
        var died = new List<(Enemy Enemy, long[] By)>();
        lock (_lock) Lose(e, pid, e.MaxHp * share, false, 1, 0, false, died);
        Bury(died);
        Settle();
    }
    /// <summary>The same kind of blow, but with all that protects an enemy. Says what became of it.</summary>
    internal string StruckForTest(long pid, Enemy e, double share)
    {
        var died = new List<(Enemy Enemy, long[] By)>();
        lock (_lock)
        {
            if (e.Dead || !_enemies.ContainsKey(e.Npc.Uid)) return "dead";
            if (e.Airy) return "not there";
            if (IsGuarded(e)) return "guarded";
            if (IsImmune(e.Npc.Uid, 0)) return "immune";
            double through = Buffs.Through(e.Npc.Uid);
            if (through <= 0) return "protected";
            Lose(e, pid, e.MaxHp * share * Math.Min(3, through), false, 1, 0, false, died);
            Dent(e, e.MostShell * share * 5);
        }
        Bury(died);
        Settle();
        return "hit";
    }
    /// <summary>Where the projectiles of one kind are that somebody has sent off.</summary>
    internal (double X, double Y)[] ShotsForTest(long uid, int tid) { lock (_lock) return [.. _stage!.Of(uid)!.Shots.Where(s => s.Tid == tid).Select(s => s.Spot).Select(s => (s.X, s.Y))]; }
    internal void SetThrownTargetForTest(long pid, long target) { lock (_lock) _stage!.Of(pid)!.Remember("Combat.Vocation.qwTgUpTargetUID", target); }
    internal bool HasThrownForTest(long pid) { lock (_lock) return _stage!.Of(pid)!.Note("Combat.Vocation.qwTgUpTargetUID") is long and > 0; }
    /// <summary>Whether an enemy, or a thing a player has put in its place, has this buff.</summary>
    internal bool HasMarkForTest(long pid, long uid, int tid) { lock (_lock) return Buffs.Has(uid, tid) || _stage!.Of(pid)!.Things.Any(d => Buffs.Has(d.Body.Uid, tid)); }
    internal bool HasMarkerForTest(long pid) { lock (_lock) return _stage!.Of(pid)!.Things.Any(d => d.Tid == 1030011 && d.Spot.X == 2000 && d.Spot.Y == 0); }
    /// <summary>An enemy strikes a player this hard.</summary>
    internal void HurtForTest(long pid, long from, double damage) { lock (_lock) Hurt(pid, from, damage, true, 0, 0, false, _fell); }

    /// <summary>Somebody gets an effect, from whomever. False if he is protected from it.</summary>
    internal bool Bestow(long owner, long from, int buff) { lock (_lock) { Bless(owner, from, [new(buff, 1, 0)]); return Buffs.Has(owner, buff); } }

    /// <summary>A buff ends as if its time were over.</summary>
    internal void EndForTest(long who, int buff)
    {
        lock (_lock) foreach (var b in Buffs.AllOf(who).Where(b => b.Tid == buff).ToArray()) Buffs.Alter(who, b.Uid, stack: 0);
        Settle();
    }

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
    /// <summary>A boss takes up the fight with a player.</summary>
    internal void EngageForTest(int scene, int tid, long pid) { lock (_lock) foreach (var e in _enemies.Values.Where(e => e.Scene == scene && e.Npc.Tid == tid && !e.Dead).ToArray()) Engage(e, pid); }
    /// <summary>The bosses of a copy let go of everybody.</summary>
    internal void LetGoForTest(int scene) { lock (_lock) foreach (var e in _enemies.Values.Where(e => e.Scene == scene && e.Npc.Boss)) e.Calm(); }
    internal double HarderForTest(Enemy e, Choreography.Zone z, long pid) { lock (_lock) return Harder(e, z, pid); }
    internal int StackForTest(long uid, int tid) { lock (_lock) return Buffs.Find(uid, tid)?.Stack ?? 0; }
    internal double AttackForTest(long uid) { lock (_lock) return Buffs.AttackOf(uid); }
}
