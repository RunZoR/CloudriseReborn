namespace CloudriseReborn;

/// <summary>A boss who goes from one platform to another through rifts in space, see <see cref="Choreography.Rifts"/>. Players follow through them, or it fetches them.</summary>
sealed partial class Fight
{
    const double RiftReach = 150, LureReach = 1000; // effects 13170309 and 13170469 of the client
    const int LuresAt = 15;                         // seconds beside a rift, buff 2310
    const double PlatformReach = 6000, RiftLeash = 9000;
    const double FarthestRift = 12_000;
    // Our own choice: how long the boss waits for somebody to follow, how often it fetches one, and when it remembers those who stayed behind.
    const int WaitsFor = 12_000, FetchesEvery = 8000, Forgotten = 20_000;

    /// <summary>On which platform a place is. The first one is the ground, so whoever stands below another one is there.</summary>
    internal static int PlatformOf(Choreography.Rifts rifts, Place at)
    {
        int best = 0;
        double near = PlatformReach;
        for (int i = 1; i < rifts.Places.Length; i++)
            if (rifts.Places[i] is var p && at.Z > p[2] - 600 && Math.Sqrt((p[0] - at.X) * (p[0] - at.X) + (p[1] - at.Y) * (p[1] - at.Y)) is var way && way < near) (best, near) = (i, way);
        return best;
    }

    /// <summary>Whether the boss can get at somebody there.</summary>
    static bool Here(Enemy e, Place at) => e.Run is not { Plan.Rifts: { } rifts } run || PlatformOf(rifts, at) == run.Platform;

    /// <summary>Whether somebody there still belongs to the fight.</summary>
    static bool Within(Enemy e, Place at) => Way(e.Home, at.X, at.Y) <= (e.Run?.Plan.Rifts is null ? LeashOf(e) : RiftLeash);

    /// <summary>The boss opens a rift to another platform and is gone.</summary>
    void Cross(Enemy e, long life)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life || Buffs.IsHelpless(e.Npc.Uid) || e.Run is not { Plan.Rifts: { } rifts } run) return;
            int[] open = [.. Enumerable.Range(0, rifts.Places.Length).Where(k => rifts.Doors.ContainsKey($"{run.Platform}_{k}") && rifts.Doors.ContainsKey($"{k}_{run.Platform}"))];
            if (open.Length == 0) return;
            int next = open[Random.Shared.Next(open.Length)];
            foreach (string name in (string[])[$"{run.Platform}_{next}", $"{next}_{run.Platform}"])
                if (!IsOpen(run, name) && Appear(e, rifts.Npc, PlaceOn(e, rifts.Doors[name]), true) is { } door) run.Open[name] = door;
            long now = Environment.TickCount64;
            (run.Platform, run.FetchAt) = (next, now + WaitsFor);
            run.Behind.Clear();
            Shift(e, rifts.Places[next]);
            Note(e, now, $"goes to platform {next}");
        }
    }

    bool IsOpen(Choreography.Run run, string name) => run.Open.TryGetValue(name, out var door) && _enemies.ContainsKey(door.Npc.Uid);
    static Place PlaceOn(Enemy e, double[] at) => new(e.Map, at[0], at[1], at[2], at[3]);

    /// <summary>It is somewhere else at once. The clients get it anew, so that nobody sees it fly there.</summary>
    void Shift(Enemy e, double[] to)
    {
        (e.Goal, e.Then) = (null, null);
        e.Npc = e.Npc with { X = (float)to[0], Y = (float)to[1], Z = (float)Floor.At(e.Map, to[0], to[1], to[2]), Face = (float)to[3] };
        e.Base = e.Npc;
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([e.Npc.Uid]));
        Returned?.Invoke(e);
    }

    /// <summary>Called four times a second: who goes through a rift, whom the boss fetches and what comes out if somebody stays beside one.</summary>
    void Shifts(Enemy e, long now, List<(long, long)> fell)
    {
        if (e.Run is not { Plan.Rifts: { } rifts } run || e.Attackers.Count == 0 && e.Aim == 0) return;
        bool second = now >= run.LureAt;
        if (second) run.LureAt = now + 1000;
        foreach (long pid in playersOn(e.Scene))
        {
            if (_fallen.ContainsKey(pid) || where(pid) is not { } at || at.Scene != e.Scene) continue;
            foreach (var (name, door) in run.Open)
            {
                if (!_enemies.ContainsKey(door.Npc.Uid) || Math.Abs(door.Npc.Z - at.Z) > 500) continue;
                double way = Way(door.Npc, at.X, at.Y);
                if (way <= RiftReach && now >= run.Passed.GetValueOrDefault(pid))
                {
                    run.Passed[pid] = now + 1500;
                    string[] ends = name.Split('_');
                    if (Carry(pid, Exit(e, rifts.Doors[$"{ends[1]}_{ends[0]}"]), 0.5, FarthestRift)) Shake(e, pid, rifts, fell);
                    break;
                }
                // Those who fight close to the boss are left alone, the client only counts for masteries with range
                if (second && rifts.Lures != 0 && way <= LureReach && Way(e.Npc, at.X, at.Y) > 800)
                {
                    Buffs.Give(pid, rifts.Lured, 1, 1500, e.Npc.Uid);
                    int stack = Buffs.Find(pid, rifts.Lured)?.Stack ?? 0;
                    if (stack == LuresAt / 2 + 1) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(World.Warning("red", "Stay away from the rifts!")));
                    if (stack >= LuresAt)
                    {
                        Buffs.Remove(pid, rifts.Lured);
                        if (Appear(e, rifts.Lures, new(e.Map, door.Npc.X, door.Npc.Y, Floor.At(e.Map, door.Npc.X, door.Npc.Y, door.Npc.Z - 200), door.Npc.Face), false) is { } lured) lured.Threat[pid] = 100;
                    }
                    break;
                }
            }
        }
        var all = Fighters(e, true).Select(pid => (Pid: pid, Away: !Here(e, where(pid)!))).ToArray();
        foreach (var (pid, away) in all) if (!away) run.Behind.Remove(pid); else run.Behind.TryAdd(pid, now);
        if (now < run.FetchAt || e.ShellBroken || Buffs.IsHelpless(e.Npc.Uid) || now < e.SingsUntil) return;
        long who = all.Length > 0 && all.All(p => p.Away) ? Foremost(e, now).Pid : all.Where(p => p.Away && now - run.Behind[p.Pid] >= Forgotten).OrderBy(p => run.Behind[p.Pid]).FirstOrDefault().Pid;
        if (who == 0) return;
        run.FetchAt = now + FetchesEvery;
        if (!Carry(who, Exit(e, [e.Npc.X, e.Npc.Y, e.Npc.Z + 200, e.Npc.Face + 180]), 0.5, FarthestRift)) return;
        run.Passed[who] = now + 1500;
        Shake(e, who, rifts, fell);
        Note(e, now, "fetches somebody");
    }

    /// <summary>Two meters behind a rift, as in the client. Rifts hang in the air.</summary>
    static Place Exit(Enemy e, double[] door)
    {
        double turn = door[3] * Math.PI / 180, x = door[0] - Math.Cos(turn) * 200, y = door[1] - Math.Sin(turn) * 200;
        return new(e.Map, x, y, Floor.At(e.Map, x, y, door[2] - 200), door[3] + 180);
    }

    void Shake(Enemy e, long pid, Choreography.Rifts rifts, List<(long, long)> fell)
    {
        foreach (var (buff, lasts) in rifts.Shocks) Buffs.Give(pid, buff, 1, lasts, e.Npc.Uid);
        Hurt(pid, e.Npc.Uid, Worth(e, 0) * rifts.Hurt, false, 0, rifts.Effect, false, fell);
    }

    /// <summary>The fight is over. Without rifts nobody gets down from a platform, so everybody comes back to the first.</summary>
    void Gather(Enemy e, bool dead)
    {
        if (e.Run is not { Plan.Rifts: { } rifts } run) return;
        if (!dead && run.Platform != 0) Shift(e, rifts.Places[0]);
        (run.Platform, e.Base) = (0, null);
        _ = Later(dead ? 3000 : 500, () =>
        {
            lock (_lock)
                foreach (long pid in playersOn(e.Scene))
                    if (where(pid) is { } at && at.Scene == e.Scene && PlatformOf(rifts, at) != 0) Carry(pid, PlaceOn(e, rifts.Places[0]), 0.5, FarthestRift);
        });
    }

    /// <summary>What a zone with Sends does: whoever stands in it is on another platform.</summary>
    void Send(Enemy e, long pid)
    {
        if (e.Run is not { Plan.Rifts: { } rifts } run) return;
        int to = (run.Platform + 1 + Random.Shared.Next(rifts.Places.Length - 1)) % rifts.Places.Length;
        long now = Environment.TickCount64;
        run.Passed[pid] = now + 1500;
        run.FetchAt = Math.Max(run.FetchAt, now + WaitsFor); // whoever is alone would be back at once
        Carry(pid, PlaceOn(e, rifts.Places[to]), 0.5, FarthestRift);
    }

    /// <summary>A ball goes slowly ahead of the boss and hurts whoever it touches. An open rift takes it to the other side.</summary>
    async Task Drift(Enemy e, Choreography.Step step, Choreography.Zone z)
    {
        const int Beat = 250;
        Choreography.Run? run;
        Place at;
        long uid = 0, ends = Environment.TickCount64 + (long)(z.Lasts * 1000), passed = 0;
        var next = new Dictionary<long, long>();
        void Show(Place start)
        {
            uid = Interlocked.Increment(ref _nextThing);
            double turn = start.Face * Math.PI / 180, left = Math.Max(0, ends - Environment.TickCount64) / 1000.0 * z.Drifts;
            frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnter, World.EnterDummy(uid, z.Thing, start, e.Npc.Uid, 0, z.Radius, true, ""));
            frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnterFinish, World.EnterFinish(uid));
            frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(uid, start, start with { X = start.X + Math.Cos(turn) * left, Y = start.Y + Math.Sin(turn) * left }, z.Drifts));
        }
        lock (_lock)
        {
            run = e.Run;
            double turn = e.Npc.Face * Math.PI / 180;
            at = new(e.Map, e.Npc.X + Math.Cos(turn) * 200, e.Npc.Y + Math.Sin(turn) * 200, e.Npc.Z + 300, e.Npc.Face);
            Show(at);
        }
        for (long last = Environment.TickCount64; ;)
        {
            await Task.Delay(Beat);
            var fell = new List<(long Pid, long Death)>();
            lock (_lock)
            {
                long now = Environment.TickCount64;
                if (now >= ends || e.Dead || e.Run != run || e.Attackers.Count == 0) break;
                double turn = at.Face * Math.PI / 180, way = z.Drifts * (now - last) / 1000;
                last = now;
                at = at with { X = at.X + Math.Cos(turn) * way, Y = at.Y + Math.Sin(turn) * way };
                if (run?.Plan.Rifts is { } rifts && now >= passed)
                    foreach (var (name, door) in run.Open)
                        if (_enemies.ContainsKey(door.Npc.Uid) && Math.Abs(door.Npc.Z - at.Z) < 600 && Way(door.Npc, at.X, at.Y) <= z.Radius)
                        {
                            string[] sides = name.Split('_');
                            frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([uid]));
                            at = Exit(e, rifts.Doors[$"{sides[1]}_{sides[0]}"]);
                            at = at with { Z = at.Z + 300 };
                            passed = now + 5000;
                            Show(at);
                            break;
                        }
                foreach (long pid in Fighters(e, true))
                {
                    if (next.GetValueOrDefault(pid) > now || where(pid) is not { } there || Math.Abs(there.Z + 300 - at.Z) > 500 || Way(there, at) > z.Radius + Body) continue;
                    next[pid] = now + (long)(z.Every * 1000) - 50;
                    Hurt(pid, e.Npc.Uid, Worth(e, 0) * Buffs.AttackOf(e.Npc.Uid) * z.Ratio, false, step.Skill, z.Effect, false, fell);
                }
            }
            foreach (var (pid, death) in fell) playerDied(pid, death, true);
        }
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([uid]));
    }

    /// <summary>A player is taken to another place of the fight. False if he has fallen, is there already, or it is too far.</summary>
    bool Carry(long pid, Place to, double seconds, double farthest)
    {
        if (_fallen.ContainsKey(pid) || where(pid) is not { } at || at.Map != to.Map) return false;
        double way = Math.Sqrt((to.X - at.X) * (to.X - at.X) + (to.Y - at.Y) * (to.Y - at.Y) + (to.Z - at.Z) * (to.Z - at.Z));
        if (way < 1 || way > farthest) return false;
        Halt(pid);
        if (way > StepAtMost) Lifted?.Invoke(pid, at with { X = to.X, Y = to.Y, Z = to.Z }); else Carry(pid, to.X, to.Y, to.Z, way / seconds);
        return true;
    }
}
