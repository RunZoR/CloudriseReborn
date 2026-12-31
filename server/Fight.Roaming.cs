namespace CloudriseReborn;

/// <summary>What moves during a fight beside the boss itself: things that go around the place or after somebody. And a boss who flies in a spiral. See <see cref="Choreography.Zone"/>.</summary>
sealed partial class Fight
{
    const int RoamBeat = 200;
    const double RoamPiece = 100; // so far at most between two looks for somebody in the way, less for a thin thing: a player is 50 wide

    /// <summary>A thing goes around the place of the fight, away from the boss, or after whoever smells most. The clients are told of every stretch.</summary>
    async Task Roam(Enemy e, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place at)
    {
        long uid = Interlocked.Increment(ref _nextThing), ends = Environment.TickCount64 + (long)(z.Lasts * 1000), caught = 0;
        Choreography.Run? run;
        Choreography.Phase? phase;
        var cloud = new Choreography.Run.Cloud(z.Thing, z.Radius, z.Bursts);
        bool turns = false, ripe = false;
        if (z.Shoots != 0 && z.Ahead > 0) at = Before(at, z.Ahead);
        double turned = at.Face * Math.PI / 180;
        lock (_lock)
        {
            (run, phase) = (e.Run, e.Run?.Phase);
            cloud.At = at;
            run?.Clouds.Add(cloud);
            frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnter, World.EnterDummy(uid, z.Thing, at, e.Npc.Uid, 0, z.Radius, true, ""));
            frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnterFinish, World.EnterFinish(uid));
            // 9 and 16: it belongs to the thing and goes along with it
            if (z.Carries != "") messageToViewers(e.Scene, e.Npc.Uid, [(long)ShowEffect, uid, z.Carries, 6L, (long)(z.Lasts * 1000), 9L, "*self", 16L, "*self", 17L, z.Size]);
        }
        if (z.First > 0)
        {
            var landed = new List<(long Pid, long Death)>();
            lock (_lock) if (!e.Dead && e.Run == run) Strike(e, target, step, z with { Ratio = z.First }, next, at, Environment.TickCount64, landed);
            foreach (var (pid, death) in landed) playerDied(pid, death, true);
        }
        double far = Way(e.Ground, at.X, at.Y), angle = Math.Atan2(at.Y - e.Ground.Y, at.X - e.Ground.X);
        for (long last = Environment.TickCount64; caught == 0 && !turns;)
        {
            await Task.Delay(RoamBeat);
            var fell = new List<(long Pid, long Death)>();
            lock (_lock)
            {
                long now = Environment.TickCount64;
                ripe = now >= ends;
                if (ripe || e.Dead || e.Run != run || e.Attackers.Count == 0 || z.Bound && run?.Phase != phase || cloud.Gone) break;
                if (cloud.SetOff) { turns = true; break; }
                if (z.Feeds > 0 && Way(e.Npc, at.X, at.Y) <= z.Radius) Buffs.Give(e.Npc.Uid, z.Feeds, 1, 0, e.Npc.Uid);
                double passed = (now - last) / 1000.0, speed = Math.Abs(z.Circles + z.Shoots);
                last = now;
                var to = at;
                double began = angle;
                if (z.Circles != 0)
                {
                    angle += z.Circles * passed / Math.Max(50, far);
                    to = at with { X = e.Ground.X + Math.Cos(angle) * far, Y = e.Ground.Y + Math.Sin(angle) * far };
                }
                else if (z.Shoots != 0) to = at with { X = at.X + Math.Cos(turned) * z.Shoots * passed, Y = at.Y + Math.Sin(turned) * z.Shoots * passed };
                else if (z.Chases > 0)
                {
                    int Scent(long pid) => z.Scent == 0 ? 0 : Buffs.Find(pid, z.Scent)?.Stack ?? 0;
                    var there = Fighters(e, true);
                    if (there.Length == 0) continue;
                    // It stays with its target unless somebody else is easier to see.
                    target = there.OrderByDescending(Scent).ThenByDescending(pid => pid == target).First();
                    speed = z.Chases * (1 + Scent(target) / 10.0);
                    var goal = where(target)!;
                    double way = Way(at, goal), part = way < 1 ? 1 : Math.Min(1, speed * passed / way);
                    to = at with { X = at.X + (goal.X - at.X) * part, Y = at.Y + (goal.Y - at.Y) * part };
                }
                to = to with { Z = Floor.At(e.Map, to.X, to.Y, at.Z) };
                if (speed > 0) frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(uid, at, to, Math.Max(50, speed)));
                // In short pieces: at the end of the way alone it would have jumped over somebody, the more so after a late beat
                var left = at;
                int parts = Math.Max(1, (int)Math.Ceiling((z.Circles != 0 ? Math.Abs(angle - began) * far : Way(left, to)) / Math.Min(RoamPiece, z.Radius + PlayerBody)));
                for (int i = 1; i <= parts && caught == 0 && !turns; i++)
                {
                    double part = (double)i / parts, turn = began + (angle - began) * part;
                    at = i == parts ? to : z.Circles != 0 ? left with { X = e.Ground.X + Math.Cos(turn) * far, Y = e.Ground.Y + Math.Sin(turn) * far }
                        : left with { X = left.X + (to.X - left.X) * part, Y = left.Y + (to.Y - left.Y) * part };
                    if (i < parts) at = at with { Z = Floor.At(e.Map, at.X, at.Y, left.Z) };
                    cloud.At = at;
                    if (z.Reacts.Length > 0 && run?.Clouds.Find(c => c != cloud && !c.Gone && !c.SetOff && z.Reacts.Contains(c.Thing) && c.At is { } there && Way(there, at) < (z.Meets > 0 ? z.Meets : (c.Radius + z.Radius) * 0.7)) is { } other) { turns = true; if (z.Bursts && other.Bursts) other.SetOff = true; else other.Gone = true; break; }
                    int hit = Strike(e, target, step, z, next, at, now, fell);
                    if (z.Chases > 0 || z.Hatches.Length > 0) caught = hit;
                }
            }
            foreach (var (pid, death) in fell) playerDied(pid, death, true);
        }
        lock (_lock)
        {
            cloud.Gone = true;
            run?.Clouds.Remove(cloud);
            if (ripe && caught == 0 && z.Hatches.Length > 0 && !e.Dead && e.Run == run && e.Attackers.Count > 0) Appear(e, z.Hatches[Random.Shared.Next(z.Hatches.Length)], at, false);
        }
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([uid]));
        if (turns && e.Run == run) foreach (var into in z.Into) _ = Later((int)(into.After * 1000), () => Burst(e, e.Life, target, step, into, [], 0, at, null));
    }

    /// <summary>A helper is pushed away by the boss: to the target and on, and hurts whoever is in its way.</summary>
    async Task Roll(Enemy e, long life, long target, Choreography.Step step)
    {
        const int Beat = 150;
        var next = new Dictionary<long, long>();
        double speed = step.Rolls[0] / step.Rolls[1], face = 0;
        long last = Environment.TickCount64, ends = last + (long)(step.Rolls[1] * 1000);
        Enemy? ball;
        lock (_lock)
        {
            ball = Called(e, step.While);
            if (ball is null || where(target) is not { } goal) return;
            face = Math.Atan2(goal.Y - ball.Npc.Y, goal.X - ball.Npc.X);
        }
        while (last < ends)
        {
            await Task.Delay(Beat);
            var fell = new List<(long Pid, long Death)>();
            lock (_lock)
            {
                if (e.Dead || e.Life != life || e.Run is null || ball.Dead || !_enemies.ContainsKey(ball.Npc.Uid)) return;
                long now = Environment.TickCount64;
                double way = speed * (now - last) / 1000;
                last = now;
                var from = Feet(ball);
                // In short pieces: after a longer beat it would jump over somebody
                for (int i = 0, parts = (int)Math.Ceiling(way / 100); i < parts; i++)
                {
                    double x = ball.Npc.X + Math.Cos(face) * way / parts, y = ball.Npc.Y + Math.Sin(face) * way / parts;
                    if (Way(e.Ground, x, y) > 2500) { last = ends; break; }
                    ball.Npc = ball.Npc with { X = (float)x, Y = (float)y, Z = (float)Floor.At(e.Map, x, y, ball.Npc.Z) };
                    Strike(e, target, step, step.Zones[0], next, Feet(ball) with { Face = 0 }, now, fell);
                }
                frameToViewers(e.Scene, ball.Npc.Uid, World.MoveToPosition, World.MoveTo(ball.Npc.Uid, from, Feet(ball), speed));
            }
            foreach (var (pid, death) in fell) playerDied(pid, death, true);
        }
    }

    /// <summary>It runs after its target and hurts whoever is in its way. What it leaves behind is the second zone.</summary>
    async Task Chase(Enemy e, long life, long target, Choreography.Step step)
    {
        const int Beat = 150, Drops = 600;
        var next = new Dictionary<long, long>();
        var left = new Dictionary<long, long>();
        long began = Environment.TickCount64, last = began, dropped = began, ends = began + (long)(step.Hunts[1] * 1000);
        while (last < ends)
        {
            await Task.Delay(Beat);
            var fell = new List<(long Pid, long Death)>();
            Place at;
            lock (_lock)
            {
                if (e.Dead || e.Life != life || e.Run is null) return;
                long now = Environment.TickCount64;
                double passed = (now - last) / 1000.0;
                last = now;
                var there = Fighters(e);
                if (!there.Contains(target)) target = there.FirstOrDefault();
                var from = Feet(e);
                if (target != 0 && where(target) is { } goal && Way(e.Npc, goal.X, goal.Y) is > 30 and var way)
                {
                    double part = Math.Min(1, step.Hunts[0] * passed / way), x = e.Npc.X + (goal.X - e.Npc.X) * part, y = e.Npc.Y + (goal.Y - e.Npc.Y) * part;
                    if (Way(e.Ground, x, y) <= 2500)
                        e.Npc = e.Npc with { X = (float)x, Y = (float)y, Z = (float)Floor.At(e.Map, x, y, e.Npc.Z), Face = (float)(Math.Atan2(goal.Y - y, goal.X - x) * 180 / Math.PI) };
                }
                frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, from, Feet(e), step.Hunts[0]));
                at = new Place(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, 0);
                Strike(e, target, step, step.Zones[0], next, at, now, fell);
                if (step.Zones.Length > 1 && now - dropped >= Drops) { dropped = now; _ = Later((int)(step.Zones[1].After * 1000), () => Burst(e, life, target, step, step.Zones[1], left, 0, at, null)); }
            }
            foreach (var (pid, death) in fell) playerDied(pid, death, true);
        }
        if (step.Zones.Length > 2) _ = Later((int)(step.Zones[2].After * 1000), () => Burst(e, life, target, step, step.Zones[2], [], 0, Feet(e), null));
    }

    /// <summary>As in skill 4101236 of the client: it always flies ahead and turns a little less each time, so its way becomes wider and wider.</summary>
    async Task Soar(Enemy e, long life, long target, Choreography.Step step)
    {
        const int Turns = 100; // ms, the unit of the plan
        var z = step.Zones[0];
        var next = new Dictionary<long, long>();
        double speed = step.Spiral[0], turn = step.Spiral[1], less = step.Spiral[2];
        long began = Environment.TickCount64;
        int done = 0, all = (int)(step.Spiral[3] * 1000 / Turns);
        while (done < all)
        {
            await Task.Delay(Turns * 2);
            var fell = new List<(long Pid, long Death)>();
            lock (_lock)
            {
                if (e.Dead || e.Life != life || e.Run is null) return;
                long now = Environment.TickCount64;
                var from = Feet(e);
                double x = e.Npc.X, y = e.Npc.Y, face = e.Npc.Face;
                for (int due = Math.Min(all, (int)((now - began) / Turns)); done < due; done++)
                {
                    face += turn;
                    turn -= less;
                    x += Math.Cos(face * Math.PI / 180) * speed * Turns / 1000;
                    y += Math.Sin(face * Math.PI / 180) * speed * Turns / 1000;
                }
                e.Npc = e.Npc with { X = (float)x, Y = (float)y, Z = (float)Floor.At(e.Map, x, y, e.Npc.Z), Face = (float)Math.IEEERemainder(face, 360) };
                var at = Feet(e);
                frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, from, at, speed));
                Strike(e, target, step, z, next, at, now, fell);
            }
            foreach (var (pid, death) in fell) playerDied(pid, death, true);
        }
    }
}
