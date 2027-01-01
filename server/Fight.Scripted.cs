using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// Enemies and the programs of their skills. When which skill comes is decided on this server (Fight.Enemies.cs, and the files of the encounters). What happens then is in
/// the client's tables and programs: a frog spits bubbles, an archer calls others to the walls, a lion leaps at the place it has looked at. A skill they know nothing of,
/// or a server without them, goes by the hits of the tables as before.
/// </summary>
sealed partial class Fight
{
    /// <summary>How hard an enemy hits a player with an attack of this strength, and with this much on top. The shields take their part later.</summary>
    (double Damage, bool Critical) BlowBy(Enemy e, long pid, double strength, int kind, Stroke how, bool focused, double more = 0) =>
        BlowBy(e.Npc.Uid, pid, more + Worth(e, kind) * Buffs.AttackOf(e.Npc.Uid) * strength, how, focused);

    const int HealthOfTarget = 1001, ShellOfTarget = 1012; // TARGET_HP_MAX and TARGET_ENDURE_MAX in the client's share/enum_base

    /// <summary>
    /// Some hits of enemies take a share of all the health somebody has, however strong the enemy is: a fifth, or ten times of it, "kills at once". From the whole health on
    /// no armour helps.
    /// </summary>
    double PartOf(long pid, double share, bool pure) =>
        statsOf(pid) is var stats ? Math.Round(stats.Health * share * (pure || share >= 1 ? 1 : 1 - stats.Reduction) * Buffs.Through(pid)) : 0;

    /// <summary>An enemy gets back health.</summary>
    void Mend(Enemy e, double by)
    {
        if (e.Dead || e.Hp >= e.MaxHp) return;
        double was = e.Hp;
        e.Hp = Math.Min(e.MaxHp, e.Hp + Math.Min(by, e.MaxHp * 0.1));
        _stage?.Changes(e.Npc.Uid, 1458, Math.Round(was), Math.Round(e.Hp));
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, true));
    }

    /// <summary>A program sets the health of an enemy: ice that cracks, a boss who heals. Only the players defeat somebody, so a little always stays.</summary>
    void Leaves(Enemy e, double health)
    {
        double was = e.Hp;
        e.Hp = Math.Clamp(health, 1, e.MaxHp);
        if (e.Hp > 1 && e.Role is { Shatters: > 0 }) e.Airy = false; // whole again
        _stage?.Changes(e.Npc.Uid, 1458, Math.Round(was), Math.Round(e.Hp));
        frameToViewers(e.Scene, e.Npc.Uid, World.SyncUpdate, World.Health(e.Npc.Uid, e.Hp / e.MaxHp, true));
    }

    /// <summary>The same for a player: a boss takes his soul and leaves him a single point, for one. Nobody falls or gets up by it.</summary>
    void Leaves(long pid, double health)
    {
        if (!_players.TryGetValue(pid, out var p) || p.Part <= 0 || _fallen.ContainsKey(pid) || where(pid) is not { } at) return;
        double most = statsOf(pid).Health, was = p.Part;
        p.Part = Math.Clamp(health, 1, most) / most;
        _stage?.Changes(pid, 1458, Math.Round(was * most), Math.Round(p.Part * most));
        frameToViewers(at.Scene, pid, World.SyncUpdate, World.Health(pid, p.Part, true));
    }

    /// <summary>Whether an enemy may hit this player: those it fights and those who fight nearby.</summary>
    bool MayStrike(Enemy e, long pid) => e.Attackers.Contains(pid) || _players.ContainsKey(pid) || e.CalledBy != 0 && _enemies.GetValueOrDefault(e.CalledBy)?.Attackers.Contains(pid) == true;

    const double FarFromHome = 3500; // no leap leads further away from where it stands

    /// <summary>How much of a leap there is ground for. Otherwise a charge leads through the wall of the arena, and from there nobody gets back.</summary>
    static double Clear(Place from, Place to) => Walkways.On(from.Map)?.Clear(from.X, from.Y, from.Z, to.X, to.Y) ?? 1;

    /// <summary>
    /// An enemy glides to a place, also in the middle of a skill. While a skill runs the client does not let anybody walk, but this kind of move does not ask for that
    /// (switch 0x20, 140171F74). So one message is enough, and the figure glides there evenly. The server goes along in small steps, because its hits land on the way.
    /// </summary>
    /// <param name="frame">What the clients hear of it, if it is not the usual way of gliding.</param>
    void Slide(Enemy e, Place to, int ms, Action? there = null, byte[]? frame = null, int how = World.MoveToPosition)
    {
        var start = new Place(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face);
        if (Way(e.Home, to.X, to.Y) is > FarFromHome and var off) to = to with { X = e.Home.X + (to.X - e.Home.X) * FarFromHome / off, Y = e.Home.Y + (to.Y - e.Home.Y) * FarFromHome / off };
        if (frame is null && Clear(start, to) is < 0.999 and var clear)
            (to, ms) = (to with { X = start.X + (to.X - start.X) * clear, Y = start.Y + (to.Y - start.Y) * clear }, ms <= 1 ? ms : (int)(ms * clear));
        double length = Math.Sqrt((to.X - start.X) * (to.X - start.X) + (to.Y - start.Y) * (to.Y - start.Y));
        (e.Goal, e.Then) = (null, null);
        long life = e.Life, mine = ++e.Slides;
        Place On(double part)
        {
            var at = to with { X = start.X + (to.X - start.X) * part, Y = start.Y + (to.Y - start.Y) * part, Z = start.Z + (to.Z - start.Z) * part };
            return at with { Z = Floor.At(e.Map, at.X, at.Y, at.Z) };
        }
        frameToViewers(e.Scene, e.Npc.Uid, how, frame ?? World.MoveTo(e.Npc.Uid, OnFeet(start), OnFeet(On(1)), length / Math.Max(16, ms) * 1000));
        _ = Glide();
        async Task Glide()
        {
            for (long from = Environment.TickCount64; ; await Task.Delay(RushStep))
            {
                double part = ms <= 0 ? 1 : Math.Min(1, (Environment.TickCount64 - from) / (double)ms);
                lock (_lock)
                {
                    if (e.Dead || e.Life != life || e.Slides != mine) return;
                    var here = On(part);
                    e.Npc = e.Npc with { X = (float)here.X, Y = (float)here.Y, Z = (float)here.Z, Face = (float)to.Face };
                    if (part >= 1)
                    {
                        frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, Feet(e), Feet(e), Speed, true));
                        try { there?.Invoke(); } catch (Exception x) when (x is not OutOfMemoryException) { Program.Log("Combat: " + x); }
                        return;
                    }
                }
            }
        }
    }

    /// <summary>
    /// An enemy turns on the spot, also in the middle of a skill: a beam that goes half around the arena. The figure turns evenly by itself, and the server goes along in small
    /// steps, because the hits follow where the enemy looks.
    /// </summary>
    /// <param name="back">To where the angles get smaller. Without it to where they grow, even if that is the longer way.</param>
    void Swing(Enemy e, double to, int ms, bool back = false)
    {
        static double Whole(double a) => (a % 360 + 360) % 360;
        double from = e.Npc.Face, way = back ? -Whole(from - to) : Whole(to - from);
        long life = e.Life, mine = ++e.Swings;
        frameToViewers(e.Scene, e.Npc.Uid, World.MoveTurn, World.TurnTo(e.Npc.Uid, Feet(e), to, ms, back));
        if (ms <= 0) { e.Npc = e.Npc with { Face = (float)to }; return; }
        _ = Go();
        async Task Go()
        {
            for (long began = Environment.TickCount64; ; await Task.Delay(RushStep))
            {
                double part = Math.Min(1, (Environment.TickCount64 - began) / (double)ms);
                lock (_lock)
                {
                    if (e.Dead || e.Life != life || e.Swings != mine) return;
                    e.Npc = e.Npc with { Face = (float)((from + way * part) % 360) };
                    if (part >= 1) return;
                }
            }
        }
    }

    /// <summary>An enemy turns to somebody, the shorter way.</summary>
    void SwingTo(Enemy e, double x, double y, Func<double, double> time)
    {
        if (Way(e.Npc, x, y) < 1) return;
        double to = Math.Atan2(y - e.Npc.Y, x - e.Npc.X) * 180 / Math.PI, way = ((to - e.Npc.Face) % 360 + 540) % 360 - 180;
        if (Math.Abs(way) > 1) Swing(e, to, (int)Math.Clamp(time(Math.Abs(way)), 0, 20_000), way < 0);
    }

    sealed partial class Stage
    {
        /// <summary>The skill of an enemy as it was decided on: how strong it is, and a part of that for this time. Stays: it does not leap, whatever the table says.</summary>
        public sealed record Blow(Combat.Attack Attack, double Part, bool Stays);

        readonly Dictionary<int, bool> _known = [];
        /// <summary>Whether the tables and programs do something with this skill of an enemy that the server can follow.</summary>
        public bool Knows(int skill)
        {
            if (!ForEnemies || Closed) return false;
            if (_known.TryGetValue(skill, out bool known)) return known;
            return _known[skill] = Library.Row("skill", skill) is { } row && (Library.Program($"combat/skill/{skill}") is not null || EffectsOf(row).Any(e =>
                Library.Program($"combat/effect/{e["ID"]}") is not null || Lua.Number(e["effect_type"]) is >= 1L and <= 4L && e["IFF"] is 1L || Enumerable.Range(1, 4).Any(i => Lua.Number(e["addition_result" + i]) is long and > 0)));
        }
        IEnumerable<Lua.Table> EffectsOf(Lua.Table skill) => (skill["ie_id"] as Lua.Table)?.Pairs().Select(p => Lua.Number(p.Value) is long and > 0 and var id ? Library.Row("effect", (int)id) : null).OfType<Lua.Table>() ?? [];
        /// <summary>It moves the enemy by itself, so nobody else has to.</summary>
        public bool Leaps(int skill) => Library.Row("skill", skill) is { } row && EffectsOf(row).Any(e => Enumerable.Range(1, 4).Any(i => Lua.Number(e["addition_result" + i]) is 3L or 4L));
        /// <summary>It does not turn to its target as it begins.</summary>
        public bool KeepsLooking(int skill) => Library.Row("skill", skill)?["rotate_type"] is 3L;

        /// <summary>An enemy, or something it has put somewhere, uses a skill: everybody there sees it begin, and it takes its course here. Aside: beside another one, without a move.</summary>
        public SkillAct? Perform(Figure who, Combat.Attack attack, double part, long target, Spot aim, Lua.Table? with = null, bool stays = false, bool aside = false)
        {
            if (Closed || Row(who.Real.Uid, "skill", attack.Skill) is not { } row) return null;
            if (row["cast_target_require"] is 3L) (target, aim) = (who.Uid, who.Spot); // a skill that needs nobody is about itself (combat/module/skill, new_skill)
            long began = Wire.Moment;
            var seed = (ushort)Dice.Next(1, 65536);
            if (!aside) F.Show(who.Scene, who.Real.Uid, Wire.MoveCombat, Wire.Casting(who.Uid, who.Enemy is { } e ? Feet(e) : who.Spot.At(who.Map), attack.Skill, target, aim.At(who.Map), began, seed, with is null ? null : Wired(with, 0)));
            row = row.Copy(true);
            row["sing_time"] = (long)attack.Sing;
            if (aside) row["instant_skill"] = true;
            var act = new SkillAct(this, who, attack.Skill, row, target, aim.Copy(), with ?? new()) { Started = began, Seen = began, Same = new(seed), Blow = new(attack, part, stays || aside), Aside = aside };
            Safely(act.Program, act.Begin);
            return act;
        }

        /// <summary>An effect that no skill starts: the course of a boss names it.</summary>
        public void Spark(Enemy e, int effect, long target, Place at)
        {
            if (Closed || !ForEnemies || Of(e.Npc.Uid) is not { } by) return;
            Safely($"effect {effect}", () => Launch(by, effect, Of(target), new(at.X, at.Y, at.Z, at.Face), null, null, null, seen: true));
        }

        /// <summary>An effect of an enemy that starts at a place where nobody is any more.</summary>
        public void Leave(Enemy e, int effect, Spot at)
        {
            if (Closed || !ForEnemies || Of(e.Npc.Uid) is not { } by) return;
            var front = new Figure(this, 0) { Stands = at.Copy() };
            Safely($"effect {effect}", () => Launch(by, effect, null, at, null, null, null, seen: true, front: front));
        }

        /// <summary>A program lets somebody use a skill.</summary>
        /// <returns>0 if it begins, as in the client. Programs send a companion away when it does not.</returns>
        long Order(Figure who, int skill, object? target, object? at, Lua.Table? with)
        {
            long whom = (target as Figure)?.Uid ?? (Lua.Number(target) is long n ? n : 0);
            if (who.Dummy is { Beast: not null } beast) return beast.Use(skill, true, whom, with) ? 0 : 1;
            if (who.Real.Enemy is not { } boss)
            {
                // The clients do the same by themselves where the program lets them, but none does for a thing.
                who.Dummy?.Casts(skill, whom, SpotOf(at) ?? Of(whom)?.Spot ?? who.Spot, with);
                return who.IsPlayer && Lua.OnlyHere ? Told(who, skill, whom, at, with) : Start(who, skill, whom, at as Spot, with) is null ? 1 : 0;
            }
            if (boss.Dead) return 1;
            var attack = Scripted(Combat.AttacksOf(boss.Npc.Tid), skill);
            int late = Combat.SingAt(skill, attack.Sing, boss.Npc.Mode, Dungeons.IsRaid(boss.Map)) - attack.Sing;
            attack = attack with { Sing = attack.Sing + late, Lasts = attack.Lasts + late };
            var aim = SpotOf(at) ?? Of(whom)?.Spot ?? who.Spot;
            // Some run beside whatever it does (instant_skill): shots from its back, a circle under its feet.
            bool aside = Library.Row("skill", skill)?["instant_skill"] is { } instant && Lua.True(instant) && instant is not 0L;
            if (who.Enemy is { } own && !aside)
            {
                if (own.CalledBy != 0) own.Puppet = true;
                if (whom != own.Npc.Uid) who.LookAt(aim);
                F.Stand(own, Environment.TickCount64);
                own.NextAct = Math.Max(own.NextAct, Environment.TickCount64 + attack.Lasts + 200);
                Linger(own, attack, Environment.TickCount64);
            }
            Perform(who, attack, 1, whom, aim, with, aside: aside);
            return 0;
        }

        /// <summary>
        /// A player begins a skill only the server knows of, so his client is told as well: the great skill that calls his sword when it meets a broken shell, a blow that follows another, the
        /// way under the ground. 0 if it begins.
        /// </summary>
        long Told(Figure who, int skill, long whom, object? at, Lua.Table? with)
        {
            long began = Wire.Moment;
            var seed = (ushort)Dice.Next(1, 65536);
            var there = SpotOf(at) ?? Of(whom)?.Spot ?? who.Spot;
            F.Show(who.Scene, who.Uid, Wire.MoveCombat, Wire.Casting(who.Uid, who.Spot.At(who.Map), skill, whom, there.At(who.Map), began, seed, with is null ? null : Wired(with, 0)));
            return Start(who, skill, whom, at as Spot, with, began, began, seed) is null ? 1 : 0;
        }

        /// <summary>The skill an enemy uses ends early: 2 somebody has broken it off, 3 something else comes in between.</summary>
        public void Interrupt(long uid, int how) { if (_figures.GetValueOrDefault(uid)?.Using is { } act) Safely(act.Program, () => act.Finish(how)); }

        /// <summary>The player breaks off what he was about to cast. False if there is nothing, or if it has left his hands already.</summary>
        public bool BreakOff(long uid, int how)
        {
            if (_figures.GetValueOrDefault(uid)?.Using is not { State: < 3 } act) return false;
            Safely(act.Program, () => act.Finish(how));
            return true;
        }

        /// <summary>The fight of an enemy is over, or its life: nothing of what it has begun goes on.</summary>
        public void Quiet(long uid)
        {
            if (!_figures.TryGetValue(uid, out var who)) return;
            Interrupt(uid, 3);
            Changes(uid, 253, true, false);
            foreach (var act in who.Things.Cast<Act>().Concat(who.Shots).ToArray()) Safely(act.Program, act.End);
            who.Forgets();
            foreach (long gone in _masters.Where(m => m.Value == uid).Select(m => m.Key).ToArray()) _masters.Remove(gone);
        }

        /// <summary>The copy of a dungeon is gone.</summary>
        public void Empty(int scene)
        {
            foreach (var key in _names.Keys.Where(k => k.Item1 == scene).ToArray()) _names.Remove(key);
            foreach (var key in _sceneNotes.Keys.Where(k => k.Item1 == scene).ToArray()) _sceneNotes.Remove(key);
        }

        // ---- Whom an effect of an enemy hits ----

        const double LongWay = 800;

        /// <summary>As in combat/module/effect, get_effect_center_pos: it counts from where its target is now, which can be the enemy itself, or from the place it is meant for.</summary>
        List<Figure> ReachOf(Enemy from, EffectAct e, Func<string, double> D)
        {
            int range = (int)D("range_type"), whom = (int)D("target_relation"), needs = (int)D("target_require");
            var by = e.Owner;
            bool Works(Figure t) => t != e.Spared && !t.IsGone && t.Dummy is null && t.Scene == by.Scene && Suits(by, t, whom) && (!t.IsPlayer || F.MayStrike(from, t.Uid)) && Fits(e, t);
            if (range <= 1)
            {
                // Some are only meant for a thing (16 of target_type): it is told, and its program goes on.
                if (e.Target is { Dummy.Over: false } thing && ((int)D("target_type") & 16) != 0 && D("effect_type") == 0) return [thing];
                if (e.Target is not { } one || !Works(one)) return [];
                // Whoever has run away in time is not hit.
                bool blow = whom == 1 && D("effect_type") is >= 1 and <= 4 && e.Source is SkillAct;
                return blow && by.Spot.Way(one.Spot) > Math.Max(((SkillAct)e.Source!).Blow?.Attack.Reach ?? 0, Lua.Number(e.Source.Row["cast_distance"]) is { } far ? Math.Min(Lua.Real(far), 3000) : 0) + Follow ? [] : [one];
            }
            var at = needs == 1 ? e.At.Copy() : (e.Target ?? e.Front).Spot.Copy();
            double a = D("range_param1"), b = D("range_param2");
            if (range == 5 && e.Target is { } far2) // from where it starts to its target
            {
                at = e.Front.Spot.Copy();
                (at.W, a) = (Math.Atan2(far2.Spot.Y - at.Y, far2.Spot.X - at.X) * 180 / Math.PI, at.Way(far2.Spot));
            }
            // A rush strikes everybody on its way. Its box is as long as the way and counts from where it began, whenever it comes: most come in the middle of it or at its end.
            if (range == 4 && needs == 3 && e.Root is SkillAct { Rushed: { } rush } && Clock <= rush.Ends + 100 && rush.Length >= LongWay && Math.Abs(a - rush.Length) <= rush.Length * 0.35) at = rush.From.Copy();
            var center = Ahead(at, D("range_offset_x"), D("range_offset_y"), D("range_offset_z"));
            center.W = (at.W + D("range_offset_w") + 720) % 360;
            var here = center.At(by.Map);
            var near = new List<Figure>();
            if (whom != 1) near.AddRange(F._enemies.Values.Where(o => o.Scene == by.Scene && !o.Dead).Select(o => Of(o.Npc.Uid)!));
            if (whom is 0 or 1 or 3) near.AddRange(F.TroopOn(by.Scene).Select(Of).OfType<Figure>());
            return [.. near.Where(o => Touches(here, o, range, D, a, b) && Works(o)).OrderByDescending(o => o == e.Target).ThenBy(o => o.Spot.Way(center)).Take(Math.Clamp((int)D("max_effected"), 1, 100))];
        }

        // ---- How it moves ----

        /// <summary>
        /// The client moves its own figure with most of what it starts itself (client_move). These are started only by the programs of the server, found by the main line: to a sword thrown before
        /// (1033019), and to a target that cannot be pulled (1083018).
        /// </summary>
        static readonly HashSet<int> OnlyHere = [630705, 12340090];

        /// <summary>
        /// An effect moves whoever starts it (default/instant_effect_result_addition, 3 at once, 4 on its way): so far ahead (1) and to the side (2) of its target or of itself
        /// (3), facing somebody (4), in so many seconds or that fast (5), turned by (6). With 0 at (7) it stays if it is nearer already. The client of a player only does this by
        /// itself where the skill says so (client_move). In all other cases it waits for the server: a charge ended where it began, and a leap back did nothing.
        /// </summary>
        void Leap(EffectAct e, Figure by, Figure? target, Lua.Table p, bool atOnce)
        {
            if (by.Enemy is { Dead: true } || e.Root is SkillAct { Blow.Stays: true }) return;
            if (by.IsPlayer && by.Ally is null && !OnlyHere.Contains(e.Tid) && e.Root is SkillAct { Row: var skill } && Lua.True(skill["client_move"]) && skill["client_move"] is not 0L) return;
            if (Watched(by.Real.Uid)?.Now is { } tried) tried.Moves = true;
            double Of(long n) => Lua.Number(p[n]) is { } v ? Lua.Real(v) : 0;
            var own = by.Spot.Copy();
            var other = (OnlyHere.Contains(e.Tid) ? null : (e.Root as SkillAct)?.Kept) ?? (target is null ? e.At : target.Spot).Copy();
            string from = Lua.Show(p[3L]);
            Spot to;
            if (target is null && from == "相对目标") to = e.At.Copy();
            else if (Line(from, own, other) is { } line)
            {
                to = Along(line, Of(1), Of(2), atOnce ? Of(4) : Of(10));
                if (!atOnce && Of(7) == 0 && from == "目标到自己" && Of(1) > 0 && own.Way(other) < Of(1)) return;
            }
            else return;
            to.W = atOnce ? own.W : Facing(Lua.Show(p[4L]), own, other, to, own.W) + Of(6);
            double way = own.Way(to), time = Of(5) == 0 ? 1 : Of(5);
            int ms = atOnce ? 1 : (int)Math.Clamp(time <= 10 ? time * 1000 : way / time * 1000, 1, 10_000);
            Note(() => $"  {by.Enemy?.Npc.Tid ?? by.Uid} leaps {way:0} in {ms} ms");
            if (by.Dummy is { } thing) thing.Go(to, way / Math.Max(1, ms) * 1000, null);
            else if (by.Enemy is { } enemy)
            {
                if (e.Root is SkillAct rushing && !atOnce) { own.W = way > 1 ? Figure.Angle(own, to) : own.W; rushing.Rushed = (own, way, Clock + ms); }
                F.Slide(enemy, to.At(enemy.Map), ms);
            }
            else if (Clear(own.At(by.Map), to.At(by.Map)) is var clear) F.Carry(by.Uid, own.X + (to.X - own.X) * clear, own.Y + (to.Y - own.Y) * clear, to.Z, way * clear / ms * 1000, to.W);
        }

        /// <summary>Where a place in the tables counts from and which way: from the target to oneself or the other way round, or ahead of one of them.</summary>
        static (Spot From, double X, double Y)? Line(string how, Spot own, Spot other)
        {
            double turn = own.W * Math.PI / 180, there = other.W * Math.PI / 180;
            return how switch
            {
                "相对自己" => (own, Math.Cos(turn), Math.Sin(turn)),
                "相对目标" => (other, Math.Cos(there), Math.Sin(there)),
                "目标到自己" => (other, own.X - other.X, own.Y - other.Y),
                "自己到目标" => (own, other.X - own.X, other.Y - own.Y),
                _ => null,
            };
        }

        static Spot Along((Spot From, double X, double Y) line, double ahead, double side, double up)
        {
            double length = Math.Sqrt(line.X * line.X + line.Y * line.Y);
            return length < 0.01 ? line.From.Copy() : new Spot(line.From.X + (line.X * ahead - line.Y * side) / length, line.From.Y + (line.Y * ahead + line.X * side) / length, line.From.Z + up);
        }

        static double Facing(string how, Spot own, Spot other, Spot at, double usual)
        {
            double Towards(Spot to) => at.Way(to) < 1 ? own.W : Math.Atan2(to.Y - at.Y, to.X - at.X) * 180 / Math.PI;
            return how switch { "同自己" => own.W, "面对目标" => Towards(other), "背对目标" => Towards(other) + 180, "面对自己" => Towards(own), _ => usual };
        }

        // ---- Whom it calls and what it says ----

        const int MostCalled = 60; // by one enemy at a time
        Act? _speaks; // whose program is running at the moment

        /// <summary>A program calls somebody who fights for the enemy. Null if it is up to the file of the encounter.</summary>
        Figure? Summon(Figure by, int tid, Spot at, double face, double life)
        {
            // On behalf of a player it is a buff or something else a boss has given him.
            var from = by.Real.Enemy ?? F._enemies.Values.Where(e => e.Scene == by.Scene && !e.Dead && e.Attackers.Contains(by.Real.Uid)).OrderByDescending(e => e.Npc.Boss).ThenBy(e => Way(e.Npc, by.Spot.X, by.Spot.Y)).FirstOrDefault();
            if (from is not { Dead: false }) return null;
            var boss = from.CalledBy != 0 && F._enemies.GetValueOrDefault(from.CalledBy) is { } first ? first : from;
            if (boss.Run?.Plan.Forms.Values.Any(f => f.Rider?.Npc == tid) == true) return null;
            var theirs = F._enemies.Values.Where(o => o.CalledBy == boss.Npc.Uid).ToArray();
            if (theirs.Length >= MostCalled)
            {
                // Rocks and the like that nobody has touched stay for the whole fight. The oldest one makes room, somebody new may be needed.
                if (theirs.Where(o => o.Airy && !o.Unseen && o.Role is null).MinBy(o => o.Npc.Uid) is not { } old) return null;
                F.Dismiss(old);
            }
            if (Combat.Create(tid, new Place(boss.Map, at.X, at.Y, at.Z, face)) is not { } npc) { Tell($"there is no NPC {tid} to call"); return null; }
            // The file says how much health they have if it names the skill whose program calls them. For those with a common file its first number is enough.
            int named = Choreography.Of(tid, boss.Npc.Fights) is { } common && common.Also.Contains(tid) ? common.Boss : tid;
            npc = AsHelper(boss, npc, boss.Run?.Plan.Phases.SelectMany(p => p.Steps).FirstOrDefault(s => (s.Spawn == tid || s.Spawn == named) && s.By != 0)?.Health ?? 0);
            var helper = new Enemy(npc with { X = (float)at.X, Y = (float)at.Y, Z = (float)Floor.At(boss.Map, at.X, at.Y, at.Z), Face = (float)face, Level = boss.Npc.Level, Mode = boss.Npc.Mode, Like = boss.Npc.Like }, boss.Map, boss.Scene)
                { CalledBy = boss.Npc.Uid, NextAct = Environment.TickCount64 + 1000 };
            bool No(string what) => npc.Template.TryGetValue(what, out var set) && set.ValueKind is System.Text.Json.JsonValueKind.Number or System.Text.Json.JsonValueKind.False;
            foreach (var (what, property) in new[] { ("prop_npc_selectable", 58), ("prop_npc_hover", 59), ("prop_npc_show_bar", 67), ("prop_npc_show_name", 68) }) if (No(what)) helper.Seen[property] = false;
            helper.Airy = No("prop_npc_selectable");
            helper.Role = Choreography.Of(tid, boss.Npc.Fights);
            if (helper.Role is { Airy: true }) (helper.Airy, helper.Seen[58]) = (true, false);
            if (helper.Role is { Carried: > 0 }) helper.Seen[51] = true; // the clients offer to use it
            helper.Puppet = helper.Airy || Combat.AttacksOf(tid).Length == 0;
            helper.Attackers.UnionWith(boss.Attackers);
            if (_speaks is BuffAct { Owner: { IsPlayer: true } caught } cage && Buffs.KindOf(cage.Tid) is { Control: not 0 }) helper.Holds = (caught.Uid, cage.Tid);
            F._enemies[helper.Npc.Uid] = helper;
            boss.Called.Add(tid);
            F.Enter(helper);
            Note(() => $"  calls NPC {tid} at {at.X:0} {at.Y:0}{(life > 0 ? $" for {life:0} ms" : "")}");
            var figure = Of(helper.Npc.Uid)!;
            if (life > 0) figure.Vanish(helper.Role is { Shatters: > 0 } ? life * 1.5 : life); // the boss counts on them, and after a broken shell he may come late
            return figure;
        }

        /// <summary>
        /// Somebody says a line. The program names the channel and the words of the original with the sound, the client's own files know the words in the player's language.
        /// What a program tells a player is for him alone: why his skill does not begin, for one. The client translates those words itself.
        /// </summary>
        void Speak(Figure who, object?[] a)
        {
            if (who.IsPlayer)
            {
                if (N(a, 1) is >= 59 and <= 69 and var line && T(a, 2) is { Length: > 0 and < 400 } words)
                    F.Send(who.Uid, Wire.ScriptFrame, Pickle.Pack(Wire.ChatMessage, line, "", new LText($"L(\"{words.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n")}\")"), null));
                return;
            }
            if (who.Enemy is not { } e || Sound().Match(T(a, 2)) is not { Success: true } sound) return;
            var (text, voice) = Voices.Of(sound.Groups[1].Value);
            if (text != "") F.Say(e.Scene, e.Npc.Uid, Wire.Speech(e.Npc.Uid, e.Run?.Plan.Name ?? "", text));
            F.Say(e.Scene, e.Npc.Uid, Wire.Voice(e.Npc.Uid, voice));
        }
        [System.Text.RegularExpressions.GeneratedRegex("""event=\\?["']+(event:[^"'\\\]]+)""")] private static partial System.Text.RegularExpressions.Regex Sound();

        // Skills a program has given to a player for a while, with a button of their own beside the bars
        readonly Dictionary<long, HashSet<int>> _lent = [];
        public bool Lends(long pid, int skill) => !Closed && (_lent.GetValueOrDefault(pid)?.Contains(skill) == true || OnBar(pid, skill));

        /// <summary>
        /// A program calls a function that a window of the client offers (message 714): a guiding line, an icon that lights up, scenery that moves. The buttons for extra skills
        /// come the same way: whoever is shown one may use that skill without having learned it, until the program takes it away again.
        /// </summary>
        void Invoke(Figure who, object?[] a)
        {
            var (window, function) = (T(a, 1), T(a, 2));
            if (window == "SHORTCUTS" && N(a, 3) == 1 && N(a, 4) is > 0 and <= int.MaxValue and var skill)
            {
                if (!_lent.TryGetValue(who.Uid, out var mine)) _lent[who.Uid] = mine = [];
                if (function == "SetSpecialShortcuts") mine.Add((int)skill); else mine.Remove((int)skill);
            }
            F.Send(who.Uid, Wire.ScriptFrame, Pickle.Pack([714L, window, function, .. a.Skip(3).Select(Wired)]));
        }

        /// <summary>A program lets a player struggle. If he makes it in time, the function it has named goes on with him.</summary>
        void Try(Figure who, int times, int ms, object? does, object? with)
        {
            if (_speaks is not { } act) return;
            F.Try(who.Uid, times, ms, () => { if (does is not null) Safely(act.Program, () => act.Call(does, who, with)); });
        }

        // ---- What mostly their programs ask for ----

        readonly Dictionary<(int, string), long> _names = [];
        public void Name(int scene, string name, long uid) => _names[(scene, name)] = uid;
        /// <summary>Writes down who a helper is, under the first number nobody alive has.</summary>
        public void Enlist(int scene, string name, long uid)
        {
            for (int n = 1; n <= MostCalled; n++)
                if ((scene, name.Replace("#", n.ToString())) is var key && !(Lua.Number(_sceneNotes.GetValueOrDefault(key)) is long there && F._enemies.GetValueOrDefault(there) is { Dead: false })) { _sceneNotes[key] = uid; return; }
        }
        readonly Dictionary<(int, string), object?> _sceneNotes = []; // most of them are for the achievements

        /// <summary>Some functions fill a table they are given, all of them return one.</summary>
        static Lua.Table Into(object? given, IEnumerable<object?> all)
        {
            if (given is not Lua.Table t) return Lua.Table.Of([.. all]);
            foreach (var one in all) t.Add(one);
            return t;
        }

        /// <summary>Places around another one or in front of it, as combat/combat_interface draws them: the same ones on every client.</summary>
        Lua.Table Scattered(Act act, Spot at, double least, double most, int parts, double many, double angle, double? turn)
        {
            var all = new Lua.Table();
            parts = Math.Clamp(parts, 1, 60);
            long wide = (long)Math.Ceiling(angle / parts * 100);
            int each = (int)Math.Clamp(Math.Ceiling(many / parts), 1, 200);
            var from = turn is { } more ? new Spot(at.X, at.Y, at.Z, at.W - angle / 2 + more) : new Spot(at.X, at.Y, at.Z);
            for (int p = 1; p <= parts; p++)
            {
                var here = new Lua.Table();
                for (int n = 0; n < each; n++)
                {
                    double way = Lua.Real(RollSame(act, [wide * (p - 1), wide * p], 0)) / 100 * Math.PI / 180, far = Math.Sqrt(Math.Max(0, Lua.Real(RollSame(act, [Square(least), Square(most)], 0))));
                    var to = Ahead(from, Math.Cos(way) * far, Math.Sin(way) * far, 0);
                    here.Add(new Spot(to.X, to.Y, to.Z, turn is null ? at.W : from.W));
                }
                all.Add(here);
            }
            return all;
            static object Square(double v) => v == Math.Floor(v) ? (long)(v * v) : v * v;
        }

        sealed partial class Stadium
        {
            /// <summary>The players here who are alive.</summary>
            Lua.Table Players(double near = 0, Spot? at = null) => Lua.Table.Of([.. S.F.PlayersOn(who.Scene).Select(p => (object?)S.Of(p)).OfType<Figure>().Where(p => !p.IsGone && (at is null || p.Spot.Way(at) <= near))]);

            static Dictionary<string, Func<Stadium, object?[], object?>> OfEnemies => new()
            {
                ["IsWildScene"] = (t, _) => t.Who.Scene == t.Who.Map,
                ["GetInstanceDifficulty"] = (t, _) => (long)(t.Who.Real.Enemy?.Npc.Mode ?? t.S.F._enemies.Values.FirstOrDefault(e => e.Scene == t.Who.Scene)?.Npc.Mode ?? 1), ["GetMaxPlayerNum"] = (t, _) => Dungeons.IsRaid(t.Who.Map) ? 10L : 5L,
                ["GetNpcByNickName"] = (t, a) => t.S.Named(t.Who, T(a, 1)), ["GetActorByNickName"] = (t, a) => t.S.Named(t.Who, T(a, 1)),
                // which one, on whose behalf, where, facing where, for how long, and as the eleventh its name
                ["CreateNpc"] = (t, a) =>
                {
                    if (t.Who.IsPlayer && Creatures.ContainsKey((int)N(a, 1))) return t.S.CallCreature(t.Who, (int)N(a, 1), SpotOf(V(a, 3)) ?? t.Who.Spot, D(a, 4), D(a, 5));
                    if (t.Who.IsPlayer && IsBeast(N(a, 1))) return t.S.CallBeast(t.Who, (int)N(a, 1), SpotOf(V(a, 3)) ?? t.Who.Spot, D(a, 4));
                    if (t.S.Summon(t.Who, (int)N(a, 1), SpotOf(V(a, 3)) ?? t.Who.Spot, D(a, 4), D(a, 5)) is not { } called) return null;
                    // Called on behalf of a player it is his own tormentor (the claws of the Heart Demon, one for each).
                    if (called.Enemy is { } his && t.S.Of(V(a, 2) is Figure whose ? whose.Real.Uid : N(a, 2)) is { IsPlayer: true } victim) his.Locked = victim.Uid;
                    if (T(a, 11) is { Length: > 0 } nick) t.S._names[(t.Who.Scene, nick)] = called.Uid;
                    return called;
                },
                ["GetAllPlayersNonwild"] = (t, _) => t.Players(), ["GetAllPlayersWild"] = (t, _) => t.Players(), ["GetPlayersInRange"] = (t, a) => t.Players(D(a, 2, 1000), SpotOf(V(a, 1)) ?? t.Who.Spot),
                // The zones of the maps are not in the client. Those of a boss are the place he fights at.
                ["GetActorsByTrigger"] = (t, _) => Lua.Table.Of([.. t.S.Near(t.Who, 3, t.Who.Spot, 6000, 0)]),
                ["SetCustomValue"] = (t, a) => { if (a.Length > 2) t.S._sceneNotes[(t.Who.Scene, Figure.Key(a, 1, a.Length - 1))] = a[^1]; return null; }, ["GetCustomValue"] = (t, a) => Figure.Key(a, 1, a.Length) is var key && t.S._sceneNotes.TryGetValue((t.Who.Scene, key), out var noted) ? noted : Figure.Counted(key),
                ["GetAttachedGroundZ"] = (t, a) => t.Who.Ground(SpotOf(V(a, 1)) ?? t.Who.Spot).Z, ["SetFightNpcFightPos"] = (_, _) => null, ["UnSetSpanMask"] = (_, _) => null, ["Trail_IsTrailDungeon"] = (_, _) => false, ["SetFightNpcFightingMessage"] = (_, _) => null, ["SetFightNpcAvoidArea"] = (_, _) => null, ["SetSceneAreaGroup"] = (_, _) => null, ["SetSceneZoneVisible"] = (_, _) => null,
            };
        }
        /// <summary>Places of a map the programs ask for by name. Their outlines were on the original server. These are circles around the points the programs themselves send somebody to.</summary>
        static readonly Dictionary<(int Map, string Name), (double X, double Y, double Z, double Wide)> Areas = new()
        {
            [(1049, "boss4_0")] = (330, 48700, -2560, 2900), [(1049, "boss4_1")] = (-4462, 50157, -1390, 1900), [(1049, "boss4_2")] = (4770, 46761, 370, 1900), [(1049, "boss4_3")] = (380, 52449, 2020, 3800),
        };

        static bool Inside(Figure f, string area) => area.EndsWith("trigger", StringComparison.Ordinal)
            || Areas.TryGetValue((f.Map, area), out var there) && f.Spot is var at && Math.Abs(at.Z - there.Z) < 700 && Math.Sqrt((at.X - there.X) * (at.X - there.X) + (at.Y - there.Y) * (at.Y - there.Y)) < there.Wide;

        /// <summary>
        /// Somebody by the name the programs have given it. The bosses have theirs from the scripts of the dungeons, which only the original server had. So a name with "boss" is
        /// the one who asks or the one it fights for, and the middle of its place of fight is where it stood at first.
        /// </summary>
        Figure? Named(Figure who, string name)
        {
            if (_names.TryGetValue((who.Scene, name), out long uid) && F._enemies.ContainsKey(uid)) return Of(uid);
            if (name != "" && F._enemies.Values.FirstOrDefault(e => e.Scene == who.Scene && !e.Dead && e.Npc.Text("prop_base_name") == $"L(\"{name}\")") is { } called) return Of(called.Npc.Uid);
            if (name.Length > 1 && F._enemies.Values.FirstOrDefault(e => e.Scene == who.Scene && !e.Dead && (e.Run?.Plan ?? Choreography.Of(e.Npc.Tid, e.Npc.Fights))?.Names.Contains(name) == true) is { } known) return Of(known.Npc.Uid);
            // The original server gave its bosses names of their own, often with a title in front: "Prince Yunqing" is Yunqing.
            if (name.Length > 1 && F._enemies.Values.FirstOrDefault(e => e.Scene == who.Scene && !e.Dead && e.Npc.Boss && e.Npc.Text("prop_base_name") is ['L', '(', '"', .. var own, '"', ')'] && own.Split('·', '：')[0] is { Length: > 1 } part && (name.Contains(part) || part.Contains(name))) is { } titled) return Of(titled.Npc.Uid);
            if (!name.StartsWith("boss", StringComparison.Ordinal)) return null;
            var boss = who.Real.Enemy is { } own ? own.CalledBy != 0 ? F._enemies.GetValueOrDefault(own.CalledBy) ?? own : own
                : F._enemies.Values.Where(e => e.Scene == who.Scene && !e.Dead && e.Attackers.Count > 0).OrderByDescending(e => e.Npc.Boss).ThenBy(e => Way(e.Npc, who.Spot.X, who.Spot.Y)).FirstOrDefault();
            if (boss is null) return null;
            return name.Contains("cent", StringComparison.Ordinal) ? new Figure(this, 0) { Stands = new(boss.Home.X, boss.Home.Y, boss.Home.Z, boss.Home.Face) } : Of(boss.Npc.Uid);
        }

        /// <summary>Whom an enemy means, as its programs say it: "random_ranger", "far_no_now" … If there is nobody like that, it can be anybody.</summary>
        Figure[] Meant(Figure by, string how)
        {
            var all = by.Threats.Select(Of).OfType<Figure>().Where(p => !p.IsGone).ToArray();
            var words = how.Split('_');
            bool Not(string word) => Array.IndexOf(words, word) is > 0 and var at && words[at - 1] == "no";
            bool Is(string word) => words.Contains(word) && !Not(word);
            if (how is "" or "now") return by.Target is { } now ? [now] : all[..Math.Min(1, all.Length)];
            var fit = all.Where(p =>
            {
                var (role, shoots) = p.Person is { } who ? (Combat.RoleOf(who.Vocation, who.Mastery), Combat.Shoots(who.Vocation, who.Mastery)) : (Combat.Damager, false);
                return !(Not("now") && p == by.Target) && !(Not("tank") && role == Combat.Tank) && !(Is("tank") && role != Combat.Tank) && !(Is("dps") && role != Combat.Damager)
                    && !(Is("heal") && role != Combat.Healer) && !(Is("ranger") && !shoots) && !(Is("melee") && shoots);
            }).ToArray();
            if (fit.Length == 0) fit = all;
            if (Is("far")) return [.. fit.OrderByDescending(p => p.Spot.Way(by.Spot))];
            if (Is("near")) return [.. fit.OrderBy(p => p.Spot.Way(by.Spot))];
            if (Is("hp")) return [.. fit.OrderByDescending(p => Is("max") ? p.Health : -p.Health)];
            Dice.Shuffle(fit);
            return fit;
        }

        /// <summary>How fast something has to be thrown at an angle to come down at a place, and how long it flies (share/design_share). Things that fly fall with 2000 times their weight.</summary>
        static double Throw(Spot from, Spot to, double angle, double weight)
        {
            double way = from.Way(to), up = Math.Tan(angle * Math.PI / 180), high = (to.Z - from.Z - way * up) / Math.Max(1, way * way);
            return high >= 0 ? 0 : Math.Sqrt(2 * 2000 * weight * -(up * up) / (4 * high)) / Math.Sin(angle * Math.PI / 180);
        }

        /// <summary>
        /// Things that fly away in a fan (combat/barrage.share): who, at whom, for which program, which thing, when the first one and after what time each further one comes, how many, from
        /// this angle to that one, 1 the other way round, seen from where, how far away they begin, and how much each is turned.
        /// </summary>
        void Barrage(object?[] a)
        {
            if (V(a, 0) is not Figure who || (V(a, 2) as Act ?? (V(a, 2) as Item)?.Act) is not { } by) return;
            int tid = (int)N(a, 3), count = (int)Math.Clamp(N(a, 6, 1), 1, 60);
            double first = D(a, 4), then = D(a, 5), from = D(a, 7), to = D(a, 8), away = D(a, 11), turned = D(a, 12);
            bool back = N(a, 9) != 0;
            if (!back && to < from) to += 360; else if (back && from < to) to -= 360;
            var at = V(a, 10) is Spot side ? Beside(who.Spot, side.X, side.Y, side.Z) : who.Spot;
            for (int i = 0; i < count; i++)
            {
                double angle = at.W + from + (count > 1 ? i * (to - from) / (count - 1) : 0);
                var place = Polar(at, angle, away);
                place.W = angle + turned;
                double after = first + then * i;
                if (after <= 0) Put(who, tid, place, null, who.Uid, by);
                else Later(after, () => { if (!by.Over) Put(who, tid, place, null, who.Uid, by); });
            }
        }

        public sealed partial class Figure
        {
            static Dictionary<string, Func<Figure, object?[], object?>> OfEnemies => new()
            {
                // at once, how, where, what to do there and when something is in the way, one unused, how fast. Or at once, how, where, in what time, what to do there
                ["MoveToPos"] = (f, a) => { if (SpotOf(V(a, 3)) is { } to) f.Go(to, D(a, 7) is > 0 and var speed ? speed : Normal, V(a, 4), V(a, 6)); return null; }, ["StopMove"] = (f, _) => { f.Go(f.Spot, Normal, null); return null; },
                // On and on in a direction, so far at most. The program that lets a bird circle its nest turns it a little every time. 1638 is how fast.
                ["MoveToAngle"] = (f, a) => { double turn = D(a, 3) * Math.PI / 180, far = D(a, 4, 300); var here = f.Spot; f.Go(new(here.X + Math.Cos(turn) * far, here.Y + Math.Sin(turn) * far, here.Z, D(a, 3)), f._set.GetValueOrDefault(1638) is { } fast && Lua.Number(fast) is { } n && Lua.Real(n) > 0 ? Lua.Real(n) : 500, null); return null; },
                ["MoveToPosByTime"] = (f, a) => { if (SpotOf(V(a, 3)) is { } to) f.Go(to, f.Spot.Way(to) / Math.Max(0.02, D(a, 4, 1000) / 1000), V(a, 5)); return null; },
                ["JumpToPos"] = (f, a) => { if (SpotOf(V(a, 1)) is { } to) f.Go(to, f.Spot.Way(to) / Math.Max(0.05, D(a, 2, 1000) / 1000), null); return null; },
                ["BlinkToPositionWithDelayTimeMs"] = (f, a) => { if (SpotOf(V(a, 1)) is { } to) if (f.Dummy is { Beast: not null } beast) beast.Put(to); else if (f.Enemy is { } e) f.S.F.Slide(e, to.At(e.Map), 1);
                    // The client leaves this to the server, also for its own figure: back to a phantom (1063022) and to where one came from (1083514)
                    else if (f.IsPlayer) f.S.F.Blink(f.Uid, to.X, to.Y, to.Z); return null; },
                ["BlinkToPositionWithBlackScreen"] = (f, a) => { if (f.IsPlayer && SpotOf(V(a, 1)) is { } to) f.S.F.Blink(f.Uid, to.X, to.Y, to.Z, dark: true); return null; },
                // to somebody: with so many degrees in a second, or in so many ms. To an angle: in so many ms, and whether to where the angles get smaller
                ["RotateToActorBySpeed"] = (f, a) => { if (SpotOf(V(a, 1)) is { } to && f.Enemy is { } e) f.S.F.SwingTo(e, to.X, to.Y, far => far / Math.Max(1, D(a, 2, 360)) * 1000); return null; },
                ["SetAngleToActor"] = (f, a) => { if (SpotOf(V(a, 1)) is { } to && f.Enemy is { } e) f.S.F.SwingTo(e, to.X, to.Y, _ => D(a, 2)); return null; },
                ["RotateToAngle"] = (f, a) => { if (f.Enemy is { } e) f.S.F.Swing(e, D(a, 1) % 360, (int)Math.Clamp(D(a, 2), 0, 60_000), Lua.True(V(a, 3))); return null; }, ["GetInitPos"] = (f, _) => f.Enemy is { } e ? new Spot(e.Home.X, e.Home.Y, e.Home.Z, e.Home.Face) : f.Spot,
                ["GetAttachedGroundZ"] = (f, a) => f.Ground(SpotOf(V(a, 1)) ?? f.Spot).Z,
                // whom it knows: the first is the one it attacks, 0 means any, below 0 it counts from the end
                ["GetActorInThreatList"] = (f, a) => f.Threats is { Length: > 0 } all ? N(a, 1, 1) switch { 0 => f.S.Meant(f, "random").FirstOrDefault(), < 0 => f.S.Of(all[^1]), var n => n <= all.Length ? f.S.Of(all[n - 1]) : null } : null,
                ["GetActorsRandomInThreatList"] = (f, a) => Into(V(a, 1), f.Threats.OrderBy(_ => f.S.Dice.Next()).Take((int)Math.Clamp(N(a, 2, 1), 0, 40)).Select(p => (object?)f.S.Of(p))),
                ["SearchActorsAround"] = (f, a) => Lua.Table.Of([.. f.S.Near(f, 3, f.Spot, D(a, 1, 1000), 0)]), ["GetViewPlayers"] = (f, _) => Lua.Table.Of([.. f.S.F.PlayersOn(f.Scene).Select(p => (object?)f.S.Of(p)).OfType<Figure>()]),
                ["GetSlaveNpcs"] = (f, _) => Lua.Table.Of([.. f.S.F._enemies.Values.Where(e => e.CalledBy == f.Uid && !e.Dead).Select(e => (object?)f.S.Of(e.Npc.Uid))]),
                ["RemoveAllBuffs"] = (f, _) => { if (!f.IsPlayer) f.S.F.Buffs.Clear(f.Real.Uid); return null; },
                ["IsInTrigger"] = (f, a) => Inside(f, T(a, 1)), ["IsInTriggers"] = (f, a) => V(a, 1) is Lua.Table areas && Enumerable.Range(1, areas.Length).Any(i => areas[(long)i] is string area && Inside(f, area)), ["IsJumping"] = (f, _) => f.IsPlayer && f.S.F.Leaps(f.Uid), ["IsRangedMastery"] = (f, _) => f.Real.Person is { } p && Combat.Shoots(p.Vocation, p.Mastery), ["RemoveActorFromThreatList"] = (f, a) => { f.Enemy?.Threat.Remove(Whom(a)); return null; }, ["ClearThreatList"] = (f, _) => { if (f.IsPlayer) f.S.F.LoseSightOf(f.Uid); return null; }, ["CopyThreat"] = (_, _) => null,
                // what a class fights with: 1 strength, 2 magic, 3 it protects, 4 it heals
                ["CheckProperty"] = (f, _) => f.Real.Person is { } p && Combat.MainOf(p.Vocation) == "prop_num_add_tech" ? 20L : 17L, // which kind of attack the class has
                ["GetMasteryPropType"] = (f, _) => f.Real.Person is { } p ? Combat.RoleOf(p.Vocation, p.Mastery) switch { Combat.Tank => 3L, Combat.Healer => 4L, _ => Combat.MainOf(p.Vocation) == "prop_num_add_tech" ? 2L : 1L } : 0L,
                // how it acts
                ["AI_GetActualTarget"] = (f, a) => a.Length < 2 ? f.Target : Lua.True(V(a, 2)) ? Lua.Table.Of([.. f.S.Meant(f, T(a, 1))]) : f.S.Meant(f, T(a, 1)).FirstOrDefault(), ["AI_GetPhase"] = (f, _) => f.Enemy?.Run?.Number ?? 1L, ["AI_SkillCDReset"] = (_, _) => null, ["AI_SkillCDGap"] = (_, _) => null, ["AI_ResetPlayerAITemplate"] = (_, _) => null, ["AI_FireEvent"] = (_, _) => null, ["AI_SetSkillActionTime"] = (_, _) => null,
                ["AI_SetInstantPetSkillTID"] = (f, a) => { if (f.Dummy is { Beast: not null } beast) beast.Order((int)N(a, 1), true); return null; }, ["AI_AddSkillToPetSkillQueue"] = (f, a) => { if (f.Dummy is { Beast: not null } beast) beast.Order((int)N(a, 1), false); return null; },
                ["AI_SetPetCombatRadius"] = (_, _) => null, ["AI_FireEvent"] = (_, _) => null,
                ["AI_SetActionTime"] = (f, a) => { if (f.Enemy is { } e) e.NextAct = Environment.TickCount64 + Math.Clamp(N(a, 1), 0, 60_000); return null; },
                ["HasTimer"] = (f, a) => f._timers.ContainsKey(T(a, 1)), ["GetTimerRemainingTimeMS"] = (f, a) => f._timers.TryGetValue(T(a, 1), out var runs) ? Math.Max(0, runs.Ends - Clock) : 0L, ["KeepRotateToActor"] = (f, a) => { if (SpotOf(V(a, 1)) is { } to) f.LookAt(to); return null; }, ["StopRotate"] = (_, _) => null,
                ["GetBindSlaveUID"] = (f, a) => f.S.F.OnSeat(f.Uid, (int)N(a, 1)) is > 0 and var one ? one : null, ["GetBindPosOffset"] = (_, _) => new Spot(0, 0, 0), ["SetFightingMessage"] = (_, _) => null, ["DisablePlayerSkillInvincible"] = (_, _) => null,
                ["RemoveAOIDummy"] = (_, _) => null, ["SetSceneAreaGroup"] = (_, _) => null, ["SetSceneZoneVisible"] = (_, _) => null,
                ["Say"] = (f, a) => { f.S.Speak(f, a); return null; }, ["GetAnimLength"] = (_, _) => 0L, ["DelayCall"] = (f, a) => { if (V(a, 2) is { } does) f.Wait(D(a, 1), does, null, null); return null; },
                ["SetDummyTrackingTarget"] = (f, a) => { f.Dummy?.Hunt(Whom(a)); return null; },
                ["SetDelayKillTimeMS"] = (f, a) => { if (f.Dummy is null) f.Vanish(Math.Max(1, D(a, 1))); return null; }, ["Kill"] = (f, _) => { if (f.Dummy is null) f.Perish(); return null; },
                // A copy of a player: the programs hand his looks over as a table, here it only says whose they are.
                ["GetPlayerEquips"] = (f, _) => new Lua.Table { ["of"] = f.Real.Uid },
                ["CloneEquips"] = (f, a) => { f.DressAs(Lua.Number((V(a, 1) as Lua.Table)?["of"]) is long pid ? pid : 0); return null; },
                ["AI_SetForceAttack"] = (_, _) => null, // whoever has been called fights anyway
                ["SetNickName"] = (f, a) => { if (T(a, 1) is { Length: > 0 } nick) f.S._names[(f.Scene, nick)] = f.Uid; return null; }, ["GetNickName"] = (f, _) => f.S._names.FirstOrDefault(n => n.Value == f.Uid).Key.Item2 ?? f.Enemy?.Run?.Plan.Names.FirstOrDefault() ?? "",
                // Its body and its set of moves come from the file of the encounter, see Choreography.Form.
                ["SetNewModel"] = (_, _) => null, ["SetActionStateTID"] = (_, _) => null, ["SetCombatActionStateTID"] = (_, _) => null, ["SetNamePos"] = (_, _) => null, ["EnableClientFastSync"] = (_, _) => null, ["SetSpanMask"] = (_, _) => null,
                ["UnSetSpanMask"] = (_, _) => null, ["SetInvincibleLevel"] = (f, a) => { f.S.F.Buffs.Shelter(f.Real.Uid, D(a, 1)); return null; }, ["SetCampOverlapID"] = (_, _) => null, ["SetCampCoverID"] = (_, _) => null, ["DelayAdjustCamera"] = (_, _) => null, ["RemoveCampOverlapID"] = (_, _) => null, ["SetInteractable"] = (_, _) => null, ["SetOrientation"] = (_, _) => null,
            };

            /// <summary>It goes to a place. A player is carried there, whatever he does himself.</summary>
            /// <summary>It goes somewhere. A program can name a function for when it is there, which gets the one who walked and what the program gave along.</summary>
            public void Go(Spot to, double speed, object? then, object? with = null)
            {
                string program = S._program;
                void There() { if ((then is string name ? S.World(program)?[name] : then) is { } does) S.Safely(program, () => S.Call(does, program, [this, with])); }
                if (Dummy is { } d) d.Go(to, speed, then is null ? null : There);
                else if (Enemy is { Dead: false } e) S.F.Slide(e, new(e.Map, to.X, to.Y, to.Z, Spot.Way(to) > 1 ? Angle(Spot, to) : e.Npc.Face), (int)Math.Clamp(Spot.Way(to) / Math.Max(1, speed) * 1000, 1, 60_000), then is null ? null : There);
                else if (IsPlayer)
                {
                    S.F.Carry(Uid, to.X, to.Y, to.Z, speed);
                    if (then is not null) S.Later(Math.Clamp(Spot.Way(to) / Math.Max(1, speed) * 1000, 1, 60_000), There);
                }
            }

            /// <summary>It is gone after a while: a thing, or somebody an enemy has called.</summary>
            public void Vanish(double ms)
            {
                if (Dummy is { } d) { d.Last(ms); return; }
                if (Enemy is not { CalledBy: not 0 } e) return;
                S.Later(ms, () => { if (!e.Dead && S.F._enemies.GetValueOrDefault(Uid) == e) S.F.Dismiss(e); });
            }

            /// <summary>Whether a program belongs to a class of players: their skills, passives and buffs have numbers from 1010000 on.</summary>
            static bool IsOfClass(string program) => int.TryParse(program[(program.LastIndexOf('/') + 1)..], out int id) && id is >= 1_010_000 and < 1_130_000;

            /// <summary>A program makes an end of somebody an enemy has called. If the file of the encounter gives him a last skill, he uses that first.</summary>
            void Perish()
            {
                if (Enemy is { Dead: false, Role.Last: > 0 and var last } e) S.F.Finish(e, last); else Vanish(1);
            }

            /// <summary>The fight is over: what the programs remember of it is gone, and nothing waits any more.</summary>
            public void Forgets() { Plain(); _notes.Clear(); _set.Clear(); _timers.Clear(); }

            // ---- What the clients see of it ----

            // The programs of the original server change properties, and the clients were told: the body (2), hidden (19), whether one can use (51), attack (53), select (58) or point at it (59),
            // its health bar (67) and name (68), the weapons (72, 73), its size (216), its set of moves (224) and the part of the music (456).
            static readonly Dictionary<int, char> Seen = new() { [2] = 's', [19] = 'i', [51] = 'b', [53] = 'b', [58] = 'b', [59] = 'b', [67] = 'b', [68] = 'b', [72] = 's', [73] = 's', [216] = 'n', [224] = 'i', [456] = 'i' };

            /// <summary>If the clients see this property, they are told. Returns the value as this property has it.</summary>
            object? Looks(int n, object? value)
            {
                if (Dummy is { Beast: not null } beast)
                {
                    char how = Seen.TryGetValue(n, out char usual) ? usual : n is 26 or 27 ? 'i' : n == 45 ? 's' : ' '; // these three are how it stands in peace and in a fight, and what is written under its name
                    if (how != ' ') S.F.Show(Uid, Wire.SyncUpdate, Wire.Look(Uid, n, beast.Seen[n] = Shown(how, value)));
                    return value;
                }
                if (IsPlayer && n == 30) S.F.Show(Uid, Wire.SyncUpdate, Wire.Look(Uid, 30, Lua.Number(value) is long pet ? pet : 0L));
                if (IsPlayer && n is InPeace or InFight && IsOfClass(S._program) && Lua.Number(value) is { } moves && Lua.Real(moves) > 0) S.F.Show(Uid, Wire.SyncUpdate, Wire.Look(Uid, n, Shown('i', value)));
                if (n == 1 && Enemy is { } called && value is string { Length: > 0 and < 80 } name)
                {
                    // A copy of a player has his name. What the program names itself is in the words of the original, the client translates those.
                    object shown = name.Any(c => c >= 0x2E80) ? new LText($"L(\"{name}\")") : name;
                    called.Seen[1] = shown;
                    S.F.Show(called.Scene, Uid, Wire.SyncUpdate, Wire.Look(Uid, 1, shown));
                    return value;
                }
                if (Dummy is not null || Stands is not null || !Seen.TryGetValue(n, out char kind) || IsPlayer && n != 456) return value;
                object now = Shown(kind, value);
                if (Enemy is { } e) { e.Seen[n] = now; S.F.Show(e.Scene, Uid, Wire.SyncUpdate, Wire.Look(Uid, n, now)); }
                else S.F.Send(Uid, Wire.SyncUpdate, Wire.Look(Uid, n, now));
                return now;
            }

            void DressAs(long pid)
            {
                if (Enemy is not { } e || S.F.LooksOf(pid) is not { } looks) return;
                e.Seen[Visible.AsPlayer] = looks;
                S.F.Show(e.Scene, Uid, Wire.SyncUpdate, Wire.Look(Uid, Visible.AsPlayer, looks));
            }

            // How a player stands and runs in peace and in a fight, rows of monster_action. The client knows those of a class by itself. Some programs of the Fox Mage and the archers put others
            // in their place, such as another pose while she has the nature of a fox (1025) or steps through the air while she floats (1035), and put the usual ones back themselves.
            const int InPeace = 26, InFight = 27;
            /// <summary>For somebody who meets a player, or for himself on another map.</summary>
            public IEnumerable<byte[]> Pose() { foreach (int n in new[] { InPeace, InFight }) if (IsPlayer && _set.TryGetValue(n, out var moves) && Lua.Number(moves) is { } row && Lua.Real(row) > 0) yield return Wire.Look(Uid, n, Shown('i', moves)); }

            static object Shown(char kind, object? value) => kind switch { 'b' => Lua.True(value) && value is not 0L, 's' => value as string ?? "", 'n' => Lua.Number(value) is { } size ? Lua.Real(size) : 1.0, _ => value is true ? 1L : Lua.Number(value) is { } v ? (long)Lua.Real(v) : 0L };

            /// <summary>It looks as it did before the programs have changed it.</summary>
            void Plain()
            {
                if (Enemy is not { Seen.Count: > 0 } e) return;
                foreach (int n in e.Seen.Keys.ToArray())
                {
                    e.Seen.Remove(n);
                    object was = n switch
                    {
                        2 => e.Form?.Model is { Length: > 0 } body ? body : e.Home.Text("prop_base_model_id"), 72 => e.Form?.Weapon is { Length: > 0 } arm ? arm : e.Home.Text("prop_npc_weapon_right"), 73 => e.Home.Text("prop_npc_weapon_left"),
                        216 => 1.0, 224 => (long)(e.Form?.Moves ?? 0), 53 or 58 or 59 or 67 or 68 => true, 51 => false, Visible.AsPlayer => new LuaTable(), 1 => new LText(e.Home.Text("prop_base_name")), _ => 0L,
                    };
                    S.F.Show(e.Scene, Uid, Wire.SyncUpdate, Wire.Look(Uid, n, was));
                }
            }
        }
    }
}
