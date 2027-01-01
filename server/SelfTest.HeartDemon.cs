using System.Collections.Concurrent;
using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>The fights of Flight from the Heart Demon I and II, with everything they do once, one step right after the other. All at the same time, each on a copy of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> HeartDemonPart()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            BookOfADungeon();
            await Task.WhenAll(HeartDemon(1047, [14811, 14812, 14813, 14814], stop.Token), HeartDemon(1064, [14619, 14815, 14816, 14620], stop.Token), Zones(stop.Token),
                PlainFights(1042, [13759, 13760, 13761, 13762], [2, 3, 7], stop.Token), PlainFights(1049, [13644, 13645, 13646, 13647], [2, 3, 7], stop.Token), PlainFights(1040, [11137, 11455, 11456, 11141], [2, 3, 7], stop.Token),
                PlainFights(1041, [11563, 11560, 11559, 10646, 10647, 10648], [2, 3, 7], stop.Token), PlainFights(1012, [11479, 11477, 11478, 11480], [2, 3, 7], stop.Token),
                PlainFights(1022, [12605, 12606, 12607, 12608], [2, 3, 7], stop.Token), Elements(stop.Token),
                PlainFights(2525, [1472, 1473, 1474, 1475], [2, 3, 7], stop.Token), Firestone(stop.Token),
                Turned(stop.Token), Senses(stop.Token), Rifts(stop.Token), Roams(stop.Token), Jails(stop.Token), Stops(stop.Token));
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Bosse FEHLGESCHLAGEN: " + e); return false; }
    }

    static async Task HeartDemon(int Map, int[] bosses, CancellationToken stop)
    {
        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), $"{Map}-*.json").Length > 0) folder = Path.Combine(up.FullName, "bosses");
        if (folder is null) return; // a server without the shipped files
        var plans = Directory.GetFiles(folder, $"{Map}-*.json").Select(f => Choreography.Read(File.ReadAllText(f))).Where(p => bosses.Contains(p.Boss)).ToArray(); // not those who only help
        Expect(plans.SelectMany(p => p.Modes.Select(m => (p.Boss, m))).Order().SequenceEqual(bosses.Order().SelectMany(b => new[] { (b, 2), (b, 3) })), "Heart Demon: every boss on both difficulties");
        var steps = plans.SelectMany(p => p.Phases).SelectMany(p => p.Steps).ToArray();
        Expect(steps.Where(s => s is { Skill: > 0, Damage: > 0 }).All(s => Combat.HitsOf(s.Skill)?.Hits.Length > 0 || s.Mark > 0 || s.Zones.Length > 0 || s.Skill == 3007217), "Heart Demon: every skill hits or does something to its target"); // its program throws the balls of silk
        Expect(steps.Where(s => s.Mark > 0).All(s => Combat.BuffOf(s.Mark) is not null) && steps.Where(s => s.Buff > 0).All(s => Combat.BuffOf(s.Buff) is not null) && steps.SelectMany(s => s.Zones).All(z => (z.Buff == 0 || Combat.BuffOf(z.Buff) is not null) && new[] { z.Stands, z.Leaves }.All(n => n == 0 || Combat.Create(n, new(Map, 0, 0, 0, 0)) is not null)), "Heart Demon: the server knows what they give");
        string Wrong(string step) { try { Choreography.Read("{\"boss\":1,\"name\":\"x\",\"phases\":[{\"name\":\"A\",\"steps\":[" + step + "]}]}"); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Wrong("{\"at\":1,\"say\":\"x\",\"mark\":5}").Contains("mark") && Wrong("{\"at\":1,\"skill\":5,\"idle\":true}").Contains("idle") && Wrong("{\"at\":1,\"spawn\":5,\"while\":6}").Contains("6")
            && Wrong("{\"at\":1,\"skill\":5,\"mark\":6,\"markLasts\":2}") == "", "Heart Demon: mistakes in the new fields are named");

        var places = new Dictionary<long, Place>();
        var casts = new ConcurrentQueue<(int Scene, long Who, int Skill)>();
        var hurt = new ConcurrentDictionary<int, int>();
        Fight fight = null!;
        fight = new Fight((scene, _, type, frame) => { if (type == World.MoveCombat) casts.Enqueue((scene, BinaryPrimitives.ReadInt64LittleEndian(frame), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31)))); },
            (scene, _, m) => { if (Convert.ToInt32(m[0]) == 348) hurt.AddOrUpdate(scene, 1, (_, n) => n + 1); }, (_, _) => { }, pid => places.TryGetValue(pid, out var p) ? p : null, (_, _, _) => { },
            _ => new Stats(1, Levels.First, []), _ => null, (_, _, _) => { }, (_, _, _) => { }, at => [.. places.Where(p => at is null || p.Value.Scene == at).Select(p => p.Key)]);
        var came = new ConcurrentQueue<Enemy>();
        fight.Returned += came.Enqueue;
        var fights = new List<(Choreography.Plan Plan, Enemy Boss, long Pid)>();
        void Begin(Choreography.Plan plan, int number)
        {
            var place = new Place(Map, 200, 0, 0, 0) { Copy = new Instance(500 + number, Map, plan.Modes[0], "test", new(5, 0, 0, 0, 0)) };
            places[number] = place;
            var boss = fight.Add(new(plan.Boss, 880_000 + number, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = plan.Modes[0] }, Map, place.Scene);
            boss.Run = new(plan with { Phases = [.. plan.Phases.Select(p => p with { Steps = [.. p.Steps.Select((s, i) => s with { At = i * 0.01, Every = 0 })] })] }, Environment.TickCount64);
            boss.Attackers.Add(number); boss.Threat[number] = 100;
            fights.Add((plan, boss, number));
        }
        foreach (var (i, plan) in plans.Index())
        {
            // The same skill at another time needs no second look. Where no step waits for another one, two halves run side by side.
            var all = plan.Phases.Single().Steps;
            all = [.. all.Where((s, n) => s.Skill == 0 || !all.Take(n).Any(o => o.Skill == s.Skill))];
            Choreography.Plan With(IEnumerable<Choreography.Step> some) => plan with { Phases = [plan.Phases[0] with { Steps = [.. some] }] };
            if (all.Any(s => s is not { While: 0, With: 0, By: 0, Cover: 0 })) { Begin(With(all), i + 1); continue; }
            Begin(With(all.Where((_, n) => n % 2 == 0)), i + 1);
            Begin(With(all.Where((_, n) => n % 2 == 1)), i + 51);
        }
        // The same king, but nobody has called a cocoon
        if (plans.FirstOrDefault(p => p is { Boss: 14812, Modes: [3] }) is { } king)
            Begin(king with { Phases = [.. king.Phases.Select(p => p with { Steps = [.. p.Steps.Where(s => s.Spawn != 14907)] })] }, 99);

        var marks = new HashSet<(long, int)>();
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        bool Done((Choreography.Plan Plan, Enemy Boss, long Pid) f) => f.Plan.Phases[0].Steps.Where(s => s.Skill > 0).All(s => casts.Any(c => c.Skill == s.Skill && (s.By == 0 ? c.Who == f.Boss.Npc.Uid : c.Scene == f.Boss.Scene && c.Who != f.Boss.Npc.Uid))) && f.Plan.Phases[0].Steps.Where(s => s.Mark > 0).All(s => marks.Contains((f.Pid, s.Mark)));
        for (int i = 0; i < 1000 && !fights.All(Done); i++)
        {
            await Task.Delay(50, stop);
            foreach (var f in fights) fight.LifeForTest(f.Pid, 1); // larvae come while the king is still busy, and they are as strong as ever
            foreach (var f in fights) foreach (var s in f.Plan.Phases[0].Steps) if (s.Mark > 0 && fight.HasBuffForTest(f.Pid, s.Mark)) marks.Add((f.Pid, s.Mark));
        }
        string late = string.Join(", ", fights.Where(f => !Done(f)).Select(f => $"{f.Plan.Boss} d{f.Plan.Modes[0]}: {string.Join(' ', casts.Where(c => c.Who == f.Boss.Npc.Uid).Select(c => c.Skill))}"));
        Expect(late == "", $"Heart Demon: all of them use every skill and reach their target {late}");
        Expect(fights.All(f => hurt.GetValueOrDefault(f.Boss.Scene) > 0), "Heart Demon: they hurt");
        Expect(fights.Where(f => f.Pid != 99).All(f => f.Plan.Phases[0].Steps.Where(s => s.Spawn > 0).All(s => came.Count(h => h.Scene == f.Boss.Scene && h.Npc.Tid == s.Spawn) == f.Plan.Phases[0].Steps.Where(o => o.Spawn == s.Spawn).Sum(o => o.Count))), "Heart Demon: their helpers come, as many as the file says");
        end.Cancel();
        if (Map != 1047) return;
        var cocoons = came.Where(h => h.Npc.Tid == 14907).ToArray();
        Expect(cocoons.Length == 3 && cocoons.All(k => k.Npc.X == k.Home.X && k.Npc.Y == k.Home.Y && casts.All(c => c.Who != k.Npc.Uid)), "Heart Demon: cocoons only lie there");
        Expect(came.Where(h => h.Npc.Tid is 14906 or 15218).All(h => cocoons.Any(k => k.Scene == h.Scene && Math.Abs(k.Home.X - h.Home.X) + Math.Abs(k.Home.Y - h.Home.Y) < 500)), "Heart Demon: larvae and moths come out of one");
        Expect(came.All(h => h.Scene != fights[^1].Boss.Scene), "Heart Demon: and without one none come");
    }

    /// <summary>Places on the ground, the shelter behind a pillar and helpers who join in, each with players who stand right and wrong.</summary>
    static async Task Zones(CancellationToken stop)
    {
        var at = new Place(5, 0, 0, 0, 0);
        Expect(Fight.Covers(at, 700, 0, 0, 6, 1000, 500) && Fight.Covers(at, -700, 0, 0, 6, 1000, 500) && !Fight.Covers(at, 300, 0, 0, 6, 1000, 500) && !Fight.Covers(at, 1200, 0, 0, 6, 1000, 500), "Zones: a ring hits all around, not inside and not outside");
        string Plan(string step) => "{\"boss\":9009,\"name\":\"x\",\"phases\":[{\"name\":\"A\",\"waits\":true,\"steps\":[" + step + "]}]}"; // no blows of his own in between
        string Wrong(string step) { try { Choreography.Read(Plan(step)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Wrong("{\"at\":1,\"skill\":5,\"zones\":[{\"on\":\"moon\",\"radius\":5}]}").Contains("moon") && Wrong("{\"at\":1,\"skill\":5,\"zones\":[{}]}").Contains("radius") && Wrong("{\"at\":1,\"skill\":5,\"zones\":[{\"on\":\"boss\",\"follow\":true,\"radius\":5}]}").Contains("follow")
            && Wrong("{\"at\":1,\"skill\":5,\"cover\":7}").Contains("7") && Wrong("{\"at\":1,\"say\":\"x\",\"zones\":[{\"radius\":5}]}").Contains("zones") && Wrong("{\"at\":1,\"skill\":5,\"cover\":7,\"zones\":[{\"radius\":5,\"leaves\":7}]}") == "", "Zones: mistakes in a file are named");

        async Task<(Dictionary<long, double> Life, Fight Fight, Enemy Boss, ConcurrentQueue<int> Frames, ConcurrentQueue<Enemy> Came)> Play(string step, Dictionary<long, Place> places, int ms, Action<ConcurrentQueue<Enemy>>? meanwhile = null, int who = 9009, bool broken = false, bool leaves = false, params long[] hit)
        {
            var frames = new ConcurrentQueue<int>();
            var came = new ConcurrentQueue<Enemy>();
            var fight = new Fight((_, _, type, _) => frames.Enqueue(type), (_, _, m) => { if (m[0] is 469L) frames.Enqueue(469); }, (_, _) => { }, pid => places.GetValueOrDefault(pid), (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [.. places.Keys]);
            fight.Returned += came.Enqueue;
            if (broken) fight.Returned += o => o.Hp = 0; // as soon as it stands there
            var boss = fight.Add(new(who, 9_900_009, 0, 0, 0, 0, []) { Boss = true, Power = 0.3 }, 5);
            boss.Run = new(Choreography.Read(Plan(step)), Environment.TickCount64);
            foreach (long pid in places.Keys) boss.Attackers.Add(pid);
            boss.Threat[1] = 100;
            using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            _ = fight.Run(end.Token);
            // Counted from the moment it begins, or somebody comes. That is after about two seconds, and later on a busy computer.
            for (int i = 0; i < 1500 && came.IsEmpty && !frames.Contains(World.MoveCombat); i++) await Task.Delay(10, stop);
            if (who != 9009) meanwhile?.Invoke(came);
            await Task.Delay(ms / 2, stop);
            if (who == 9009) meanwhile?.Invoke(came);
            await Task.Delay(ms - ms / 2, stop);
            await Comes(() => hit.All(pid => fight.LifeOf(pid) < 1) && (!leaves || frames.Contains(World.SyncLeave)), 6000); // what has to hit may do so later on a busy computer
            end.Cancel();
            return (places.Keys.ToDictionary(p => p, fight.LifeOf), fight, boss, frames, came);
        }
        Place P(double x, double y = 0) => new(5, x, y, 0, 0);
        const string Only = "\"at\":0,\"skill\":3007228,\"damage\":0,\"zones\":[{";
        // 1 is the tank and stands still, 2 far from him.
        var still = Play("{" + Only + "\"at\":0.2,\"after\":1.2,\"shows\":100024,\"thing\":100039,\"radius\":300,\"ratio\":10}]}", new() { [1] = P(300), [2] = P(1500) }, 5000, leaves: true, hit: 1);
        var leaves = new Dictionary<long, Place> { [1] = P(300), [2] = P(1500) };
        var walked = Play("{" + Only + "\"at\":0.2,\"after\":6,\"radius\":300,\"ratio\":10}]}", leaves, 9000, _ => leaves[1] = P(-900));
        var hunted = new Dictionary<long, Place> { [1] = P(300), [2] = P(1500) };
        var follows = Play("{" + Only + "\"at\":0.2,\"after\":6,\"follow\":true,\"radius\":300,\"ratio\":10}]}", hunted, 9000, _ => hunted[1] = P(1400), hit: [1, 2]);
        var alone = Play("{" + Only + "\"at\":0.2,\"radius\":300,\"ratio\":10,\"share\":true}]}", new() { [1] = P(300), [2] = P(1500) }, 4400, hit: 1);
        var shared = Play("{" + Only + "\"at\":0.2,\"radius\":300,\"ratio\":10,\"share\":true}]}", Enumerable.Range(1, 5).ToDictionary(i => (long)i, i => P(300 + i)), 4400, hit: [1, 2, 3, 4, 5]);
        var sword = "{" + Only + "\"on\":\"around\",\"within\":[500,500],\"at\":0.1,\"after\":2.5,\"stands\":14621,\"radius\":2000,\"ratio\":10}]}";
        var falls = Play(sword, new() { [1] = P(300) }, 7000, hit: 1);
        var broken = Play(sword, new() { [1] = P(300) }, 7000, broken: true);
        // The pillar stands at 600, whoever is behind it is safe, in front of it or beside it not
        var hides = Play("{\"at\":0,\"spawn\":14623,\"count\":1,\"distance\":0,\"idle\":true},{\"at\":6,\"skill\":3007250,\"cover\":14623}", new() { [1] = P(300), [2] = P(1000), [3] = P(0, 1000) }, 11800,
            came => { foreach (var o in came) o.Npc = o.Npc with { X = 600, Y = 0 }; }, 14620, leaves: true, hit: 3);
        await Task.Delay(700, stop);
        var joins = Play("{\"at\":0,\"spawn\":15040,\"count\":2,\"distance\":900,\"idle\":true},{\"at\":0.5,\"skill\":3007299,\"by\":15040,\"target\":\"random\"}", new() { [1] = P(100) }, 8000, hit: 1);
        await Task.WhenAll(still, walked, follows, alone, shared, falls, broken, hides, joins);
        Expect(still.Result.Life[1] < 1 && still.Result.Life[2] == 1, $"Zones: who stays where the sign was is hit, the others not ({string.Join(' ', still.Result.Life)}, boss {still.Result.Boss.Npc.X:0} {string.Join(',', still.Result.Frames.Distinct())})");
        Expect(still.Result.Frames.Contains(World.SyncEnter) && still.Result.Frames.Contains(World.SyncLeave), "Zones: the signs come and go");
        Expect(walked.Result.Life[1] == 1, "Zones: who leaves in time is not hit");
        Expect(follows.Result.Life[1] < 1 && follows.Result.Life[2] < 1, "Zones: one that follows hits where its player has gone, and who is there");
        Expect(1 - shared.Result.Life[1] < (1 - alone.Result.Life[1]) * 0.5 && shared.Result.Life.Values.All(l => l < 1), $"Zones: five share what one alone suffers ({1 - alone.Result.Life[1]:0.0000}, {1 - shared.Result.Life[1]:0.0000})");
        Expect(falls.Result.Life[1] < 1 && broken.Result.Life[1] == 1 && broken.Result.Came.Count == 1, $"Zones: a sword falls, unless it was destroyed before ({falls.Result.Life[1]}, {broken.Result.Life[1]})");
        Expect(joins.Result.Came.Count == 2 && joins.Result.Life[1] < 1, "Zones: helpers use a skill in place of the boss");
        Expect(hides.Result.Life[3] < 1 && hides.Result.Frames.Contains(World.SyncLeave), $"Zones: beside the pillar one is hit, and it breaks ({string.Join(' ', hides.Result.Life)})");
        Expect(hides.Result.Life[2] == 1, $"Zones: behind the pillar one is safe ({string.Join(' ', hides.Result.Life)})");
    }
}
