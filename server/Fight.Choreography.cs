namespace CloudriseReborn;

/// <summary>Bosses that follow a file, see <see cref="Choreography"/>. Everything runs on the server and goes to all viewers, so every player sees the same fight.</summary>
sealed partial class Fight
{
    /// <summary>The course of this fight, started with the first blow. Moves on to the next phase when it is time.</summary>
    Choreography.Run? Follows(Enemy e, long now)
    {
        if (!e.Npc.Boss) return null;
        if (e.Run is null)
        {
            if (Choreography.Of(e.Npc.Tid, e.Npc.Mode) is not { } plan) return null;
            e.Run = new(plan, now);
            Note(e, now, $"phase \"{e.Run.Phase.Name}\"");
        }
        if (e.Run.Advance(e.Hp / e.MaxHp, _enemies.Values.Any(o => o.CalledBy == e.Npc.Uid && !o.Dead), now)) Note(e, now, $"phase \"{e.Run.Phase.Name}\" at {e.Hp / e.MaxHp:P0}");
        Attire(e, e.Run);
        return e.Run;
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
        var all = Fighters(e).Select(pid => (Pid: pid, At: where(pid)!)).Select(p => (p.Pid, p.At, Way: Way(e.Npc, p.At.X, p.At.Y))).OrderBy(p => p.Way).ToArray();
        return all.Length == 0 ? tank : whom switch { "far" => all[^1], "near" => all[0], _ => all[Random.Shared.Next(all.Length)] };
    }

    /// <summary>What a step does besides its skill.</summary>
    void Extras(Enemy e, Choreography.Step step, long now)
    {
        if (step.Form != "") { Wear(e, e.Run!.Plan.Forms[step.Form]); Dressed?.Invoke(e); Note(e, now, $"form \"{step.Form}\""); }
        if (step.Buff != 0) { Buffs.Give(e.Npc.Uid, step.Buff, 1, (int)(step.Lasts * 1000), e.Npc.Uid); Note(e, now, $"buff {step.Buff}"); }
        if (step.Say != "" || step.Voice != "")
        {
            var (text, voice) = step.Say == "" ? ("", "") : Voices.Of(step.Say);
            if (step.Voice != "") voice = step.Voice;
            if (text != "") messageToViewers(e.Scene, e.Npc.Uid, World.Speech(e.Npc.Uid, e.Run!.Plan.Name, text));
            if (voice != "") messageToViewers(e.Scene, e.Npc.Uid, World.Voice(e.Npc.Uid, voice));
            Note(e, now, voice == "" ? "says a line without a voice" : $"says {voice}");
        }
        if (step.Warn != "") { messageToViewers(e.Scene, e.Npc.Uid, World.Warning(step.Color, step.Warn)); Note(e, now, "warns"); }
        if (step.Clears.Length > 0) foreach (var cloud in e.Run!.Clouds) if (step.Clears.Contains(cloud.Thing)) cloud.Gone = true;
        if (step.Dismiss != 0) foreach (var h in Kind(e, step.Dismiss)) Dismiss(h);
        if (step.Spawn != 0 && (step.IfAtMost is not { } most || _enemies.Values.Count(o => o.CalledBy == e.Npc.Uid && !o.Dead) <= most)) Call(e, step);
    }

    /// <summary>The body of a boss has changed: everybody there has to see it.</summary>
    public event Action<Enemy>? Dressed;
    static long _nextRider = 19_000_000;

    /// <summary>Before the first blow a boss has the body its fight begins with.</summary>
    void Prepare(Enemy e)
    {
        if (!e.Npc.Boss) return;
        var form = Choreography.Of(e.Npc.Tid, e.Npc.Mode) is { Start: not "" } plan ? plan.Forms[plan.Start] : null;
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
            ? sits with { Uid = Interlocked.Increment(ref _nextRider), X = e.Npc.X, Y = e.Npc.Y, Z = e.Npc.Z, Face = e.Npc.Face, Level = e.Npc.Level, Mode = e.Npc.Mode } : null;
        if (form.Buff != 0) Buffs.Give(e.Npc.Uid, form.Buff, 1, 0, e.Npc.Uid);
    }

    /// <summary>
    /// The boss rushes at the place its target had, a little further than that, or leaps away from it. Returns where it is at a time after the start of the skill, because its hits
    /// land along the way.
    /// </summary>
    const int RushStep = 48; // ms, the client counts in steps of 16

    Func<int, Place> Rush(Enemy e, Place start, Place aim, double[] times, bool away = false)
    {
        int begins = (int)(times[0] * 1000), ends = (int)(times[1] * 1000);
        double dx = aim.X - start.X, dy = aim.Y - start.Y, way = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), far = away ? -900 : Math.Clamp(way + 300, 300, 2500);
        var to = start with { X = start.X + dx / way * far, Y = start.Y + dy / way * far, Z = start.Z + (aim.Z - start.Z) * Math.Clamp(far / way, 0, 1) };
        // It stays at its place of fight.
        if (Way(e.Ground, to.X, to.Y) is > 2500 and var off) to = to with { X = e.Ground.X + (to.X - e.Ground.X) * 2500 / off, Y = e.Ground.Y + (to.Y - e.Ground.Y) * 2500 / off };
        double length = Math.Sqrt((to.X - start.X) * (to.X - start.X) + (to.Y - start.Y) * (to.Y - start.Y));
        long life = e.Life;
        Place On(double part)
        {
            var at = start with { X = start.X + (to.X - start.X) * part, Y = start.Y + (to.Y - start.Y) * part, Z = start.Z + (to.Z - start.Z) * part };
            return at with { Z = Floor.At(e.Map, at.X, at.Y, at.Z) };
        }
        // While a skill runs the client does not let anybody walk, but this kind of move does not ask for that (switch 0x20, 140171F74). So one message is enough,
        // and the figure glides there evenly. The server goes along in small steps, because its hits land on the way.
        _ = Later(begins, () => _ = Glide());
        async Task Glide()
        {
            bool told = false;
            for (long from = Environment.TickCount64; ; await Task.Delay(RushStep))
            {
                double part = Math.Min(1, (Environment.TickCount64 - from) / (double)(ends - begins));
                lock (_lock)
                {
                    if (e.Dead || e.Life != life) return;
                    var here = On(part);
                    e.Npc = e.Npc with { X = (float)here.X, Y = (float)here.Y, Z = (float)here.Z };
                    if (!told) frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, here, On(1), length / Math.Max(100, ends - begins) * 1000));
                    told = true;
                    if (part >= 1) frameToViewers(e.Scene, e.Npc.Uid, World.MoveToPosition, World.MoveTo(e.Npc.Uid, here, here, Speed, true));
                }
                if (part >= 1) return;
            }
        }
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
        _stage?.Interrupt(e);
        Taught?.Invoke(e, Lessons.Interrupt);
        e.Life++; // its hits do not land any more
        e.NextAct = now + 1000;
        frameToViewers(e.Scene, e.Npc.Uid, World.MoveCombat, World.Casting(e.Npc.Uid, new(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face), Plain.Skill, e.Aim, new(e.Map, e.Npc.X, e.Npc.Y, e.Npc.Z, e.Npc.Face)));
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
            if (e.Dead || e.Life != life || Buffs.IsHelpless(e.Npc.Uid) || !Fighters(e).Contains(target)) return;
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

    /// <summary>Helpers appear around the place of the boss, or around the helper they come out of, and go for those who fight it.</summary>
    void Call(Enemy boss, Choreography.Step step)
    {
        for (int i = 0; i < step.Count; i++)
        {
            double angle = 2 * Math.PI * i / step.Count + Random.Shared.NextDouble() * 0.5;
            var from = (step.While != 0 ? Called(boss, step.While)?.Npc : null) ?? boss.Ground;
            var at = new Place(boss.Map, from.X, from.Y, from.Z, 0);
            at = at with { X = at.X + Math.Cos(angle) * step.Distance, Y = at.Y + Math.Sin(angle) * step.Distance };
            int kind = step.Or.Length == 0 ? step.Spawn : step.Or.Append(step.Spawn).ElementAt(Random.Shared.Next(step.Or.Length + 1));
            if (Appear(boss, kind, at, step.Idle) is not { } came) return;
            came.Safe = step.Safe;
            Note(boss, Environment.TickCount64, $"NPC {kind}");
        }
    }

    /// <summary>A helper of the boss comes, exactly there.</summary>
    Enemy? Appear(Enemy boss, int tid, Place at, bool idle)
    {
        if (Combat.Create(tid, at) is not { } npc) { Program.Log($"Boss {boss.Npc.Tid}: there is no NPC {tid} to call"); return null; }
        var helper = new Enemy(npc with { X = (float)at.X, Y = (float)at.Y, Z = (float)at.Z, Level = boss.Npc.Level, Mode = boss.Npc.Mode }, boss.Map, boss.Scene) { CalledBy = boss.Npc.Uid, Idle = idle, NextAct = Environment.TickCount64 + 2000 };
        helper.Attackers.UnionWith(boss.Attackers);
        _enemies[helper.Npc.Uid] = helper;
        Returned?.Invoke(helper);
        return helper;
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
