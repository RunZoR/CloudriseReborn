using System.Collections.Generic;

namespace CloudriseReborn;

/// <summary>Places on the ground where a boss hits a moment later, and helpers who fight along with it. See <see cref="Choreography.Zone"/>.</summary>
sealed partial class Fight
{
    const int ShowEffect = 469; // an effect at a place: 6 its duration, 17 its size, 10 to 12 the place
    // Behind a pillar one is safe for so long and so wide, as in effect 13860300 of the client.
    const double ShelterLong = 1200, ShelterWide = 600;

    const double Jump = 50; // so high above the ground nothing low touches anybody, our own choice

    void Lay(Enemy e, long life, long target, Choreography.Step step, int late)
    {
        var run = e.Run;
        foreach (var z in step.Zones)
        {
            var next = new Dictionary<long, long>(); // several places at once hurt nobody twice
            for (int i = 0; i < z.Times; i++) _ = Later(late + (int)((z.At + i * z.Pause) * 1000), () => Open(e, LifeOf(e, life, run, z), target, step, z, next));
        }
    }

    /// <summary>What stays when the boss is stopped goes on in its next life, unless the fight is another one.</summary>
    static long LifeOf(Enemy e, long life, Choreography.Run? run, Choreography.Zone z) => z.Stays && run is not null && e.Run == run ? e.Life : life;

    void Open(Enemy e, long life, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life) return;
            var fighters = Fighters(e).Where(p => z.Has == 0 || Buffs.Has(p, z.Has)).ToArray();
            if (z.On == "pair") { Link(e, life, target, step, z, next, fighters); return; }
            var helper = step.By != 0 ? Called(e, step.By) : null;
            if (step.By != 0 && helper is null) return; // destroyed before it was done
            var from = helper?.Npc ?? e.Npc;
            (long Pid, Place At)[] places = z.On switch
            {
                "boss" => [.. z.Turns.DefaultIfEmpty(0).Select(turn => (0L, new Place(e.Map, from.X, from.Y, from.Z, z.Width > 0 || z.Angle > 0 || z.Shoots != 0 || z.Ahead > 0 ? from.Face + turn : 0)))],
                "around" => [.. Enumerable.Range(0, z.Count).Select(i => (0L, Around(e, i, z)))],
                _ => [.. (z.On == "target" ? fighters.Where(p => p == target) : z.On == "all" ? fighters : fighters.OrderBy(_ => Random.Shared.Next()).Take(z.Count)).Select(p => (p, where(p)! with { Face = 0 }))],
            };
            if (z.Ahead > 0 && z is { Width: 0, Angle: 0, Shoots: 0 }) places = [.. places.Select(p => (p.Pid, Before(p.At, z.Ahead)))]; // a lane begins at the boss, only its thing is ahead
            if (z.Row > 1) places = [.. places.SelectMany(p => Enumerable.Range(0, z.Row).Select(i => (p.Pid, Before(p.At with { Face = p.At.Face + 90 }, (i - (z.Row - 1) / 2.0) * 100) with { Face = p.At.Face })))];
            foreach (var (pid, at) in places)
            {
                if (z.Sign != "") messageToViewers(e.Scene, e.Npc.Uid, [(long)ShowEffect, e.Npc.Uid, z.Sign, 6L, (long)(Math.Max(0.5, z.After) * 1000), 17L, z.Size, 10L, at.X, 11L, at.Y, 12L, at.Z]);
                if (z.Shows != 0) Set(e, z.Shows, at, z.Radius, Math.Max(0.5, z.After));
                var stands = z.Stands != 0 ? Appear(e, z.Stands, at, true) : null;
                if (z.Stands != 0 && stands is null) continue;
                if (stands is not null && z.Melts > 0) { long until = Environment.TickCount64 + (long)(z.After * 1000); _ = Later(300, () => Grows(e, stands, z, until)); continue; }
                var run = e.Run;
                _ = Later((int)(z.After * 1000), () => Burst(e, LifeOf(e, life, run, z), target, step, z, next, pid, at, stands));
            }
        }
    }

    /// <summary>One of several places around the place of the fight, not all on one side.</summary>
    static Place Around(Enemy e, int number, Choreography.Zone z)
    {
        double angle = 2 * Math.PI * (number + Random.Shared.NextDouble()) / z.Count;
        double far = Math.Sqrt(z.Within[0] * z.Within[0] + Random.Shared.NextDouble() * (z.Within[1] * z.Within[1] - z.Within[0] * z.Within[0]));
        double x = e.Ground.X + Math.Cos(angle) * far, y = e.Ground.Y + Math.Sin(angle) * far;
        return new(e.Map, x, y, Floor.At(e.Map, x, y, e.Ground.Z), 0);
    }

    void Burst(Enemy e, long life, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, long pid, Place at, Enemy? stands)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life) return;
            if (stands is not null)
            {
                if (stands.Dead || !_enemies.ContainsKey(stands.Npc.Uid)) return; // destroyed in time
                Dismiss(stands);
            }
            if (z.Follow && pid != 0)
            {
                if (_fallen.ContainsKey(pid) || where(pid) is not { } now || now.Scene != e.Scene) return;
                at = now with { Face = 0 };
            }
            if (z.Wakes > 0) foreach (var c in e.Run?.Clouds ?? []) if (c.Bursts && c.At is { } lies && Way(lies, at) < z.Wakes) c.SetOff = true;
            if (z.Grows > 0) { _ = Wall(e, target, step, z, next, at); return; }
            if (z.Swells > 0) { _ = Swell(e, target, step, z, next, at); return; }
            if (z.Drifts > 0) { _ = Drift(e, step, z); return; }
            if (z.Circles != 0 || z.Chases > 0 || z.Shoots != 0 || z.Bound || z.Reacts.Length > 0 || z.Hatches.Length > 0) { _ = Roam(e, target, step, z, next, at); return; }
            if (z.Box > 0) for (int i = 0; i < 4; i++) Set(e, z.Thing, Before(at with { Face = i * 90 }, z.Box), z.Radius, Math.Max(0.5, z.Lasts));
            else if (z.Thing != 0) Set(e, z.Thing, z.Ahead > 0 && z.Width > 0 ? Before(at, z.Ahead) : at, z.Radius, Math.Max(0.5, z.Lasts));
            if (z.Leaves != 0) Appear(e, z.Leaves, at, true);
            if (z.Calls != 0) Appear(e, z.Calls, at, false);
        }
        Beat(e, life, e.Run, target, step, z, next, at, Environment.TickCount64 + (long)(z.Lasts * 1000));
    }

    void Beat(Enemy e, long life, Choreography.Run? run, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place at, long ends)
    {
        var fell = new List<(long Pid, long Death)>();
        long now = Environment.TickCount64;
        lock (_lock)
        {
            // What lies on the ground stays when somebody stops the boss, and goes with the fight. What only the boss itself does ends with it.
            if (e.Dead || (z.Thing != 0 && z.Lasts > 0 ? run is null || e.Run != run : e.Life != life)) return;
            Strike(e, target, step, z, next, at, now, fell);
        }
        foreach (var (pid, death) in fell) playerDied(pid, death, true);
        if (now + z.Every * 1000 <= ends) _ = Later((int)(z.Every * 1000), () => Beat(e, life, run, target, step, z, next, at, ends));
    }

    /// <summary>Everybody who stands there and was not hit a moment ago. Returns how many. Called with the lock held.</summary>
    int Strike(Enemy e, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place at, long now, List<(long Pid, long Death)> fell)
    {
        var struck = Struck(e, target, at, 0, z.Angle > 0 ? 3 : z.Width > 0 ? 4 : z.Inner > 0 ? 6 : 2, z.Radius, z.Angle > 0 ? z.Angle : z.Width > 0 ? z.Width : z.Inner, 100).Where(p => next.GetValueOrDefault(p) <= now && !(z.Low && where(p) is { } there && there.Z - Floor.At(e.Map, there.X, there.Y, at.Z) > Jump)).ToArray();
        if (z.Has != 0) struck = [.. struck.Where(p => Buffs.Has(p, z.Has))];
        foreach (long pid in struck)
        {
            next[pid] = now + (long)(z.Every * 1000) - 50;
            if (z.Ratio > 0) Hurt(pid, e.Npc.Uid, Stats.EnemyBlow(e.Npc.Level) * e.Npc.Power * Buffs.AttackOf(e.Npc.Uid) * z.Ratio * Harder(e, z, pid) / (z.Share ? struck.Length : 1), false, step.Skill != 0 ? step.Skill : step.As, z.Effect, false, fell);
            if (z.Buff != 0 && !_fallen.ContainsKey(pid)) { Bless(pid, e.Npc.Uid, [new(z.Buff, z.Stacks, (int)(z.BuffLasts * 1000))]); Ripen(e, pid, z.Buff); }
            foreach (int buff in z.Frees) Buffs.Remove(pid, buff);
            if (z.Sends && !_fallen.ContainsKey(pid)) Send(e, pid);
            if (z.Push.Length == 2) Shove(z.Push[0] < 0 ? Feet(e) : at, pid, new(z.Push[0], z.Push[1], false, 1));
        }
        return struck.Length;
    }

    /// <summary>Close to others or after some of these blows one is hurt more.</summary>
    double Harder(Enemy e, Choreography.Zone z, long pid) =>
        (z.Crowded && where(pid) is { } here ? Math.Max(1, Fighters(e).Count(o => where(o) is { } at && Way(here, at) <= z.Radius)) : 1)
        * (z.Worse.Length == 2 ? 1 + z.Worse[1] * (Buffs.Find(pid, (int)z.Worse[0])?.Stack ?? 0) : 1);

    static Place Before(Place at, double far) => at with { X = at.X + Math.Cos(at.Face * Math.PI / 180) * far, Y = at.Y + Math.Sin(at.Face * Math.PI / 180) * far };

    /// <summary>A ground object of the client. It draws it by itself, here it only comes and goes.</summary>
    void Set(Enemy e, int tid, Place at, double radius, double seconds)
    {
        long uid = Interlocked.Increment(ref _nextThing);
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnter, World.EnterDummy(uid, tid, at, e.Npc.Uid, 0, radius, true, ""));
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncEnterFinish, World.EnterFinish(uid));
        _ = Later((int)(seconds * 1000), () => frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([uid])));
    }

    Enemy[] Kind(Enemy boss, int tid) => [.. _enemies.Values.Where(o => o.CalledBy == boss.Npc.Uid && o.Npc.Tid == tid && !o.Dead)];

    /// <summary>Helpers use a skill, each from its own place. A target at random is another one for each of them.</summary>
    void Join(Enemy boss, int tid, Combat.Attack attack, Choreography.Step step, long target)
    {
        long now = Environment.TickCount64;
        foreach (var h in Kind(boss, tid))
        {
            long aim = step.Target == "random" ? Fighters(boss).OrderBy(_ => Random.Shared.Next()).FirstOrDefault(target) : target;
            if (where(aim) is not { } to || to.Scene != h.Scene) continue;
            h.Npc = h.Npc with { Face = (float)(Math.Atan2(to.Y - h.Npc.Y, to.X - h.Npc.X) * 180 / Math.PI) };
            var at = new Place(h.Map, h.Npc.X, h.Npc.Y, h.Npc.Z, h.Npc.Face);
            frameToViewers(h.Scene, h.Npc.Uid, World.MoveCombat, World.Casting(h.Npc.Uid, Feet(h), attack.Skill, aim, to));
            h.NextAct = Math.Max(h.NextAct, now + attack.Lasts + 200);
            long life = h.Life;
            foreach (var hit in step.Damage == 0 ? [] : Combat.HitsOf(attack.Skill)?.Hits ?? [])
                _ = Later(attack.Sing + Math.Clamp(hit.Time, 0, 10000), () => Land(h, life, aim, at, to, attack, hit, null));
        }
    }

    /// <summary>Somebody stands behind a pillar, seen from the boss.</summary>
    bool Sheltered(Enemy boss, int tid, long pid) => where(pid) is { } p && Kind(boss, tid).Any(o =>
        Covers(new(boss.Map, o.Npc.X, o.Npc.Y, o.Npc.Z, Math.Atan2(o.Npc.Y - boss.Npc.Y, o.Npc.X - boss.Npc.X) * 180 / Math.PI), p.X, p.Y, p.Z, 4, ShelterLong, ShelterWide));
}
