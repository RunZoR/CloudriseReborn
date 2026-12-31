namespace CloudriseReborn;

/// <summary>
/// What the fights of the Firestone Grave of Dreams brought: a boss who hides in the dark until somebody lights it up, a burning line between two players, walls of fire,
/// slabs that go around the boss and keep attacks off, and waves that run outwards. See <see cref="Choreography"/>.
/// </summary>
sealed partial class Fight
{
    const double SlabWide = 45; // dummy 3332025 of the client

    /// <summary>What the boss wears belongs to the phase.</summary>
    void Attire(Enemy e, Choreography.Run run)
    {
        var wears = run.Phase.Wears;
        if (run.Worn == wears) return;
        foreach (int buff in run.Worn.Except(wears)) Buffs.Remove(e.Npc.Uid, buff);
        foreach (int buff in wears) Buffs.Give(e.Npc.Uid, buff, 1, 0, e.Npc.Uid);
        run.Worn = wears;
    }

    /// <summary>A helper has fallen. Where a soul was set free it is light, and one that carries a light may show where the boss is.</summary>
    void Fallen(Enemy helper)
    {
        if (helper.CalledBy == 0 || _enemies.GetValueOrDefault(helper.CalledBy) is not { Dead: false, Run: { } run } boss) return;
        var at = Feet(helper);
        if (run.Phase.Gloom is { } gloom && gloom.Souls == helper.Npc.Tid)
        {
            run.Lights.Add(at);
            if (gloom.Sign != "") messageToViewers(boss.Scene, boss.Npc.Uid, [(long)ShowEffect, boss.Npc.Uid, gloom.Sign, 6L, 60_000L, 17L, 1.0, 10L, at.X, 11L, at.Y, 12L, at.Z]);
        }
        if (run.Phase.Found is not { } found || found.Npc != helper.Npc.Tid) return;
        if (found.Blast is { } blast) _ = Later((int)(blast.After * 1000), () => Burst(boss, boss.Life, 0, new(0) { As = 4101106 }, blast, [], 0, at, null));
        if (Way(boss.Npc, at.X, at.Y) > found.Reach) return;
        run.Seen = true;
        boss.NextAct = Environment.TickCount64;
        Note(boss, Environment.TickCount64, "is found");
    }

    /// <summary>Once a second: it gets darker for everybody who is not near a light.</summary>
    void Darken(Enemy e, Choreography.Run run, (long Pid, Place At)[] there)
    {
        if (run.Phase.Gloom is not { } gloom)
        {
            if (!run.Dim) return;
            run.Dim = false;
            foreach (var p in run.Plan.Phases) if (p.Gloom is { } was) foreach (var (pid, _) in there) { Buffs.Remove(pid, was.Buff); Pace(pid); }
            return;
        }
        run.Dim = true;
        Place[] lights = [.. run.Lights, .. gloom.Npcs.SelectMany(n => Kind(e, n)).Select(Feet)];
        foreach (var (pid, at) in there)
        {
            if (lights.Any(l => Way(l, at) <= gloom.Reach)) Buffs.Remove(pid, gloom.Buff);
            else Buffs.Give(pid, gloom.Buff, 1, 0, e.Npc.Uid);
            Pace(pid);
        }
    }

    /// <summary>Two players are linked. A moment later the ground burns on the line through both, on either side of the first one.</summary>
    void Link(Enemy e, long life, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, long[] fighters)
    {
        long first = fighters.Contains(target) ? target : fighters.FirstOrDefault(), second = fighters.Where(p => p != first).OrderBy(_ => Random.Shared.Next()).FirstOrDefault();
        if (first == 0) return;
        if (z.Binds != 0) foreach (long pid in new[] { first, second }) if (pid != 0) Bless(pid, e.Npc.Uid, [new(z.Binds, 1, (int)(z.After * 1000))]);
        var run = e.Run;
        _ = Later((int)(z.After * 1000), () =>
        {
            lock (_lock)
            {
                if (e.Dead || run is null || e.Run != run || where(first) is not { } here || here.Scene != e.Scene) return;
                var to = second != 0 && where(second) is { } other && other.Scene == e.Scene ? other : Feet(e); // whoever is alone gets the line towards the boss
                var middle = here with { Face = Way(here, to) < 1 ? 0 : Math.Atan2(to.Y - here.Y, to.X - here.X) * 180 / Math.PI };
                _ = Burn(e, target, step, z, next, Before(middle, -z.Radius / 2));
            }
        });
    }

    async Task Burn(Enemy e, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place start)
    {
        const double Apart = 150; // as in buff 3333052 of the client
        var run = e.Run;
        long ends = Environment.TickCount64 + (long)(z.Lasts * 1000);
        var things = new List<long>();
        lock (_lock)
            for (double far = 0; far <= z.Radius; far += Apart)
            {
                var at = Before(start, far);
                things.Add(Put(e, z.Thing, at with { Z = Floor.At(e.Map, at.X, at.Y, start.Z) }, z.Width / 2));
            }
        await Hurts(e, run, ends, now => (z, start), target, step, next);
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([.. things]));
    }

    /// <summary>A stone face spits fire: a wall that grows across the place where the boss is now.</summary>
    async Task FireWall(Enemy e, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place at)
    {
        var run = e.Run;
        long began = Environment.TickCount64, thing;
        at = at with { Face = Math.Atan2(e.Npc.Y - at.Y, e.Npc.X - at.X) * 180 / Math.PI };
        lock (_lock)
        {
            thing = Put(e, z.Thing, at, z.Width / 2);
            frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(thing, at, Before(at, z.Radius), z.Grows));
        }
        await Hurts(e, run, began + (long)(z.Lasts * 1000), now => (z with { Radius = Math.Clamp((now - began) / 1000.0 * z.Grows, 1, z.Radius) }, at), target, step, next);
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([thing]));
    }

    /// <summary>A wave runs outwards. Each is hit once, when it passes.</summary>
    async Task Swell(Enemy e, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place at)
    {
        var run = e.Run;
        long began = Environment.TickCount64, thing;
        double inner = 0;
        lock (_lock) thing = Put(e, z.Thing, at, z.Radius);
        await Hurts(e, run, began + (long)(z.Lasts * 1000), now =>
        {
            double outer = Math.Min(z.Swells, z.Radius + (z.Swells - z.Radius) * (now - began) / 1000.0 / z.Lasts);
            var wave = z with { Radius = outer, Inner = Math.Max(0, Math.Min(inner, outer - 1)), Every = 10 };
            inner = outer;
            return (wave, at);
        }, target, step, next);
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([thing]));
    }

    /// <summary>Looks again and again who stands in something that changes, as long as the fight lasts.</summary>
    async Task Hurts(Enemy e, Choreography.Run? run, long ends, Func<long, (Choreography.Zone, Place)> now, long target, Choreography.Step step, Dictionary<long, long> next)
    {
        while (Environment.TickCount64 < ends)
        {
            await Task.Delay(RoamBeat);
            var fell = new List<(long Pid, long Death)>();
            lock (_lock)
            {
                if (e.Dead || run is null || e.Run != run || e.Attackers.Count == 0) return;
                long at = Environment.TickCount64;
                var (z, place) = now(at);
                Strike(e, target, step, z, next, place, at, fell);
            }
            foreach (var (pid, death) in fell) playerDied(pid, death, true);
        }
    }

    /// <summary>One of the client's things that stays until somebody takes it away.</summary>
    long Put(Enemy e, int tid, Place at, double radius)
    {
        long uid = Interlocked.Increment(ref _nextThing);
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnter, World.EnterDummy(uid, tid, at, e.Npc.Uid, 0, radius, true, ""));
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnterFinish, World.EnterFinish(uid));
        return uid;
    }

    /// <summary>What is left of the slabs stands up and goes around the boss, see <see cref="Choreography.Ring"/>. The places of destroyed ones stay empty.</summary>
    async Task Turn(Enemy e, long life, long target, Choreography.Step step, Choreography.Ring ring)
    {
        var next = new Dictionary<long, long>();
        var run = e.Run;
        long last = Environment.TickCount64, ends = last + (long)(ring.Lasts * 1000);
        double turned = Random.Shared.NextDouble() * 360;
        Enemy[] slabs;
        lock (_lock)
        {
            if (run is null) return;
            slabs = run.Walls = [.. Kind(e, ring.Npc).Take(8)];
            if (ring.Buff != 0) foreach (var s in slabs) Buffs.Give(s.Npc.Uid, ring.Buff, 1, 0, e.Npc.Uid);
        }
        while (last < ends && slabs.Length > 0)
        {
            var fell = new List<(long Pid, long Death)>();
            lock (_lock)
            {
                if (e.Dead || e.Life != life || e.Run != run) break;
                long now = Environment.TickCount64;
                turned += ring.Speed * (now - last) / 1000;
                last = now;
                for (int i = 0; i < slabs.Length; i++)
                {
                    var s = slabs[i];
                    if (s.Dead || !_enemies.ContainsKey(s.Npc.Uid)) continue;
                    var to = Before(Feet(e) with { Face = turned + i * SlabWide }, ring.Far);
                    to = to with { Z = Floor.At(e.Map, to.X, to.Y, e.Ground.Z) };
                    var from = Feet(s);
                    s.Npc = s.Npc with { X = (float)to.X, Y = (float)to.Y, Z = (float)to.Z, Face = (float)to.Face };
                    frameToViewers(e.Scene, s.Npc.Uid, World.MoveToPosition, World.MoveTo(s.Npc.Uid, from, to, Math.Max(50, Way(from, to) * 1000 / RoamBeat)));
                    Strike(e, target, step, ring.Wind, next, to, now, fell);
                }
            }
            foreach (var (pid, death) in fell) playerDied(pid, death, true);
            await Task.Delay(RoamBeat);
        }
        lock (_lock)
        {
            run.Walls = [];
            foreach (var s in slabs) if (!s.Dead && _enemies.ContainsKey(s.Npc.Uid)) Dismiss(s);
        }
    }

    /// <summary>A slab stands between this player and the boss.</summary>
    bool Walled(Enemy e, Choreography.Run run, long pid) => where(pid) is { } at && run.Walls.Any(s =>
    {
        if (s.Dead || Way(e.Npc, at.X, at.Y) <= Way(e.Npc, s.Npc.X, s.Npc.Y)) return false;
        double off = Math.Atan2(at.Y - e.Npc.Y, at.X - e.Npc.X) * 180 / Math.PI - Math.Atan2(s.Npc.Y - e.Npc.Y, s.Npc.X - e.Npc.X) * 180 / Math.PI;
        return Math.Abs(Math.IEEERemainder(off, 360)) <= SlabWide / 2;
    });
}
