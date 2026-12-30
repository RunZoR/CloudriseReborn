namespace CloudriseReborn;

sealed partial class Fight
{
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

    /// <summary>A living enemy of one of these kinds. Only for the self-test, like the rest here.</summary>
    internal Enemy? Find(int scene, int[] tids) { lock (_lock) return _enemies.Values.FirstOrDefault(e => e.Scene == scene && !e.Dead && tids.Contains(e.Npc.Tid)); }

    /// <summary>As if this player had scratched the enemy.</summary>
    internal void Provoke(Enemy e, long pid) { lock (_lock) if (!e.Dead) { e.Attackers.Add(pid); Fighting(pid, Environment.TickCount64); } }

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
