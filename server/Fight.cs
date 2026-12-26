namespace CloudriseReborn;

/// <summary>An enemy standing on a map or on a copy of it. All players there see the same one.</summary>
sealed class Enemy(Quests.Npc npc, int map, int scene)
{
    public readonly double MaxHp = Stats.EnemyHealth(npc.Level);
    public Quests.Npc Npc = npc; // with its current position
    public readonly Quests.Npc Home = npc;
    public readonly int Map = map, Scene = scene; // see Place.Scene
    public bool Returns => Scene == Map; // on a copy the defeated stay away until it is reset
    public double Hp = Stats.EnemyHealth(npc.Level);
    public bool Dead => Hp <= 0;
    public long NextAct; // when it does something again, in ticks
    public long Aim; // the player it goes for, as the clients know it
    public readonly HashSet<long> Attackers = []; // players who hit it in this life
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
    const int BlowSkill = 2154, BlowEffect = 13860663, BlowTime = 300; // a basic attack from the client's tables, the one most monsters share
    const double EnemyCritical = 0.1, Critical = 1.5;
    const double HelpReach = 5000; // how far away the player may be whom a skill helps, guessed
    const int ActEvery = 1500, Calm = 8000;
    const int CorpseTime = 5000, ReturnTime = 15000;

    readonly Lock _lock = new();
    readonly Dictionary<long, Enemy> _enemies = [];
    readonly Dictionary<long, Fighter> _players = [];
    readonly Dictionary<long, long> _fallen = []; // the death awaiting revival, cleared on arrival
    long _lastDeath;
    Buffs? _buffs;
    Buffs Buffs => _buffs ??= new((owner, message) => { if (SceneOf(owner) is { } scene) messageToViewers(scene, owner, message); });
    int? SceneOf(long id) => _enemies.TryGetValue(id, out var e) ? e.Scene : where(id)?.Scene;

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
        if (now - _rested >= 1000)
        {
            foreach (long pid in playersOn(null)) lock (_lock)
                if (resourcesOf(pid) is { } r && r.Rest(now - _rested, _players.ContainsKey(pid))) frameToPlayer(pid, World.SyncUpdate, World.Resource(pid, r));
            _rested = now;
        }
        lock (_lock)
        {
            Breathe(now);
            foreach (long id in Buffs.Expire()) if (!_enemies.ContainsKey(id)) Pace(id);
            EndActs();
            foreach (var e in _enemies.Values)
            {
                if (e.Attackers.Count == 0 || e.Dead || now < e.NextAct) continue;
                e.NextAct = now + ActEvery;
                if (Buffs.IsHelpless(e.Npc.Uid)) continue;
                Act(e);
            }
            foreach (var (pid, p) in _players.ToArray())
                if (now - p.LastFight > Calm)
                {
                    _players.Remove(pid);
                    if (where(pid) is { } at) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, 1, false));
                }
        }
    }

    void Act(Enemy e)
    {
        var target = e.Attackers.Select(pid => (Pid: pid, At: where(pid))).Where(t => t.At?.Scene == e.Scene)
            .Select(t => (t.Pid, At: t.At!, Way: Way(e.Npc, t.At!.X, t.At.Y))).OrderBy(t => t.Way).FirstOrDefault();
        if (target.At is null || Way(e.Home, target.At.X, target.At.Y) > Leash) // nobody left to fight: home, healed
        {
            e.Attackers.Clear();
            TurnTo(e, 0);
            e.Hp = e.MaxHp;
            Walk(e, e.Home.X, e.Home.Y, e.Home.Z, double.MaxValue);
            frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, 1, false));
            return;
        }
        TurnTo(e, target.Pid);
        if (target.Way > Reach)
        {
            if (Buffs.IsRooted(e.Npc.Uid)) return;
            double part = (target.Way - Reach * 0.6) / target.Way;
            Walk(e, e.Npc.X + (target.At.X - e.Npc.X) * part, e.Npc.Y + (target.At.Y - e.Npc.Y) * part, target.At.Z, Speed * ActEvery / 1000 * (Buffs.IsSlowed(e.Npc.Uid) ? Slow : 1));
            return;
        }
        e.Npc = e.Npc with { Face = (float)(Math.Atan2(target.At.Y - e.Npc.Y, target.At.X - e.Npc.X) * 180 / Math.PI) };
        frameToViewers(e.Scene, target.Pid, World.MoveCombat, World.Casting(e.Npc.Uid, new(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face), BlowSkill, target.Pid, target.At));
        long pid = target.Pid;
        _ = Later(BlowTime, () => Land(e, pid));
    }

    /// <summary>The players see whom an enemy goes for.</summary>
    void TurnTo(Enemy e, long pid)
    {
        if (e.Aim == pid) return;
        e.Aim = pid;
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Aim(e.Npc.Uid, pid));
    }

    /// <summary>The blow of an enemy reaches the player.</summary>
    void Land(Enemy e, long pid)
    {
        long death;
        lock (_lock)
        {
            if (e.Dead || !e.Attackers.Contains(pid) || _fallen.ContainsKey(pid) || where(pid)?.Scene != e.Scene || Buffs.IsHelpless(e.Npc.Uid)) return;
            var stats = statsOf(pid);
            Halt(pid);
            var (damage, critical) = Damage(Stats.EnemyBlow(e.Npc.Level) * (1 - stats.Reduction) * Buffs.Through(pid), EnemyCritical);
            var p = Fighting(pid, Environment.TickCount64);
            damage = Math.Min(damage, Math.Ceiling(p.Part * stats.Health));
            p.Part = Math.Max(0, p.Part - damage / stats.Health);
            messageToViewers(e.Scene, pid, World.HitMessage(e.Npc.Uid, pid, damage, BlowSkill, BlowEffect, critical));
            if (p.Part > 0)
            {
                frameToViewers(e.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
                return;
            }
            death = MarkFallen(pid, e.Scene, true);
        }
        playerDied(pid, death, true);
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
        _players.Remove(pid);
        Halt(pid);
        StopActing(pid);
        Dismount(pid);
        frameToViewers(scene, pid, World.SyncUpdate, World.Health(pid, 0, fighting));
        Buffs.Clear(pid);
        Pace(pid);
        foreach (var enemy in _enemies.Values) enemy.Attackers.Remove(pid);
        return death;
    }

    public long? DeathOf(long pid) { lock (_lock) return _fallen.TryGetValue(pid, out long death) ? death : null; }

    /// <summary>A fallen player stands up where it is. The enemies have let go of it when it fell.</summary>
    public bool Rise(long pid)
    {
        lock (_lock)
        {
            if (where(pid) is not { } at || !_fallen.Remove(pid)) return false;
            frameToViewers(at.Scene, pid, World.SyncUpdate, World.Risen(pid));
            return true;
        }
    }

    /// <summary>The health of a player from 0 to 1.</summary>
    public double LifeOf(long pid) { lock (_lock) return _fallen.ContainsKey(pid) ? 0 : _players.TryGetValue(pid, out var p) ? p.Part : 1; }

    /// <summary>A player is healed. Outside of a fight it is healthy anyway. With a skill and its effect everybody in sight gets the number, as for a hit.</summary>
    public void Heal(long pid, int amount, long from = 0, int skill = 0, int effect = 0)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(pid, out var p) || p.Part <= 0 || where(pid) is not { } at) return;
            double before = p.Part;
            p.Part = Math.Min(1, p.Part + amount * Math.Max(0, 1 + Buffs.Sum(pid, Buffs.MoreHealing) - Buffs.Sum(pid, Buffs.LessHealing)) / statsOf(pid).Health);
            if (skill != 0 && Math.Round((p.Part - before) * statsOf(pid).Health) is >= 1 and var healed) messageToViewers(at.Scene, pid, World.HitMessage(from, pid, -healed, skill, effect));
            frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
        }
    }

    public bool IsFighting(long pid) { lock (_lock) return _players.ContainsKey(pid); }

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
        if (!_players.TryGetValue(pid, out var p)) _players[pid] = p = new();
        p.LastFight = now;
        return p;
    }

    static double Way(Quests.Npc n, double x, double y) => Math.Sqrt((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y));

    void Walk(Enemy e, double x, double y, double z, double most)
    {
        double way = Way(e.Npc, x, y);
        if (way < 1) return;
        double part = Math.Min(1, most / way);
        var here = new Place(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face);
        double face = Math.Atan2(y - e.Npc.Y, x - e.Npc.X) * 180 / Math.PI;
        var to = here with { X = here.X + (x - here.X) * part, Y = here.Y + (y - here.Y) * part, Z = here.Z + (z - here.Z) * part, Face = face };
        e.Npc = e.Npc with { X = (float)to.X, Y = (float)to.Y, Z = (float)to.Z, Face = (float)face };
        frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, here, to, Speed));
    }

    /// <summary>The living enemies on a map or a copy, for a player who arrives there.</summary>
    public Enemy[] On(int scene) { lock (_lock) return [.. _enemies.Values.Where(e => e.Scene == scene && !e.Dead)]; }

    /// <summary>The copy is gone, and all enemies on it.</summary>
    public void Clear(int scene)
    {
        lock (_lock)
            foreach (var e in _enemies.Values.Where(e => e.Scene == scene).ToArray()) { e.Attackers.Clear(); Buffs.Clear(e.Npc.Uid); _enemies.Remove(e.Npc.Uid); }
    }

    public Enemy Add(Quests.Npc npc, int map, int? scene = null)
    {
        var e = new Enemy(npc, map, scene ?? map);
        lock (_lock) _enemies[npc.Uid] = e;
        return e;
    }

    /// <summary>A player uses a skill. The hits follow at the times the client's table gives.</summary>
    public void Cast(long pid, Place at, World.Cast cast)
    {
        lock (_lock)
            if (Combat.CostsOf(cast.Skill).Length > 0 && resourcesOf(pid) is { } r)
            {
                r.Pay(cast.Skill);
                frameToPlayer(pid, World.SyncUpdate, World.Resource(pid, r));
            }
        foreach (var gain in Combat.GainsOf(cast.Skill)) _ = Later(Math.Clamp(gain.Time, 0, 10000), () => Help(pid, at, cast, gain));
        // An effect that hits and gives a buff does it in this order.
        var gives = Combat.GivesOf(cast.Skill).ToList();
        foreach (var hit in Combat.HitsOf(cast.Skill)?.Hits ?? [])
        {
            var after = gives.Find(g => g.Id == hit.Id && g.Time == hit.Time);
            if (after is not null) gives.Remove(after);
            _ = Later(Math.Clamp(hit.Time, 0, 10000), () => { Strike(pid, at, cast, Combat.HitsOf(cast.Skill)!, hit); if (after is not null) Give(pid, at, cast, after); });
        }
        foreach (var give in gives) _ = Later(Math.Clamp(give.Time, 0, 10000), () => Give(pid, at, cast, give));
    }

    /// <summary>A skill helps the player itself, the chosen player or those around.</summary>
    void Help(long pid, Place at, World.Cast cast, Combat.Gain gain)
    {
        lock (_lock)
        {
            if (_fallen.ContainsKey(pid) || where(pid) is not { } now || now.Scene != at.Scene) return;
            if (gain.Resource != 1)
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
                double of = gain.Property switch { 11 => own.Health, 1001 => statsOf(o).Health, 95 => own.Attack, _ => 0 }; // 95 is the healing value, taken as strong as the attack
                Heal(o, (int)(gain.Amount + of * gain.Ratio), pid, cast.Skill, gain.Id);
            }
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
                foreach (var e in Reached(at, cast, Combat.HitsOf(cast.Skill)?.Range ?? 400, new(0, 0, give.Shape, give.A, give.B, 0, give.Max, Unless: give.Unless)))
                    foreach (var b in give.Buffs) Buffs.Give(e.Npc.Uid, b.Buff, b.Stack, b.Lasts, pid);
                return;
            }
            foreach (long o in give.Self ? [pid] : Friends(pid, now, cast, give.Shape, give.A, give.Max))
                if (give.Unless == 0 || !Buffs.Has(o, give.Unless)) { foreach (var b in give.Buffs) Buffs.Give(o, b.Buff, b.Stack, b.Lasts, pid); Pace(o); }
        }
    }

    /// <summary>The chosen player, the player itself, or those around.</summary>
    long[] Friends(long pid, Place now, World.Cast cast, int shape, double radius, int most) =>
        shape == 1 ? [cast.Target != 0 && where(cast.Target) is { } there && there.Scene == now.Scene && Math.Abs(there.X - now.X) < HelpReach && Math.Abs(there.Y - now.Y) < HelpReach ? cast.Target : pid]
            : [.. playersOn(now.Scene).Where(o => where(o) is { } p && Math.Sqrt((p.X - now.X) * (p.X - now.X) + (p.Y - now.Y) * (p.Y - now.Y)) <= radius).Take(Math.Clamp(most, 1, 100))];

    readonly Dictionary<long, double> _pace = [];
    /// <summary>How fast a player may run at the moment, 1 is normal.</summary>
    public double PaceOf(long pid) { lock (_lock) return _pace.GetValueOrDefault(pid, 1); }

    /// <summary>Tells everybody if a player has become faster or slower.</summary>
    void Pace(long pid)
    {
        double speed = Buffs.SpeedOf(pid);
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
            if (_pace.TryGetValue(owner, out double speed)) frames.Add((World.SyncUpdate, World.Pace(owner, speed)));
            if (_fallen.ContainsKey(owner)) frames.Add((World.SyncUpdate, World.Health(owner, 0, false)));
            else if (_players.TryGetValue(owner, out var p)) frames.Add((World.SyncUpdate, World.Health(owner, p.Part, true)));
            if (frames.Count > 0) showState(viewer, owner, [.. frames]);
        }
    }

    /// <summary>Other players are handled by Game.ShareEffects, both on entry and while walking.</summary>
    public void Arrived(long pid)
    {
        lock (_lock)
        {
            _fallen.Remove(pid);
            if (where(pid) is not { } at) return;
            Brake(pid);
            if (_riding.TryGetValue(pid, out var mount)) Wings(pid, mount, at); // the mount comes along, but it cannot fly everywhere
            if (_breath.TryGetValue(pid, out double left)) frameToPlayer(pid, World.SyncUpdate, World.Breath(pid, left));
            Show(pid, pid);
            foreach (var e in _enemies.Values) if (e.Scene == at.Scene && !e.Dead) Show(pid, e.Npc.Uid);
        }
    }

    /// <summary>The player has left the world.</summary>
    public void Left(long pid) { lock (_lock) { StopActing(pid); _gestured.Remove(pid); Dismount(pid); Buffs.Clear(pid); _pace.Remove(pid); _fallen.Remove(pid); _breath.Remove(pid); _boostRests.Remove(pid); _sprinting.Remove(pid); _pilots.Remove(pid); } }

    static async Task Later(int ms, Action what)
    {
        await Task.Delay(ms);
        try { what(); } catch (Exception e) { Program.Log("Combat: " + e); }
    }

    void Strike(long pid, Place at, World.Cast cast, Combat.SkillHits skill, Combat.Hit hit)
    {
        var died = new List<(Enemy Enemy, long[] By)>();
        var stats = statsOf(pid);
        lock (_lock)
        {
            if (_fallen.ContainsKey(pid) || where(pid)?.Scene != at.Scene) return;
            foreach (var e in Reached(at, cast, skill.Range, hit))
            {
                // The order of the client's combat/compute_result_system: amount plus share of the attack, then the defence, then a critical hit.
                double mean = (hit.Amount + stats.Attack * Buffs.AttackOf(pid) * stats.Power * hit.Ratio) * Buffs.Through(e.Npc.Uid)
                    * (hit.Pure ? 1 : 1 - Math.Max(0, Stats.EnemyDefence(e.Npc.Level) - Buffs.Sum(e.Npc.Uid, Buffs.Armor)));
                var (damage, critical) = Damage(mean, stats.Critical, Buffs.Sum(pid, Buffs.CriticalBonus));
                damage = Math.Min(damage, e.Hp);
                e.Hp -= damage;
                if (e.Attackers.Count == 0) e.NextAct = Environment.TickCount64 + 500;
                e.Attackers.Add(pid);
                var p = Fighting(pid, Environment.TickCount64);
                frameToViewers(e.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
                messageToViewers(e.Scene, pid, World.HitMessage(pid, e.Npc.Uid, damage, cast.Skill, hit.Id, critical));
                frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, !e.Dead));
                if (e.Dead) { died.Add((e, [.. e.Attackers])); e.Attackers.Clear(); TurnTo(e, 0); Buffs.Clear(e.Npc.Uid); }
            }
        }
        foreach (var (e, by) in died)
        {
            killed(e, by);
            _ = Later(CorpseTime, () => frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave([e.Npc.Uid])));
            if (e.Returns) _ = Later(ReturnTime, () => { lock (_lock) { e.Hp = e.MaxHp; e.Npc = e.Home; } Returned?.Invoke(e); });
        }
    }

    public event Action<Enemy>? Returned;

    /// <summary>The enemies in the area of a hit: 1 a single target, 2 a circle, 3 a sector (radius, angle), 4 a box in front (length, width).</summary>
    List<Enemy> Reached(Place at, World.Cast cast, double range, Combat.Hit hit)
    {
        const double Body = 60; // half the width of an enemy, guessed
        double face = at.Face * Math.PI / 180;
        var near = new List<(double Way, Enemy Enemy)>();
        foreach (var e in _enemies.Values)
        {
            if (e.Scene != at.Scene || e.Dead || hit.Unless != 0 && Buffs.Has(e.Npc.Uid, hit.Unless)) continue;
            double dx = e.Npc.X - at.X, dy = e.Npc.Y - at.Y, way = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(e.Npc.Z - at.Z) > 500) continue;
            double front = dx * Math.Cos(face) + dy * Math.Sin(face), side = Math.Abs(-dx * Math.Sin(face) + dy * Math.Cos(face));
            bool In(double radius, double angle) => way <= radius + Body && (way < Body || angle >= 360 || Math.Acos(Math.Clamp(front / way, -1, 1)) * 180 / Math.PI <= angle / 2 + 10);
            if (hit.Shape switch
                {
                    2 => In(hit.A, 360),
                    3 => In(hit.A, hit.B),
                    4 or 6 => front >= -Body && front <= hit.A + Body && side <= hit.B / 2 + Body,
                    _ => cast.Target != 0 ? e.Npc.Uid == cast.Target && way <= range + Body : In(range, 60),
                }) near.Add((way, e));
        }
        return [.. near.OrderBy(n => n.Way).Take(hit.Shape is 2 or 3 or 4 or 6 ? Math.Clamp(hit.Max, 1, 100) : 1).Select(n => n.Enemy)];
    }
}
