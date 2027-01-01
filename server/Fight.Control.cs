namespace CloudriseReborn;

/// <summary>
/// What takes the control from somebody: a stun, ice, a root or a silence, a hard blow that makes him flinch, a push, and a blow that lifts him up, throws him down or away. The
/// rules are those of the original server, they came along with the client: combat/server/combat_crowd_control, the buffs 20, 21 and 22, and in combat/default
/// action_state_compute, heavy_hit_compute and instant_effect_result_addition. What one sees of it the clients do on their own as soon as they are told.
/// </summary>
sealed partial class Fight
{
    // ---- What holds somebody ----

    const int Stunned = 254, Silenced = 255, Bound = 256, Flinches = 276, Pushed = 277;
    /// <summary>The kinds of control (bits, see <see cref="Buffs"/>), the property that shows each of them (stars, ice, a seal at the feet), and what it takes: everything, the skills or the steps.</summary>
    static readonly (int Kind, int Shown, int[] Takes)[] Holds =
    [
        (1, 265, []), (2, 262, [Stunned]), (64, 267, [Stunned]), (4, 266, [Stunned]), (8, 264, [Bound]), (128, 269, [Bound]), (16, 263, [Silenced]), (256, 268, [Silenced]),
        (Asleep, 270, [Stunned]), (AsleepToo, 271, [Stunned]), (2048, 272, [Silenced, Bound]), (4096, 273, [Silenced, Bound]), (8192, 274, []), (16384, 275, []),
    ];
    const int Asleep = 512, AsleepToo = 1024;
    readonly Dictionary<long, Dictionary<int, long>> _held = []; // as the clients know it

    /// <summary>The buffs that hold somebody have changed. The clients hear of it, and whoever is held from now on stops what he is doing.</summary>
    void Hold(long who)
    {
        var now = new Dictionary<int, long>();
        foreach (var b in Buffs.AllOf(who))
            if (Buffs.KindOf(b.Tid) is { Control: not 0 } kind)
                foreach (var (bit, shown, takes) in Holds)
                    if ((kind.Control & bit) != 0)
                        foreach (int property in (int[])[shown, .. takes]) now[property] = Math.Max(now.GetValueOrDefault(property), Math.Max(1, kind.Grade));
        var was = _held.GetValueOrDefault(who, []);
        var changed = was.Keys.Union(now.Keys).Where(p => was.GetValueOrDefault(p) != now.GetValueOrDefault(p)).Order().Select(p => (p, now.GetValueOrDefault(p))).ToArray();
        if (changed.Length == 0) return;
        if (now.Count == 0) _held.Remove(who); else _held[who] = now;
        Show(who, World.SyncUpdate, World.Held(who, changed));
        foreach (var (property, level) in changed) _stage?.Changes(who, property, was.GetValueOrDefault(property), level);
        bool More(int property) => now.GetValueOrDefault(property) > was.GetValueOrDefault(property);
        if (More(Stunned) || More(Silenced)) Stop(who);
        if (More(Stunned) || More(Bound)) StopSteps(who);
        if (More(272) || More(273)) Lure(who);
        if (!_enemies.ContainsKey(who))
            foreach (var b in Buffs.AllOf(who).Where(b => b.Ends == 0 && Buffs.KindOf(b.Tid) is { Control: not (0 or 1 or 32) } && where(b.From) is null)) Loosen(who, b.Uid, LongestHold);
        // It does not wait for its next turn when it is free again.
        if (_enemies.TryGetValue(who, out var e) && !now.ContainsKey(Stunned) && was.ContainsKey(Stunned)) e.NextAct = Math.Min(e.NextAct, Environment.TickCount64 + 300);
    }

    /// <summary>
    /// Some buffs hold a player without an end of their own: the original server lets go of him when the boss goes on, or when he presses a button this server does not know.
    /// So that nobody is caught for good, they end after this time. Not while there is something around him that others can break, that has four times as long.
    /// </summary>
    internal static int LongestHold { get => OwnLongestHold.Now; set => OwnLongestHold.Now = value; }
    static readonly Setting<int> OwnLongestHold = new(8000);
    readonly HashSet<long> _loosening = [];

    void Loosen(long pid, long buff, int after, int round = 1)
    {
        if (round == 1 && !_loosening.Add(buff)) return;
        _ = Later(after, () =>
        {
            lock (_lock)
            {
                if (Buffs.ByUid(pid, buff) is { Ends: 0 } b && round < 4 && _enemies.Values.Any(e => !e.Dead && e.Holds == (pid, b.Tid))) { Loosen(pid, buff, after, round + 1); return; }
                _loosening.Remove(buff);
                if (Buffs.ByUid(pid, buff) is { Ends: 0 }) Buffs.Alter(pid, buff, stack: 0);
            }
        });
    }

    /// <summary>Everybody who sees him is told, he himself as well.</summary>
    void Show(long who, int type, byte[] frame) { if (SceneOf(who) is { } scene) frameToViewers(scene, SeenWith(who), type, frame); }

    /// <summary>What he has begun does not come to its end.</summary>
    void Stop(long who, int why = 2)
    {
        if (_enemies.TryGetValue(who, out var e))
        {
            if (e.Dead) return;
            e.Life++;
            e.SingsUntil = 0;
        }
        else
        {
            if (where(who) is null) return;
            _stopped[who] = Environment.TickCount64;
        }
        _stage?.Interrupt(who, why);
        if (SceneOf(who) is { } scene) messageToViewers(scene, who, [694L, who, (long)why]);
    }

    /// <summary>
    /// The player has broken off a skill (message 461), his client has ended it already and the others see it. What has left his hands stays: from the launch on the client
    /// only cuts the end of the movement short, and then nothing may be lost here.
    /// </summary>
    public void BreakOff(long pid, int why)
    {
        lock (_lock)
        {
            if (!StopRaising(pid) && _stage?.BreakOff(pid, why) != true || SceneOf(pid) is not { } scene) return;
            (int, byte[])[] told = [(World.ScriptFrame, Pickle.Pack(694, pid, (long)why))];
            foreach (long other in playersOn(scene)) if (other != pid) showState(other, pid, told);
        }
    }

    readonly Dictionary<long, long> _stopped = []; // when a player was last stopped in the middle of a skill
    /// <summary>Whether something has stopped him since then. What hits by the tables alone asks for it.</summary>
    bool IsStopped(long pid, long since) => _stopped.TryGetValue(pid, out long at) && at >= since;

    void StopSteps(long who)
    {
        if (_enemies.TryGetValue(who, out var e)) Stand(e, Environment.TickCount64);
        else if (where(who) is { } at) { Halt(who); frameToPlayer(who, World.MoveStop, World.Halt(who, at)); }
    }

    /// <summary>Whoever is charmed takes a slow step towards the one who has done it, once a second (charmed_move).</summary>
    void Lure(long who)
    {
        if (Buffs.AllOf(who).FirstOrDefault(b => Buffs.KindOf(b.Tid) is { } kind && (kind.Control & (2048 | 4096)) != 0) is not { } charm || Whereabouts(who) is not { } at || Whereabouts(charm.From) is not { } to) return;
        double dx = to.X - at.X, dy = to.Y - at.Y, way = Math.Sqrt(dx * dx + dy * dy);
        if (way >= 150)
        {
            var next = Along(at, at.X + dx / way * 100, at.Y + dy / way * 100);
            if (_enemies.TryGetValue(who, out var e)) Walk(e, next.X, next.Y, next.Z, 100, Environment.TickCount64);
            else { Carried(who, 1000, 100); frameToPlayer(who, World.MoveToPosition, World.Shove(who, at, next, 100, 0, true)); }
        }
        _ = Later(1000, () => { lock (_lock) Lure(who); });
    }

    bool IsStunned(long who) => _held.GetValueOrDefault(who)?.ContainsKey(Stunned) == true;

    /// <summary>A blow wakes whoever sleeps.</summary>
    void Wake(long who)
    {
        if (!_held.TryGetValue(who, out var held) || !held.ContainsKey(270) && !held.ContainsKey(271)) return;
        foreach (var b in Buffs.AllOf(who)) if (Buffs.KindOf(b.Tid) is { } kind && (kind.Control & (Asleep | AsleepToo)) != 0) Buffs.Alter(who, b.Uid, stack: 0);
    }

    /// <summary>Whether a blow does nothing at all to somebody. An effect can be stronger than that (ignore_invincible).</summary>
    bool IsImmune(long who, int effect) => Buffs.LevelOf(who, Buffs.Invincible) is > 0 and var level
        && level > (Lua.Number(_stage?.Library.Row("effect", effect)?["ignore_invincible"]) is { } through ? Lua.Real(through) : 0);

    // ---- A hard blow, a push ----

    readonly Dictionary<(long Who, int How), long> _reels = [];
    long _turns;

    /// <summary>He flinches (276) or reels (277) for so long and does nothing meanwhile. A later blow counts anew.</summary>
    void Reel(long who, int how, int ms)
    {
        long turn = ++_turns;
        bool already = !_reels.TryAdd((who, how), turn);
        _reels[(who, how)] = turn;
        if (!already) Show(who, World.SyncUpdate, World.Reels(who, how, true));
        Stop(who);
        if (_enemies.TryGetValue(who, out var e))
        {
            Stand(e, Environment.TickCount64);
            e.NextAct = Math.Max(e.NextAct, Environment.TickCount64 + ms);
        }
        _ = Later(ms, () =>
        {
            lock (_lock)
            {
                if (_reels.GetValueOrDefault((who, how)) != turn) return;
                _reels.Remove((who, how));
                Show(who, World.SyncUpdate, World.Reels(who, how, false));
            }
        });
    }

    /// <summary>A hard blow makes him flinch, and keeps up whoever floats or lies on the ground. Returns what the message of the hit says of it.</summary>
    Combat.Jolt? Shake(long who, Combat.Jolt? by)
    {
        if (by is not { Time: > 0 } || IsFirm(who) || Buffs.Any(who, Buffs.Steady)) return null;
        Reel(who, Flinches, by.Time);
        Juggle(who, by.Time);
        return by;
    }

    /// <summary>Nothing moves a boss, a golden shell that is still whole, and whoever nothing can stop at the moment.</summary>
    bool IsFirm(long who, int level = 0) =>
        _enemies.TryGetValue(who, out var e) && (e.Npc.Boss || e.Npc.Dummy || e.Airy || e.MostShell > 0 && !e.ShellBroken) || Buffs.Any(who, Buffs.Golden) || level < 2 && Buffs.Any(who, Buffs.Unstoppable) || _fallen.ContainsKey(who);

    /// <summary>Where somebody is, whoever it is.</summary>
    Place? Whereabouts(long who) => _enemies.TryGetValue(who, out var e) ? new(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face) : where(who);

    /// <summary>How far he gets on this way before something is in it.</summary>
    static Place Along(Place start, double x, double y)
    {
        var ways = Walkways.On(start.Map);
        bool known = ways?.Has(start.X, start.Y, start.Z) == true;
        for (double part = 1; part > 0.04; part -= 0.05)
        {
            double tx = start.X + (x - start.X) * part, ty = start.Y + (y - start.Y) * part;
            if (!known || ways!.IsStraight(start.X, start.Y, start.Z, tx, ty)) return start with { X = tx, Y = ty, Z = Floor.At(start.Map, tx, ty, start.Z) };
        }
        return start;
    }

    /// <summary>
    /// Addition 1: somebody is pushed away, or pulled with a distance below 0. Pace up to 10 is the time it takes in seconds, else the speed. Up to: not by so far, but until he is
    /// that far away. Way: 1 along the line between the two, 2 where the other one looks, 3 to his left, 4 to his right. It starts twice as fast and ends slowly.
    /// </summary>
    void Push(long who, Place by, double distance, double pace, bool upTo, int way)
    {
        if (Whereabouts(who) is not { } at || distance == 0) return;
        if (_tumbles.TryGetValue(who, out var tumble))
        {
            if (tumble.How == 2) Drop(who, tumble); // whoever floats comes down
            if (tumble.How is 1 or 2 or 3 or 7) return;
        }
        double dx = at.X - by.X, dy = at.Y - by.Y, apart = Math.Sqrt(dx * dx + dy * dy), face = by.Face * Math.PI / 180;
        if (way is 2 or 3 or 4)
        {
            face += way switch { 3 => Math.PI / 2, 4 => -Math.PI / 2, _ => 0 };
            apart = dx * Math.Cos(face) + dy * Math.Sin(face); // how far away he is in this direction
            (dx, dy) = (Math.Cos(face), Math.Sin(face));
        }
        else if (apart > 0.1) (dx, dy) = (dx / apart, dy / apart);
        else (dx, dy) = (Math.Cos(face), Math.Sin(face));
        // Nobody is pulled past the one who does it.
        double far = distance > 0 ? upTo ? Math.Max(0, distance - apart) : distance : -Math.Max(0, upTo ? apart + distance : Math.Min(-distance, apart));
        var to = Along(at, at.X + dx * far, at.Y + dy * far);
        double length = Math.Sqrt((to.X - at.X) * (to.X - at.X) + (to.Y - at.Y) * (to.Y - at.Y));
        if (length < 1) return;
        double time = pace <= 0 ? 0.3 : pace <= 10 ? pace : length / Math.Max(50, pace), speed = Math.Max(100, 2 * length / time);
        // The message has little room for the pull. What does not fit in takes the usual speed.
        double pull = -speed / time;
        if (pull < short.MinValue || speed > short.MaxValue) (speed, pull) = (Math.Min(short.MaxValue, length / time), 0);
        Reel(who, Pushed, 600);
        int ms = (int)(time * 1000);
        if (_enemies.TryGetValue(who, out var e)) Slide(e, to, ms, frame: World.Shove(who, Feet(e), OnFeet(to), speed, pull, true));
        else { Halt(who); Carried(who, ms, length); frameToPlayer(who, World.MoveToPosition, World.Shove(who, at, to, speed, pull, true)); }
    }

    /// <summary>A program moves a player to a place, whatever he does himself.</summary>
    void Carry(long pid, double x, double y, double z, double speed, double? face = null)
    {
        if (where(pid) is not { } at || _fallen.ContainsKey(pid) || Math.Abs(x - at.X) > 10_000 || Math.Abs(y - at.Y) > 10_000) return;
        var to = at with { X = x, Y = y, Z = Floor.At(at.Map, x, y, z), Face = face ?? at.Face };
        Halt(pid);
        double far = Math.Sqrt((x - at.X) * (x - at.X) + (y - at.Y) * (y - at.Y));
        Carried(pid, (int)(far / Math.Max(1, speed) * 1000), far + Math.Max(0, to.Z - at.Z));
        frameToPlayer(pid, World.MoveToPosition, World.Shove(pid, at, to, Math.Clamp(speed, 1, short.MaxValue), 0, true));
    }

    readonly Dictionary<long, (long Until, double Reach)> _carried = [];
    const double CarriedLeeway = 500;
    /// <summary>Until then a player is moved by something else and may be faster than he can run, but only about as far as it takes him.</summary>
    void Carried(long pid, int ms, double reach)
    {
        long now = Environment.TickCount64;
        var left = _carried.GetValueOrDefault(pid);
        _carried[pid] = (Math.Max(left.Until, now + ms + 1000), (left.Until > now ? left.Reach : 0) + reach + CarriedLeeway);
    }
    public bool IsCarried(long pid) { lock (_lock) return _carried.TryGetValue(pid, out var c) && (Environment.TickCount64 < c.Until || !_carried.Remove(pid)); }

    /// <summary>Whether a step of this length is part of being moved. It is taken from what is left of the way.</summary>
    public bool CarriedBy(long pid, double way)
    {
        lock (_lock)
        {
            if (!IsCarried(pid) || _carried[pid] is var c && way > c.Reach) return false;
            _carried[pid] = (c.Until, c.Reach - way);
            return true;
        }
    }

    /// <summary>Additions 17 and 18: something draws or drives a player, who can still walk against it. Speed is in percent of 500 units a second.</summary>
    void Draw(long pid, long toward, double yaw, double speed, double up, int ms)
    {
        if (where(pid) is not { } at || _fallen.ContainsKey(pid)) return;
        if (ms > 0) Carried(pid, ms, speed * 5 * ms / 1000); // percent of 500 units a second
        frameToPlayer(pid, World.MovePassive, World.Drift(pid, at, yaw, toward, speed, up, ms));
    }

    // ---- Up in the air, down on the ground ----

    /// <summary>
    /// Somebody has lost his footing. How is prop_combat_action_state of the client, told with message 726: 1 he is lifted, 2 he floats, 3 he falls, 5 he lies on the ground, 6 he gets
    /// up, 7 he is thrown away.
    /// </summary>
    sealed class Tumble
    {
        public int How, Downs, Again;
        public long Turn, Ends, FreeAt;
        public int Struggles; // the skill with which he can free himself, 0 if he cannot
        public bool Shown; // the client shows the mouse
        public Place Ground = null!;
    }
    readonly Dictionary<long, Tumble> _tumbles = [];
    const int Rises = 183, Floats = 3500, LiftedBy = 250, StandsUp = 1000, Press = 600, FreeInTheAir = 1000045, FreeOnTheGround = 1000046, Protected = 65;

    /// <summary>What somebody does at the moment besides standing, see <see cref="Tumble"/>.</summary>
    int TumbleOf(long who) => _tumbles.GetValueOrDefault(who)?.How ?? 0;

    /// <summary>The column action_state of an effect: 1 lifts, 2 throws down, 3 throws away.</summary>
    void Topple(long who, Place by, int how, Func<int, double> value)
    {
        int level = (int)value(how switch { 1 => 1, 2 => 3, _ => 6 });
        if (how != 3 && Buffs.Has(who, Protected) || IsFirm(who, level) || Whereabouts(who) is not { } at) return;
        switch (how)
        {
            case 1: Lift(who, at); break;
            case 2: Down(who, at, value(1) is > 0 and var ms ? (int)ms : 2000, value(2) != 1); break;
            case 3: Away(who, at, by, value(1), value(2) is > 0 and var height ? (int)height : 300, value(3) is > 0 and var time ? (int)time : 500, value(4) is > 0 and var lies ? (int)lies : 2000, value(5)); break;
        }
    }

    Tumble Begins(long who, Place at)
    {
        if (_tumbles.TryGetValue(who, out var t)) { EndStruggle(who, t); return t; }
        Stop(who);
        if (_enemies.TryGetValue(who, out var e)) Stand(e, Environment.TickCount64);
        else { Dismount(who); StopActing(who); Halt(who); }
        return _tumbles[who] = new() { Ground = at };
    }

    void Goes(long who, Tumble t, int how, Place at, int ms, Action<long, Tumble> then)
    {
        (t.How, t.Ends) = (how, Environment.TickCount64 + ms);
        if (_enemies.TryGetValue(who, out var e)) e.NextAct = Math.Max(e.NextAct, t.Ends + 300); else Carried(who, ms, 1000);
        if (SceneOf(who) is { } scene) messageToViewers(scene, who, [726L, who, (long)how, new Float4(at.X, at.Y, at.Z, at.Face)]);
        After(who, t, ms, then);
    }

    void After(long who, Tumble t, int ms, Action<long, Tumble> then)
    {
        long turn = t.Turn = ++_turns;
        _ = Later(ms, () => { lock (_lock) if (_tumbles.GetValueOrDefault(who) == t && t.Turn == turn) then(who, t); });
    }

    static Place Above(Place ground) => ground with { Z = ground.Z + LiftedBy };

    /// <summary>He is lifted into the air, floats there for a while and falls. Another blow of this kind keeps him up.</summary>
    void Lift(long who, Place at)
    {
        if (_tumbles.TryGetValue(who, out var old))
        {
            if (old.How is 1 or 3 or 7) return;
            if (old.How == 2) { old.Again = 0; Stays(who, old, Floats); Struggle(who, old, Floats, FreeInTheAir); return; }
        }
        var t = Begins(who, at);
        t.Again = 0;
        Goes(who, t, 1, Above(t.Ground), Rises, (_, _) => Goes(who, t, 2, Above(t.Ground), Floats, Drop));
        Struggle(who, t, Rises + Floats, FreeInTheAir);
    }

    /// <summary>He stays up in the air for so long from now on (message 637).</summary>
    void Stays(long who, Tumble t, int ms)
    {
        t.Ends = Environment.TickCount64 + ms;
        var up = Above(t.Ground);
        if (SceneOf(who) is { } scene) messageToViewers(scene, who, [637L, who, new Float4(up.X, up.Y, up.Z, up.Face)]);
        After(who, t, ms, Drop);
    }

    /// <summary>A hard blow keeps whoever floats up in the air, every time a little less, and whoever lies there on the ground.</summary>
    void Juggle(long who, int ms)
    {
        if (_tumbles.GetValueOrDefault(who) is not { } t) return;
        long left = t.Ends - Environment.TickCount64;
        if (t.How == 5 && left < ms) { t.Ends = Environment.TickCount64 + ms; After(who, t, ms, GetsUpAgain); }
        if (t.How != 2 || Floats - (t.Again + 1) * 300 is var more && more <= left) return;
        t.Again++;
        Stays(who, t, more);
    }

    void Drop(long who, Tumble t)
    {
        EndStruggle(who, t);
        Goes(who, t, 3, Above(t.Ground), 193, (_, _) => Lies(who, t, 50)); // 1200 units a second at the start, and faster by 980 in each
    }

    void Lies(long who, Tumble t, int lies) => Goes(who, t, 5, t.Ground, lies, GetsUpAgain);
    void GetsUpAgain(long who, Tumble t) { EndStruggle(who, t); Goes(who, t, 6, t.Ground, StandsUp, (_, _) => Stands(who)); }

    /// <summary>He is thrown down and lies there. Whoever lies there already stays longer, each time by half as much.</summary>
    void Down(long who, Place at, int ms, bool struggles)
    {
        if (_tumbles.TryGetValue(who, out var old))
        {
            if (old.How == 7) return;
            if (old.How is 5 or 6)
            {
                if (++old.Downs > 3) return;
                ms = Math.Max(500, ms >> old.Downs);
                if (old.How == 5) ms += (int)Math.Max(0, old.Ends - Environment.TickCount64);
                Lies(who, old, ms);
                Struggle(who, old, ms, struggles ? FreeOnTheGround : 0);
                return;
            }
        }
        var t = Begins(who, at);
        t.Downs = 0;
        Lies(who, t, ms);
        Struggle(who, t, ms, struggles && ms >= 500 ? FreeOnTheGround : 0);
    }

    /// <summary>He flies away in a curve, looks at the one who has done it, and lies there for a while.</summary>
    void Away(long who, Place at, Place by, double distance, int height, int ms, int lies, double yaw)
    {
        if (Math.Abs(distance) <= 0.0001) return;
        double dx = at.X - by.X, dy = at.Y - by.Y, apart = Math.Sqrt(dx * dx + dy * dy), way = (apart > 0.01 ? Math.Atan2(dy, dx) : by.Face * Math.PI / 180) + yaw * Math.PI / 180;
        var t = Begins(who, at);
        var start = at with { Face = (float)Math.IEEERemainder(way * 180 / Math.PI + 180, 360) };
        t.Ground = Along(start, at.X + Math.Cos(way) * distance, at.Y + Math.Sin(way) * distance);
        t.Downs = 0;
        var fling = World.Fling(who, start, t.Ground, ms, height);
        if (_enemies.TryGetValue(who, out var e)) Slide(e, t.Ground, ms, frame: fling, how: World.MoveJump); else frameToPlayer(who, World.MoveJump, fling);
        Goes(who, t, 7, start, ms, (_, _) => Lies(who, t, lies));
    }

    /// <summary>He stands again, and nothing keeps him any more.</summary>
    void Stands(long who, bool told = true)
    {
        if (!_tumbles.Remove(who, out var t)) return;
        EndStruggle(who, t);
        if (told && SceneOf(who) is { } scene && Whereabouts(who) is { } at) messageToViewers(scene, who, [726L, who, 0L, new Float4(at.X, at.Y, at.Z, at.Face)]);
        if (_enemies.TryGetValue(who, out var e)) e.NextAct = Math.Min(e.NextAct, Environment.TickCount64 + 300);
    }

    // ---- To free oneself: left and right mouse button in turn ----

    void Struggle(long who, Tumble t, int ms, int skill)
    {
        if (_enemies.ContainsKey(who) || Buffs.Has(who, 3333064)) return;
        t.Struggles = skill;
        t.Shown = true;
        int times = (int)Math.Ceiling((double)ms / Press);
        t.FreeAt = Environment.TickCount64 + (times - 1) * 200 - 300; // the client counts one press in 200 ms at most
        frameToPlayer(who, World.ScriptFrame, Pickle.Pack(World.Struggle(skill == 0 ? World.Useless : World.LeftRight, times, ms)));
    }

    void EndStruggle(long who, Tumble t)
    {
        if (!t.Shown) return;
        t.Shown = false;
        frameToPlayer(who, World.ScriptFrame, Pickle.Pack(World.StruggleOver(t.Struggles == 0 ? World.Useless : World.LeftRight)));
        t.Struggles = 0;
    }

    readonly Dictionary<long, (long FreeAt, Action Does)> _tries = [];

    /// <summary>He can free himself of something else in the same way, such as ice: so many presses in this time.</summary>
    void Try(long pid, int times, int ms, Action does)
    {
        times = Math.Clamp(times, 1, 100);
        long free = Environment.TickCount64 + (times - 1) * 200 - 300;
        _tries[pid] = (free, does);
        frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(World.Struggle(World.LeftRight, times, ms)));
        _ = Later(ms + 1000, () => { lock (_lock) if (_tries.GetValueOrDefault(pid).FreeAt == free) _tries.Remove(pid); });
    }

    void GiveUp(long pid) { if (_tries.Remove(pid)) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(World.StruggleOver(World.LeftRight))); }

    /// <summary>The client says that he has struggled free. He rolls to his feet, everybody sees it.</summary>
    public void Freed(long pid)
    {
        lock (_lock)
        {
            if (_tries.Remove(pid, out var tried) && Environment.TickCount64 >= tried.FreeAt) { tried.Does(); return; }
            if (!_tumbles.TryGetValue(pid, out var t) || t.Struggles is not (> 0 and var skill) || Environment.TickCount64 < t.FreeAt || where(pid) is not { } at) return;
            frameToViewers(at.Scene, pid, World.MoveCombat, World.Casting(pid, at, skill, pid, at));
            Stands(pid);
        }
    }

    // Only for the self-test
    internal void Knock(long who, Place by, int how) { lock (_lock) Topple(who, by, how, _ => 0); }
    internal double Adds(long who, string prop) { lock (_lock) return Buffs.Sum(who, prop); }
    internal bool Carries(long who, int buff) { lock (_lock) return Buffs.AllOf(who).Any(b => b.Tid == buff); }
    internal double ShareOf(long who) { lock (_lock) return Share(who, 0); }
    internal int StacksOf(long who, int buff) { lock (_lock) return Buffs.Find(who, buff)?.Stack ?? 0; }
    internal long UidOf(long who, int buff) { lock (_lock) return Buffs.Find(who, buff)?.Uid ?? 0; }
    internal void ShieldForTest(long who, int buff, double worth) { lock (_lock) Buffs.Protect(who, buff, worth, 1e9, who); }
    internal void Calmly(long pid) { lock (_lock) Unhand(pid, told: false); }
    internal void GiveKnown(long pid, int buff) { lock (_lock) _stage!.Give(_stage.Of(pid)!, buff, pid, 1, 0); }

    /// <summary>Whatever keeps somebody down or away from his skills is over: he has left, died or come back.</summary>
    void Unhand(long who, bool told)
    {
        Stands(who, told);
        foreach (var key in _reels.Keys.Where(k => k.Who == who).ToArray()) { _reels.Remove(key); if (told) Show(who, World.SyncUpdate, World.Reels(who, key.How, false)); }
        _carried.Remove(who);
        _stopped.Remove(who);
    }

    /// <summary>The property of the client that tells about it, null if this is another one.</summary>
    object? HoldOf(long who, int property) => property switch
    {
        Stunned or Silenced or Bound or >= 262 and <= 275 => _held.GetValueOrDefault(who)?.GetValueOrDefault(property) ?? 0L,
        Flinches or Pushed => _reels.ContainsKey((who, property)),
        20 => (long)Buffs.LevelOf(who, Buffs.Stealth), 24 => IsRival(who) ? 1L : 0L, 279 => (long)Buffs.LevelOf(who, Buffs.Unstoppable), 1119 => (long)Buffs.LevelOf(who, Buffs.Invincible), 281 => Buffs.Any(who, Buffs.Golden),
        1379 when TumbleOf(who) is > 0 and var how => (long)how,
        CannotBeStopped => Buffs.Any(who, "prop_combat_state_uninterruptable") ? 1L : 0L,
        World.PushProof => IsFirm(who),
        _ => null,
    };

    /// <summary>What somebody who sees him for the first time has to know of it.</summary>
    IEnumerable<(int, byte[])> HoldsOf(long who)
    {
        if (_held.TryGetValue(who, out var held)) yield return (World.SyncUpdate, World.Held(who, held.Select(h => (h.Key, h.Value))));
        if (_tumbles.TryGetValue(who, out var t) && Whereabouts(who) is { } at)
            yield return (World.ScriptFrame, Pickle.Pack(726L, who, (long)t.How, t.How is 1 or 2 or 3 ? new Float4(at.X, at.Y, at.Z + LiftedBy, at.Face) : new Float4(at.X, at.Y, at.Z, at.Face)));
    }
}
