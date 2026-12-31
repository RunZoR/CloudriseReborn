namespace CloudriseReborn;

/// <summary>
/// How enemies fight. Which skills one has comes from the client's data (see <see cref="Content"/>), like the area, the time and the buffs of each
/// hit. Where a hit lands is decided when it lands: whoever has left the area by then is not hit. How often each kind comes is our own choice.
/// </summary>
sealed partial class Fight
{
    /// <summary>How long an enemy waits before it uses an attack of this kind again, in milliseconds. Its usual attack does not rest.</summary>
    static readonly Dictionary<string, int> Rests = new() { ["heavy"] = 8000, ["area"] = 11000, ["combo"] = 14000, ["ranged"] = 5000, ["basic"] = 0 };
    // For bodies without moves of their own: the basic attack most monsters share.
    static readonly Combat.Attack Plain = new(2154, "basic", 0, 1500, Reach, 1);
    static readonly Combat.Hit[] PlainHits = [new(13860663, 300, 1, 0, 0, 1, 1)];
    // Bosses: the time between two skills, and the share of health from which on they hurry.
    const int Pause = 3500;
    const double Rage = 0.3;
    const double Body = 60; // half the width of someone, guessed
    const double Follow = 250; // how much further away a target may be when a hit meant for it alone lands

    void Act(Enemy e, long now)
    {
        var target = Foremost(e, now);
        if (target.At is null) // nobody left to fight: home, healed
        {
            if (e.CalledBy != 0) { Dismiss(e); return; }
            Gather(e, false);
            SendAway(e);
            Calmed(e);
            Buffs.Clear(e.Npc.Uid);
            Buffs.Release(e.Npc.Uid);
            e.Guard = 0;
            TurnTo(e, 0);
            e.Hp = e.MaxHp;
            Prepare(e);
            Walk(e, e.Home.X, e.Home.Y, e.Home.Z, Speed, now);
            frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, 1, false));
            if (e.Form is null && Combat.StanceOf(e.Npc.Tid) > 0)
            {
                long same = e.Life;
                _ = Later((int)(Way(e.Npc, e.Home.X, e.Home.Y) / Speed * 1000) + 300, () => { lock (_lock) if (e.Life == same && e.Aim == 0) frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Stance(e.Npc.Uid, 0)); });
            }
            return;
        }
        if (e.Idle) { e.NextAct = now + 1000; return; }
        TurnTo(e, target.Pid);
        var attacks = Combat.AttacksOf(e.Npc.Tid) is { Length: > 0 } own ? own : [Plain];
        var run = Follows(e, now);
        double off = run?.Plan.Distance ?? 0; // some shoot, and want to stand away from their target
        if ((e.Form is { Basic: > 0 } form ? form.Basic : run?.Plan.Basic ?? 0) is > 0 and var basic)
            attacks = [Scripted(attacks, basic) with { Kind = "basic", Reach = off > 0 ? off * 1.4 : MeleeOf(basic) }, .. attacks[1..]];
        if (run is not null && !Here(e, target.At)) { Stand(e, now); run.Hold(500); e.NextAct = now + 500; return; } // on another platform, see Shifts
        Choreography.Step? doing = null;
        Combat.Attack? chosen;
        if (run is not null)
        {
            if (run.Take(now) is { } step)
            {
                if (step.While != 0 && Called(e, step.While) is null) { e.NextAct = now; return; }
                if (step.IfAll != 0 && !(Fighters(e) is { Length: > 0 } there && there.All(pid => Buffs.Find(pid, step.IfAll)?.Stack >= Combat.BuffOf(step.IfAll)?.Stacks))) { e.NextAct = now; return; }
                if (step.Jails && !Guilty(e).Any()) { e.NextAct = now; return; }
                if (step.Alone > 0 && Fighters(e).Any(pid => where(pid) is { } p && Way(e.Npc, p.X, p.Y) <= step.Alone)) { e.NextAct = now; return; }
                if (step is { Skill: > 0, IfAtMost: { } most } && _enemies.Values.Count(o => o.CalledBy == e.Npc.Uid && !o.Dead) > most) { e.NextAct = now; return; }
                Extras(e, step, now);
                if (step is { Skill: 0, Zones.Length: > 0 }) Lay(e, e.Life, Aimed(e, step.Target, target).Pid, step, 0);
                if (step.Skill == 0) { if (step.Busy > 0) Stand(e, now); e.NextAct = now + (long)(step.Busy * 1000); return; } // the next one may be due as well
                doing = step;
                chosen = Scripted(attacks, step.Skill) is var usual ? usual with { Strength = usual.Strength * step.Damage, Swings = step.Swings, Cools = step.Cools } : null;
                target = Aimed(e, step.Target, target);
                if (step.To != 0 && Called(e, step.To)?.Npc is { } goal) target = (target.Pid, new(e.Map, goal.X, goal.Y, goal.Z, 0), Way(e.Npc, goal.X, goal.Y));
                if (step.By != 0) { if (step.Mends > 0) Mend(e, step, chosen!.Sing + 1000); Lay(e, e.Life, target.Pid, step, 0); Join(e, step.By, chosen!, step, target.Pid); e.NextAct = now; return; }
            }
            else
            {
                if (run.Phase.Quiet) { Stand(e, now); e.NextAct = Math.Min(run.NextAt, now + 500); return; }
                chosen = target.Way <= attacks[0].Reach ? attacks[0] : null;
                // Better a short wait than a step that comes too late.
                if (chosen is not null && run.NextAt < now + chosen.Lasts + 200) { e.NextAct = run.NextAt; return; }
                e.NextAct = Math.Min(e.NextAct, run.NextAt);
            }
        }
        else chosen = Choose(e, attacks, target.Way, now);
        if (chosen is not { } attack)
        {
            e.NextAct = Math.Min(e.NextAct, now + WalkEvery - 50); // the clock is never exact, and a beat left out lets it stop on its way
            if (Buffs.IsRooted(e.Npc.Uid) || run?.Plan.Rooted == true) { Stand(e, now); return; }
            double part = Math.Max(0, (target.Way - attacks[0].Reach * 0.6) / Math.Max(1, target.Way));
            var (leadX, leadY) = Lead(e, target.Pid, target.At, now);
            Walk(e, e.Npc.X + (target.At.X - e.Npc.X) * part + leadX, e.Npc.Y + (target.At.Y - e.Npc.Y) * part + leadY, target.At.Z, PaceTo(e, target.Way) * (Buffs.IsSlowed(e.Npc.Uid) ? Slow : 1), now);
            return;
        }
        (e.Goal, e.Then) = (null, null); // the skill says where it stands
        int late = Combat.SingAt(attack.Skill, attack.Sing, e.Npc.Mode, Dungeons.IsRaid(e.Map)) - attack.Sing;
        if (late != 0) attack = attack with { Sing = attack.Sing + late, Lasts = attack.Lasts + late };
        if (doing is { Prepares: > 0 } && run is not null)
        {
            int sing = (int)(doing.Prepares * 1000 * Math.Pow(doing.Quicker, run.Stopped));
            attack = attack with { Sing = sing, Lasts = attack.Lasts - attack.Sing + sing };
        }
        if (attack.Whom == 1)
        {
            var all = Fighters(e);
            if (all.Length > 0 && all[Random.Shared.Next(all.Length)] is var any && where(any) is { } there) target = (any, there, Way(e.Npc, there.X, there.Y));
        }
        e.Npc = e.Npc with { Face = (float)(Math.Atan2(target.At.Y - e.Npc.Y, target.At.X - e.Npc.X) * 180 / Math.PI) };
        var at = new Place(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face);
        frameToViewers(e.Scene, target.Pid, World.MoveCombat, World.Casting(e.Npc.Uid, Feet(e), attack.Skill, target.Pid, target.At));
        e.NextAct = now + Math.Max(ActEvery, doing is { Busy: > 0 } ? (int)(doing.Busy * 1000) + late : attack.Lasts + 200); // it stands still until the move is over
        if (e.Run is not null && attack.Skill != attacks[0].Skill) Note(e, now, $"skill {attack.Skill}");
        (e.SingsUntil, e.Sings) = (doing is { Breakable: true } && !(run!.Plan.Steady is > 0 and var steady && Buffs.Has(e.Npc.Uid, steady)) ? now + attack.Sing + (int)(doing!.Channels * 1000) : 0, attack.Skill);
        e.Stoppers.Clear();
        e.Needed = doing is { Together: true } ? Math.Max(1, Fighters(e).Length / 2) : 1;
        var rush = doing?.Rush is { } times ? Rush(e, at, target.At, [times[0] + late / 1000.0, times[1] + late / 1000.0], doing.Away) : null;
        long life = e.Life;
        if (doing is { Mark: > 0 }) _ = Later(attack.Sing, () => Mark(e, life, target.Pid, doing));
        if (doing is { Splits.Length: > 0 }) _ = Later(attack.Sing, () => Split(e, life, doing.Splits));
        if (doing is { Shifts.Length: > 0 }) _ = Later(attack.Sing + 300, () => Shift(e, life, run!, doing));
        if (doing is { Parry: { } parry }) _ = Later((int)(parry.From * 1000) + late, () => Await(e, life, parry));
        if (doing is { Jails: true }) _ = Later(attack.Sing, () => Lock(e, life));
        if (doing is { Rift: true }) _ = Later(attack.Sing + 500, () => Cross(e, life));
        if (doing is { Drains: true }) _ = Later(attack.Sing, () => Drain(e, life));
        if (doing is { Spiral.Length: > 0 }) _ = Later(attack.Sing, () => _ = Soar(e, life, target.Pid, doing));
        else if (doing is { Hunts.Length: > 0 }) _ = Later(attack.Sing, () => _ = Chase(e, life, target.Pid, doing));
        else if (doing is { Rolls.Length: > 0 }) _ = Later(attack.Sing, () => _ = Roll(e, life, target.Pid, doing));
        else if (doing is { Zones.Length: > 0 }) Lay(e, life, target.Pid, doing, late);
        if (doing is { Ring: { } ring }) _ = Later(attack.Sing, () => _ = Turn(e, life, target.Pid, doing, ring));
        if (doing is { With: > 0 }) Join(e, doing.With, attack, doing, target.Pid);
        if (doing is { Cover: > 0 }) _ = Later(attack.Lasts, () => { lock (_lock) foreach (var o in Kind(e, doing.Cover)) Dismiss(o); });
        if (doing is { Damage: > 0 } && BossSkill(e, attack, target.Pid, target.At)) return;
        var gives = Combat.GivesOf(attack.Skill).ToList();
        foreach (var hit in doing is { Damage: 0 } ? [] : attack == Plain ? PlainHits : Combat.HitsOf(attack.Skill)?.Hits ?? (attack.Strength > 0 ? PlainHits : []))
        {
            var with = gives.Find(g => g.Id == hit.Id && g.Time == hit.Time);
            if (with is not null) gives.Remove(with);
            _ = Later(attack.Sing + Math.Clamp(hit.Time, 0, 10000), () => Land(e, life, target.Pid, rush?.Invoke(attack.Sing + hit.Time) ?? at, target.At, attack, hit, with, cover: doing?.Cover ?? 0));
        }
        if (doing is { Damage: 0 }) return; // only seen, so its buffs do not come either
        foreach (var give in gives) _ = Later(attack.Sing + Math.Clamp(give.Time, 0, 10000), () => Land(e, life, target.Pid, at, target.At, attack, null, give));
    }

    /// <summary>
    /// How far ahead of somebody who runs away an enemy has to aim. With the place where its target is now it would get there and stop again and again.
    /// </summary>
    static (double X, double Y) Lead(Enemy e, long pid, Place at, long now)
    {
        var (who, x, y, since) = e.Chased;
        e.Chased = (pid, at.X, at.Y, now);
        double passed = (now - since) / 1000.0;
        if (who != pid || passed is < 0.1 or > 1) return (0, 0);
        double vx = (at.X - x) / passed, vy = (at.Y - y) / passed, speed = Math.Sqrt(vx * vx + vy * vy);
        if (speed is < 50 or > 1500 || vx * (at.X - e.Npc.X) + vy * (at.Y - e.Npc.Y) <= 0) return (0, 0);
        return (vx * LeadFor, vy * LeadFor);
    }
    const double LeadFor = 0.8; // seconds

    /// <summary>How close an enemy has to be for a usual attack: as far as its hits reach, but not further than an arm.</summary>
    static double MeleeOf(int skill) => Math.Clamp(Combat.HitsOf(skill)?.Hits.Where(h => h.Shape is 2 or 3 or 4 or 6).Select(h => h.A * 0.8).DefaultIfEmpty(300).Max() ?? 300, 250, 450);

    /// <summary>A player runs 500 units in a second. Ordinary enemies are a little slower, a boss is faster and does not let anybody get away.</summary>
    static double PaceTo(Enemy e, double way) => !e.Npc.Boss ? Speed : way > 1200 ? BossSpeed * 1.4 : BossSpeed;
    const double BossSpeed = 620;

    /// <summary>It stops where it is.</summary>
    void Stand(Enemy e, long now)
    {
        e.Then = null;
        if (e.Goal is null) return;
        Stride(e, now);
        e.Goal = null;
        frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, Feet(e), Feet(e), Speed, true));
    }

    /// <summary>Only for the self-test, whose parts run side by side.</summary>
    internal Config.EnemyRules? OtherRules;
    const double AlertHeight = 400;
    static double LeashOf(Enemy e) => Combat.MindOf(e.Npc.Tid, e.Npc.Mode) is { Range: >= 500 } mind ? Math.Clamp(mind.Range, 1500, 8000) : Leash;
    const double StrollWay = 250, StrollSpeed = 120, StrollSeen = 6000;
    readonly Dictionary<long, long> _spared = []; // who has just arrived or got up again is left alone until then
    const int SpareFor = 5000;
    long _watched;

    /// <summary>Enemies notice players who come close and go for them. Those without anything to do walk about a little.</summary>
    void Watch(long now)
    {
        if (now - _watched < 500) return;
        _watched = now;
        var rules = OtherRules ?? Config.Now.Enemies;
        var players = playersOn(null).Select(pid => (Pid: pid, At: where(pid))).Where(p => p.At is not null && !_fallen.ContainsKey(p.Pid)).ToLookup(p => p.At!.Scene, p => (p.Pid, At: p.At!));
        if (players.Count == 0) return;
        foreach (var e in _enemies.Values)
        {
            // A dummy to practise on has no skills of its own. Who goes home does not turn round.
            if (e.Dead || e.Attackers.Count > 0 || !players.Contains(e.Scene) || Combat.AttacksOf(e.Npc.Tid).Length == 0) continue;
            if (rules.Attack && e.Aim == 0 && !(e.Npc.Boss && e.Returns) && (e.Goal is not { } way || way.Speed == StrollSpeed))
            {
                // Without a sight of its own it only fights back, the client shows its name in yellow then.
                double sight = Combat.SightOf(e.Npc) * rules.Sight, nearest = sight;
                long who = 0;
                foreach (var (pid, at) in players[e.Scene])
                    if (Math.Abs(at.Z - e.Npc.Z) < AlertHeight && Way(e.Npc, at.X, at.Y) is var far && far < nearest && now >= _spared.GetValueOrDefault(pid) && !_riding.ContainsKey(pid) && !_hidden.ContainsKey(pid) && Meets(pid, e)) (who, nearest) = (pid, far);
                if (who != 0)
                {
                    e.Attackers.Add(who);
                    e.NextAct = now;
                    continue;
                }
            }
            if (!rules.Stroll || e.Npc.Boss || !Combat.Strolls(e.Npc.Tid) || e.Goal is not null || e.Aim != 0 || Buffs.IsHelpless(e.Npc.Uid)) continue;
            if (e.NextStroll == 0) e.NextStroll = now + Random.Shared.Next(1000, 15000);
            if (now < e.NextStroll) continue;
            e.NextStroll = now + Random.Shared.Next(6000, 20000);
            if (!players[e.Scene].Any(p => Way(e.Npc, p.At.X, p.At.Y) < StrollSeen)) continue;
            double angle = Random.Shared.NextDouble() * 2 * Math.PI, off = Random.Shared.NextDouble() * StrollWay;
            Walk(e, e.Home.X + Math.Cos(angle) * off, e.Home.Y + Math.Sin(angle) * off, e.Home.Z, StrollSpeed, now);
        }
    }

    /// <summary>The next attack: a special one if it has rested and reaches the target, otherwise the usual one. None if the target is too far away.</summary>
    static Combat.Attack? Choose(Enemy e, Combat.Attack[] attacks, double way, long now)
    {
        if (e.Npc.Boss) return Skill(e, attacks, way, now);
        foreach (var a in attacks[1..])
        {
            // At the beginning of a fight none is ready.
            if (!e.Rested.TryGetValue(a.Skill, out long ready)) e.Rested[a.Skill] = ready = now + Rests[a.Kind] / 2;
            if (ready > now || way > a.Reach) continue;
            e.Rested[a.Skill] = now + Rests[a.Kind];
            return a;
        }
        return way <= attacks[0].Reach ? attacks[0] : null;
    }

    /// <summary>A boss: of the skills of this difficulty and phase the one that has waited longest. With little health left they come faster.</summary>
    public static Combat.Attack? Skill(Enemy e, Combat.Attack[] attacks, double way, long now)
    {
        double part = e.Hp / e.MaxHp, haste = part < Rage ? 0.7 : 1;
        if (now >= e.NextSpecial)
        {
            Combat.Attack? next = null;
            long since = long.MaxValue;
            foreach (var a in attacks[1..])
            {
                if (part > a.Below || e.Npc.Mode != 0 && a.Modes is { Length: > 0 } && !a.Modes.Contains(e.Npc.Mode)) continue;
                // In the order of the book. What a new phase brings comes soon.
                if (!e.Rested.TryGetValue(a.Skill, out long ready)) e.Rested[a.Skill] = ready = a.Below < 1 ? now - 1 : now + Pause + e.Rested.Count * 500;
                if (ready <= now && ready < since && way <= a.Reach) (next, since) = (a, ready);
            }
            if (next is not null)
            {
                e.Rested[next.Skill] = now + (long)((next.Rest > 0 ? next.Rest : Rests[next.Kind]) * haste);
                e.NextSpecial = now + next.Lasts + (long)(Pause * haste);
                return next;
            }
        }
        return way <= attacks[0].Reach ? attacks[0] : null;
    }

    /// <summary>Everybody the enemy fights.</summary>
    long[] Fighters(Enemy e, bool everywhere = false) => [.. e.Attackers.Where(pid => !_fallen.ContainsKey(pid) && where(pid) is { } p && p.Scene == e.Scene && Within(e, p) && (everywhere || Here(e, p)))];

    /// <summary>The players see whom an enemy goes for.</summary>
    void TurnTo(Enemy e, long pid)
    {
        if (e.Aim == pid) return;
        // From here on it counts as fighting, not only from the first blow: the client then takes its moves for the fight. Some have none for peace.
        if (e.Aim == 0)
        {
            frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, true));
            // And some have no steps for the fight. They get other moves until they are home again.
            if (e.Form is null && Combat.StanceOf(e.Npc.Tid) is > 0 and var stance) frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Stance(e.Npc.Uid, stance));
        }
        e.Aim = pid;
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Aim(e.Npc.Uid, pid));
    }

    /// <summary>One hit of an attack lands, or its buffs come. Areas hit everybody who fights, attacks from afar around the place the target had at the start.</summary>
    void Land(Enemy e, long life, long target, Place at, Place aim, Combat.Attack attack, Combat.Hit? hit, Combat.Give? give, List<(long, long)>? pending = null, int cover = 0)
    {
        var fell = pending ?? new List<(long, long)>();
        lock (_lock)
        {
            if (e.Dead || e.Life != life || Buffs.IsHelpless(e.Npc.Uid)) return;
            if (hit is null && give!.Self) { Bless(e.Npc.Uid, e.Npc.Uid, give.Buffs); return; }
            if (hit is null && !give!.Enemies) return; // helping other enemies is not built yet
            var (shape, a, b, most) = hit is null ? (give!.Shape, give.A, give.B, give.Max) : (hit.Shape, hit.A, hit.B, hit.Max);
            var (turn, ahead, beside) = hit is null ? (give!.Turn, give.Ahead, give.Beside) : (hit.Turn, hit.Ahead, hit.Beside);
            at = Shifted(at, turn, ahead, beside);
            var struck = attack.Whom == 2 && shape is not (2 or 3 or 4 or 6) ? Fighters(e) : Struck(e, target, attack.Kind == "ranged" && shape == 2 ? aim : at, attack.Reach, shape, a, b, most);
            double each = attack.Shared ? 1.0 / Math.Max(1, struck.Length) : 1;
            foreach (long pid in struck)
            {
                if (cover != 0 && Sheltered(e, cover, pid)) continue;
                if (hit is not null && Buffs.Allows(pid, hit.Unless)) Hurt(pid, e.Npc.Uid, Stats.EnemyBlow(e.Npc.Level) * e.Npc.Power * each * Buffs.AttackOf(e.Npc.Uid) * attack.Strength * hit.Ratio, hit.Pure, attack.Skill, hit.Id, false, fell, hit.Through);
                if (hit is not null && attack.Swings is [var falls, var grows] && !_fallen.ContainsKey(pid)) Swing(e, pid, falls, grows);
                if (hit is not null && !_fallen.ContainsKey(pid)) Cool(e, pid, attack.Cools, fell);
                if (give is { Enemies: true } && !_fallen.ContainsKey(pid) && Buffs.Allows(pid, give.Unless)) Bless(pid, e.Npc.Uid, give.Buffs);
            }
        }
        if (pending is null) foreach (var (pid, death) in fell) playerDied(pid, death, true);
    }

    /// <summary>An area does not always lie in front of the one who hits: it can be turned, or begin somewhere else.</summary>
    public static Place Shifted(Place at, double turn, double ahead, double beside)
    {
        double face = at.Face * Math.PI / 180;
        return turn == 0 && ahead == 0 && beside == 0 ? at
            : at with { X = at.X + ahead * Math.Cos(face) - beside * Math.Sin(face), Y = at.Y + ahead * Math.Sin(face) + beside * Math.Cos(face), Face = at.Face + turn };
    }

    long[] Struck(Enemy e, long target, Place at, double reach, int shape, double a, double b, int most)
    {
        if (shape is not (2 or 3 or 4 or 6))
            return e.Attackers.Contains(target) && !_fallen.ContainsKey(target) && where(target) is { } there && there.Scene == e.Scene && Way(e.Npc, there.X, there.Y) <= reach + Follow ? [target] : [];
        return [.. playersOn(e.Scene).Where(pid => !_fallen.ContainsKey(pid) && (e.Attackers.Contains(pid) || _players.ContainsKey(pid)) && where(pid) is { } p && p.Scene == e.Scene && Covers(at, p.X, p.Y, p.Z, shape, a, b))
            .OrderByDescending(pid => pid == target).Take(Math.Clamp(most, 1, 100))];
    }

    /// <summary>Whether someone stands in the area of a hit: 2 a circle, 3 a sector (radius, angle), 4 a box in front (length, width), 6 a ring (outer and inner radius).</summary>
    public static bool Covers(Place at, double x, double y, double z, int shape, double a, double b)
    {
        double face = at.Face * Math.PI / 180, dx = x - at.X, dy = y - at.Y, way = Math.Sqrt(dx * dx + dy * dy);
        if (Math.Abs(z - at.Z) > 500) return false;
        double front = dx * Math.Cos(face) + dy * Math.Sin(face), side = Math.Abs(-dx * Math.Sin(face) + dy * Math.Cos(face));
        if (shape == 6 && b < a) return way <= a + Body && way >= b - Body;
        return shape is 4 or 6 ? front >= -Body && front <= a + Body && side <= b / 2 + Body
            : way <= a + Body && (shape == 2 || way < Body || b >= 360 || Math.Acos(Math.Clamp(front / way, -1, 1)) * 180 / Math.PI <= b / 2 + 10);
    }

    /// <summary>A player loses health: first the armour, then the shields take their part. Called with the lock held, the caller reports the fallen after it.</summary>
    void Hurt(long pid, long from, double mean, bool pure, int source, int effect, bool buff, List<(long Pid, long Death)> fell, int through = 0)
    {
        if (_fallen.ContainsKey(pid) || where(pid) is null || from != pid && !_enemies.ContainsKey(from) && !Foes(pid, from)) return;
        if (Taught is not null && _enemies.GetValueOrDefault(from) is { } striker) Taught(striker, Lessons.Guard);
        if (from != pid && Shielded(pid, through)) { TellImmune(from, pid, source, effect, buff); return; }
        var (damage, critical) = Foes(pid, from) ? BlowOn(pid, from, statsOf(from), mean, pure)
            : Damage(mean * (pure ? 1 : 1 - statsOf(pid).Reduction) * Buffs.Through(pid), EnemyCritical);
        var told = Struck(pid, from, ref damage, critical, effect);
        Harm(pid, from, damage, critical, source, effect, buff, fell, told);
        if (told is not null && !_fallen.ContainsKey(pid)) _stage?.Emit(pid, 19, told);
    }

    Lua.Table? Struck(long pid, long from, ref double damage, bool critical, int effect)
    {
        Halt(pid);
        Fighting(pid, Environment.TickCount64);
        return _stage?.Struck(pid, from, ref damage, critical, effect);
    }

    /// <summary>The damage is known, and the programs have been asked.</summary>
    void Harm(long pid, long from, double damage, bool critical, int source, int effect, bool buff, List<(long Pid, long Death)> fell, Lua.Table? told)
    {
        if (_fallen.ContainsKey(pid) || where(pid) is not { } at) return;
        var stats = statsOf(pid);
        Halt(pid);
        var p = Fighting(pid, Environment.TickCount64);
        var absorbed = Buffs.Absorb(pid, damage);
        damage = Math.Min(damage - absorbed.Sum(s => s.Amount), Math.Ceiling(p.Part * stats.Health));
        double was = p.Part;
        p.Part = Math.Max(0, p.Part - damage / stats.Health);
        if (p.Part <= 0 && _stage?.Saves(pid, from, told, damage) is > 0 and var left) p.Part = Math.Min(1, left / stats.Health);
        var lost = p.Part <= 0 && Foes(pid, from) ? _duels[pid] : null;
        if (lost is not null) p.Part = 1 / stats.Health; // nobody falls in a duel
        messageToViewers(at.Scene, pid, World.HitMessage(from, pid, damage, source, effect, critical, buff, absorbed));
        if (p.Part <= 0) { fell.Add((pid, MarkFallen(pid, at.Scene, true))); return; }
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
        if (absorbed.Length > 0) Pace(pid);
        _stage?.Changes(pid, 1458, Math.Round(was * stats.Health), Math.Round(p.Part * stats.Health));
        if (lost is not null && Foes(pid, from)) Decide(lost, from);
    }

    /// <summary>How hard a player hits the one it duels with.</summary>
    (double Damage, bool Critical) BlowOn(long target, long pid, Stats stats, double mean, bool pure)
    {
        var own = statsOf(target);
        var (damage, critical) = Damage(mean * DuelStrength * Buffs.Through(target) * (pure ? 1 : 1 - own.Reduction), ChanceOf(pid, stats), Buffs.Sum(pid, Buffs.CriticalBonus));
        return (Math.Min(damage, Math.Round(own.Health * MostAtOnce)), critical);
    }

    /// <summary>Gives buffs to a player or an enemy.</summary>
    void Bless(long owner, long from, Combat.Given[] buffs, bool dents = true)
    {
        // Nobody holds a boss.
        bool firm = _enemies.TryGetValue(owner, out var e) && e.Npc.Boss && from != owner;
        if (e is not null && buffs.FirstOrDefault(b => b.Buff == Combat.Taunt) is { } taunt && where(from) is not null) Provoke(e, from, taunt.Lasts); // a boss as well
        if (firm && buffs.Where(b => Combat.BuffOf(b.Buff) is { Control: not 0 }).ToArray() is { Length: > 0 } holds)
        {
            Break(e!, from);
            // With its shell it cannot be held, but that costs the shell as much as an attack of that length.
            if (dents) Dent(e!, holds.Sum(b => Math.Clamp(b.Lasts > 0 ? b.Lasts : Combat.BuffOf(b.Buff)!.Time, 0, 6000)) / 10.0);
        }
        foreach (var b in buffs) if (!Withstands(owner, from, b.Buff) && b.Buff != Combat.Rescue && (!firm || Combat.BuffOf(b.Buff) is not { Control: not 0 })) Buffs.Give(owner, b.Buff, b.Stack, b.Lasts, from, b.Values); // see Raise
        if (!_enemies.ContainsKey(owner)) Pace(owner);
    }

    /// <summary>A buff does what it does again and again: damage, healing, qi or more buffs.</summary>
    void Pulse(long owner, long from, int tid, Combat.Beat beat, List<(Enemy, long[])> died, List<(long, long)> fell)
    {
        var enemy = _enemies.GetValueOrDefault(owner);
        if (enemy is { Dead: true } || _fallen.ContainsKey(owner)) return;
        if (_stage?.Beats(owner, from, tid) == true) return;
        if (beat.Gives.Length > 0) Bless(owner, from, beat.Gives);
        if (beat.Resource < 0) return;
        var giver = _enemies.GetValueOrDefault(from);
        if (giver is null && where(from) is null) return; // whoever gave it has left the game
        var stats = giver is null ? statsOf(from) : null;
        double attack = giver is null ? stats!.Attack * stats.Power : Stats.EnemyBlow(giver.Npc.Level) * giver.Npc.Power;
        if (beat.Resource == 0)
        {
            double mean = beat.Amount + attack * Buffs.AttackOf(from) * beat.Ratio;
            if (enemy is null) Hurt(owner, from, mean, beat.Pure, tid, beat.Id, true, fell);
            else if (giver is null) Wound(enemy, from, stats!, mean, beat.Pure, tid, beat.Id, true, died);
            return;
        }
        if (enemy is not null) return;
        if (beat.Resource == 1)
            Heal(owner, (int)Math.Round(beat.Amount + Of(beat.Property, stats, owner) * beat.Ratio), from, tid, beat.Id, true);
        else if (resourcesOf(owner) is { } r)
        {
            r.Gain(beat.Resource == 5, beat.Amount, beat.Property is 13 or 14 or 305 or 1011 ? beat.Ratio : 0);
            frameToPlayer(owner, World.SyncUpdate, World.Resource(owner, r));
        }
    }

    /// <summary>What a share is taken of: 11 the health of the one who helps, 1001 of the one who is helped, 95 the healing value.</summary>
    double Of(int property, Stats? from, long whom) => property switch { 11 => from?.Health ?? 0, 1001 => statsOf(whom).Health, 95 => from?.Healing ?? 0, _ => 0 };

    /// <summary>An enemy loses health. Called with the lock held, the caller passes the dead to <see cref="Bury"/> after it.</summary>
    void Wound(Enemy e, long pid, Stats stats, double mean, bool pure, int source, int effect, bool buff, List<(Enemy, long[])> died, double dent = 0, int through = 0)
    {
        if (Shielded(e.Npc.Uid, through)) { TellImmune(pid, e.Npc.Uid, source, effect, buff); return; }
        var (damage, critical) = Blow(e, pid, stats, mean, pure);
        Lose(e, pid, damage, critical, source, effect, buff, died, dent: dent);
    }

    /// <summary>How hard an enemy is hit.</summary>
    (double Damage, bool Critical) Blow(Enemy e, long pid, Stats stats, double mean, bool pure)
    {
        // The order of the client's combat/compute_result_system: amount plus share of the attack, then the defence, then a critical hit.
        if (e.Safe || e.Run is { Phase.Immune: true }) mean = 0;
        mean *= e.Run?.Phase.Taken ?? 1;
        if (e.Run is { Walls.Length: > 0 } walled && Walled(e, walled, pid)) mean = 0;
        mean *= Buffs.Through(e.Npc.Uid) * (pure ? 1 : 1 - Math.Max(0, Stats.EnemyDefence(e.Npc.Level) - Buffs.Sum(e.Npc.Uid, Buffs.Armor)));
        return Damage(mean, ChanceOf(pid, stats), Buffs.Sum(pid, Buffs.CriticalBonus));
    }

    /// <summary>How often a player hits critically.</summary>
    internal double CriticalChance(long pid) { lock (_lock) return ChanceOf(pid, statsOf(pid)); }
    double ChanceOf(long pid, Stats stats) =>
        (Stats.BaseCritical + (stats.Critical - Stats.BaseCritical) * (1 + Buffs.Sum(pid, Buffs.CriticalLevel)) + Buffs.Sum(pid, Buffs.CriticalChance)) * Math.Max(0, 1 + Buffs.Sum(pid, Buffs.CriticalRate));

    void Lose(Enemy e, long pid, double damage, bool critical, int source, int effect, bool buff, List<(Enemy, long[])> died, (double, double)? threat = null, double dent = 0)
    {
        if (e.Npc.Dummy) damage = Count(e, pid, damage, critical);
        if (e.Guard > 0) damage = AgainstGuard(e, damage);
        damage = Math.Min(damage, e.Hp);
        e.Hp -= damage;
        Menace(e, pid, damage, threat ?? Combat.ThreatOf(effect));
        messageToViewers(e.Scene, pid, World.HitMessage(pid, e.Npc.Uid, damage, source, effect, critical, buff, dent: e.ShellBroken || e.MostShell <= 0 ? 0 : dent));
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, !e.Dead));
        if (!e.Dead) { if (!buff && damage > 0) Answer(e); Dent(e, dent); return; }
        died.Add((e, [.. e.Attackers.Where(e.Threat.ContainsKey)])); // not those it has only noticed
        e.Life++;
        e.Deaths++;
        Fallen(e);
        Gather(e, true);
        SendAway(e);
        Calmed(e);
        TurnTo(e, 0);
        Buffs.Clear(e.Npc.Uid);
        Buffs.Release(e.Npc.Uid);
    }

    void Bury(List<(Enemy Enemy, long[] By)> died)
    {
        foreach (var (e, by) in died)
        {
            int away = e.Npc.Spirit ? SpiritsReturn ?? e.Npc.ReturnMinutes * 60_000 : e.Npc.Boss ? Config.Now.Bosses.ReturnMinutes * 60_000 : EnemiesReturn;
            e.Back = DateTime.UtcNow.AddMilliseconds(away);
            if (e.CalledBy == 0) killed(e, by); // helpers leave nothing, otherwise a boss could be used to collect
            else lock (_lock) { _stage?.Leave(e.Npc.Uid); _enemies.Remove(e.Npc.Uid); }
            _ = Later(CorpseTime, () => frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave(e.Rider is { } rider ? [rider.Uid, e.Npc.Uid] : [e.Npc.Uid])));
            if (e.Returns && e.Npc.Spirit) _ = Later(away, () => Reappear(e));
            else if (e.Returns) _ = Later(away, () => { lock (_lock) { e.Hp = e.MaxHp; e.Npc = e.Home; Prepare(e); } Returned?.Invoke(e); });
        }
    }

    /// <summary>The defeated of a map that will return.</summary>
    public Enemy[] Away(int scene) { lock (_lock) return [.. _enemies.Values.Where(e => e.Scene == scene && e.Dead && e.Returns && e.Back > DateTime.UtcNow)]; }

    /// <summary>For the self-test: how long spirits stay away, in milliseconds.</summary>
    internal static int? SpiritsReturn;

    /// <summary>A spirit comes back with a new difficulty, which changes its level and health. So a new one takes its place.</summary>
    void Reappear(Enemy e)
    {
        Enemy next;
        lock (_lock)
        {
            if (_enemies.GetValueOrDefault(e.Npc.Uid) != e) return;
            _stage?.Leave(e.Npc.Uid);
            next = new(Spirits.Renew(e.Home), e.Map, e.Scene);
            Prepare(next);
            _enemies[e.Npc.Uid] = next;
        }
        Returned?.Invoke(next);
    }

    readonly Dictionary<long, double> _shields = []; // what the clients know
    /// <summary>Tells everybody when the shields of a player have changed.</summary>
    void Cover(long pid)
    {
        double left = Buffs.ShieldOf(pid);
        if (left == _shields.GetValueOrDefault(pid)) return;
        if (left == 0) _shields.Remove(pid); else _shields[pid] = left;
        if (where(pid) is { } at) frameToViewers(at.Scene, pid, World.SyncUpdate, World.Shield(pid, left));
    }
}
