namespace CloudriseReborn;

/// <summary>Bosses that follow a file, see <see cref="Choreography"/>. Everything runs on the server and goes to all viewers, so every player sees the same fight.</summary>
sealed partial class Fight
{
    /// <summary>The file of a boss. Without the programs of the client the one that does their work by hand, if there is one.</summary>
    Choreography.Plan? PlanOf(int tid, int mode) => Choreography.Of(tid, mode, plain: _stage is not { ForEnemies: true });

    /// <summary>The course of this fight, started with the first blow. Moves on to the next phase when it is time.</summary>
    Choreography.Run? Follows(Enemy e, long now)
    {
        if (!e.Npc.Boss && e.CalledBy == 0) return null; // a helper can have a file of its own
        if (e.Run is null)
        {
            if (PlanOf(e.Npc.Tid, e.Npc.Fights) is not { } plan) return null;
            e.Run = new(plan, now);
            Note(e, now, $"phase \"{e.Run.Phase.Name}\", {e.MaxHp:0} health for {e.For}");
        }
        if (e.Run.Advance(e.Hp / e.MaxHp, _enemies.Values.Any(o => o.CalledBy == e.Npc.Uid && !o.Dead && !o.Airy), now, skill => _stage?.Knows(skill) == true, buff => Buffs.Has(e.Npc.Uid, buff)))
        {
            if (e.Busy > now + 5000 && e.NextAct == e.Busy) _stage?.Interrupt(e.Npc.Uid, 3);
            Note(e, now, $"phase \"{e.Run.Phase.Name}\" at {e.Hp / e.MaxHp:P0}");
        }
        Attire(e, e.Run);
        return e.Run;
    }

    const int LongSkill = 8000;

    /// <summary>
    /// Some skills go on for half a minute or longer: a boss draws something together, or beams turn around him. He does nothing else until their program ends, whatever he began in between
    /// would break them off. Recorded fights show the same gap. The file can say otherwise (lasts), and the next part of the fight does not wait for them.
    /// </summary>
    static void Linger(Enemy e, Combat.Attack attack, long now)
    {
        if (Combat.TimeOf(attack.Skill) is var (sing, launch) && Math.Max(sing, launch) > LongSkill) e.NextAct = e.Busy = now + attack.Sing + Math.Min(launch, 120_000) + 200;
    }

    // The same times as in a video, to compare them.
    static void Note(Enemy e, long now, string what) => Program.Log($"Boss {e.Npc.Tid} {TimeSpan.FromMilliseconds(now - e.Run!.Began):m\\:ss\\.f} {what}");

    /// <summary>A step uses its skill also if the dungeon book does not name it. As strong as the skills of the book; without known hits it is only seen.</summary>
    static Combat.Attack Scripted(Combat.Attack[] own, int skill)
    {
        if (own.FirstOrDefault(a => a.Skill == skill) is { } known) return known with { Whom = known.Whom == 1 ? 0 : known.Whom };
        double total = Combat.HitsOf(skill)?.Hits.Sum(h => h.Ratio) ?? 0;
        var (sing, launch) = Combat.TimeOf(skill) ?? (0, 2000);
        return new(skill, "area", sing, sing + Math.Clamp(launch, 500, 8000), 2500, total > 0 ? Math.Clamp(total, 0.6, 3.5) / total : 0);
    }

    (long Pid, Place At, double Way) Aimed(Enemy e, string whom, (long Pid, Place At, double Way) tank)
    {
        if (whom == "tank") return tank;
        if (whom == "home") return (tank.Pid, new(e.Map, e.Home.X, e.Home.Y, e.Home.Z, e.Home.Face), Way(e.Npc, e.Home.X, e.Home.Y));
        var all = Fighters(e).Select(pid => (Pid: pid, At: where(pid)!)).Select(p => (p.Pid, p.At, Way: Way(e.Npc, p.At.X, p.At.Y))).OrderBy(p => p.Way).ToArray();
        if (Choreography.AfterHelper(whom) is > 0 and var helper)
            return _enemies.Values.FirstOrDefault(o => !o.Dead && o.CalledBy == e.Npc.Uid && o.Npc.Tid == helper) is { } one && Array.FindIndex(all, p => p.Pid == one.Aim) is >= 0 and var goal ? all[goal] : tank;
        if (whom == "other" && all.Length > 1) all = [.. all.Where(p => p.Pid != tank.Pid)]; // anybody but the one he is after
        return all.Length == 0 ? tank : whom switch { "far" => all[^1], "near" => all[0], _ => all[Random.Shared.Next(all.Length)] };
    }

    /// <summary>How strong something of this enemy is in the file of the fight, also if it is one of the boss's helpers.</summary>
    double Share(long from, int source, int effect = 0)
    {
        if (_enemies.GetValueOrDefault(from) is not { } e) return 1;
        double Of(Enemy? one) => one?.Run?.Plan.Strengths is { Count: > 0 } all ? all.GetValueOrDefault(source, 1) * (effect == source ? 1 : all.GetValueOrDefault(effect, 1)) : 1;
        return Of(e) * (e.CalledBy == 0 ? 1 : Of(_enemies.GetValueOrDefault(e.CalledBy))) * (e.Beside && e.Run?.Plan.StrongerBeside is { } pair ? 1 + pair.Damage : 1);
    }

    /// <summary>What a step does besides its skill.</summary>
    void Extras(Enemy e, Choreography.Step step, long now)
    {
        if (step.Form != "") { Wear(e, e.Run!.Plan.Forms[step.Form]); Dressed?.Invoke(e); Note(e, now, $"form \"{step.Form}\""); }
        if (step.Buff != 0)
        {
            if (_stage is { ForEnemies: true } own) own.Take(e, step.Buff, (int)(step.Lasts * 1000), step.Stacks); else Buffs.Give(e.Npc.Uid, step.Buff, step.Stacks, (int)(step.Lasts * 1000), e.Npc.Uid);
            Note(e, now, $"buff {step.Buff}");
        }
        foreach (int buff in step.Ends) Buffs.Remove(e.Npc.Uid, buff);
        if (step.Dismiss != 0) foreach (var h in Kind(e, step.Dismiss)) Dismiss(h);
        if (step.Gives != 0)
        {
            if (step.Lasts == 0) e.Run!.Handed.Add(step.Gives);
            foreach (long pid in Fighters(e).ToArray()) Hand(e, pid, step.Gives, (int)(step.Lasts * 1000));
            Note(e, now, $"gives everybody {step.Gives}");
        }
        if (step.Say != "" || step.Voice != "")
        {
            var (text, voice) = step.Say == "" ? ("", "") : Voices.Of(step.Say);
            if (step.Voice != "") voice = step.Voice;
            if (text != "") messageToViewers(e.Scene, e.Npc.Uid, World.Speech(e.Npc.Uid, e.Run!.Plan.Name, text));
            if (voice != "") messageToViewers(e.Scene, e.Npc.Uid, World.Voice(e.Npc.Uid, voice));
            Note(e, now, voice == "" ? "says a line without a voice" : $"says {voice}");
        }
        if (step.Warn != "")
        {
            if (Warns is { } warns) warns(e.Scene, e.Npc.Uid, step.Color, step.Warn); else messageToViewers(e.Scene, e.Npc.Uid, World.Warning(step.Color, step.Warn));
            Note(e, now, "warns");
        }
        if (step.Loses > 0) Leaves(e, Math.Max(e.MaxHp / 100, e.Hp - e.MaxHp * step.Loses / 100));
        if (step.Spawn != 0 && !(step.By != 0 && _stage?.Knows(step.By) == true) && (step.IfAtMost is not { } most || (e.CalledBy == 0 ? _enemies.Values.Count(o => o.CalledBy == e.Npc.Uid && !o.Dead && !o.Airy)
            : _enemies.Values.Count(o => o.CalledBy == e.CalledBy && !o.Dead && o.Npc.Tid == step.Spawn)) <= most)) Call(e, step);
        if (step.Clears.Length > 0) foreach (var cloud in e.Run!.Clouds) if (step.Clears.Contains(cloud.Thing)) cloud.Gone = true;
    }

    const int FarAgain = 6000; // between two leaps at somebody who stays away

    /// <summary>A helper that only walks to somebody. It ends where it meets a player, where it reaches the boss, or when its time is over.</summary>
    void Seek(Enemy e, Choreography.Errand errand, long now)
    {
        if (e.Ends) { e.NextAct = now + 1000; return; }
        if (_enemies.GetValueOrDefault(e.CalledBy) is not { Dead: false } boss) { Dismiss(e); return; }
        if (e.Since == 0) e.Since = now;
        if (Follows(e, now) is not null) Beside(e, now); // it may use skills on its way
        var players = Fighters(e).Select(pid => (Pid: pid, At: where(pid))).Where(p => p.At is not null).ToArray();
        if (errand.Lasts > 0 && now - e.Since >= errand.Lasts * 1000 || !errand.Passes && players.Any(p => Way(e.Npc, p.At!.X, p.At.Y) <= errand.Touch))
        {
            if (errand.Skill > 0) Finish(e, errand.Skill); else Dismiss(e);
            return;
        }
        if (errand.To == "player" && !players.Any(p => p.Pid == e.After)) e.After = players.Length > 0 ? players[Random.Shared.Next(players.Length)].Pid : 0;
        var goal = errand.To == "boss" ? new Place(e.Map, boss.Npc.X, boss.Npc.Y, boss.Npc.Z, 0) : players.FirstOrDefault(p => p.Pid == e.After).At;
        if (goal is null) { Stand(e, now); e.NextAct = now + 500; return; }
        if (errand.To == "boss" && Way(e.Npc, goal.X, goal.Y) <= errand.Touch)
        {
            if (errand.Feeds > 0 && boss.MostShell > 0 && !boss.ShellBroken) { boss.Shell = Math.Min(boss.MostShell, boss.Shell + boss.MostShell * errand.Feeds / 100); TellShell(boss); }
            if (errand.Wakes > 0) boss.Run?.Soon(errand.Wakes);
            Note(boss, now, $"takes in NPC {e.Npc.Tid}");
            if (errand is { Passes: true, Skill: > 0 }) Finish(e, errand.Skill); else Dismiss(e);
            return;
        }
        Walk(e, goal.X, goal.Y, goal.Z, errand.Speed, now);
        e.NextAct = now + WalkEvery - 50;
    }

    /// <summary>What asks for no move of the boss does not wait until his own is over: helpers come, a buff begins, something falls from the sky. Some of his skills take a minute.</summary>
    void Beside(Enemy e, long now)
    {
        if (e.Run is null || e.ShellBroken || Follows(e, now) is not { } run || run.BesideAt > now || Foremost(e, now) is not { At: { } at } target || run.Take(now, buff => Buffs.Has(e.Npc.Uid, buff), beside: true) is not { } step) return;
        if (step.While != 0 && Called(e, step.While) is null) return;
        Extras(e, step, now);
        var goal = Aimed(e, step.Target, (target.Pid, at, target.Way));
        if (step.Effect != 0) _stage?.Spark(e, step.Effect, goal.Pid, goal.At);
        if (step.Aside) Accompany(e, step, Scripted([], step.Skill), goal, now);
    }

    /// <summary>A skill of the boss without a move of his.</summary>
    void Accompany(Enemy e, Choreography.Step step, Combat.Attack attack, (long Pid, Place At, double Way) goal, long now)
    {
        if (_stage is { } stage && stage.Knows(step.Skill)) stage.Perform(stage.Of(e.Npc.Uid)!, attack, step.Damage, goal.Pid, new(goal.At.X, goal.At.Y, goal.At.Z, e.Npc.Face), aside: true);
        Note(e, now, $"skill {step.Skill} beside");
    }

    void Hand(Enemy e, long pid, int buff, int ms)
    {
        if (_stage is { ForEnemies: true } stage) stage.Give(pid, buff, e.Npc.Uid, ms);
        else if (Buffs.KindOf(buff) is not null) Bless(pid, e.Npc.Uid, [new(buff, 1, ms)]);
    }

    /// <summary>Who gets the line of a step to read (map or copy, boss, color, text). Without it everybody who is there.</summary>
    public Action<int, long, string, string>? Warns;

    /// <summary>The body of a boss has changed: everybody there has to see it.</summary>
    public event Action<Enemy>? Dressed;
    static long _nextRider = 19_000_000;

    /// <summary>Before the first blow a boss has the body its fight begins with.</summary>
    void Prepare(Enemy e)
    {
        if (!e.Npc.Boss) return;
        var form = PlanOf(e.Npc.Tid, e.Npc.Fights) is { Start: not "" } plan ? plan.Forms[plan.Start] : null;
        if (form == e.Form) { if (form is { Buff: not 0 }) Buffs.Give(e.Npc.Uid, form.Buff, 1, 0, e.Npc.Uid); return; }
        Wear(e, form ?? new(e.Home.Text("prop_base_model_id")));
        if (_enemies.ContainsKey(e.Npc.Uid)) Dressed?.Invoke(e); // otherwise nobody has seen it yet
    }

    void Wear(Enemy e, Choreography.Form form)
    {
        if (e.Form is { Buff: not 0 } before) Buffs.Remove(e.Npc.Uid, before.Buff);
        e.Form = form;
        e.RiderBefore = e.Rider?.Uid ?? 0;
        e.Rider = form.Rider is { } r && Combat.Create(r.Npc, new(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face)) is { } sits
            ? sits with { Uid = Interlocked.Increment(ref _nextRider), X = e.Npc.X, Y = e.Npc.Y, Z = e.Npc.Z, Face = e.Npc.Face, Level = e.Npc.Level, Mode = e.Npc.Mode, Like = e.Npc.Like } : null;
        if (form.Buff != 0) Buffs.Give(e.Npc.Uid, form.Buff, 1, 0, e.Npc.Uid);
    }

    const int RushStep = 48; // ms, the client counts in steps of 16

    /// <summary>
    /// The boss rushes at the place its target had, a little further than that, or leaps away from it. Returns where it is at a time after the start of the skill, because its hits
    /// land along the way.
    /// </summary>
    Func<int, Place> Rush(Enemy e, Place start, Place aim, double[] times, bool away = false, bool exactly = false)
    {
        int begins = (int)(times[0] * 1000), ends = (int)(times[1] * 1000);
        double dx = aim.X - start.X, dy = aim.Y - start.Y, way = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), far = away ? -900 : exactly ? way : Math.Clamp(way + 300, 300, 2500);
        var to = start with { X = start.X + dx / way * far, Y = start.Y + dy / way * far, Z = start.Z + (aim.Z - start.Z) * Math.Clamp(far / way, 0, 1) };
        // It stays at its place of fight.
        if (Way(e.Ground, to.X, to.Y) is > 2500 and var off) to = to with { X = e.Ground.X + (to.X - e.Ground.X) * 2500 / off, Y = e.Ground.Y + (to.Y - e.Ground.Y) * 2500 / off };
        if (!exactly && Clear(start, to) is < 0.999 and var clear) to = to with { X = start.X + (to.X - start.X) * clear, Y = start.Y + (to.Y - start.Y) * clear };
        long life = e.Life;
        Place On(double part)
        {
            var at = start with { X = start.X + (to.X - start.X) * part, Y = start.Y + (to.Y - start.Y) * part, Z = start.Z + (to.Z - start.Z) * part };
            return at with { Z = Floor.At(e.Map, at.X, at.Y, at.Z) };
        }
        _ = Later(begins, () => { lock (_lock) if (!e.Dead && e.Life == life) Slide(e, to, ends - begins); });
        return time => On(Math.Clamp((time - begins) / (double)(ends - begins), 0, 1));
    }

    /// <summary>Somebody has stopped the skill the boss was preparing.</summary>
    internal void Break(Enemy e, long by = 0)
    {
        long now = Environment.TickCount64;
        if (now >= e.SingsUntil) return;
        if (e.Needed > 1 && e.Stoppers.Add(by) && e.Stoppers.Count < e.Needed) { Note(e, now, $"{e.Stoppers.Count} of {e.Needed} to stop it"); return; }
        if (e.Stoppers.Count < e.Needed && e.Needed > 1) return; // the same one again
        e.SingsUntil = 0;
        e.Life++; // its hits do not land any more
        e.NextAct = now + 1000;
        Learnt?.Invoke(e, Lessons.Interrupt);
        if (_stage is { ForEnemies: true } stage) { stage.Interrupt(e.Npc.Uid, 2); messageToViewers(e.Scene, e.Npc.Uid, [694L, e.Npc.Uid, 2L]); }
        else frameToViewers(e.Scene, e.Npc.Uid, World.MoveCombat, World.Casting(e.Npc.Uid, Feet(e), Plain.Skill, e.Aim, Feet(e)));
        if (e.Run is not { } run) return;
        Note(e, now, "interrupted");
        if (run.Break(now, e.Sings) is > 0 and var buff) Buffs.Give(e.Npc.Uid, buff, 1, 0, e.Npc.Uid);
    }

    /// <summary>Nobody has stopped it: the fight goes on in another phase.</summary>
    void Shift(Enemy e, long life, Choreography.Run run, Choreography.Step step)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life || e.Run != run) return;
            if (step.Stopped > 0) Buffs.Remove(e.Npc.Uid, step.Stopped);
            if (run.Enter(step.Shifts, Environment.TickCount64)) Note(e, Environment.TickCount64, $"phase \"{run.Phase.Name}\", not stopped");
        }
    }

    /// <summary>From now on the boss waits for a blow.</summary>
    void Await(Enemy e, long life, Choreography.Parry parry)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life || e.Run is null) return;
            Buffs.Give(e.Npc.Uid, parry.Buff, 1, (int)(parry.Lasts * 1000), e.Npc.Uid);
            e.Awaits = (parry, life, Environment.TickCount64 + (long)(parry.Lasts * 1000));
        }
    }

    /// <summary>A player has struck the boss itself, wounds that bleed do not count. Called with the lock held.</summary>
    void Answer(Enemy e)
    {
        if (e.Awaits is not { } waits) return;
        e.Awaits = null;
        long now = Environment.TickCount64;
        if (e.Life != waits.Life || now > waits.Until || e.Run is not { } run) return;
        Buffs.Remove(e.Npc.Uid, waits.How.Buff);
        if (waits.How.Struck > 0) Buffs.Give(e.Npc.Uid, waits.How.Struck, 1, 5000, e.Npc.Uid);
        run.Answer(now);
        e.NextAct = now;
        Note(e, now, "struck while it waited for that");
    }

    Enemy? Called(Enemy boss, int kind) => _enemies.Values.FirstOrDefault(o => o.CalledBy == boss.Npc.Uid && o.Npc.Tid == kind && !o.Dead);

    /// <summary>What a script of the original gave to the target of a skill. Nobody gets it who has fallen or left, or if the boss was stopped.</summary>
    void Mark(Enemy e, long life, long target, Choreography.Step step)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life || Buffs.IsHelpless(e.Npc.Uid) || !Fighters(e).Contains(target) && !(IsAlly(target) && e.Attackers.Contains(target))) return;
            Grow(e, target, step.Mark, step.MarkStacks, (int)(step.MarkLasts * 1000));
            Note(e, Environment.TickCount64, $"mark {step.Mark}");
        }
    }

    /// <summary>More of a buff. The plan can name another one that comes in its place once it has grown as high as it can.</summary>
    void Grow(Enemy e, long pid, int buff, int stacks, int lasts = 0)
    {
        Buffs.Give(pid, buff, stacks, lasts, e.Npc.Uid);
        Ripen(e, pid, buff);
    }

    void Ripen(Enemy e, long pid, int buff)
    {
        if (e.Run?.Plan.Full.GetValueOrDefault(buff) is not (> 0 and var full) || Buffs.Find(pid, buff) is not { } now || now.Stack < Combat.BuffOf(buff)!.Stacks) return;
        Buffs.Remove(pid, buff);
        Bless(pid, e.Npc.Uid, [new(full, 1, 0)]);
    }

    /// <summary>Two buffs against each other: whoever has the first loses a part of it, everybody else gets more of the second.</summary>
    void Swing(Enemy e, long pid, int falls, int grows)
    {
        const int Part = 30; // as in the effects 14340369 to 14340381 of the client
        if (Buffs.Has(pid, falls)) Buffs.Lose(pid, falls, Part);
        else Grow(e, pid, grows, Part);
    }

    /// <summary>Everybody gets one of the two, half of them this and half of them that. Whoever has one keeps it.</summary>
    void Split(Enemy e, long life, int[] buffs)
    {
        lock (_lock)
        {
            if (e.Dead || e.Life != life || Buffs.IsHelpless(e.Npc.Uid)) return;
            var all = Fighters(e);
            int first = all.Count(p => Buffs.Has(p, buffs[0])), second = all.Count(p => !Buffs.Has(p, buffs[0]) && Buffs.Has(p, buffs[1]));
            foreach (long pid in all.Where(p => !buffs.Any(b => Buffs.Has(p, b))).OrderBy(_ => Random.Shared.Next()).ToArray())
                Grow(e, pid, first < second || first == second && Random.Shared.Next(2) == 0 ? (first++, buffs[0]).Item2 : (second++, buffs[1]).Item2, 1);
        }
    }

    /// <summary>Helpers appear around the place of the boss and go for those who fight it. What a helper calls comes to where he is, and belongs to the boss like himself.</summary>
    void Call(Enemy by, Choreography.Step step)
    {
        var boss = by.CalledBy == 0 ? by : _enemies.GetValueOrDefault(by.CalledBy);
        if (boss is not { Dead: false }) return;
        var origin = step.While != 0 ? Called(boss, step.While)?.Npc : null; // the helper they come out of
        var (x, y, z) = step.Place is [var px, var py, var pz] ? (px + boss.Off.X, py + boss.Off.Y, pz + boss.Off.Z) : origin is not null ? ((double)origin.X, origin.Y, origin.Z) : by == boss ? (boss.Home.X, boss.Home.Y, boss.Home.Z) : ((double)by.Npc.X, by.Npc.Y, by.Npc.Z);
        double around = step.Place is null ? step.Distance : 0;
        for (int i = 0; i < step.Count; i++)
        {
            double angle = 2 * Math.PI * i / step.Count + Random.Shared.NextDouble() * 0.5;
            int kind = step.Or.Length == 0 ? step.Spawn : step.Or.Append(step.Spawn).ElementAt(Random.Shared.Next(step.Or.Length + 1));
            if (Appear(boss, kind, x + Math.Cos(angle) * around, y + Math.Sin(angle) * around, z, step.Place is null ? 0 : (Math.Atan2(boss.Home.Y - y, boss.Home.X - x) * 180 / Math.PI + 360) % 360, step.Health, step.Unseen) is not { } helper) return;
            helper.Idle = step.Idle;
            helper.Safe = step.Safe;
            if (step.Named != "") _stage?.Name(boss.Scene, step.Named.Replace("#", (i + 1).ToString()), helper.Npc.Uid);
            if (step.Noted != "") _stage?.Enlist(boss.Scene, step.Noted, helper.Npc.Uid);
        }
        Note(by, Environment.TickCount64, $"{step.Count} × NPC {step.Spawn}");
    }

    /// <summary>As strong as this difficulty asks for. Health: in percent of the boss, 0 for an ordinary enemy.</summary>
    static Quests.Npc AsHelper(Enemy boss, Quests.Npc npc, double health) =>
        (health > 0 ? npc with { Size = boss.Npc.Size * boss.For * health / 100, Power = boss.Npc.Power * InPlace } : npc with { Size = npc.Size * boss.For * boss.Npc.Tier, Power = boss.Npc.Foe > 0 ? OfHelper : npc.Power })
        with { Foe = boss.Npc.Foe, Party = boss.Npc.Party, Tier = boss.Npc.Tier, MadeFor = boss.Npc.MadeFor };

    /// <summary>A helper of the boss comes, exactly there.</summary>
    Enemy? Appear(Enemy boss, int tid, Place at, bool idle)
    {
        if (Appear(boss, tid, at.X, at.Y, at.Z, at.Face) is not { } helper) return null;
        helper.Idle = idle;
        return helper;
    }

    /// <summary>Somebody who fights for a boss appears at a place. Health: in percent of the boss, 0 for an ordinary enemy.</summary>
    Enemy? Appear(Enemy boss, int tid, double x, double y, double z, double face, double health = 0, bool unseen = false)
    {
        if (Combat.Create(tid, new(boss.Map, x, y, z, face)) is not { } npc) { Program.Log($"Boss {boss.Npc.Tid}: there is no NPC {tid} to call"); return null; }
        npc = AsHelper(boss, npc, health);
        var helper = new Enemy(npc with { X = (float)x, Y = (float)y, Z = (float)z, Face = (float)face, Level = boss.Npc.Level, Mode = boss.Npc.Mode, Like = boss.Npc.Like }, boss.Map, boss.Scene) { CalledBy = boss.Npc.Uid, NextAct = Environment.TickCount64 + 2000 };
        if ((helper.Role = PlanOf(tid, boss.Npc.Fights)) is { Airy: true })
        {
            helper.Airy = helper.Puppet = true;
            helper.Seen[58] = false; // nobody can select it
            helper.NextAct = Environment.TickCount64;
        }
        if (unseen) helper.Airy = helper.Puppet = helper.Unseen = true;
        if (helper.Role is { Height: > 0 and var height })
        {
            helper.Floats = true;
            helper.Npc = helper.Npc with { Z = (float)(Floor.At(boss.Map, x, y, z) + height) };
            helper.Seen[World.Weightless] = true;
        }
        helper.Attackers.UnionWith(boss.Attackers);
        _enemies[helper.Npc.Uid] = helper;
        Enter(helper);
        return helper;
    }

    /// <summary>A helper uses its last skill where it stands, then it goes. An ordinary enemy falls then, by the hand of whoever has defeated it.</summary>
    internal void Finish(Enemy e, int skill, long by = 0)
    {
        if (e.Ends) return;
        (e.Puppet, e.Ends) = (true, true);
        var attack = Scripted([], skill);
        Stand(e, Environment.TickCount64);
        Use(e, attack, null, (e.Npc.Uid, new(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face), 0), Environment.TickCount64, false);
        _ = Later(attack.Lasts + 100, () =>
        {
            if (by != 0 && e.CalledBy == 0) { Slay(e.Npc.Uid, by); return; }
            lock (_lock) if (!e.Dead && _enemies.GetValueOrDefault(e.Npc.Uid) == e) Dismiss(e);
        });
    }

    /// <summary>A helper goes, and another one comes in its place.</summary>
    void Turn(Enemy e, int tid, long now)
    {
        if (_enemies.GetValueOrDefault(e.CalledBy) is not { Dead: false } boss) return;
        Note(e, now, $"turns into NPC {tid}");
        Dismiss(e);
        Appear(boss, tid, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face);
    }

    /// <summary>Nobody can hurt a boss in some phases, nor somebody whose guards still stand.</summary>
    internal bool IsGuarded(Enemy e) => e.Run is { Phase.Immune: true } || (e.Role ?? e.Run?.Plan)?.GuardedBy is { Length: > 0 } guards && _enemies.Values.Any(o => o != e && !o.Dead && o.Scene == e.Scene && (o.CalledBy == e.CalledBy || o.Npc.Uid == e.CalledBy || o.CalledBy == e.Npc.Uid) && guards.Contains(o.Npc.Tid));

    readonly HashSet<(long Boss, int Buff)> _sheltered = [];
    /// <summary>A boss carries a stack of a buff for each of the helpers that protect him.</summary>
    void Shelter()
    {
        var now = new Dictionary<(long Boss, int Buff), int>();
        foreach (var e in _enemies.Values) if (e.CalledBy != 0 && !e.Dead && e.Role?.Protects is > 0 and var buff) now[(e.CalledBy, buff)] = now.GetValueOrDefault((e.CalledBy, buff)) + 1;
        foreach (var key in now.Keys.Union(_sheltered).ToArray())
        {
            int want = Math.Min(now.GetValueOrDefault(key), Math.Max(1, Buffs.KindOf(key.Buff)?.Stacks ?? 1)), has = Buffs.Find(key.Boss, key.Buff)?.Stack ?? 0;
            if (want > has) Buffs.Give(key.Boss, key.Buff, want - has, 0, key.Boss); else if (want < has) Buffs.Lose(key.Boss, key.Buff, has - want);
            if (want == 0) _sheltered.Remove(key); else _sheltered.Add(key);
        }
    }

    /// <summary>Two who fight together and are stronger side by side. A little further apart than where it begins it ends, otherwise it would flicker.</summary>
    void Pair(long now)
    {
        const double Loose = 200;
        foreach (var e in _enemies.Values.ToArray())
        {
            var pair = e.Dead ? null : e.Run?.Plan.StrongerBeside;
            if (pair is null && !e.Beside) continue;
            bool beside = pair is not null && _enemies.Values.Any(o => o != e && !o.Dead && o.Scene == e.Scene && o.Npc.Tid == pair.Npc && Way(e.Npc, o.Npc.X, o.Npc.Y) <= pair.Within + (e.Beside ? Loose : 0));
            if (beside != e.Beside)
            {
                (e.Beside, e.NextRest) = (beside, now + 1000);
                if (beside) e.BesideBuff = pair!.Buff;
                if (e.BesideBuff != 0) { if (beside) Buffs.Give(e.Npc.Uid, e.BesideBuff, 1, 0, e.Npc.Uid); else Buffs.Remove(e.Npc.Uid, e.BesideBuff); }
                if (e.Run is not null) Note(e, now, beside ? $"stands beside NPC {pair!.Npc}" : "stands alone again");
                if (beside && pair!.Warn != "") { if (Warns is { } warns) warns(e.Scene, e.Npc.Uid, "yellow", pair.Warn); else messageToViewers(e.Scene, e.Npc.Uid, World.Warning("yellow", pair.Warn)); }
            }
            else if (beside && pair!.Heals > 0 && now >= e.NextRest) { e.NextRest = now + 1000; Mend(e, e.MaxHp * pair.Heals); }
        }
    }

    /// <summary>The fight is over, the helpers go.</summary>
    void SendAway(Enemy boss)
    {
        foreach (var h in _enemies.Values.Where(o => o.CalledBy == boss.Npc.Uid && !o.Dead).ToArray()) Dismiss(h);
        if (boss.Run is { } run) Unlock(run, all: true);
    }

    void Dismiss(Enemy helper)
    {
        helper.Life++; // nothing of it lands any more
        helper.Deaths++;
        Calmed(helper);
        Buffs.Clear(helper.Npc.Uid);
        if (helper.Holds is { } cage) Buffs.Remove(cage.Pid, cage.Buff); // whoever is in it is free
        _stage?.Leave(helper.Npc.Uid);
        _enemies.Remove(helper.Npc.Uid);
        frameToViewers(helper.Scene, helper.Npc.Uid, World.SyncLeave, World.Leave([helper.Npc.Uid]));
    }

    /// <summary>For testing: the bosses who are fighting there jump to a phase, by number from 1 or by name.</summary>
    public string? Skip(int scene, string phase)
    {
        lock (_lock)
        {
            if (_enemies.Values.FirstOrDefault(o => o.Scene == scene && !o.Dead && o.Run is not null) is not { Run: { } run } e) return null;
            int to = int.TryParse(phase, out int n) ? n - 1 : Array.FindIndex(run.Plan.Phases, p => p.Name.Equals(phase, StringComparison.OrdinalIgnoreCase));
            if (to < 0 || to >= run.Plan.Phases.Length) return "The phases are: " + string.Join(", ", run.Plan.Phases.Select((p, i) => $"{i + 1} {p.Name}"));
            SendAway(e);
            run.Enter(to, Environment.TickCount64);
            Note(e, Environment.TickCount64, $"phase \"{run.Phase.Name}\" by command");
            return $"Phase {to + 1}: {run.Phase.Name}";
        }
    }
}
