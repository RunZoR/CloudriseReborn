namespace CloudriseReborn;

/// <summary>An enemy standing on a map or on a copy of it. All players there see the same one.</summary>
sealed class Enemy(Quests.Npc npc, int map, int scene)
{
    public readonly double MaxHp = Stats.EnemyHealth(npc.Level) * npc.Size;
    public Quests.Npc Npc = npc; // with its current position
    public readonly Quests.Npc Home = npc;
    public Quests.Npc? Base; // where it fights at the moment, if not at home, see Fight.Rifts.cs
    public Quests.Npc Ground => Base ?? Home;
    public readonly int Map = map, Scene = scene; // see Place.Scene
    public (Choreography.Parry How, long Life, long Until)? Awaits; // a blow, see Choreography.Parry
    public Choreography.Run? Run; // the course of the fight, if there is a file for this boss
    public long CalledBy; // the boss it helps
    public bool Idle; // it only stands there
    public bool Safe; // and nobody can hurt it
    public Choreography.Form? Form; // its body at the moment, if it is not its own
    public Quests.Npc? Rider; // who sits on it
    public long RiderBefore; // who sat there last, to take it away
    public long SingsUntil; // until then a breakable skill can be stopped
    public int Sings; // which one
    public int Needed; // how many it takes to stop it
    public readonly HashSet<long> Stoppers = []; // who has tried
    public bool Returns => Scene == Map && CalledBy == 0; // on a copy the defeated stay away until it is reset
    public DateTime Back; // when it returns after its defeat
    public double Hp = Stats.EnemyHealth(npc.Level) * npc.Size;
    public bool Dead => Hp <= 0;
    public long NextAct; // when it does something again, in ticks
    public long Aim; // the player it goes for, as the clients know it
    public readonly HashSet<long> Attackers = []; // players who hit it in this life
    public long Life; // counts its deaths and interruptions, so that nothing it had begun lands any more
    public long Deaths; // only those: what is on its way to it still hits after an interruption
    public readonly Dictionary<int, long> Rested = []; // when it may use a special attack again, by skill
    public readonly Dictionary<long, double> Threat = []; // by player, see Fight.Menace. It goes for the most
    public (long By, long Until) Provoked; // who has taunted it, and until when nobody else counts
    public readonly Dictionary<long, long> Listed = []; // the threat by player as the clients know it
    public long ListedAt;
    public long NextSpecial; // a boss pauses between two of them
    /// <summary>Where it walks at the moment, how fast, and up to when Npc has the way it has covered.</summary>
    public (double X, double Y, double Z, double Speed)? Goal;
    public long WalkedAt, ToldAt;
    public Queue<(double X, double Y, double Z)>? Then; // the corners after that
    public (long Pid, double X, double Y, long At) Chased; // whom it runs after, and where that player was when it looked last
    public (long At, double X, double Y) Planned; // when it looked for a way around something, and where to
    public double LastSpeed;
    public int Pace = 80; // prop_move_speed as the clients know it
    /// <summary>The golden shell, see Fight.Shell.cs. MostShell 0: it has none.</summary>
    public double MostShell = npc.Boss || npc.Dummy ? 3000 : 0, Shell = npc.Boss || npc.Dummy ? 3000 : 0;
    public bool ShellBroken;
    public double Guard; // what is left of the shield it put up before it falls
    public long NextStroll;
    public readonly Dictionary<long, Fight.Practice> Practised = []; // what a dummy has endured, by player

    /// <summary>The fight is over.</summary>
    public void Calm() { Attackers.Clear(); Rested.Clear(); Threat.Clear(); Provoked = default; NextSpecial = 0; Run = null; SingsUntil = 0; }
}

/// <summary>
/// Fighting: who is hit by a skill, how hard, death and return of the enemies. Range and strength of the skills come from
/// the client's tables, attack and health of the players from their equipment (see <see cref="Stats"/>).
/// </summary>
sealed partial class Fight(Action<int, long, int, byte[]> frameToViewers, Action<int, long, object?[]> messageToViewers, Action<Enemy, IReadOnlyCollection<long>> killed,
    Func<long, Place?> where, Action<long, long, bool> playerDied, Func<long, Stats> statsOf,
    Func<long, Resources?> resourcesOf, Action<long, int, byte[]> frameToPlayer,
    Action<long, long, (int Type, byte[] Frame)[]> showState, Func<int?, long[]> playersOn)
{
    // How the enemies fight back: one blow of this strength when the player is near enough, otherwise after it, but not too far.
    const double Reach = 250, Speed = 400, Leash = 3000, Slow = 0.5; // how much slower is not in the tables
    const double Normal = 500; // units per second at a pace of 1
    const double EnemyCritical = 0.1, Critical = 1.5;
    const double HelpReach = 5000; // how far away the player may be whom a skill helps, guessed
    const int ActEvery = 1500, Calm = 8000;
    const int WalkEvery = 250, TellAgain = 3000; // how often an enemy on its way looks where its target is, and the clients hear where it is
    const int CorpseTime = 5000, ReturnTime = 15000;

    readonly Lock _lock = new();
    readonly Dictionary<long, Enemy> _enemies = [];
    readonly Dictionary<long, Fighter> _players = [];
    readonly Dictionary<long, long> _fallen = []; // the death awaiting revival, cleared on arrival
    long _lastDeath;
    Buffs? _buffs;
    Buffs Buffs => _buffs ??= new((owner, message) => { if (SceneOf(owner) is { } scene) messageToViewers(scene, _stage?.MasterOf(owner) ?? owner, message); })
        { Gone = (owner, tid) => { if (Cooking.BuffOf(tid) is not null) MealEnded?.Invoke(owner); } };
    /// <summary>Whether an enemy is there for a player at all. Some only appear in a vision, and nobody else may hit them or be noticed by them.</summary>
    public Func<long, Enemy, bool> Meets = (_, _) => true;
    /// <summary>The buff of a meal has ended. Called under the lock of the fight.</summary>
    public Action<long>? MealEnded;
    int? SceneOf(long id) => _enemies.TryGetValue(id, out var e) ? e.Scene : where(id)?.Scene ?? _stage?.SceneOf(id);

    readonly Dictionary<long, Perks> _perks = []; // of the players in the world
    public void Learn(long pid, Perks perks)
    {
        lock (_lock)
        {
            _perks[pid] = perks;
            Buffs.Always[pid] = perks.Changes;
            Pace(pid);
            perks.Rows = RowsOf(pid);
            _stage?.Learn(pid, perks.Passives);
        }
        Settle();
    }
    Perks PerksOf(long pid) => _perks.GetValueOrDefault(pid, Perks.None);
    public bool IsFighting(long pid) { lock (_lock) return _players.ContainsKey(pid); }

    sealed class Fighter { public double Part = 1; public long LastFight; }

    /// <summary>Lets the enemies act and the players recover, until the server stops.</summary>
    public async Task Run(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        try { while (await clock.WaitForNextTickAsync(stop)) try { Tick(); } catch (Exception e) { Program.Log("Combat: " + e); } }
        catch (OperationCanceledException) { }
    }

    long _rested = Environment.TickCount64;

    void Tick()
    {
        long now = Environment.TickCount64;
        var died = new List<(Enemy, long[])>();
        var fell = new List<(long Pid, long Death)>();
        if (now - _rested >= 1000)
        {
            foreach (long pid in playersOn(null)) lock (_lock)
                if (resourcesOf(pid) is { } r && r.Rest(now - _rested, _players.ContainsKey(pid), PointPause(pid), Buffs.Has(pid, SpiritForm))) frameToPlayer(pid, World.SyncUpdate, World.Resource(pid, r));
            _rested = now;
        }
        lock (_lock)
        {
            Breathe(now);
            EndGlides(now);
            foreach (var (owner, from, tid, beat) in Buffs.Due()) Pulse(owner, from, tid, beat, died, fell);
            foreach (long id in Buffs.Expire()) if (!_enemies.ContainsKey(id)) Pace(id);
            EndActs();
            Watch(now);
            foreach (var e in _enemies.Values.ToArray()) // a boss may call others
            {
                Stride(e, now);
                TurnCorner(e, now);
                if (e.Attackers.Count > 0 || e.Listed.Count > 0) TellThreat(e, now);
                if (!e.Dead) { Sense(e, now); Shifts(e, now, fell); }
                if (e.Attackers.Count == 0 && e.Aim == 0 || e.Dead || now < e.NextAct) continue; // with an aim but no attackers left it goes home
                e.NextAct = now + ActEvery;
                if (e.Npc.Dummy) { Endure(e, now); continue; }
                if (Buffs.IsHelpless(e.Npc.Uid)) continue;
                Act(e, now);
            }
            Play(now);
            Judge(now);
            foreach (var (pid, p) in _players.ToArray())
                if (now - p.LastFight > Calm)
                {
                    _players.Remove(pid);
                    if (where(pid) is { } at) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, 1, false));
                    _stage?.Changes(pid, 253, true, false);
                }
        }
        Settle();
        Bury(died);
        foreach (var (pid, death) in fell) playerDied(pid, death, true);
    }

    /// <summary>The player has confirmed the game's option to be knocked out.</summary>
    public void Fall(long pid)
    {
        long death;
        lock (_lock)
        {
            if (_fallen.ContainsKey(pid) || where(pid) is not { } at) return;
            death = MarkFallen(pid, at.Scene, _players.ContainsKey(pid));
        }
        playerDied(pid, death, false);
    }

    // Called with the fight lock held. One death corresponds to one scheduled revival.
    long MarkFallen(long pid, int scene, bool fighting)
    {
        long death = ++_lastDeath;
        _fallen.Add(pid, death);
        _stage?.Interrupt(pid);
        _players.Remove(pid);
        Halt(pid);
        StopActing(pid);
        Dismount(pid);
        frameToViewers(scene, pid, World.SyncUpdate, World.Health(pid, 0, fighting));
        Buffs.Clear(pid, SignIn.Blessings.Contains); // the blessing of the day outlasts a defeat
        Pace(pid);
        foreach (var enemy in _enemies.Values) { enemy.Attackers.Remove(pid); enemy.Threat.Remove(pid); }
        return death;
    }

    /// <summary>For so many milliseconds no enemy notices the player. Who is after it already stays so.</summary>
    public void Spare(long pid, int time) { lock (_lock) _spared[pid] = Environment.TickCount64 + time; }

    public long? DeathOf(long pid) { lock (_lock) return _fallen.TryGetValue(pid, out long death) ? death : null; }

    /// <summary>A fallen player stands up where it is, with this share of its health. The enemies have let go of it when it fell.</summary>
    public bool Rise(long pid, double part = 1)
    {
        lock (_lock)
        {
            if (where(pid) is not { } at || !_fallen.Remove(pid)) return false;
            _spared[pid] = Environment.TickCount64 + SpareFor;
            frameToViewers(at.Scene, pid, World.SyncUpdate, World.Risen(pid));
            Buffs.Lose(pid, Combat.Rescue, 0); // with its end the clients show the light of whoever has raised it
            _stage?.Restart(pid);
            if (part < 1)
            {
                Fighting(pid, Environment.TickCount64).Part = part;
                frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, part, true));
            }
            return true;
        }
    }

    /// <summary>A fallen player may be raised: who, by whom, and which death it is.</summary>
    public event Action<long, long, long>? Raised;
    const double RescueStep = 200; // whoever goes further than this while raising somebody has broken it off

    /// <summary>The skill of a healer has raised somebody. It is only an offer, the fallen player decides.</summary>
    void Raise(long by, Place from, long whom)
    {
        lock (_lock)
        {
            if (_fallen.ContainsKey(by) || where(by) is not { } at || at.Scene != from.Scene || Math.Abs(at.X - from.X) + Math.Abs(at.Y - from.Y) > RescueStep) return;
            if (!_fallen.TryGetValue(whom, out long death) || where(whom) is not { } there || there.Scene != at.Scene || Buffs.Has(whom, Combat.Rescue)) return;
            if (Math.Abs(there.X - at.X) > HelpReach || Math.Abs(there.Y - at.Y) > HelpReach) return;
            Buffs.Give(whom, Combat.Rescue, 1, 0, by);
            Raised?.Invoke(whom, by, death);
        }
    }

    /// <summary>The health of a player from 0 to 1.</summary>
    public double LifeOf(long pid) { lock (_lock) return _fallen.ContainsKey(pid) ? 0 : _players.TryGetValue(pid, out var p) ? p.Part : 1; }

    /// <summary>A player is healed. Outside of a fight it is healthy anyway. With its source, a skill or a buff, everybody in sight gets the number, as for a hit.</summary>
    public void Heal(long pid, int amount, long from = 0, int source = 0, int effect = 0, bool buff = false, (double, double)? threat = null)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(pid, out var p) || p.Part <= 0 || where(pid) is not { } at) return;
            double before = p.Part, health = statsOf(pid).Health;
            p.Part = Math.Min(1, p.Part + amount * StrengthOn(pid) * Math.Max(0, 1 + Buffs.Sum(pid, Buffs.MoreHealing) - Buffs.Sum(pid, Buffs.LessHealing)) / statsOf(pid).Health);
            if (source != 0 && Math.Round((p.Part - before) * statsOf(pid).Health) is >= 1 and var healed)
            {
                messageToViewers(at.Scene, pid, World.HitMessage(from, pid, -healed, source, effect, buff: buff));
                Soothe(from, pid, healed, threat ?? Combat.ThreatOf(effect));
            }
            frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
            _stage?.Changes(pid, 1458, Math.Round(before * health), Math.Round(p.Part * health));
        }
    }

    /// <summary>Full health, qi and points of the class, for the commands of the administrators.</summary>
    public void Restore(long pid)
    {
        lock (_lock)
        {
            if (where(pid) is not { } at) return;
            bool fighting = _players.TryGetValue(pid, out var p);
            if (fighting) p!.Part = 1;
            frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, 1, fighting));
            if (resourcesOf(pid) is not { } r) return;
            r.Fill();
            frameToPlayer(pid, World.SyncUpdate, World.Resource(pid, r));
        }
    }

    static (double Damage, bool Critical) Damage(double mean, double chance, double bonus = 0)
    {
        bool critical = Random.Shared.NextDouble() < chance;
        return (Math.Round(mean * (critical ? Critical + bonus : 1) * (0.9 + Random.Shared.NextDouble() * 0.2)), critical);
    }

    Fighter Fighting(long pid, long now)
    {
        Dismount(pid);
        StopActing(pid);
        if (!_players.TryGetValue(pid, out var p))
        {
            _players[pid] = p = new();
            p.LastFight = now;
            _stage?.Changes(pid, 253, false, true);
        }
        p.LastFight = now;
        return p;
    }

    static double Way(Quests.Npc n, double x, double y) => Math.Sqrt((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y));

    /// <summary>
    /// Where the clients put an enemy: a little lower than it stands, as far as we know. One that is too high falls first, from below the client lifts it to the floor
    /// with the first step (up to 50 units, 1401DEE50).
    /// </summary>
    static Place Feet(Enemy e) => new(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z - 12, e.Npc.Face);

    /// <summary>
    /// An enemy sets off. The client walks the whole way by itself, so it only has to hear of a new goal, and now and then where the enemy is by now.
    /// </summary>
    void Walk(Enemy e, double x, double y, double z, double speed, long now)
    {
        Stride(e, now);
        z = Floor.At(e.Map, x, y, z);
        // Around what is in its way, one straight piece after the other. Looking for a way takes a moment, so it keeps to one as long as its target is there.
        if (Walkways.On(e.Map) is { } ways && ways.Has(e.Npc.X, e.Npc.Y, e.Npc.Z) && !ways.IsStraight(e.Npc.X, e.Npc.Y, e.Npc.Z, x, y))
        {
            if (now - e.Planned.At < PlanAgain && Math.Abs(e.Planned.X - x) + Math.Abs(e.Planned.Y - y) < 200 && (e.Goal is null || e.Goal.Value.Speed == speed)) return;
            e.Then = null;
            e.Planned = (now, x, y);
            if (ways.Route(e.Npc.X, e.Npc.Y, e.Npc.Z, x, y, z) is { } corners)
            {
                if (corners.Count == 0) { Stand(e, now); return; } // nobody gets nearer
                (x, y, z) = corners[0];
                if (corners.Count > 1) e.Then = new(corners.Skip(1));
            }
        }
        else e.Then = null;
        SetOff(e, x, y, z, speed, now);
    }

    /// <summary>The next piece of a way with corners, a little before it is at the corner: so it does not stop there.</summary>
    void TurnCorner(Enemy e, long now)
    {
        if (e.Then is not { Count: > 0 } then || e.Goal is { } old && Way(e.Npc, old.X, old.Y) > old.Speed * 0.12) return;
        var (x, y, z) = then.Dequeue();
        double speed = e.Goal?.Speed ?? e.LastSpeed;
        if (speed > 0) SetOff(e, x, y, z, speed, now, true);
    }

    void SetOff(Enemy e, double x, double y, double z, double speed, long now, bool corner = false)
    {
        if (Way(e.Npc, x, y) < 1) { e.Goal = null; return; }
        e.LastSpeed = speed;
        if (!corner && now - e.ToldAt < TellAgain && StaysOnCourse(e, x, y, speed)) return;
        bool same = e.Goal is { } old && old.Speed == speed && Math.Abs(old.X - x) + Math.Abs(old.Y - y) < 40;
        if (same && now - e.ToldAt < TellAgain) return;
        double face = Math.Atan2(y - e.Npc.Y, x - e.Npc.X) * 180 / Math.PI;
        e.Npc = e.Npc with { Face = (float)face };
        (e.Goal, e.WalkedAt, e.ToldAt) = ((x, y, z, speed), now, now);
        var here = Feet(e);
        int pace = (int)Math.Round(speed / Normal * 100);
        frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, here, here with { X = x, Y = y, Z = z }, speed, true));
        PaceOf(e, pace);
        // The client sets the speed to 0 as a move begins (140171FE3) and picks the animation at once. With 0 it plays none (get_anim_speed), and it only
        // tries again when 1325 changes. So it changes a little as soon as the figure is on its way.
        long told = now;
        _ = Later(Settled, () => { lock (_lock) if (!e.Dead && e.Goal is not null && e.ToldAt == told) PaceOf(e, e.Pace == pace ? pace + 1 : pace); });
    }

    const int Settled = 80, PlanAgain = 1000;
    void PaceOf(Enemy e, int pace)
    {
        e.Pace = pace;
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Pace(e.Npc.Uid, pace / 100.0));
    }

    /// <summary>
    /// Whether an enemy may simply go on: the new goal lies about where it is going anyway, and it does not get to the old one before it looks again.
    /// Every message puts the actor where the server has it, so one for each step of the target makes it twitch.
    /// </summary>
    static bool StaysOnCourse(Enemy e, double x, double y, double speed)
    {
        if (e.Goal is not { } old || old.Speed != speed) return false;
        double left = Way(e.Npc, old.X, old.Y), next = Way(e.Npc, x, y);
        if (left < speed * 2 * WalkEvery / 1000 || next < left - 40) return false; // nearly there, or it would run past
        double along = ((old.X - e.Npc.X) * (x - e.Npc.X) + (old.Y - e.Npc.Y) * (y - e.Npc.Y)) / (left * next);
        return along > 0.985; // ten degrees
    }

    /// <summary>Takes a walking enemy as far as it has come since the last time.</summary>
    static void Stride(Enemy e, long now)
    {
        if (e.Goal is not { } to) return;
        double way = Way(e.Npc, to.X, to.Y), part = way < 1 ? 1 : Math.Min(1, (now - e.WalkedAt) * to.Speed / 1000 / way);
        e.WalkedAt = now;
        e.Npc = e.Npc with { X = (float)(e.Npc.X + (to.X - e.Npc.X) * part), Y = (float)(e.Npc.Y + (to.Y - e.Npc.Y) * part), Z = (float)Floor.At(e.Map, e.Npc.X + (to.X - e.Npc.X) * part, e.Npc.Y + (to.Y - e.Npc.Y) * part, e.Npc.Z + (to.Z - e.Npc.Z) * part) };
        if (part >= 1) e.Goal = null;
    }

    /// <summary>An enemy is no longer there for this player, so the fight between the two is over.</summary>
    public void Part(long pid, long uid)
    {
        lock (_lock) if (_enemies.TryGetValue(uid, out var e) && e.Attackers.Remove(pid)) e.Threat.Remove(pid);
    }

    /// <summary>The living enemies on a map or a copy, for a player who arrives there.</summary>
    public Enemy[] On(int scene) { lock (_lock) return [.. _enemies.Values.Where(e => e.Scene == scene && !e.Dead)]; }

    /// <summary>The copy is gone, and all enemies on it.</summary>
    public void Clear(int scene)
    {
        lock (_lock)
            foreach (var e in _enemies.Values.Where(e => e.Scene == scene).ToArray()) { e.Attackers.Clear(); Buffs.Clear(e.Npc.Uid); Buffs.Release(e.Npc.Uid); _stage?.Leave(e.Npc.Uid); _enemies.Remove(e.Npc.Uid); }
    }

    public Enemy Add(Quests.Npc npc, int map, int? scene = null)
    {
        var e = new Enemy(npc, map, scene ?? map);
        lock (_lock) Prepare(e);
        lock (_lock) _enemies[npc.Uid] = e;
        return e;
    }

    /// <summary>Puts an enemy that nobody fights elsewhere on its map, where it lives from now on. Null if it is gone or busy.</summary>
    public Enemy? Move(long uid, float[] to)
    {
        lock (_lock)
        {
            if (_enemies.GetValueOrDefault(uid) is not { Dead: false, Aim: 0, Attackers.Count: 0 } e) return null;
            _stage?.Leave(uid);
            Buffs.Clear(uid);
            var moved = new Enemy(e.Home with { X = to[0], Y = to[1], Z = to[2], Face = to[3] }, e.Map, e.Scene);
            Prepare(moved);
            return _enemies[uid] = moved;
        }
    }

    /// <summary>A player uses a skill. The hits follow at the times the client's table gives.</summary>
    public void Cast(long pid, Place at, World.Cast cast)
    {
        // With and without the programs. One of these skills helps the living in another way.
        if (Combat.RescueOf(cast.Skill) is { } raising && DeathOf(cast.Target) is not null) { _ = Later(Math.Clamp(raising, 0, 15_000), () => Raise(pid, at, cast.Target)); return; }
        Perks perks;
        bool taken;
        lock (_lock) taken = _stage?.Cast(pid, at, cast) == true;
        if (taken) { Settle(); return; }
        lock (_lock)
        {
            perks = PerksOf(pid);
            if (perks.Costs(cast.Skill) is { Length: > 0 } costs && resourcesOf(pid) is { } r)
            {
                r.Pay(costs);
                frameToPlayer(pid, World.SyncUpdate, World.Resource(pid, r));
            }
        }
        int gone = Underway(cast.Time, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        int Left(int time) => Math.Clamp(time - gone, 1, 10000);
        foreach (var gain in Combat.GainsOf(cast.Skill).Select(perks.Gain)) _ = Later(Left(gain.Time), () => Help(pid, at, cast, gain));
        // An effect that hits and gives a buff does it in this order.
        var gives = Combat.GivesOf(cast.Skill).ToList();
        foreach (var hit in Combat.HitsOf(cast.Skill)?.Hits ?? [])
        {
            var after = gives.Find(g => g.Id == hit.Id && g.Time == hit.Time);
            if (after is not null) gives.Remove(after);
            _ = Later(Left(hit.Time), () => { Strike(pid, at, cast, Combat.HitsOf(cast.Skill)!, perks.Hit(cast.Skill, hit)); if (after is not null) Give(pid, at, cast, after); });
        }
        foreach (var give in gives) _ = Later(Left(give.Time), () => Give(pid, at, cast, give));
    }

    const int MostUnderway = 150;
    /// <summary>
    /// How long the message of a skill was on its way, in milliseconds. The player has seen its figure begin that much earlier, so the blow is due that much sooner.
    /// The client takes its clock from the server (frame 2). Nobody gains more than a moment with a wrong one.
    /// </summary>
    internal static int Underway(long began, long now) => began <= 0 ? 0 : (int)Math.Clamp(now - began, 0, MostUnderway);

    /// <summary>A skill helps the player itself, the chosen player or those around.</summary>
    void Help(long pid, Place at, World.Cast cast, Combat.Gain gain)
    {
        lock (_lock)
        {
            if (_fallen.ContainsKey(pid) || where(pid) is not { } now || now.Scene != at.Scene) return;
            if (gain.Resource is not (1 or 12))
            {
                if (!gain.Self || resourcesOf(pid) is not { } r) return; // giving qi to others is not built yet
                bool share = gain.Property is 13 or 14 or 305 or 1011;
                r.Gain(gain.Resource == 5, gain.Amount, share ? gain.Ratio : 0);
                frameToPlayer(pid, World.SyncUpdate, World.Resource(pid, r));
                return;
            }
            long[] whom = gain.Self ? [pid] : Friends(pid, now, cast, gain.Shape, gain.Radius, gain.Max);
            var own = statsOf(pid);
            foreach (long o in whom)
            {
                double amount = gain.Amount + Of(gain.Property, own, o) * gain.Ratio;
                if (gain.Resource == 1) Heal(o, (int)amount, pid, cast.Skill, gain.Id);
                else { Buffs.Protect(o, gain.Shield, amount * StrengthOn(o), statsOf(o).Health, pid); Pace(o); }
            }
        }
    }

    /// <summary>The buff of a dish. It replaces the one of the meal before.</summary>
    public void Meal(long pid, int buff)
    {
        lock (_lock)
        {
            foreach (int other in Cooking.MealBuffs) Buffs.Remove(pid, other);
            Buffs.Give(pid, buff, 1, 0, pid);
            Pace(pid);
        }
    }
    /// <summary>The blessing of the calendar for so many milliseconds, instead of another one.</summary>
    public void Blessed(long pid, int buff, int time)
    {
        lock (_lock)
        {
            if (Buffs.Has(pid, buff)) return;
            foreach (int other in SignIn.Blessings) Buffs.Remove(pid, other);
            Buffs.Give(pid, buff, 1, time, pid);
        }
    }
    /// <summary>How much the buffs of a player add to a property.</summary>
    public double Bonus(long pid, string property) { lock (_lock) return Buffs.Sum(pid, property); }
    public bool Eaten(long pid) { lock (_lock) return Cooking.MealBuffs.Any(b => Buffs.Has(pid, b)); }

    /// <summary>The compass points at what is near: on, off, or the other way with null. Returns whether it does now.</summary>
    public bool Sense(long pid, bool? on)
    {
        lock (_lock)
        {
            bool now = Buffs.Has(pid, Treasures.Sensing), then = on ?? !now;
            if (then && !now) Buffs.Give(pid, Treasures.Sensing, 1, 0, pid); else if (!then && now) Buffs.Remove(pid, Treasures.Sensing);
            return then;
        }
    }

    /// <summary>The player gives itself a buff, for testing.</summary>
    public void Give(long pid, int buff) { lock (_lock) { Buffs.Give(pid, buff, 1, 0, pid); Pace(pid); } }

    /// <summary>An effect of a skill gives its buffs.</summary>
    void Give(long pid, Place at, World.Cast cast, Combat.Give give)
    {
        lock (_lock)
        {
            if (_fallen.ContainsKey(pid) || where(pid) is not { } now || now.Scene != at.Scene) return;
            if (give.Enemies)
            {
                var area = new Combat.Hit(0, 0, give.Shape, give.A, give.B, 0, give.Max, Unless: give.Unless, Where: give.Where);
                double range = Combat.HitsOf(cast.Skill)?.Range ?? 400;
                foreach (var e in Reached(pid, at, cast, range, area)) Bless(e.Npc.Uid, pid, give.Buffs);
                if (ReachedFoe(pid, at, cast, range, area) is { } foe) Bless(foe, pid, give.Buffs);
                return;
            }
            foreach (long o in give.Self ? [pid] : Friends(pid, now, cast, give.Shape, give.A, give.Max))
                if (Buffs.Allows(o, give.Unless)) Bless(o, pid, give.Buffs);
        }
    }

    /// <summary>The chosen player, the player itself, or those around.</summary>
    long[] Friends(long pid, Place now, World.Cast cast, int shape, double radius, int most) =>
        shape == 1 ? [cast.Target != 0 && !Apart(pid, cast.Target) && where(cast.Target) is { } there && there.Scene == now.Scene && Math.Abs(there.X - now.X) < HelpReach && Math.Abs(there.Y - now.Y) < HelpReach ? cast.Target : pid]
            : [.. playersOn(now.Scene).Where(o => !Apart(pid, o) && where(o) is { } p && Math.Sqrt((p.X - now.X) * (p.X - now.X) + (p.Y - now.Y) * (p.Y - now.Y)) <= radius).Take(Math.Clamp(most, 1, 100))];

    readonly Dictionary<long, double> _pace = [];
    /// <summary>How fast a player may run at the moment, 1 is normal.</summary>
    public double PaceOf(long pid) { lock (_lock) return _pace.GetValueOrDefault(pid, 1); }

    /// <summary>Tells everybody if a player has become faster or slower, or its shields have changed.</summary>
    void Pace(long pid)
    {
        Cover(pid);
        Conceal(pid);
        _stage?.UpdateRate(pid);
        double speed = Buffs.SpeedOf(pid) + (Buffs.Has(pid, Mounts.Boost) ? BoostSpeed : 0);
        if (speed == _pace.GetValueOrDefault(pid, 1)) return;
        if (speed == 1) _pace.Remove(pid); else _pace[pid] = speed;
        if (where(pid) is { } at) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Pace(pid, speed));
    }

    /// <summary>Restore current effects and health when another player becomes visible.</summary>
    public void Show(long viewer, long owner)
    {
        lock (_lock)
        {
            var frames = new List<(int, byte[])>();
            if (_riding.TryGetValue(owner, out var mount))
            {
                frames.Add((World.SyncUpdate, World.Riding(owner, mount)));
                frames.Add((World.ScriptFrame, Pickle.Pack(World.Bind(owner, mount, false))));
            }
            foreach (var m in Buffs.Of(owner)) frames.Add((World.ScriptFrame, Pickle.Pack(m)));
            if (Buffs.Has(owner, Mounts.Flying)) frames.Add((World.SyncUpdate, World.Wings(owner, true)));
            if (_soaring.GetValueOrDefault(owner) is { Up: true }) frames.Add((World.SyncUpdate, World.Soars(owner, true)));
            if (_stage?.RateOf(owner) is { } rate) frames.Add((World.ScriptFrame, Pickle.Pack(rate)));
            if (_pace.TryGetValue(owner, out double speed)) frames.Add((World.SyncUpdate, World.Pace(owner, speed)));
            if (_shields.TryGetValue(owner, out double shield)) frames.Add((World.SyncUpdate, World.Shield(owner, shield)));
            if (_hidden.ContainsKey(owner)) frames.Add((World.SyncUpdate, World.Stealth(owner, true)));
            if (FoeOf(owner) is { } foe) frames.Add((World.SyncUpdate, World.Duels(owner, foe)));
            if (_fallen.ContainsKey(owner)) frames.Add((World.SyncUpdate, World.Health(owner, 0, false)));
            else if (_players.TryGetValue(owner, out var p)) frames.Add((World.SyncUpdate, World.Health(owner, p.Part, true)));
            if (_enemies.TryGetValue(owner, out var enemy) && ThreatsOf(enemy) is { } threats) frames.Add((World.ScriptFrame, threats));
            if (frames.Count > 0) showState(viewer, owner, [.. frames]);
        }
    }

    /// <summary>Other players are handled by Game.ShareEffects, both on entry and while walking.</summary>
    public void Arrived(long pid)
    {
        lock (_lock)
        {
            if (_fallen.Remove(pid))
            {
                // The client keeps its own figure from map to map, and that one lies there until it is told otherwise. The entry says nothing about it.
                frameToPlayer(pid, World.SyncUpdate, World.Risen(pid));
                Buffs.Lose(pid, Combat.Rescue, 0);
            }
            _spared[pid] = Environment.TickCount64 + SpareFor;
            if (where(pid) is not { } at) return;
            Brake(pid);
            if (_riding.TryGetValue(pid, out var mount)) Wings(pid, mount, at); // the mount comes along, but it cannot fly everywhere
            if (_breath.TryGetValue(pid, out double left)) frameToPlayer(pid, World.SyncUpdate, World.Breath(pid, left));
            _stage?.Restart(pid);
            // The own character may be the same as before, with the enemies of the last map on its list
            if (_foes.Remove(pid)) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(ThreatAll, pid, new LuaTable()));
            Show(pid, pid);
            foreach (var e in _enemies.Values) if (e.Scene == at.Scene && !e.Dead) Show(pid, e.Npc.Uid);
        }
        Settle();
    }

    /// <summary>The player has left the world.</summary>
    public void Left(long pid) { lock (_lock) { _shownHearts.Remove(pid); _stage?.Leave(pid); StopActing(pid); _gestured.Remove(pid); Dismount(pid); Buffs.Clear(pid); _pace.Remove(pid); _shields.Remove(pid); _hidden.Remove(pid); _perks.Remove(pid); Buffs.Always.Remove(pid); _fallen.Remove(pid); _breath.Remove(pid); _boostRests.Remove(pid); _sprinting.Remove(pid); _descending.Remove(pid); _pilots.Remove(pid); _spared.Remove(pid); _leapt.Remove(pid); _soaring.Remove(pid); _foes.Remove(pid); } }

    static async Task Later(int ms, Action what)
    {
        await Task.Delay(ms);
        try { what(); } catch (Exception e) { Program.Log("Combat: " + e); }
    }

    void Strike(long pid, Place at, World.Cast cast, Combat.SkillHits skill, Combat.Hit hit)
    {
        var died = new List<(Enemy Enemy, long[] By)>();
        var fell = new List<(long Pid, long Death)>();
        var stats = statsOf(pid);
        lock (_lock)
        {
            if (_fallen.ContainsKey(pid) || where(pid)?.Scene != at.Scene) return;
            Reveal(pid, Vanished, Faded);
            double mean = hit.Amount + stats.Attack * Buffs.AttackOf(pid) * stats.Power * hit.Ratio, onPlayers = hit.Amount + stats.AttackOnPlayers * Buffs.AttackOf(pid) * stats.Power * hit.Ratio;
            foreach (var e in Reached(pid, at, cast, skill.Range, hit))
            {
                Engage(e, pid);
                Wound(e, pid, stats, mean, hit.Pure, cast.Skill, hit.Id, false, died, hit.Dent ?? UsualDent, hit.Through);
            }
            if (ReachedFoe(pid, at, cast, skill.Range, hit) is { } foe) Hurt(foe, pid, onPlayers, hit.Pure, cast.Skill, hit.Id, false, fell, hit.Through);
        }
        Bury(died);
        foreach (var (who, death) in fell) playerDied(who, death, true);
    }

    /// <summary>A player and an enemy fight each other from now on.</summary>
    void Engage(Enemy e, long pid)
    {
        if (e.Attackers.Count == 0) e.NextAct = Environment.TickCount64 + 500;
        if (e.Attackers.Add(pid)) Harden(e);
        var p = Fighting(pid, Environment.TickCount64);
        frameToViewers(e.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
    }

    public event Action<Enemy>? Returned;

    /// <summary>
    /// Where the area of a hit lies. Many skills from afar strike around their target and not around the player. Some send a row of boxes to the target, here that is one long box.
    /// Null if the target is too far away.
    /// </summary>
    (Place At, Combat.Hit Hit)? Aimed(Place at, World.Cast cast, double range, Combat.Hit hit)
    {
        if (hit.Where is not (1 or 2) || hit.Shape is not (2 or 4)) return (at, hit);
        var target = _enemies.TryGetValue(cast.Target, out var e) ? e.Scene == at.Scene ? (e.Npc.X, e.Npc.Y, e.Npc.Z) : null
            : where(cast.Target) is { } p && p.Scene == at.Scene ? (p.X, p.Y, p.Z) : ((double X, double Y, double Z)?)null;
        if (target is null && hit is { Where: 1, Shape: 2 } && cast.Aim() is { } aim) target = Math.Sqrt((aim.X - at.X) * (aim.X - at.X) + (aim.Y - at.Y) * (aim.Y - at.Y)) <= range + Body ? (aim.X, aim.Y, aim.Z) : null;
        if (hit.Shape == 4)
        {
            if (hit.Where != 1) return (at, hit);
            if (target is { } to) at = at with { Face = Math.Atan2(to.Y - at.Y, to.X - at.X) * 180 / Math.PI };
            return (at, hit with { A = Math.Max(hit.A, range) });
        }
        if (target is not { } there) return (at, hit);
        if (Math.Sqrt((there.X - at.X) * (there.X - at.X) + (there.Y - at.Y) * (there.Y - at.Y)) > range + Body || Math.Abs(there.Z - at.Z) > 500) return null;
        return (at with { X = there.X, Y = there.Y, Z = there.Z }, hit);
    }

    /// <summary>The enemies in the area of a hit: 1 a single target, 2 a circle, 3 a sector (radius, angle), 4 a box in front (length, width).</summary>
    List<Enemy> Reached(long pid, Place at, World.Cast cast, double range, Combat.Hit hit)
    {
        if (Aimed(at, cast, range, hit) is not { } area) return [];
        (at, hit) = area;
        var near = new List<(double Way, Enemy Enemy)>();
        foreach (var e in _enemies.Values)
        {
            if (e.Scene != at.Scene || e.Dead || !Buffs.Allows(e.Npc.Uid, hit.Unless) || !Meets(pid, e)) continue;
            double dx = e.Npc.X - at.X, dy = e.Npc.Y - at.Y, way = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(e.Npc.Z - at.Z) > 500) continue;
            // Without a target it is the one in front.
            if (hit.Shape switch
                {
                    2 or 3 or 4 or 6 => Covers(at, e.Npc.X, e.Npc.Y, e.Npc.Z, hit.Shape, hit.A, hit.B),
                    _ => cast.Target != 0 ? e.Npc.Uid == cast.Target && way <= range + Body : Covers(at, e.Npc.X, e.Npc.Y, e.Npc.Z, 3, range, 60),
                }) near.Add((way, e));
        }
        return [.. near.OrderBy(n => n.Way).Take(hit.Shape is 2 or 3 or 4 or 6 ? Math.Clamp(hit.Max, 1, 100) : 1).Select(n => n.Enemy)];
    }
}
