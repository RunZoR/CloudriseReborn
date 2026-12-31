using System.Collections.Generic;

namespace CloudriseReborn;

/// <summary>
/// Places on the ground where a boss hits a moment later, and helpers who fight along with it. See <see cref="Choreography.Zone"/>.
/// Where the server has the program of a skill from the client, the program lays its places itself, see Fight.Scripted.cs.
/// </summary>
sealed partial class Fight
{
    const int ShowEffect = 469; // an effect at a place: 6 its duration, 17 its size, 10 to 12 the place
    // Behind a pillar one is safe for so long and so wide, as in effect 13860300 of the client.
    const double ShelterLong = 1200, ShelterWide = 600;

    void Lay(Enemy e, long life, long target, Choreography.Step step, int late)
    {
        foreach (var z in step.Zones)
        {
            var next = new Dictionary<long, long>(); // several places at once hurt nobody twice
            for (int i = 0; i < z.Times; i++) _ = Later(late + (int)((z.At + i * z.Pause) * 1000), () => Open(e, life, target, step, z, next));
        }
    }

    void Open(Enemy e, long life, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life) return;
            var fighters = Fighters(e);
            var from = (step.By != 0 ? Called(e, step.By) : null)?.Npc ?? e.Npc;
            (long Pid, Place At)[] places = z.On switch
            {
                "boss" => [.. z.Turns.DefaultIfEmpty(0).Select(turn => (0L, new Place(e.Map, from.X, from.Y, from.Z, z.Width > 0 || z.Angle > 0 || z.Shoots != 0 ? from.Face + turn : 0)))],
                "around" => [.. Enumerable.Range(0, z.Count).Select(i => (0L, Around(e, i, z)))],
                _ => [.. (z.On == "target" ? fighters.Where(p => p == target) : z.On == "all" ? fighters : fighters.OrderBy(_ => Random.Shared.Next()).Take(z.Count)).Select(p => (p, where(p)! with { Face = 0 }))],
            };
            foreach (var (pid, at) in places)
            {
                if (z.Sign != "") messageToViewers(e.Scene, e.Npc.Uid, [(long)ShowEffect, e.Npc.Uid, z.Sign, 6L, (long)(Math.Max(0.5, z.After) * 1000), 17L, z.Size, 10L, at.X, 11L, at.Y, 12L, at.Z]);
                if (z.Shows != 0) Set(e, z.Shows, at, z.Radius, Math.Max(0.5, z.After));
                var stands = z.Stands != 0 ? Put(e, z.Stands, at) : null;
                if (z.Stands != 0 && stands is null) continue;
                if (stands is not null && z.Melts > 0) { long until = Environment.TickCount64 + (long)(z.After * 1000); _ = Later(300, () => Grows(e, stands, z, until)); continue; }
                _ = Later((int)(z.After * 1000), () => Burst(e, life, target, step, z, next, pid, at, stands));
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
            if (z.Drifts > 0) { _ = Drift(e, step, z); return; }
            if (z.Circles != 0 || z.Chases > 0 || z.Shoots != 0 || z.Bound) { _ = Roam(e, target, step, z, next, at); return; }
            if (z.Thing != 0) Set(e, z.Thing, z.Ahead > 0 ? Before(at, z.Ahead) : at, z.Radius, Math.Max(0.5, z.Lasts));
            if (z.Leaves != 0) Put(e, z.Leaves, at);
        }
        Beat(e, life, target, step, z, next, at, Environment.TickCount64 + (long)(z.Lasts * 1000));
    }

    void Beat(Enemy e, long life, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place at, long ends)
    {
        var fell = new List<(long Pid, long Death)>();
        long now = Environment.TickCount64;
        lock (_lock)
        {
            if (e.Dead || e.Life != life) return;
            Strike(e, target, step, z, next, at, now, fell);
        }
        foreach (var (pid, death) in fell) playerDied(pid, death, true);
        if (now + z.Every * 1000 <= ends) _ = Later((int)(z.Every * 1000), () => Beat(e, life, target, step, z, next, at, ends));
    }

    /// <summary>Everybody who stands there and was not hit a moment ago. Returns how many. Called with the lock held.</summary>
    int Strike(Enemy e, long target, Choreography.Step step, Choreography.Zone z, Dictionary<long, long> next, Place at, long now, List<(long Pid, long Death)> fell)
    {
        var struck = Struck(e, target, at, 0, z.Angle > 0 ? 3 : z.Width > 0 ? 4 : z.Inner > 0 ? 6 : 2, z.Radius, z.Angle > 0 ? z.Angle : z.Width > 0 ? z.Width : z.Inner, 100).Where(p => next.GetValueOrDefault(p) <= now).ToArray();
        foreach (long pid in struck)
        {
            next[pid] = now + (long)(z.Every * 1000) - 50;
            if (z.Ratio > 0) Hurt(pid, e.Npc.Uid, Worth(e, 0) * Buffs.AttackOf(e.Npc.Uid) * z.Ratio / (z.Share ? struck.Length : 1), false, step.Skill, z.Effect, false, fell);
            if (z.Buff != 0 && !_fallen.ContainsKey(pid)) Bless(pid, e.Npc.Uid, [new(z.Buff, z.Stacks, (int)(z.BuffLasts * 1000))]);
            foreach (int buff in z.Frees) Buffs.Remove(pid, buff);
            if (z.Sends && !_fallen.ContainsKey(pid)) Send(e, pid);
            if (z.Push is [var far, var pace]) Push(pid, far < 0 ? Feet(e) : at, far, pace, false, 1);
        }
        return struck.Length;
    }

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

    /// <summary>Somebody who stands still comes, exactly there.</summary>
    Enemy? Put(Enemy boss, int tid, Place at)
    {
        var helper = Appear(boss, tid, at.X, at.Y, at.Z, at.Face);
        if (helper is not null) helper.Idle = true;
        return helper;
    }

    /// <summary>Helpers use a skill, each from its own place. A target at random is another one for each of them.</summary>
    void Join(Enemy boss, int tid, Combat.Attack attack, Choreography.Step step, long target)
    {
        long now = Environment.TickCount64;
        var own = step with { With = 0, By = 0, Cover = 0, Zones = [], Rush = null, Mark = 0 };
        foreach (var h in Kind(boss, tid))
        {
            long aim = step.Target == "random" ? Fighters(boss).OrderBy(_ => Random.Shared.Next()).FirstOrDefault(target) : target;
            if (where(aim) is { } to && to.Scene == h.Scene) Use(h, attack, own, (aim, to, Way(h.Npc, to.X, to.Y)), now, true);
        }
    }

    /// <summary>Somebody stands behind a pillar, seen from the boss.</summary>
    bool Hides(Enemy boss, int tid, long pid) => where(pid) is { } p && Kind(boss, tid).Any(o =>
        Covers(new(boss.Map, o.Npc.X, o.Npc.Y, o.Npc.Z, Math.Atan2(o.Npc.Y - boss.Npc.Y, o.Npc.X - boss.Npc.X) * 180 / Math.PI), p.X, p.Y, p.Z, 4, ShelterLong, ShelterWide));
}
