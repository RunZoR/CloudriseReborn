using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// The lessons of the classes: "Start" in the client's window leads to a place of one's own, the goals are counted there, and the window gives the reward once.
/// What the window shows it reads from values of the character (SkillTrain.*), what happens in a lesson the server tells its functions.
/// </summary>
sealed partial class Game
{
    const string LessonScript = "scripts/common/skilltrain/lesson.lua", LessonWindow = "SkillTrain", LessonValue = "\0\0SkillTrain.";
    const int LessonSpell = 3350026, LessonSings = 5099, LessonPause = 3000; // the skill Pengpeng is interrupted at, from the client. The pause is our own
    const int LessonRest = 3000; // no skill rests longer in a lesson, some interrupts would take a minute each time. Our own rule
    const int BeginsAfter = 10; // seconds until a step begins without the button of its explanation
    const double RescuePart = 0.12, RescueLoss = 0.02; // Kunkun in the fight: what a heal gives it, and what it loses each second

    internal sealed class LessonRun(Lessons.Lesson lesson)
    {
        public readonly Lessons.Course Course = new(lesson);
        public readonly List<Enemy> Foes = [];
        public readonly List<Quests.Npc> Friends = [];
        public bool Arrived, Begun;
        public long BeginAt, SingAt;
        public readonly Dictionary<int, long> Rests = []; // when a skill is ready again in a lesson
        public double Part = 0.5; // the health of Kunkun
    }

    readonly ConcurrentDictionary<int, Connection> _pupils = []; // by scene

    static LuaTable LessonValues(Connection c)
    {
        var t = new LuaTable();
        var bag = c.Items!;
        foreach (var l in Lessons.All.Where(l => l.Vocation == bag.Vocation))
        {
            if (bag.LessonOf(l.Id) >= 1) t.Set(LessonValue + "Complete" + l.Id, 1L);
            if (bag.LessonOf(l.Id) >= 2) t.Set(LessonValue + "Reward" + l.Id, 1L);
        }
        for (int group = 1; group <= 3; group++) if (bag.LessonOf(-group) >= 2) t.Set(LessonValue + "Reward-" + group, 1L);
        return CurrentLesson(t, c.Lesson?.Course);
    }

    static LuaTable CurrentLesson(LuaTable t, Lessons.Course? now) => t.Set(LessonValue + "CurrentLesson", (long)(now is { Done: false } ? now.Lesson.Id : 0))
        .Set(LessonValue + "CurrentStep", (long)(now is { Done: false } ? now.Number : 0));

    static Task TellLesson(Connection c, LuaTable values, CancellationToken stop) => c.Send(stop, CustomValues, Pid(c.Selected!), values, false, new LuaTable());

    /// <summary>"Start": the number of the lesson.</summary>
    async Task<bool> StartLessonButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long id, ..] || c.Items is not { } bag) return false;
        long pid = Pid(c.Selected!);
        if (id is < 1 or > int.MaxValue || Lessons.Of((int)id) is not { } lesson) { await Tell(c, "This lesson is not available on this server yet.", stop); return true; }
        if (!Allowed(c, lesson.Vocation == bag.Vocation, "lesson of another class")) return true;
        if (!Allowed(c, bag.Level >= lesson.Level, "level too low for the lesson")) { await Tell(c, "Your level is too low for this lesson.", stop); return true; }
        if (!Allowed(c, lesson.After == 0 || Lessons.Of(lesson.After) is null || bag.LessonOf(lesson.After) >= 1, "the lesson before is missing")) { await Tell(c, "Finish the lesson before it first.", stop); return true; }
        bool there = c.Place.Copy is { Map: Lessons.Map };
        if (_fight.DeathOf(pid) is not null || c.Lifting is not null || c.Watching is not null || !there && (!_fight.IsCalm(pid) || c.Place.Copy is not null || c.Body is not null))
        {
            await Tell(c, "A lesson cannot begin here and now.", stop);
            return true;
        }
        ClearLesson(c);
        c.Lesson = new(lesson);
        c.Log($"Lesson {id}");
        if (there) { await BeginLesson(c, stop); return true; }
        if (_instances.Open(OwnerOf(pid), Lessons.Entry, 1, Config.Now.Dungeons.MostCopies, _ => { }) is not { } copy)
        {
            c.Lesson = null;
            await Tell(c, "Too many places are in use right now, please try again later.", stop);
            return true;
        }
        _fight.Dismount(pid);
        await GoTo(c, copy.Entry with { Copy = copy }, stop);
        return true;
    }

    /// <summary>After every arrival: what the window shows, and the lesson if this is its place.</summary>
    async Task EnterLesson(Connection c, CancellationToken stop)
    {
        if (c.Items is null) return;
        if (c.Place.Copy is not { Map: Lessons.Map }) ClearLesson(c);
        await TellLesson(c, LessonValues(c), stop);
        if (c.Lesson is { Arrived: false }) await BeginLesson(c, stop);
    }

    async Task BeginLesson(Connection c, CancellationToken stop)
    {
        var run = c.Lesson!;
        run.Arrived = true;
        _pupils[c.Place.Scene] = c;
        await c.Send(stop, World.InvokeClient, LessonWindow, "StartTrainTrace", (long)run.Course.Lesson.Id);
        await PrepareStep(c, run, stop);
    }

    async Task PrepareStep(Connection c, LessonRun run, CancellationToken stop)
    {
        (run.Begun, run.BeginAt) = (false, Environment.TickCount64 + BeginsAfter * 1000);
        await TellLesson(c, CurrentLesson(new(), run.Course), stop); // the button of the explanation compares these
        await c.Send(stop, World.InvokeClient, LessonWindow, "StartStep", (long)run.Course.Lesson.Id, (long)run.Course.Number);
        PutFigures(c, run);
    }

    void PutFigures(Connection c, LessonRun run)
    {
        TakeFigures(c, run);
        var step = run.Course.Step;
        int level = c.Items!.Level;
        for (int i = 0; i < step.Figures; i++)
        {
            if (Lessons.Figure(step.Figure, level, i, step.Figures) is not { } npc) { c.Log($"Lesson figure {step.Figure} is missing"); return; }
            if (step.Figure is Lessons.Friend or Lessons.HealingPost) Befriend(npc);
            else Oppose(npc, fights: step.Kind == Lessons.Guard);
        }
        if (step.Kind == Lessons.Rescue && Lessons.Figure(Lessons.Foe, level, 1, 1) is { } foe) Oppose(foe with { X = foe.X + 250 }, fights: false);

        void Befriend(Quests.Npc npc)
        {
            run.Friends.Add(npc);
            c.Show(npc.Uid);
            c.Post(World.SyncEnter, World.EnterNpc(npc));
            c.Post(World.SyncEnterFinish, World.EnterFinish(npc.Uid));
            c.Post(World.SyncUpdate, World.Health(npc.Uid, run.Part = 0.5, false));
        }
        void Oppose(Quests.Npc npc, bool fights)
        {
            // One that fights back hits lightly and does not fall, the others only stand there.
            var e = _fight.Add(npc with { Size = 1000, Power = 0.05, Meek = true, Dummy = !fights }, c.Place.Map, c.Place.Scene);
            if (step.Kind == Lessons.Shell) (e.Shell, e.MostShell) = (1000, 1000); // a third of the usual one, alone it would take long
            run.Foes.Add(e);
            Present(c, e);
        }
    }

    void TakeFigures(Connection c, LessonRun run)
    {
        if (run.Foes.Count > 0) _fight.TakeAway(run.Foes[0].Scene);
        var gone = run.Friends.Where(f => c.Hide(f.Uid)).Select(f => f.Uid).ToArray();
        if (gone.Length > 0) c.Post(World.SyncLeave, World.Leave(gone));
        run.Foes.Clear();
        run.Friends.Clear();
    }

    void ClearLesson(Connection c)
    {
        if (c.Lesson is not { } run) return;
        TakeFigures(c, run);
        foreach (var (scene, pupil) in _pupils) if (pupil == c) _pupils.TryRemove(new(scene, c));
        c.Lesson = null;
    }

    /// <summary>The button under the explanation of a step: lesson and step.</summary>
    Task<bool> StartStepButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long id, long number, ..]) return Task.FromResult(false);
        if (c.Lesson is { Arrived: true, Course: { Done: false } now } run && now.Lesson.Id == id && now.Number == number) run.Begun = true;
        return Task.FromResult(true);
    }

    async Task<bool> LeaveLessonButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (c.Place.Copy is { Map: Lessons.Map }) await LeaveDungeon(c, stop);
        return true;
    }

    /// <summary>The number of a lesson, or below 0 that of a group.</summary>
    async Task<bool> LessonRewardButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long id, ..] || id is 0 or < -3 or > int.MaxValue || c.Items is not { } bag) return false;
        Lessons.Gift[]? gifts;
        if (id > 0) gifts = Lessons.Of((int)id) is { } lesson && lesson.Vocation == bag.Vocation && bag.LessonOf(lesson.Id) == 1 ? lesson.Rewards : null;
        else gifts = Lessons.PrizeOf(bag.Vocation, (int)-id) is { } prize && bag.LessonOf((int)id) == 0
            && Lessons.All.Count(l => l.Vocation == bag.Vocation && l.Group == -id && bag.LessonOf(l.Id) >= 1) >= prize.Count ? prize.Rewards : null;
        if (gifts is null) { c.Log($"Reward of lesson {id} refused"); return true; }
        bag.SetLesson((int)id, 2);
        foreach (var g in gifts) if (Items.Of(g.Item) is not null && Fitting(bag, g.Item, g.Count) is > 0 and var fits) bag.Give(g.Item, fits);
        Store(c, ItemKey, bag.Save()); // the mark and the reward are saved as one
        await TellLesson(c, new LuaTable().Set(LessonValue + "Reward" + id, 1L), stop);
        await c.Send(stop, World.InvokeClient, LessonWindow, "UpdateLessonState", id);
        if (bag.Waiting > 0) await Tell(c, "Your bag is full. The reward waits until there is room.", stop);
        await ItemNews(c, stop);
        return true;
    }

    /// <summary>The player has used a skill. Runs under its gate.</summary>
    Task LessonCast(Connection c, World.Cast cast, CancellationToken stop)
    {
        if (c.Lesson is not { Arrived: true, Course.Done: false } run || cast.Skill < 1_000_000) return Task.CompletedTask;
        run.Rests[cast.Skill] = Environment.TickCount64 + LessonRest;
        if (!run.Course.Used(cast.Skill, Environment.TickCount64)) return Task.CompletedTask;
        if (run.Friends.FirstOrDefault() is { } friend)
        {
            run.Part = Math.Min(1, run.Part + RescuePart);
            c.Post(World.SyncUpdate, World.Health(friend.Uid, run.Part, false));
        }
        return Counted(c, run, stop);
    }

    /// <summary>From the fight, with its lock held: the connection is served later.</summary>
    void LessonNews(Enemy e, string kind)
    {
        if (!_pupils.TryGetValue(e.Scene, out var c)) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await With(c, CancellationToken.None, async () =>
                {
                    if (c.Lesson is not { Arrived: true, Course: { Done: false } now } run || !run.Foes.Contains(e)) return;
                    if (kind == Lessons.Interrupt) run.SingAt = Environment.TickCount64 + LessonPause;
                    if (kind == Lessons.Guard ? now.Struck(Environment.TickCount64) : now.Happened(kind)) await Counted(c, run, CancellationToken.None);
                });
            }
            catch (Exception x) when (x is IOException or ObjectDisposedException or OperationCanceledException) { } // the player has left
        });
    }

    async Task Counted(Connection c, LessonRun run, CancellationToken stop)
    {
        var now = run.Course;
        // A rescue has one goal, the defeat of the enemy. The heals until then are not shown.
        if (now.Step.Kind == Lessons.Rescue && now.Count < now.Step.Count) return;
        await c.Send(stop, World.InvokeClient, LessonWindow, "UpdateTrace", (long)now.Lesson.Id, (long)now.Number, (long)(now.Step.Kind == Lessons.Rescue ? 1 : now.Count));
        if (!now.Complete) return;
        now.Next();
        if (!now.Done) { await PrepareStep(c, run, stop); return; }
        TakeFigures(c, run);
        var bag = c.Items!;
        if (bag.LessonOf(now.Lesson.Id) == 0)
        {
            bag.SetLesson(now.Lesson.Id, 1);
            Store(c, ItemKey, bag.Save());
        }
        await TellLesson(c, CurrentLesson(new LuaTable().Set(LessonValue + "Complete" + now.Lesson.Id, 1L), now), stop);
        await c.Send(stop, World.InvokeClient, LessonWindow, "CompleteLesson");
        await Tell(c, "Lesson finished. Take the reward from the window, choose another lesson or type !leave to go back.", stop);
        c.Log($"Lesson {now.Lesson.Id} finished");
    }

    async Task RunLessons(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await clock.WaitForNextTickAsync(stop))
                foreach (var c in _pupils.Values)
                {
                    if (!await c.Gate.WaitAsync(0, stop)) continue; // busy, a second later is soon enough
                    try { if (c.InWorld && c.Selected is not null) await WatchLesson(c, stop); }
                    catch (Exception e) when (e is not OperationCanceledException) { c.Log("Lesson: " + e); }
                    finally { c.Gate.Release(); }
                }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Once a second: what the figures do.</summary>
    async Task WatchLesson(Connection c, CancellationToken stop)
    {
        if (c.Lesson is not { Arrived: true, Course: { Done: false } course } run) return;
        long now = Environment.TickCount64, pid = Pid(c.Selected!);
        foreach (var (skill, ready) in run.Rests.ToArray())
        {
            if (now < ready) continue;
            run.Rests.Remove(skill);
            if (_cooldowns.Shift(pid, skill, -_cooldowns.Left(pid, skill)) is { } rested) await c.Send(stop, (int)rested[0]!, rested[1..]);
            if (c.Perks.Charge(skill) is { } rule) await c.Send(stop, Cooldowns.SomeCharges, _cooldowns.Recharge(pid, rule, rule.Most)[1..]);
        }
        if (course.Step.Kind == Lessons.Mastery)
        {
            if (Combat.MasteryOf(c.Selected![IStorage.PreferenceKey] as LuaTable) == 1 && course.Happened(Lessons.Mastery)) await Counted(c, run, stop);
            return;
        }
        if (!run.Begun && now < run.BeginAt) return;
        run.Begun = true;
        switch (course.Step.Kind)
        {
            case Lessons.Interrupt when now >= run.SingAt:
                run.SingAt = now + LessonSings + LessonPause;
                foreach (var e in run.Foes) _fight.Sing(e, LessonSpell, LessonSings, pid);
                break;
            case Lessons.Guard:
                foreach (var e in run.Foes) if (e.Aim == 0) _fight.Provoke(e, pid);
                break;
            case Lessons.Rescue when run.Friends.FirstOrDefault() is { } friend:
                run.Part = Math.Max(0.1, run.Part - RescueLoss);
                c.Post(World.SyncUpdate, World.Health(friend.Uid, run.Part, false));
                break;
        }
    }
}
