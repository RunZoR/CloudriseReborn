using System.Collections.Concurrent;
using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// How the battle companions fight, see <see cref="Allies"/>. For the fight they are players without a connection: the same blows, heals, threat and programs count for them. What only looks for
/// players passes them by, as most scripts of the client do: how much health a boss has, how many hearts there are, whom a mechanic picks. Areas on the ground hit them like everybody.
/// What the original server decided, when they use which skill, where they stand and when they step aside, is our own estimate.
/// </summary>
sealed partial class Fight
{
    public const long FirstAlly = 960_000_000;
    const double AllySpeed = 600, AllyLost = 5000, AllyReach = 6000, AllyBeside = 220;
    const int AllyRises = 3000, AllyGivesUp = 10_000, AllyTaunts = 12_000, AllyCarries = 5000;
    static readonly int[] AllyRests = [0, 8000, 15_000]; // of their three skills

    public sealed class Ally(long id, Allies.Kind kind, long owner, int place, int level, Stats stats, Place at)
    {
        public readonly long Id = id, Owner = owner;
        public readonly Allies.Kind Kind = kind;
        public readonly int Number = place, Level = level;
        public readonly Stats Stats = stats;
        /// <summary>Where it is. Others read it without the lock.</summary>
        public volatile Place At = at;
        public readonly long[] Ready = new long[3];
        public long NextAct, TauntsAt, WalkedAt, ToldAt, PlannedAt, AsideUntil;
        public long Aim;
        public Place? Goal;
        public Queue<(double X, double Y, double Z)> Steps = [];
        public (double X, double Y, double Far, long Until) Hot; // something on the ground that has just hurt it
        public bool Tank => Kind.Role == Allies.Tank;
        public bool Healer => Kind.Role == Allies.Healer;
    }

    readonly ConcurrentDictionary<long, Ally> _allies = [];
    long _lastAlly = FirstAlly;
    readonly Dictionary<int, long> _allDown = []; // by the scene: since when no player stands there

    public Ally? AllyOf(long id) => id > FirstAlly && _allies.TryGetValue(id, out var a) ? a : null;
    public long[] AlliesOn(int scene) => _allies.IsEmpty ? [] : [.. _allies.Values.Where(a => a.At.Scene == scene).Select(a => a.Id).Order()];
    public long[] AlliesOf(params long[] owners) => _allies.IsEmpty ? [] : [.. _allies.Values.Where(a => owners.Contains(a.Owner)).Select(a => a.Id).Order()];
    bool IsAlly(long id) => AllyOf(id) is not null;
    /// <summary>Everybody the group has there: the players and who came along with them.</summary>
    long[] TroopOn(int scene) => _allies.IsEmpty ? playersOn(scene) : [.. playersOn(scene), .. AlliesOn(scene)];
    /// <summary>What a companion has done counts for the player it came with.</summary>
    public long[] Credited(IEnumerable<long> by) => [.. by.Select(pid => AllyOf(pid)?.Owner ?? pid).Distinct()];
    /// <summary>Without the programs of the client nobody can use the skills of the companions.</summary>
    public bool HasAllies { get { lock (_lock) return _stage is not null; } }

    /// <summary>A companion comes along. Nobody sees it yet.</summary>
    public Ally Join(Allies.Kind kind, long owner, int place, int level, double strength, Place by)
    {
        lock (_lock)
        {
            var values = Allies.At(level, kind.Role);
            var ally = new Ally(++_lastAlly, kind, owner, place, level, Stats.Ally(values[3] * strength, values[0] * strength, values[2] * strength, values[1]), by);
            ally.At = AtSide(ally, by);
            _people[ally.Id] = new(kind.Name, kind.Vocation, 0, level, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>());
            _allies[ally.Id] = ally;
            return ally;
        }
    }

    /// <summary>A companion is gone, and nothing of it is left.</summary>
    public void Part(long id)
    {
        lock (_lock)
        {
            if (!_allies.ContainsKey(id)) return;
            foreach (var e in _enemies.Values) { e.Attackers.Remove(id); e.Threat.Remove(id); if (e.Locked == id) e.Locked = 0; if (e.Provoked.By == id) e.Provoked = default; if (e.Listed.ContainsKey(id)) TellThreat(e, Environment.TickCount64); }
            _stage?.Interrupt(id);
            _stage?.Leave(id);
            foreach (long uid in _bonds.Where(b => b.Key == id || b.Value.Carrier == id).Select(b => b.Key).ToArray()) Unhand(uid, told: true);
            Buffs.Clear(id);
            Buffs.Release(id);
            _tumbles.Remove(id);
            foreach (var all in new System.Collections.IDictionary[] { _players, _fallen, _spared, _people, _pace, _shields, _foes, _carried, _within }) all.Remove(id);
            _allies.TryRemove(id, out _);
        }
    }

    /// <summary>The player they came with has arrived: as long as nobody fights they come to him, and whoever lies there gets up. In the original a Dragonstar did that.</summary>
    public void Rally(long owner)
    {
        lock (_lock)
        {
            if (where(owner) is not { } at || IsBattle(at.Scene)) return;
            foreach (var a in _allies.Values.Where(a => a.Owner == owner && a.At.Scene == at.Scene).ToArray())
            {
                Blink(a, AtSide(a, at));
                if (_fallen.ContainsKey(a.Id)) Rise(a.Id);
            }
        }
        Settle();
    }

    /// <summary>Whether somebody could help it up: it lies there, and nobody fights.</summary>
    public bool CanHelpUp(long id) { lock (_lock) return AllyOf(id) is { } a && _fallen.ContainsKey(id) && !_enemies.Values.Any(e => e.Scene == a.At.Scene && !e.Dead && e.Attackers.Count > 0); }

    /// <summary>It lies on the ground. For the clients it is not dead: a buff of theirs shows it and keeps it out of the fight.</summary>
    void LieDown(Ally a)
    {
        if (Buffs.KindOf(Allies.Down) is null && _stage?.Library.Buff(Allies.Down) is { } kind) Combat.Learn(Allies.Down, kind);
        a.Steps.Clear();
        (a.Goal, a.Aim) = (null, 0);
        Buffs.Give(a.Id, Allies.Down, 1, 0, a.Id);
    }

    void GetUp(Ally a)
    {
        Buffs.Remove(a.Id, Allies.Down);
        _players.Remove(a.Id);
        frameToViewers(a.At.Scene, a.Id, World.SyncUpdate, World.Health(a.Id, 1, false));
        a.NextAct = Environment.TickCount64 + AllyRises;
    }

    /// <summary>A push, a leap, a throw: the client of a player goes there by itself and says so. Nobody does that for a companion.</summary>
    void Moves(long who, int type, byte[] frame, Place to)
    {
        if (AllyOf(who) is not { } a) { frameToPlayer(who, type, frame); return; }
        a.At = to with { Copy = a.At.Copy };
        a.Steps.Clear();
        a.Goal = null;
        frameToViewers(a.At.Scene, who, type, frame);
    }

    /// <summary>Only for the self-test: a companion uses one of its skills now, and somebody has only so much health left.</summary>
    internal void Let(long id, int which, long target) { lock (_lock) { var a = _allies[id]; _stage?.Interrupt(id); Cast(a, which, target, Environment.TickCount64); a.NextAct = long.MaxValue; } Settle(); }
    internal void Leave(long pid, double part) { lock (_lock) Fighting(pid, Environment.TickCount64).Part = part; }
    internal void Away(Enemy e) { lock (_lock) Dismiss(e); }
    internal int BuffsOfTest(long id) { lock (_lock) return Buffs.AllOf(id).Count(); }
    internal bool IsDown(long id) { lock (_lock) return _fallen.ContainsKey(id); }
    internal double ThreatOf(Enemy e, long id) { lock (_lock) return e.Threat.GetValueOrDefault(id); }
    /// <summary>As if an enemy were about to strike a circle around this place.</summary>
    internal void Threaten(Enemy e, Place aim, int circle, int sings) { lock (_lock) e.Doing = (new(circle, "ranged", sings, sings, 0, 1), Environment.TickCount64, aim); }
    /// <summary>What is still noted about a companion who has gone.</summary>
    internal string[] TracesOf(long id)
    {
        lock (_lock)
            return [.. new (string Name, bool Left)[] { ("itself", _allies.ContainsKey(id)), ("health", _players.ContainsKey(id)), ("fallen", _fallen.ContainsKey(id)), ("person", _people.ContainsKey(id)), ("buffs", Buffs.AllOf(id).Any()),
                ("threat", _enemies.Values.Any(e => e.Threat.ContainsKey(id) || e.Attackers.Contains(id) || e.Aim == id)), ("bond", _bonds.ContainsKey(id)) }.Where(x => x.Left).Select(x => x.Name)];
    }

    // ---- What they do. All of this is called with the lock held ----

    void Assist(long now)
    {
        if (_allies.IsEmpty) return;
        foreach (var here in _allies.Values.GroupBy(a => a.At.Scene).ToArray())
        {
            long[] players = playersOn(here.Key);
            if (players.Length == 0 || players.Any(p => !_fallen.ContainsKey(p))) _allDown.Remove(here.Key);
            else if (!_allDown.TryGetValue(here.Key, out long since)) _allDown[here.Key] = now;
            else if (now - since > AllyGivesUp) foreach (var a in here) if (!_fallen.ContainsKey(a.Id)) MarkFallen(a.Id, here.Key, false); // they do not go on alone (buff 3002057 of the client)
            if (players.Length == 0) continue;
            var foes = _enemies.Values.Where(e => e.Scene == here.Key && !e.Dead && !e.Airy && !e.Safe && !e.Npc.Dummy && (e.Attackers.Count > 0 || e.Aim != 0)).ToArray();
            foreach (var a in here) if (!_fallen.ContainsKey(a.Id)) Decide(a, players, foes, now);
        }
    }

    void Decide(Ally a, long[] players, Enemy[] foes, long now)
    {
        if (Buffs.IsHelpless(a.Id) || _tumbles.ContainsKey(a.Id) || _bonds.ContainsKey(a.Id)) { a.WalkedAt = now; return; }
        foes = [.. foes.Where(e => Math.Abs(e.Npc.Z - a.At.Z) < Storey && Way(e.Npc, a.At.X, a.At.Y) < AllyReach)];
        // Out of what is about to hit: to the nearest free place, even if that breaks off what it was about to do
        if (now >= a.AsideUntil && IsHot(a, a.At, foes, now) && Aside(a, foes, now) is { } free && (!Busy(a) || Drops(a)))
        {
            a.AsideUntil = now + 600;
            a.NextAct = Math.Max(a.NextAct, now + 300);
            WalkTo(a, free, now, true);
            return;
        }
        if (Busy(a)) { a.WalkedAt = now; return; }
        if (now < a.AsideUntil) { Step(a, now); return; }
        var owner = where(a.Owner) is { } o && o.Scene == a.At.Scene ? o : players.Select(where).FirstOrDefault(p => p?.Scene == a.At.Scene);
        if (foes.Length == 0 || owner is not null && Way(owner, a.At) > AllyReach) { Aims(a, 0); Trail(a, owner, now); return; }
        if (a.Healer) Tend(a, players, foes, owner, now); else Attack(a, foes, now);
    }

    bool Busy(Ally a) => _stage?.Of(a.Id)?.Using is { Over: false };
    /// <summary>It breaks off what has not left its hands yet.</summary>
    bool Drops(Ally a)
    {
        if (_stage?.BreakOff(a.Id, 2) != true) return false;
        messageToViewers(a.At.Scene, a.Id, [694L, a.Id, 2L]);
        return true;
    }

    void Attack(Ally a, Enemy[] foes, long now)
    {
        double Off(Enemy e) => Way(e.Npc, a.At.X, a.At.Y);
        bool Held(Enemy e) => e.Aim == a.Id || e.Aim != 0 && IsTank(e.Aim);
        long his = AimOf(a.Owner);
        var foe = (a.Tank ? foes.OrderBy(Held).ThenByDescending(e => e.Npc.Boss) : foes.OrderByDescending(e => e.Npc.Uid == his)).ThenByDescending(e => e.Npc.Uid == a.Aim).ThenByDescending(e => e.Npc.Boss).ThenBy(Off).First();
        Aims(a, foe.Npc.Uid);
        double close = CloseOf(a.Kind) + foe.Body;
        if (a.Tank && !Held(foe) && now >= a.TauntsAt && now >= a.NextAct && Off(foe) < 1500)
        {
            a.TauntsAt = now + AllyTaunts;
            Provoke(foe, a.Id, 3000);
        }
        if (Off(foe) <= close + 60)
        {
            Halts(a, now);
            if (now >= a.NextAct) Use(a, foe.Npc.Uid, now);
            return;
        }
        // The others go behind it, where its blows do not lead. The one it goes for comes straight.
        double turn = foe.Aim == a.Id || a.Tank ? Math.Atan2(a.At.Y - foe.Npc.Y, a.At.X - foe.Npc.X) : (foe.Npc.Face + 180 + (a.Number % 2 == 0 ? 35 : -35)) * Math.PI / 180;
        Place At(double angle) => a.At with { X = foe.Npc.X + Math.Cos(angle) * close * 0.85, Y = foe.Npc.Y + Math.Sin(angle) * close * 0.85, Z = foe.Npc.Z };
        var goal = At(turn);
        if (!Stands(goal) || IsHot(a, goal, foes, now)) goal = Enumerable.Range(1, 7).Select(n => At(turn + n * Math.PI / 4)).FirstOrDefault(p => Stands(p) && !IsHot(a, p, foes, now)) ?? a.At;
        if (Way(goal, a.At) > 40) WalkTo(a, goal, now); else Halts(a, now);
    }

    void Tend(Ally a, long[] players, Enemy[] foes, Place? owner, long now)
    {
        var all = players.Concat(AlliesOn(a.At.Scene)).Where(p => !_fallen.ContainsKey(p) && !Buffs.IsHelpless(p)).Select(p => (Pid: p, At: where(p), Part: LifeOf(p))).Where(p => p.At?.Scene == a.At.Scene).OrderBy(p => p.Part).ToArray();
        var hurt = all.Where(p => p.Part < 0.9).ToArray();
        // Away from the blows, but with everybody in reach
        var boss = foes.OrderByDescending(e => e.Npc.Boss).ThenBy(e => Way(e.Npc, a.At.X, a.At.Y)).First();
        var near = hurt.Length > 0 ? hurt[0].At : owner;
        if (near is not null && Way(near, a.At) > 1800) { WalkTo(a, near, now); return; }
        if (hurt.Length > 0 && now >= a.NextAct)
        {
            Halts(a, now);
            Aims(a, hurt[0].Pid);
            int skill = now >= a.Ready[1] && (hurt[0].Part < 0.5 || hurt.Count(p => p.Part < 0.8) > 1) ? 1 : now >= a.Ready[2] && hurt[0].Part < 0.7 ? 2 : 0;
            Cast(a, skill, hurt[0].Pid, now);
            return;
        }
        double away = Way(boss.Npc, a.At.X, a.At.Y), want = boss.Body + 900;
        if (Math.Abs(away - want) < 350) { Halts(a, now); return; }
        double turn = Math.Atan2(a.At.Y - boss.Npc.Y, a.At.X - boss.Npc.X);
        var goal = a.At with { X = boss.Npc.X + Math.Cos(turn) * want, Y = boss.Npc.Y + Math.Sin(turn) * want };
        if (Stands(goal) && !IsHot(a, goal, foes, now)) WalkTo(a, goal, now); else Halts(a, now);
    }

    /// <summary>The strongest of its skills that has rested, otherwise the one it uses all the time.</summary>
    void Use(Ally a, long target, long now) => Cast(a, now >= a.Ready[2] ? 2 : now >= a.Ready[1] ? 1 : 0, target, now);

    void Cast(Ally a, int which, long target, long now)
    {
        a.Ready[which] = now + AllyRests[which];
        a.NextAct = now + 300;
        if (where(target) is { } to || _enemies.TryGetValue(target, out var e) && (to = Feet(e)) is not null)
            if (Way(to, a.At) > 1) a.At = a.At with { Face = Math.Atan2(to.Y - a.At.Y, to.X - a.At.X) * 180 / Math.PI };
        _stage?.Uses(a.Id, a.Kind.Skills[which], target);
    }

    void Aims(Ally a, long whom)
    {
        if (a.Aim == whom) return;
        a.Aim = whom;
        frameToViewers(a.At.Scene, a.Id, World.SyncUpdate, World.Aim(a.Id, whom));
    }

    /// <summary>How near it goes: a little less than what its usual skill reaches.</summary>
    static double CloseOf(Allies.Kind kind) => kind.Group switch { 8 => 500, 7 => 320, _ => 240 };

    static bool Stands(Place at) => Walkways.On(at.Map) is not { } ground || ground.Has(at.X, at.Y, at.Z);
    Place AtSide(Ally a, Place by)
    {
        double turn = (by.Face + 180 + (a.Number % 2 == 0 ? 45 : -45)) * Math.PI / 180;
        var to = by with { X = by.X + Math.Cos(turn) * AllyBeside, Y = by.Y + Math.Sin(turn) * AllyBeside };
        if (Walkways.On(by.Map) is { } ground && !(ground.Has(to.X, to.Y, by.Z) && ground.Clear(by.X, by.Y, by.Z, to.X, to.Y) >= 1)) to = by;
        return to with { Z = Floor.At(by.Map, to.X, to.Y, by.Z) };
    }

    void Trail(Ally a, Place? owner, long now)
    {
        if (owner is null) { Halts(a, now); return; }
        double way = Way(owner, a.At);
        if (way > AllyLost || way < 400 && Math.Abs(owner.Z - a.At.Z) > Storey) { Blink(a, AtSide(a, owner)); return; }
        if (way < (a.Goal is null ? AllyBeside + 200 : AllyBeside + 40)) { Halts(a, now); return; }
        WalkTo(a, AtSide(a, owner), now);
    }

    // ---- Walking ----

    void WalkTo(Ally a, Place to, long now, bool hurries = false)
    {
        if (a.Goal is null) a.WalkedAt = now;
        if (a.Goal is null || Way(a.Goal, to) > 80 || a.Steps.Count == 0)
        {
            bool free = Walkways.On(to.Map) is not { } ground || ground.Clear(a.At.X, a.At.Y, a.At.Z, to.X, to.Y) >= 1;
            if (free || hurries) a.Steps = new([(to.X, to.Y, to.Z)]);
            else if (now - a.PlannedAt > 1000 || a.Steps.Count == 0)
            {
                a.PlannedAt = now;
                if (Walkways.On(to.Map)!.Route(a.At.X, a.At.Y, a.At.Z, to.X, to.Y, to.Z) is { Count: > 0 } around) a.Steps = new(around);
                else if (now >= a.AsideUntil && Way(a.At, to) > 1200) { Blink(a, to); return; } // the way is blocked (OnAI_PetMoveBlocked)
                else a.Steps = new([(to.X, to.Y, to.Z)]);
            }
            a.Goal = to;
            a.ToldAt = 0;
        }
        Step(a, now);
    }

    void Step(Ally a, long now)
    {
        double passed = Math.Clamp(now - a.WalkedAt, 0, 500) / 1000.0, far = a.Goal is { } end ? Way(end, a.At) : 0;
        a.WalkedAt = now;
        double pace = AllySpeed * PaceOf(a.Id) * (far > 800 ? 1.6 : 1), step = pace * passed;
        while (a.Steps.TryPeek(out var next))
        {
            double dx = next.X - a.At.X, dy = next.Y - a.At.Y, way = Math.Sqrt(dx * dx + dy * dy), face = way > 1 ? Math.Atan2(dy, dx) * 180 / Math.PI : a.At.Face;
            if (now - a.ToldAt > 1000 && way > 1)
            {
                a.ToldAt = now;
                frameToViewers(a.At.Scene, a.Id, World.MoveToPosition, World.MoveTo(a.Id, a.At with { Face = face }, new(a.At.Map, next.X, next.Y, next.Z, face), pace, true));
            }
            if (way > step) { double x = a.At.X + dx / way * step, y = a.At.Y + dy / way * step; a.At = a.At with { X = x, Y = y, Z = Floor.At(a.At.Map, x, y, a.At.Z), Face = face }; return; }
            a.At = a.At with { X = next.X, Y = next.Y, Z = Floor.At(a.At.Map, next.X, next.Y, next.Z), Face = face };
            step -= way;
            a.Steps.Dequeue();
            a.ToldAt = 0;
        }
        a.Goal = null;
    }

    void Halts(Ally a, long now)
    {
        if (a.Goal is null) return;
        (a.Goal, a.WalkedAt) = (null, now);
        a.Steps.Clear();
        frameToViewers(a.At.Scene, a.Id, World.MoveToPosition, World.MoveTo(a.Id, a.At, a.At, AllySpeed, true));
    }

    void Blink(Ally a, Place to) => Moves(a.Id, World.MoveToPosition, World.Shove(a.Id, a.At, to, short.MaxValue, 0, true), to);

    // ---- What hurts on the ground ----

    /// <summary>Something on the ground has hurt a companion: it leaves that place.</summary>
    void Burns(long pid, int thing)
    {
        if (AllyOf(pid) is not { } a || _stage?.ThingAt(thing, a.At) is not { } at) return;
        a.Hot = (at.X, at.Y, Math.Min(1200, Way(a.At, a.At with { X = at.X, Y = at.Y }) + 150), Environment.TickCount64 + 5000);
        a.AsideUntil = Math.Min(a.AsideUntil, Environment.TickCount64);
    }

    /// <summary>Whether a place is in the area of a skill that is about to hit, or in something that has just hurt it.</summary>
    static bool IsHot(Ally a, Place at, Enemy[] foes, long now)
    {
        if (now < a.Hot.Until && Way(at, at with { X = a.Hot.X, Y = a.Hot.Y }) < a.Hot.Far) return true;
        foreach (var e in foes)
        {
            if (e.Doing is not { } doing || doing.Attack.Kind == "basic" || now - doing.Began > doing.Attack.Sing + 10_000) continue;
            foreach (var hit in Combat.HitsOf(doing.Attack.Skill)?.Hits ?? [])
            {
                if (!IsArea(hit.Shape) || now - doing.Began > doing.Attack.Sing + hit.Time + 100) continue;
                var from = hit.Where is 1 or 2 || doing.Attack.Kind == "ranged" && hit.Shape == 2 ? doing.Aim : Feet(e);
                if (Covers(Shifted(from, hit.Turn, hit.Ahead, hit.Beside), at.X, at.Y, at.Z, hit.Shape, hit.A, hit.B, body: PlayerBody + 50)) return true;
            }
        }
        return false;
    }

    /// <summary>As in combat/assistnpc/base of the client: in eight directions, every meter up to eight, the nearest place that is free and can be walked to.</summary>
    static Place? Aside(Ally a, Enemy[] foes, long now)
    {
        var ground = Walkways.On(a.At.Map);
        for (int far = 100; far <= 800; far += 100)
            for (int n = 0; n < 8; n++)
            {
                double turn = (a.At.Face + n * 45) * Math.PI / 180, x = a.At.X + Math.Cos(turn) * far, y = a.At.Y + Math.Sin(turn) * far;
                var to = a.At with { X = x, Y = y, Z = Floor.At(a.At.Map, x, y, a.At.Z) };
                if (!IsHot(a, to, foes, now) && (ground is null || ground.Has(x, y, to.Z) && ground.Clear(a.At.X, a.At.Y, a.At.Z, x, y) >= 1)) return to;
            }
        return null;
    }

    sealed partial class Stage
    {
        /// <summary>A companion uses a skill. The clients hear of it like of one that only the server knows.</summary>
        public void Uses(long id, int skill, long target) { if (Of(id) is { } who) Safely($"companion skill {skill}", () => Told(who, skill, target, null, null)); }

        /// <summary>Where the nearest thing of this kind lies that belongs to an enemy.</summary>
        public Spot? ThingAt(int tid, Place near)
        {
            var at = new Spot(near.X, near.Y, near.Z);
            return _figures.Values.Where(f => f.Dummy is { Over: false } d && d.Tid == tid && d.Owner.Real.Enemy is not null && f.Scene == near.Scene).Select(f => f.Spot).MinBy(s => s.Way(at));
        }

        public sealed partial class Figure
        {
            public Ally? Ally => Dummy is null ? S.F.AllyOf(Uid) : null;
            object? OfAlly(int n) => Ally is not { } a ? null : n switch { 40 => 9L, 1098 => 2L, 1099 => (long)a.Kind.Tid, 9 => (long)a.Level, 185 or 448 => a.Aim, _ => null };
            static readonly Dictionary<string, Func<Figure, object?[], object?>> AllyMethods = new()
            {
                ["IsFightNpc"] = (f, _) => f.Ally is not null, ["ClearFightingMessage"] = (_, _) => null, ["GetFightNpcGroupID"] = (f, _) => (long)(f.Ally?.Kind.Group ?? 0), ["GetFightNpcMasterUID"] = (f, _) => f.Ally?.Owner ?? 0,
                ["IsFightNpcEquipActive"] = (_, _) => false, // the three pieces of each figure are not built
                ["GetFightNpcDeadAnim"] = (f, _) => Lua.Table.Of([.. (f.Ally?.Kind.Falls ?? []).Cast<object?>()]),
            };
        }
    }
}
