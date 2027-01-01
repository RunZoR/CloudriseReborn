namespace CloudriseReborn;

/// <summary>
/// How enemies fight. Which skills one has comes from the client's data (see <see cref="Content"/>), like the area, the time and the buffs of each
/// hit. Where a hit lands is decided when it lands: whoever has left the area by then is not hit. How often each kind comes is our own choice.
/// </summary>
sealed partial class Fight
{
    /// <summary>How long an enemy waits before it uses an attack of this kind again, in milliseconds. Its usual attack does not rest.</summary>
    static readonly Dictionary<string, int> Rests = new() { ["heavy"] = 8000, ["area"] = 11000, ["combo"] = 14000, ["ranged"] = 5000, ["basic"] = 0 };
    const int Between = 5000; // two special attacks of an ordinary enemy
    // For bodies without moves of their own: the basic attack most monsters share.
    static readonly Combat.Attack Plain = new(2154, "basic", 0, 1500, Reach, 1);
    static readonly Combat.Hit[] PlainHits = [new(13860663, 300, 1, 0, 0, 1, 1)];
    // Bosses: the time between two skills, and the share of health from which on they hurry.
    const int Pause = 3500;
    const double Rage = 0.3;
    /// <summary>Half the width of somebody and how tall he is, if the client has no box for his body. A player's box is 50 by 50 by 180 (update_avatar_box_base).</summary>
    public const double Body = 60, Tall = 180;
    const double PlayerBody = 25;
    /// <summary>The kinds of areas. All others are for one target.</summary>
    static bool IsArea(int shape) => shape is 2 or 3 or 4 or 6 or 8;
    const double Follow = 250; // how much further away a target may be when a hit meant for it alone lands

    void Act(Enemy e, long now)
    {
        var target = Foremost(e, now);
        // What only stands there or has a part in the fight goes on as long as the boss has somebody to fight, however far away that is.
        if (target.At is null && (e.Puppet || e.Role is not null) && _enemies.GetValueOrDefault(e.CalledBy) is { Dead: false } master && Foremost(master, now) is { At: { } far } his) target = (his.Pid, far, Way(e.Npc, far.X, far.Y));
        if (target.At is null) // nobody left to fight: home, healed
        {
            if (e.CalledBy != 0) { Dismiss(e); return; }
            Gather(e, false);
            _stage?.Quiet(e.Npc.Uid);
            SendAway(e);
            Calmed(e);
            Buffs.Clear(e.Npc.Uid);
            Buffs.Release(e.Npc.Uid);
            e.Guard = 0;
            Unhand(e.Npc.Uid, told: true);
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
        if (!e.Puppet) TurnTo(e, target.Pid);
        if (e.Idle) { e.NextAct = now + 1000; return; }
        if (e.CalledBy != 0 && e.Role?.Seeks is { } errand) { Seek(e, errand, now); return; }
        TurnTo(e, target.Pid);
        var attacks = Combat.AttacksOf(e.Npc.Tid) is { Length: > 0 } own ? own : [Plain];
        var run = Follows(e, now);
        if (run is not null && !Here(e, target.At)) { Stand(e, now); run.Hold(500); e.NextAct = now + 500; return; } // on another platform, see Shifts
        double off = run?.Plan.Distance ?? 0; // some shoot, and want to stand away from their target
        if ((e.Form is { Basic: > 0 } form ? form.Basic : run?.Basic ?? 0) is > 0 and var basic)
            attacks = [Scripted(attacks, basic) with { Kind = "basic", Reach = off > 0 ? off * 1.4 : MeleeOf(basic) }, .. attacks[1..]];
        Choreography.Step? doing = null;
        Combat.Attack? chosen;
        if (run is not null)
        {
            if (run.Take(now, buff => Buffs.Has(e.Npc.Uid, buff)) is { } step)
            {
                if (step.While != 0 && Called(e, step.While) is null) { e.NextAct = now; return; }
                if (step.IfAll != 0 && !(Fighters(e) is { Length: > 0 } there && there.All(pid => Buffs.Find(pid, step.IfAll)?.Stack >= Combat.BuffOf(step.IfAll)?.Stacks))) { e.NextAct = now; return; }
                if (step.Jails && !Guilty(e).Any()) { e.NextAct = now; return; }
                if (step.Alone > 0 && Fighters(e).Any(pid => where(pid) is { } p && Way(e.Npc, p.X, p.Y) <= step.Alone)) { e.NextAct = now; return; }
                if (step is { Skill: > 0, IfAtMost: { } most } && _enemies.Values.Count(o => o.CalledBy == e.Npc.Uid && !o.Dead) > most) { e.NextAct = now; return; }
                Extras(e, step, now);
                if (step.Turns != 0) { Turn(e, step.Turns, now); return; }
                if (step.Last && e.CalledBy != 0) { Finish(e, step.Skill); return; }
                var goal = Aimed(e, step.Target, target);
                if (step.Effect != 0) _stage?.Spark(e, step.Effect, goal.Pid, goal.At);
                if (step is { Skill: 0, Zones.Length: > 0 }) Lay(e, e.Life, Aimed(e, step.Target, target).Pid, step, 0);
                if (step.Skill == 0) { if (step.Busy > 0) Stand(e, now); e.NextAct = now + (long)(step.Busy * 1000); return; } // the next one may be due as well
                var usual = Scripted(attacks, step.Skill);
                chosen = usual with { Strength = usual.Strength * step.Damage, Part = step.Damage, Lasts = step.Lasts > 0 && (step.Buff == 0 || !run.Plan.ByHand) ? usual.Sing + (int)(step.Lasts * 1000) : usual.Lasts, Swings = step.Swings, Cools = step.Cools };
                if (step.Aside)
                {
                    Accompany(e, step, usual, goal, now);
                    e.NextAct = now;
                    return;
                }
                (doing, target) = (step, goal);
                if (step.To != 0 && Called(e, step.To)?.Npc is { } aim) target = (target.Pid, new(e.Map, aim.X, aim.Y, aim.Z, 0), Way(e.Npc, aim.X, aim.Y));
                if (step.By != 0 && step.Spawn == 0) { if (step.Mends > 0) Mend(e, step, chosen.Sing + 1000); Lay(e, e.Life, target.Pid, step, 0); Join(e, step.By, chosen, step, goal.Pid); e.NextAct = now; return; }
            }
            else if (run.Phase.Waits || e.Puppet) { Stand(e, now); e.NextAct = Math.Min(now + 250, run.NextAt); return; }
            else
            {
                if (run.Phase.Quiet) { Stand(e, now); e.NextAct = Math.Min(run.NextAt, now + 500); return; }
                chosen = target.Way <= attacks[0].Reach ? attacks[0] : run.Plan.Far > 0 && target.Way > run.Plan.FarFrom && now >= e.NextFar ? Scripted(attacks, run.Plan.Far) : null;
                // Better a short wait than a step that comes too late.
                if (chosen is not null && run.NextAt < now + chosen.Lasts + 200) { e.NextAct = run.NextAt; return; }
                if (run.Plan.FarFrom > 0 && chosen?.Skill == run.Plan.Far) e.NextFar = now + chosen.Lasts + FarAgain;
                e.NextAct = Math.Min(e.NextAct, run.NextAt);
            }
        }
        else chosen = Choose(e, attacks, target.Way, now);
        if (Buffs.Under(e.Npc.Uid, 16 | 256)) chosen = null; // silenced
        if (chosen is not { } attack)
        {
            e.NextAct = Math.Min(e.NextAct, now + WalkEvery - 50); // the clock is never exact, and a beat left out lets it stop on its way
            if (Buffs.IsRooted(e.Npc.Uid) || run?.Plan.Stays == true || run?.Plan.Rooted == true) { Stand(e, now); return; }
            double part = Math.Max(0, (target.Way - attacks[0].Reach * 0.6) / Math.Max(1, target.Way));
            var (leadX, leadY) = Lead(e, target.Pid, target.At, now);
            Walk(e, e.Npc.X + (target.At.X - e.Npc.X) * part + leadX, e.Npc.Y + (target.At.Y - e.Npc.Y) * part + leadY, target.At.Z, PaceTo(e, target.Way) * (Buffs.IsSlowed(e.Npc.Uid) ? Slow : 1), now);
            return;
        }
        if (doing is null) run?.Struck();
        Use(e, attack, doing, target, now, attack.Skill != attacks[0].Skill);
    }

    /// <summary>An enemy uses a skill. When what of it lands is in the tables, or its program does it all, see Fight.Scripted.cs.</summary>
    void Use(Enemy e, Combat.Attack attack, Choreography.Step? doing, (long Pid, Place At, double Way) target, long now, bool special)
    {
        (e.Goal, e.Then) = (null, null); // the skill says where it stands
        e.Swings++;
        if (doing is { With: > 0 }) Join(e, doing.With, attack, doing, target.Pid);
        int late = Combat.SingAt(attack.Skill, attack.Sing, e.Npc.Mode, Dungeons.IsRaid(e.Map)) - attack.Sing;
        if (late != 0) attack = attack with { Sing = attack.Sing + late, Lasts = attack.Lasts + late };
        if (attack.Whom == 1)
        {
            var all = Fighters(e);
            if (all.Length > 0 && all[Random.Shared.Next(all.Length)] is var any && where(any) is { } there) target = (any, there, Way(e.Npc, there.X, there.Y));
        }
        var stage = _stage?.Knows(attack.Skill) == true ? _stage : null;
        if (doing is { Prepares: > 0 } && e.Run is { } going)
        {
            int sing = (int)(doing.Prepares * 1000 * Math.Pow(doing.Quicker, going.Stopped));
            attack = attack with { Sing = sing, Lasts = attack.Lasts - attack.Sing + sing };
        }
        bool home = doing?.Target == "home";
        if (!home && stage?.KeepsLooking(attack.Skill) != true) e.Npc = e.Npc with { Face = (float)(Math.Atan2(target.At.Y - e.Npc.Y, target.At.X - e.Npc.X) * 180 / Math.PI) };
        var at = new Place(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face);
        if (stage is null) frameToViewers(e.Scene, target.Pid, World.MoveCombat, World.Casting(e.Npc.Uid, Feet(e), attack.Skill, target.Pid, target.At));
        e.NextAct = now + Math.Max(ActEvery, doing is { Busy: > 0 } ? (int)(doing.Busy * 1000) + late : attack.Lasts + 200); // it stands still until the move is over
        e.Doing = (attack, now, target.At);
        if (stage is not null && doing is not { Lasts: > 0 }) Linger(e, attack, now);
        if (e.Run is not null && special) Note(e, now, $"skill {attack.Skill}");
        (e.SingsUntil, e.Sings) = (doing is { Breakable: true } && !(e.Run?.Plan.Steady is > 0 and var steady && Buffs.Has(e.Npc.Uid, steady)) ? now + attack.Sing + (int)(doing.Channels * 1000) : 0, attack.Skill);
        e.Stoppers.Clear();
        e.Needed = doing is { Together: true } ? Math.Max(1, Fighters(e).Length / 2) : 1;
        if (stage is not null)
        {
            // The table knows best when and where it leaps. Only leaping away is our own.
            if (doing is { Rush: { } when } && (doing.Away || home || !stage.Leaps(attack.Skill))) Rush(e, at, target.At, [when[0] + late / 1000.0, when[1] + late / 1000.0], doing.Away, home);
            // Its program lays the zones of a step itself, with their damage. They are only for a server without the programs.
            double damage = doing is { Damage: 0, Zones.Length: > 0 } ? 1 : doing?.Damage ?? 1;
            stage.Perform(stage.Of(e.Npc.Uid)!, attack, damage, target.Pid, new(target.At.X, target.At.Y, target.At.Z, e.Npc.Face), stays: doing is { Away: true });
            return;
        }
        var rush = doing?.Rush is { } times ? Rush(e, at, target.At, [times[0] + late / 1000.0, times[1] + late / 1000.0], doing.Away, home) : null;
        long life = e.Life;
        if (doing is { Mark: > 0 }) _ = Later(attack.Sing, () => Mark(e, life, target.Pid, doing));
        if (doing is { Splits.Length: > 0 }) _ = Later(attack.Sing, () => Split(e, life, doing.Splits));
        if (doing is { Shifts.Length: > 0 }) _ = Later(attack.Sing + 300, () => Shift(e, life, e.Run!, doing));
        if (doing is { Parry: { } parry }) _ = Later((int)(parry.From * 1000) + late, () => Await(e, life, parry));
        if (doing is { Jails: true }) _ = Later(attack.Sing, () => Lock(e, life));
        if (doing is { Ring: { } ring }) _ = Later(attack.Sing, () => _ = Turn(e, life, target.Pid, doing, ring));
        if (doing is { Rift: true }) _ = Later(attack.Sing + 500, () => Cross(e, life));
        if (doing is { Drains: true }) _ = Later(attack.Sing, () => Drain(e, life));
        if (doing is { Spiral.Length: > 0 }) _ = Later(attack.Sing, () => _ = Soar(e, life, target.Pid, doing));
        else if (doing is { Hunts.Length: > 0 }) _ = Later(attack.Sing, () => _ = Chase(e, life, target.Pid, doing));
        else if (doing is { Rolls.Length: > 0 }) _ = Later(attack.Sing, () => _ = Roll(e, life, target.Pid, doing));
        else if (doing is { Zones.Length: > 0 }) Lay(e, life, target.Pid, doing, late);
        if (doing is { Cover: > 0 }) _ = Later(attack.Lasts, () => { lock (_lock) foreach (var o in Kind(e, doing.Cover)) Dismiss(o); });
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

    /// <summary>For testing: the nearest enemy that can fight uses a skill at once, against whoever asks for it.</summary>
    public string Let(long pid, int skill)
    {
        string? answer = null;
        lock (_lock)
        {
            if (where(pid) is not { } at) return "You are not on a map";
            if (_enemies.Values.Where(e => e.Scene == at.Scene && !e.Dead && !e.Npc.Dummy && e.CalledBy == 0 && Way(e.Npc, at.X, at.Y) < 5000).OrderByDescending(e => e.Npc.Boss).ThenBy(e => Way(e.Npc, at.X, at.Y)).FirstOrDefault() is not { } e)
                return "There is no enemy nearby";
            if (Combat.TimeOf(skill) is null && Combat.HitsOf(skill) is null && _stage?.Knows(skill) != true) return $"There is no skill {skill} an enemy could use";
            long now = Environment.TickCount64;
            Engage(e, pid);
            TurnTo(e, pid);
            var attack = Scripted(Combat.AttacksOf(e.Npc.Tid), skill);
            Use(e, attack, null, (pid, at, Way(e.Npc, at.X, at.Y)), now, false);
            answer = $"NPC {e.Npc.Tid} uses skill {skill}{(_stage?.Knows(skill) == true ? "" : ", by the tables only")}";
        }
        Settle();
        return answer;
    }

    /// <summary>For testing: the boss nearby, or else the nearest enemy, falls at once as if this player had defeated it.</summary>
    public string Slay(long pid)
    {
        Enemy? found;
        lock (_lock)
        {
            if (where(pid) is not { } at) return "You are not on a map";
            found = _enemies.Values.Where(e => e.Scene == at.Scene && !e.Dead && !e.Npc.Dummy && Way(e.Npc, at.X, at.Y) < 5000)
                .OrderByDescending(e => e.Npc.Boss && e.CalledBy == 0).ThenBy(e => Way(e.Npc, at.X, at.Y)).FirstOrDefault();
        }
        if (found is null) return "There is no enemy nearby";
        Slay(found.Npc.Uid, pid);
        return $"NPC {found.Npc.Tid} has fallen";
    }

    internal void Slay(long uid, long pid)
    {
        var died = new List<(Enemy, long[])>();
        lock (_lock)
        {
            if (_enemies.GetValueOrDefault(uid) is not { Dead: false } e) return;
            e.Attackers.Add(pid);
            Lose(e, pid, double.MaxValue, false, 0, 0, false, died);
        }
        Bury(died);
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
    /// <summary>How far from where it stands an enemy fights. The arena of a boss in a dungeon is large, and there he does not give up because somebody runs to its edge.</summary>
    static double LeashOf(Enemy e) => Math.Max(e.Npc.Boss && e.Scene != e.Map ? Math.Max(ArenaLeash, ShapeLeash(e)) : 0, Combat.MindOf(e.Npc.Tid, e.Npc.Fights) is { Range: >= 500 } mind ? Math.Clamp(mind.Range, 1500, 8000) : Leash);
    const double ArenaLeash = 6000;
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
            if (e.Dead || e.Airy || e.Attackers.Count > 0 || !players.Contains(e.Scene)) continue;
            Fit(e);
            if (Combat.AttacksOf(e.Npc.Tid).Length == 0) continue; // a dummy to practise on has no skills of its own. Who goes home does not turn round
            if (rules.Attack && e.Aim == 0 && !(e.Npc.Boss && e.Returns) && (e.Goal is not { } way || way.Speed <= PatrolSpeed))
            {
                // Without a sight of its own it only fights back, the client shows its name in yellow then.
                double sight = Combat.SightOf(e.Npc) * rules.Sight, nearest = sight;
                long who = 0;
                foreach (var (pid, at) in players[e.Scene])
                    if (Math.Abs(at.Z - e.Npc.Z) < AlertHeight && Way(e.Npc, at.X, at.Y) is var far && far < nearest && now >= _spared.GetValueOrDefault(pid) && !_riding.ContainsKey(pid) && !_hidden.Contains(pid) && Meets(pid, e)) (who, nearest) = (pid, far);
                if (who != 0)
                {
                    e.Attackers.Add(who);
                    e.NextAct = now;
                    continue;
                }
            }
            if (!rules.Stroll || e.Npc.Boss || e.Npc.Walks is not null || !Combat.Strolls(e.Npc.Tid) || e.Goal is not null || e.Aim != 0 || Buffs.IsHelpless(e.Npc.Uid)) continue;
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
        double part = e.Hp / e.MaxHp;
        foreach (var a in attacks[1..])
        {
            if (part > a.Below || e.Npc.Mode != 0 && a.Modes is { Length: > 0 } && !a.Modes.Contains(e.Npc.Fights)) continue;
            // At the beginning of a fight none is ready. One of the book says itself how long it rests.
            int rest = a.Rest > 0 ? a.Rest : Rests[a.Kind];
            if (!e.Rested.TryGetValue(a.Skill, out long ready)) e.Rested[a.Skill] = ready = now + rest / 2;
            if (ready > now || now < e.NextSpecial || way > a.Reach) continue;
            e.Rested[a.Skill] = now + rest;
            e.NextSpecial = now + a.Lasts + Between; // one with many skills does not do more than others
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
                if (part > a.Below || e.Npc.Mode != 0 && a.Modes is { Length: > 0 } && !a.Modes.Contains(e.Npc.Fights)) continue;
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

    /// <summary>Every player the enemy fights. Companions only if there is nobody else: what a boss does to somebody it picks is meant for players.</summary>
    long[] Fighters(Enemy e, bool everywhere = false)
    {
        long[] all = [.. e.Attackers.Where(pid => !_fallen.ContainsKey(pid) && where(pid) is { } p && p.Scene == e.Scene && Within(e, p) && (everywhere || Here(e, p)))];
        return !_allies.IsEmpty && all.Where(pid => !IsAlly(pid)).ToArray() is { Length: > 0 } players ? players : all;
    }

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
    void Land(Enemy e, long life, long target, Place at, Place aim, Combat.Attack attack, Combat.Hit? hit, Combat.Give? give, int cover = 0)
    {
        var fell = new List<(long, long)>();
        lock (_lock)
        {
            if (e.Dead || e.Life != life || Buffs.IsHelpless(e.Npc.Uid) || _tumbles.ContainsKey(e.Npc.Uid)) return;
            if (hit is null && give!.Self) { Bless(e.Npc.Uid, e.Npc.Uid, give.Buffs); return; }
            if (hit is null && !give!.Enemies) return; // helping other enemies is not built yet
            var (shape, a, b, most) = hit is null ? (give!.Shape, give.A, give.B, give.Max) : (hit.Shape, hit.A, hit.B, hit.Max);
            var (turn, ahead, beside) = hit is null ? (give!.Turn, give.Ahead, give.Beside) : (hit.Turn, hit.Ahead, hit.Beside);
            at = Shifted(at, turn, ahead, beside);
            var struck = attack.Whom == 2 && !IsArea(shape) ? Fighters(e) : Struck(e, target, attack.Kind == "ranged" && shape == 2 ? aim : at, attack.Reach, shape, a, b, most);
            double each = Each(e, hit is null ? 0 : (int)RowOf(hit.Id, "shared_damage_min"), attack.Shared, struck.Length);
            foreach (long pid in struck)
            {
                if (cover != 0 && Hides(e, cover, pid)) continue;
                if (hit is not null && Buffs.Allows(pid, hit.Unless)) Hurt(pid, e.Npc.Uid, Worth(e, attack.Kind == "basic" ? Tanks : (int)RowOf(hit.Id, "property1")) * each * Buffs.AttackOf(e.Npc.Uid) * (e.Npc.Foe > 0 ? attack.Part : attack.Strength) * hit.Ratio, hit.Pure, attack.Skill, hit.Id, false, fell, hit.Jolt);
                if (hit is not null && attack.Swings is [var falls, var grows] && !_fallen.ContainsKey(pid)) Swing(e, pid, falls, grows);
                if (hit is not null && !_fallen.ContainsKey(pid)) Cool(e, pid, attack.Cools, fell);
                if (give is { Enemies: true } && !_fallen.ContainsKey(pid) && Buffs.Allows(pid, give.Unless)) Bless(pid, e.Npc.Uid, give.Buffs);
            }
        }
        foreach (var (pid, death) in fell) playerDied(pid, death, true);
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
        if (!IsArea(shape))
            return e.Attackers.Contains(target) && !_fallen.ContainsKey(target) && where(target) is { } there && there.Scene == e.Scene && Way(e.Npc, there.X, there.Y) <= reach + Follow ? [target] : [];
        return [.. TroopOn(e.Scene).Where(pid => !_fallen.ContainsKey(pid) && (e.Attackers.Contains(pid) || _players.ContainsKey(pid)) && where(pid) is { } p && p.Scene == e.Scene && Covers(at, p.X, p.Y, p.Z, shape, a, b, body: PlayerBody))
            .OrderByDescending(pid => pid == target).Take(Math.Clamp(most, 1, 100))];
    }

    /// <summary>
    /// Whether the area of a hit touches somebody, as the client reckons it itself (actor_get_range_actors, 1401ada00 and 1401abf80): his body is a cylinder where he stands.
    /// 2 a circle, 3 a part of it (radius, angle), 4 and 5 a box in front (length, width), 6 a ring (outside, inside), 7 a line, 8 a part of a ring (outside, inside, angle).
    /// It reaches up to high and down to low.
    /// </summary>
    public static bool Covers(Place at, double x, double y, double z, int shape, double a, double b, double c = 0, double body = Body, double low = -500, double high = 500, double tall = Tall)
    {
        if (z > at.Z + high || z + tall < at.Z + low) return false;
        double face = at.Face * Math.PI / 180, dx = x - at.X, dy = y - at.Y, way = Math.Sqrt(dx * dx + dy * dy);
        double front = dx * Math.Cos(face) + dy * Math.Sin(face), side = Math.Abs(-dx * Math.Sin(face) + dy * Math.Cos(face));
        bool Toward(double angle) => angle is <= 0 or >= 360 || way <= body || Math.Acos(Math.Clamp(front / way, -1, 1)) <= angle * Math.PI / 360 + Math.Asin(body / way);
        return shape switch
        {
            3 => way <= a + body && Toward(b),
            4 or 5 => front >= -body && front <= a + body && side <= b / 2 + body,
            6 => way <= a + body && way >= b - body,
            7 => front >= -body && front <= a + body && side <= body,
            8 => way <= a + body && way >= b - body && Toward(c),
            _ => way <= a + body,
        };
    }

    /// <summary>A player loses health: first the armour, then the shields take their part. Called with the lock held, the caller reports the fallen after it.</summary>
    void Hurt(long pid, long from, double mean, bool pure, int source, int effect, bool buff, List<(long Pid, long Death)> fell, Combat.Jolt? jolt = null)
    {
        if (_fallen.ContainsKey(pid) || where(pid) is null || from != pid && !_enemies.ContainsKey(from) && !Foes(pid, from)) return;
        if (Learnt is not null && _enemies.GetValueOrDefault(from) is { } striker) Learnt(striker, Lessons.Guard);
        if (from != pid && Shrugs(pid, from, source, effect, buff)) return;
        var (damage, critical) = Foes(pid, from) ? BlowOn(pid, MightOf(from), mean, new(pure ? 4 : 0)) : BlowBy(from, pid, mean * Share(from, source, effect), new(pure ? 1 : 0));
        var told = Struck(pid, from, ref damage, critical, effect);
        Harm(pid, from, damage, critical, source, effect, buff, fell, told, jolt: Shake(pid, jolt));
        if (told is not null && !_fallen.ContainsKey(pid)) _stage?.Emit(pid, 19, told);
    }

    Lua.Table? Struck(long pid, long from, ref double damage, bool critical, int effect)
    {
        Halt(pid);
        Fighting(pid, Environment.TickCount64);
        return _stage?.Struck(pid, from, ref damage, critical, effect);
    }

    /// <summary>The damage is known, and the programs have been asked.</summary>
    void Harm(long pid, long from, double damage, bool critical, int source, int effect, bool buff, List<(long Pid, long Death)> fell, Lua.Table? told, int kind = 0, Combat.Jolt? jolt = null, bool focused = true, long broken = 0)
    {
        if (_fallen.ContainsKey(pid) || where(pid) is not { } at) return;
        var stats = statsOf(pid);
        Halt(pid);
        Wake(pid);
        var p = Fighting(pid, Environment.TickCount64);
        if ((OtherRules ?? Config.Now.Enemies).Damage is not 1 and var strength && _enemies.ContainsKey(from)) damage = Math.Round(damage * strength);
        var absorbed = Buffs.Absorb(pid, damage);
        damage = Math.Min(damage - absorbed.Sum(s => s.Amount), Math.Ceiling(p.Part * stats.Health));
        double was = p.Part;
        // Less than half a point is nothing. The sum of shares misses 0 by a hair now and then, and somebody would stand there without any health.
        p.Part = p.Part * stats.Health - damage < 0.5 ? 0 : p.Part - damage / stats.Health;
        if (p.Part <= 0 && _stage?.Saves(pid, from == pid ? 3 : _enemies.ContainsKey(from) ? 1 : 2, from, damage) is > 0 and var left) p.Part = Math.Min(1, left / stats.Health);
        var lost = p.Part <= 0 && Foes(pid, from) ? _duels[pid] : null;
        if (lost is not null) p.Part = 1 / stats.Health; // nobody falls in a duel
        if (p.Part <= 0 && _kept.TryGetValue(pid, out int times)) (p.Part, _kept[pid]) = (1, times + 1);
        messageToViewers(at.Scene, pid, World.HitMessage(from, pid, damage, source, effect, critical, buff, absorbed, kind: kind, jolt: jolt, focused: focused, broken: broken));
        if (p.Part <= 0) { _stage?.Fell(pid, from); fell.Add((pid, MarkFallen(pid, at.Scene, true))); return; }
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
        if (absorbed.Length > 0) Pace(pid);
        if (kind == 5 && _enemies.ContainsKey(from)) Burns(pid, source);
        _stage?.Changes(pid, 1458, Math.Round(was * stats.Health), Math.Round(p.Part * stats.Health));
        if (lost is not null && Foes(pid, from)) Decide(lost, from);
    }

    /// <summary>A few skills cost health. Never the last of it, the client does not begin them then. Outside of a fight it is back at once.</summary>
    void Bleed(long pid, double amount)
    {
        if (amount <= 0 || !_players.TryGetValue(pid, out var p) || p.Part <= 0 || where(pid) is not { } at) return;
        double health = statsOf(pid).Health, was = p.Part;
        p.Part = Math.Max(Math.Min(was, 1 / health), was - amount / health);
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
        _stage?.Changes(pid, 1458, Math.Round(was * health), Math.Round(p.Part * health));
    }

    /// <summary>What a phantom does counts for the Berserker it belongs to. Everybody else speaks for himself.</summary>
    long MasterOf(long who) => _stage?.CreatureOf(who) ?? who;

    /// <summary>Gives buffs to a player or an enemy. Returns the last of them.</summary>
    Buffs.Active? Bless(long owner, long from, Combat.Given[] buffs, bool dents = true)
    {
        Buffs.Active? given = null;
        // Nobody holds a boss.
        bool firm = _enemies.TryGetValue(owner, out var e) && e.Npc.Boss && from != owner;
        if (e is not null && buffs.FirstOrDefault(b => b.Buff == Combat.Taunt) is { } taunt && MasterOf(from) is var by && where(by) is not null) Provoke(e, by, taunt.Lasts); // a boss as well
        if (firm && buffs.Where(b => Combat.BuffOf(b.Buff) is { Control: not 0 }).ToArray() is { Length: > 0 } holds)
        {
            Break(e!, from);
            foreach (var b in holds) Buffs.Refused?.Invoke(owner, b.Buff, from, Buffs.Unstopped);
            // With its shell it cannot be held, but that costs the shell as much as an attack of that length.
            if (dents) Dent(e!, holds.Sum(b => Math.Clamp(b.Lasts > 0 ? b.Lasts : Combat.BuffOf(b.Buff)!.Time, 0, 6000)) / 10.0);
        }
        foreach (var b in buffs) if (b.Buff != Combat.Rescue && (!firm || Combat.BuffOf(b.Buff) is not { Control: not 0 })) given = Buffs.Give(owner, b.Buff, b.Stack, b.Lasts, from, b.Values, b.Stays, own: e is not null && from == owner); // see Raise
        if (!_enemies.ContainsKey(owner)) Pace(owner);
        return given;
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
        var might = giver is null ? MightOf(from) : null;
        double attack = might is not null ? might.Attack * Mastered(statsOf(from)) : Worth(giver!, beat.Property) * Buffs.AttackOf(from);
        if (beat.Resource == 0)
        {
            double mean = beat.Amount + (giver is not null && beat.Property == HealthOfTarget && enemy is null ? statsOf(owner).Health : attack) * beat.Ratio;
            if (enemy is null) Hurt(owner, from, mean, beat.Pure, tid, beat.Id, true, fell);
            else if (might is not null) Wound(enemy, from, might, mean, beat.Pure, tid, beat.Id, true, died);
            return;
        }
        if (enemy is not null) return;
        if (beat.Resource == 1)
            Heal(owner, (int)Math.Round(beat.Amount + Of(beat.Property, might, from, owner) * beat.Ratio), from, tid, beat.Id, true);
        else if (resourcesOf(owner) is { } r)
        {
            r.Gain(Resources.Given(beat.Resource), beat.Amount, Resources.ShareOf(beat.Property, beat.Ratio));
            frameToPlayer(owner, World.SyncUpdate, World.Resource(owner, r));
        }
    }

    /// <summary>An enemy loses health. Called with the lock held, the caller passes the dead to <see cref="Bury"/> after it.</summary>
    void Wound(Enemy e, long pid, Might might, double mean, bool pure, int source, int effect, bool buff, List<(Enemy, long[])> died, double dent = 0, Combat.Jolt? jolt = null)
    {
        if (Shrugs(e.Npc.Uid, pid, source, effect, buff)) return;
        var (damage, critical) = Blow(e, might, mean, new(pure ? 1 : 0), by: pid);
        Lose(e, pid, damage, critical, source, effect, buff, died, dent: dent, jolt: Shake(e.Npc.Uid, jolt));
    }

    /// <summary>Nothing hurts somebody at the moment. The clients show a word for it instead of a number.</summary>
    bool Shrugs(long who, long from, int source, int effect, bool buff, int kind = 0)
    {
        if (!IsImmune(who, effect)) return false;
        if (SceneOf(who) is { } scene) messageToViewers(scene, who, World.HitMessage(from, who, 0, source, effect, buff: buff, kind: kind, immune: true));
        return true;
    }

    void Lose(Enemy e, long pid, double damage, bool critical, int source, int effect, bool buff, List<(Enemy, long[])> died, (double, double)? threat = null, double dent = 0, int kind = 0, Combat.Jolt? jolt = null, bool focused = true, long broken = 0)
    {
        Wake(e.Npc.Uid);
        if (e.Npc.Dummy) damage = Count(e, pid, damage, critical);
        if (e.Guard > 0) damage = AgainstGuard(e, damage);
        damage = Math.Min(damage, e.Hp);
        if (damage >= e.Hp && !e.Ends && (e.Role is { Dying: > 0 } last ? last.Dying : e.Npc.Boss ? 0 : Combat.PartingOf(e.Npc.Tid, e.Npc.Fights)) is > 0 and var parting && _stage?.Knows(parting) == true)
        {
            // It is as good as dead, but it still has something to do.
            damage = Math.Max(0, e.Hp - 1);
            Missed(e);
            e.Airy = true;
            messageToViewers(e.Scene, pid, World.HitMessage(pid, e.Npc.Uid, damage, source, effect, critical, buff, kind: kind, focused: focused));
            Leaves(e, 1);
            Finish(e, parting, pid);
            return;
        }
        if (damage >= e.Hp && e.Role is { Shatters: > 0 and var pieces } && _stage is { ForEnemies: true } owner)
        {
            // It is in pieces, but the programs count on it: the next time the boss needs it he gives it health again.
            damage = Math.Max(0, e.Hp - 1);
            Missed(e);
            e.Airy = true;
            messageToViewers(e.Scene, pid, World.HitMessage(pid, e.Npc.Uid, damage, source, effect, critical, buff, kind: kind, focused: focused));
            Leaves(e, 1);
            owner.Take(e, pieces, 0, 1);
            return;
        }
        if (damage >= e.Hp) _stage?.Saves(e.Npc.Uid, 2, pid, damage); // the programs hear of it, but no enemy is saved: only the original server would know when to let it die
        e.Hp -= damage;
        _stage?.Changes(e.Npc.Uid, 1458, Math.Round(e.Hp + damage), Math.Round(e.Hp));
        Menace(e, pid, damage, threat ?? Combat.ThreatOf(effect));
        messageToViewers(e.Scene, pid, World.HitMessage(pid, e.Npc.Uid, damage, source, effect, critical, buff, dent: e.ShellBroken || e.MostShell <= 0 ? 0 : dent, kind: kind, jolt: jolt, focused: focused, broken: broken));
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, !e.Dead));
        if (!buff) StrikeBack(e, pid, damage);
        if (!e.Dead) { if (!buff && damage > 0) Answer(e); Dent(e, dent); return; }
        died.Add((e, [.. e.Attackers.Where(e.Threat.ContainsKey)])); // not those it has only noticed
        e.Life++;
        if (e.Role is { } role && _enemies.GetValueOrDefault(e.CalledBy) is { Dead: false } master)
        {
            foreach (int id in role.Falls) _stage?.Leave(master, id, new(e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face));
            if (role.Clears > 0) foreach (var o in _enemies.Values.Where(o => o.CalledBy == e.CalledBy && o != e && !o.Dead && Way(o.Npc, e.Npc.X, e.Npc.Y) < 250).ToArray()) Buffs.Remove(o.Npc.Uid, role.Clears);
            if (role.Becomes > 0) Appear(master, role.Becomes, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face);
        }
        if (_enemies.GetValueOrDefault(e.CalledBy) is { Dead: false, Run.Plan.ShelteredBy: var shelters } boss && shelters.TryGetValue(e.Npc.Tid, out int cover)) Buffs.Remove(boss.Npc.Uid, cover);
        if (_enemies.GetValueOrDefault(e.CalledBy) is { Dead: false, Run.Plan.Swaps: var swaps } lord && swaps.TryGetValue(e.Npc.Tid, out int blessing))
        {
            if (Buffs.Has(lord.Npc.Uid, blessing)) Buffs.Remove(lord.Npc.Uid, blessing);
            else if (_stage is { ForEnemies: true } own) own.Take(lord, blessing, 0); else Buffs.Give(lord.Npc.Uid, blessing, 1, 0, lord.Npc.Uid);
        }
        _stage?.Fell(e.Npc.Uid, pid);
        if (e.Holds is { } cage) Buffs.Remove(cage.Pid, cage.Buff);
        _stage?.Quiet(e.Npc.Uid);
        e.Deaths++;
        Fallen(e);
        Gather(e, true);
        SendAway(e);
        Calmed(e);
        TurnTo(e, 0);
        Buffs.Clear(e.Npc.Uid);
        Buffs.Release(e.Npc.Uid);
        Unhand(e.Npc.Uid, told: false);
    }

    const int BackAtOnce = 12890284; // the effect of the shields that strike back in the client's tables
    const double MostBack = 0.03; // of all health with one blow, a great one would kill its owner otherwise
    bool _strikesBack;

    /// <summary>A shield made of helpers: the more of them stand, the more of the damage comes back.</summary>
    void StrikeBack(Enemy e, long pid, double damage)
    {
        if (_strikesBack || damage <= 0 || e.Run?.Plan.Thorns is not { } thorns) return;
        int many = _enemies.Values.Count(o => o.CalledBy == e.Npc.Uid && !o.Dead && thorns.Npcs.Contains(o.Npc.Tid));
        if (many == 0) return;
        _strikesBack = true; // what somebody gives back in turn ends here
        try { Harm(pid, e.Npc.Uid, Math.Min(damage * thorns.Share * many, statsOf(pid).Health * MostBack), false, 1, BackAtOnce, false, _fell, null); }
        finally { _strikesBack = false; }
    }

    /// <summary>Whoever has called this one notices that players have defeated it.</summary>
    void Missed(Enemy e)
    {
        if (e.CalledBy == 0 || _enemies.GetValueOrDefault(e.CalledBy) is not { } caller) return;
        if (!e.Airy) caller.Run?.Fell();
        if (e.Role?.Takes is > 0 and var shield) Buffs.Lose(caller.Npc.Uid, shield, 1);
    }

    void Bury(List<(Enemy Enemy, long[] By)> died)
    {
        foreach (var (e, by) in died)
        {
            int away = e.Npc.Spirit ? SpiritsReturn ?? e.Npc.ReturnMinutes * 60_000 : e.Npc.Boss ? Config.Now.Bosses.ReturnMinutes * 60_000 : EnemiesReturn;
            e.Back = DateTime.UtcNow.AddMilliseconds(away);
            if (e.CalledBy == 0) killed(e, by); // helpers leave nothing, otherwise a boss could be used to collect
            else
                lock (_lock)
                {
                    Missed(e);
                    _stage?.Leave(e.Npc.Uid);
                    _enemies.Remove(e.Npc.Uid);
                }
            _ = Later(CorpseTime, () =>
            {
                frameToViewers(e.Scene, e.Npc.Uid, World.SyncLeave, World.Leave(e.Rider is { } rider ? [rider.Uid, e.Npc.Uid] : [e.Npc.Uid]));
                if (e.Npc.Rival || e.Npc.Event) lock (_lock) { _stage?.Leave(e.Npc.Uid); _enemies.Remove(e.Npc.Uid); }
            });
            if (e.Returns && e.Npc.Spirit) _ = Later(away, () => Reappear(e));
            else if (e.Returns && !e.Npc.Rival) _ = Later(away, () => { lock (_lock) { e.Hp = e.MaxHp; if (e.Ends) e.Ends = e.Puppet = e.Airy = false; (e.Shell, e.ShellBroken) = (e.MostShell, false); e.ShellTurn++; e.Npc = e.Home; Prepare(e); } Enter(e); });
        }
    }

    /// <summary>
    /// Somebody is there who was not there before. Some rise from the ground or fall from the sky first. Until the client hears that this is over it shows nothing else of
    /// them, so they glided or jumped from place to place without steps.
    /// </summary>
    void Enter(Enemy e)
    {
        lock (_lock)
            if (e.Npc.Text("prop_npc_action_born") != "")
            {
                int time = Math.Clamp(e.Npc.Int("prop_npc_action_born_time") is > 0 and var told ? told < 20 ? told * 1000 : told : 1500, 200, 5000);
                long life = e.Life;
                e.RisesUntil = Environment.TickCount64 + time;
                e.NextAct = Math.Max(e.NextAct, e.RisesUntil);
                _ = Later(time, () => { lock (_lock) if (e.Life == life && !e.Dead) frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Look(e.Npc.Uid, World.Rising, false)); });
            }
        Returned?.Invoke(e);
    }

    /// <summary>The defeated of a map that will return.</summary>
    public Enemy[] Away(int scene) { lock (_lock) return [.. _enemies.Values.Where(e => e.Scene == scene && e.Dead && e.Returns && e.Back > DateTime.UtcNow)]; }

    /// <summary>For the self-test: how long spirits stay away, in milliseconds.</summary>
    internal static int? SpiritsReturn { get => OwnSpiritsReturn.Now; set => OwnSpiritsReturn.Now = value; }
    static readonly Setting<int?> OwnSpiritsReturn = new(null);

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
        Enter(next);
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
