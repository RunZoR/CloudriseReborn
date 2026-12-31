using System.Collections.Concurrent;
using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>The fights of Flight from the Heart Demon I and II of Wild Demon Isle and of Three-Legged Sea, with everything they do once, one step right after the other. All at the same time, each on a copy of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> HeartDemonPart()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            await Task.WhenAll(HeartDemon(1047, [14811, 14812, 14813, 14814], [2, 3], stop.Token), HeartDemon(1064, [14619, 14815, 14816, 14620], [2, 3], stop.Token),
                HeartDemon(1042, [13759, 13760, 13761, 13762], [2, 3, 7], stop.Token), Turned(stop.Token),
                HeartDemon(1049, [13644, 13645, 13646, 13647], [2, 3, 7], stop.Token), HeartDemon(1040, [11137, 11455, 11456, 11141], [2, 3, 7], stop.Token), HeartDemon(1041, [11563, 11560, 11559, 10646, 10647, 10648], [2, 3, 7], stop.Token), HeartDemon(1012, [11479, 11477, 11478, 11480], [2, 3, 7], stop.Token), HeartDemon(1022, [12605, 12606, 12607, 12608], [2, 3, 7], stop.Token), HeartDemon(2525, [1472, 1473, 1474, 1475], [2, 3, 7], stop.Token), Firestone(stop.Token), Elements(stop.Token), Senses(stop.Token), Rifts(stop.Token), Jails(stop.Token), Stops(stop.Token), Roams(stop.Token), Zones(stop.Token));
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Bosse FEHLGESCHLAGEN: " + e); return false; }
    }

    static async Task HeartDemon(int Map, int[] bosses, int[] modes, CancellationToken stop)
    {
        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), $"{Map}-*.json").Length > 0) folder = Path.Combine(up.FullName, "bosses");
        if (folder is null) return; // a server without the shipped files
        var plans = Directory.GetFiles(folder, $"{Map}-*.json").Select(f => Choreography.Read(File.ReadAllText(f))).ToArray();
        Expect(plans.SelectMany(p => p.Modes.Select(m => (p.Boss, m))).Order().SequenceEqual(bosses.Order().SelectMany(b => modes.Where(m => b is not (13647 or 11141 or 10646 or 10647 or 10648 or 11480 or 12608) || m != 2).Select(m => (b, m)))), "Heart Demon: every boss on both difficulties");
        Expect(plans.All(p => p.Phases.SelectMany(o => o.Steps).Where(s => s.Mark > 0 && s.MarkLasts == 0 && Combat.BuffOf(s.Mark) is { Time: 0, Beats.Length: > 0 }).All(s => p.Wounds.Contains(s.Mark))), "Heart Demon: what bleeds without an end can be healed");
        var steps = plans.SelectMany(p => p.Phases).SelectMany(p => p.Steps).ToArray();
        Expect(steps.Where(s => s is { Skill: > 0, Damage: > 0 }).All(s => Combat.HitsOf(s.Skill)?.Hits.Length > 0 || s.Mark > 0 || s.Zones.Length > 0), "Heart Demon: every skill hits or does something to its target");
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
            // A wound could be healed again before anybody has looked, the player is in full health
            boss.Run = new(plan with { Wounds = [], Phases = [.. plan.Phases.Select(p => p with { Steps = [.. p.Steps.OrderBy(s => s.Dismiss > 0).Select((s, i) => s with { At = i * 0.01, Every = 0 })] })] }, Environment.TickCount64);
            boss.Attackers.Add(number); boss.Threat[number] = 100;
            fights.Add((plan, boss, number));
        }
        // Every step once, whichever phase it belongs to, and nothing keeps the boss busy for longer than its move
        foreach (var (i, plan) in plans.Select(p => p with { Phases = [p.Phases[0] with { UntilHealth = null, Steps = [.. p.Phases.SelectMany(o => o.Steps).SelectMany(s => s.Or.Append(s.Spawn).Select(kind => s with { Spawn = kind, Or = [] })).Select(s => s with { Busy = 0, AfterStop = false, AfterBlow = false, Shifts = "", Alone = 0, IfAtMost = null, IfAll = 0, Jails = false })] }] }).Index())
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
        bool Called((Choreography.Plan Plan, Enemy Boss, long Pid) f) => f.Pid == 99 || f.Plan.Phases[0].Steps.Where(s => s.Spawn > 0).All(s => came.Count(h => h.Scene == f.Boss.Scene && h.Npc.Tid == s.Spawn) == f.Plan.Phases[0].Steps.Where(o => o.Spawn == s.Spawn).Sum(o => o.Count));
        bool Done((Choreography.Plan Plan, Enemy Boss, long Pid) f) => f.Plan.Phases[0].Steps.Where(s => s.Skill > 0).All(s => casts.Any(c => c.Skill == s.Skill && (s.By == 0 ? c.Who == f.Boss.Npc.Uid : c.Scene == f.Boss.Scene && c.Who != f.Boss.Npc.Uid))) && f.Plan.Phases[0].Steps.Where(s => s.Mark > 0).All(s => marks.Contains((f.Pid, s.Mark)));
        for (int i = 0; i < 1000 && !fights.All(f => Done(f) && Called(f)); i++)
        {
            await Task.Delay(50, stop);
            foreach (var f in fights) foreach (var s in f.Plan.Phases[0].Steps) if (s.Mark > 0 && fight.HasBuffForTest(f.Pid, s.Mark)) marks.Add((f.Pid, s.Mark));
        }
        string missing = string.Join(", ", fights.Where(f => !Called(f)).Select(f => $"{f.Plan.Boss} d{f.Plan.Modes[0]}"));
        string late = string.Join(", ", fights.Where(f => !Done(f)).Select(f => $"{f.Plan.Boss} d{f.Plan.Modes[0]}: {string.Join(' ', casts.Where(c => c.Who == f.Boss.Npc.Uid).Select(c => c.Skill))}"));
        Expect(late == "", $"Heart Demon: all of them use every skill and reach their target {late}");
        Expect(fights.All(f => hurt.GetValueOrDefault(f.Boss.Scene) > 0), "Heart Demon: they hurt");
        Expect(missing == "", $"Heart Demon: their helpers come, as many as the file says {missing}");
        end.Cancel();
        if (Map != 1047) return;
        var cocoons = came.Where(h => h.Npc.Tid == 14907).ToArray();
        Expect(cocoons.Length == 3 && cocoons.All(k => k.Npc.X == k.Home.X && k.Npc.Y == k.Home.Y && casts.All(c => c.Who != k.Npc.Uid)), "Heart Demon: cocoons only lie there");
        Expect(came.Where(h => h.Npc.Tid is 14906 or 15218).All(h => cocoons.Any(k => k.Scene == h.Scene && Math.Abs(k.Home.X - h.Home.X) + Math.Abs(k.Home.Y - h.Home.Y) < 500)), "Heart Demon: larvae and moths come out of one");
        Expect(came.All(h => h.Scene != fights[^1].Boss.Scene), "Heart Demon: and without one none come");
    }

    /// <summary>What the Rotting Grotto brought: skills to stop while they already hurt, steps for one stopped skill only, threads, silk to shake off and a pearl that rolls.</summary>
    static async Task Stops(CancellationToken stop)
    {
        Place P(double x, double y = 0, double z = 0) => new(99_999, x, y, z, 0);
        string Plan(string steps, string top = "") => "{\"boss\":9009,\"name\":\"x\"," + top + "\"phases\":[{\"name\":\"A\",\"steps\":[" + steps + "]}]}";
        string Wrong(string step, string top = "") { try { Choreography.Read(Plan(step, top)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        const string Blow = "\"skill\":4101409,\"damage\":0,", Hits = "\"buff\":1490,\"ratio\":0.1,";
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        Expect(Wrong("{\"at\":1," + Blow + "\"channels\":5}").Contains("channels") && Wrong("{\"at\":1," + Blow + "\"breakable\":true},{\"at\":1,\"afterStop\":true,\"of\":5,\"buff\":1488}").Contains("of names")
            && Wrong("{\"at\":1," + Blow + "\"rolls\":[500,2]}").Contains("rolls") && Wrong("{\"at\":1," + Blow + "\"zones\":[]}", "\"shakes\":{\"1619\":0},").Contains("shakes"), "Stops: mistakes in the new fields are named");

        await Task.WhenAll(
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"breakable\":true,\"prepares\":0.5,\"channels\":8,\"busy\":9,\"zones\":[{" + Hits + "\"buffLasts\":1,\"on\":\"boss\",\"at\":1,\"times\":25,\"pause\":0.3,\"every\":0.25,\"radius\":1000},{\"buff\":1489,\"buffLasts\":1.5,\"on\":\"target\",\"at\":0.8,\"thing\":332072,\"radius\":200,\"lasts\":30}]},"
                + "{\"at\":0.1,\"afterStop\":true,\"of\":4101409,\"buff\":1488},{\"at\":60,\"skill\":4101183,\"breakable\":true},{\"at\":0.1,\"afterStop\":true,\"of\":4101183,\"buff\":1445}"), new() { [1] = P(300) }, stop, async (fight, boss, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490) && fight.HasBuffForTest(1, 1489), 6000), "Stops: a long skill hurts while it goes on");
                fight.BreakForTest(boss);
                Expect(await Soon(() => fight.HasBuffForTest(boss.Npc.Uid, 1488), 4000) && !fight.HasBuffForTest(boss.Npc.Uid, 1445), "Stops: stopped then, only what belongs to this skill follows");
                await Task.Delay(2500, stop);
                Expect(!fight.HasBuffForTest(1, 1490) && fight.HasBuffForTest(1, 1489), "Stops: it ends, and what lies on the ground stays");
            }),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{" + Hits + "\"on\":\"all\",\"has\":1537,\"at\":1,\"radius\":2000},{\"on\":\"boss\",\"has\":1490,\"at\":1.5,\"radius\":2000,\"buff\":1619,\"stacks\":10}]}", "\"full\":{\"1619\":3333118},"), new() { [1] = P(300), [2] = P(350) }, stop, async (fight, boss, _, _) =>
            {
                fight.Bestow(1, boss.Npc.Uid, 1537);
                Expect(await Soon(() => fight.HasBuffForTest(1, 3333118), 6000) && !fight.HasBuffForTest(1, 1619), "Stops: a buff that a place gives turns into another one as well");
                Expect(!fight.HasBuffForTest(2, 1490) && !fight.HasBuffForTest(2, 3333118), "Stops: and only those with the thread are meant");
            }),
            FoughtOn(Plan("{\"at\":60," + Blow + "\"zones\":[]}", "\"shakes\":{\"1619\":3},"), new() { [1] = P(300, 0, 150), [2] = P(300) }, stop, async (fight, boss, _, _) =>
            {
                for (int i = 0; i < 7; i++) { fight.Bestow(1, boss.Npc.Uid, 1619); fight.Bestow(2, boss.Npc.Uid, 1619); }
                Expect(await Soon(() => !fight.HasBuffForTest(1, 1619), 5000) && fight.StackForTest(2, 1619) == 7, "Stops: silk is shaken off in the air, not on the ground");
            }),
            // The pearl stands close by, wherever chance puts it, and rolls at whoever is farther from the boss by then
            FoughtOn(Plan("{\"at\":0.2,\"spawn\":11481,\"distance\":400,\"idle\":true},{\"at\":1.5," + Blow + "\"target\":\"far\",\"while\":11481,\"rolls\":[2200,2],\"zones\":[{" + Hits + "\"on\":\"boss\",\"radius\":150}]}"), new() { [1] = P(1400), [2] = P(0, 100) }, stop, async (fight, _, _, came) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490) || fight.HasBuffForTest(2, 1490), 9000), "Stops: the pearl rolls over somebody");
                var pearl = came.First(h => h.Npc.Tid == 11481);
                Expect(await Soon(() => Math.Sqrt(Math.Pow(pearl.Npc.X - pearl.Home.X, 2) + Math.Pow(pearl.Npc.Y - pearl.Home.Y, 2)) > 800, 3000), "Stops: and goes on");
            }),
            Burst(false), Burst(true));

        async Task Burst(bool destroyed) => await FoughtOn(Plan("{\"at\":0.2,\"spawn\":11481,\"distance\":400,\"idle\":true},{\"at\":1.5,\"skill\":4101370,\"by\":11481,\"damage\":0,\"zones\":[{" + Hits + "\"on\":\"boss\",\"at\":3,\"radius\":2500}]}"), new() { [1] = P(300) }, stop, async (fight, _, _, came) =>
        {
            Expect(await Soon(() => came.Count > 0, 4000), "Stops: the pearl is there");
            if (destroyed)
            {
                await Task.Delay(1800, stop);
                fight.LoseForTest(came.First(), 1, 1e9);
                await Task.Delay(4500, stop);
                Expect(!fight.HasBuffForTest(1, 1490), "Stops: destroyed in time it does not burst");
            }
            else Expect(await Soon(() => fight.HasBuffForTest(1, 1490), 8000), "Stops: left alone it bursts");
        });
    }

    /// <summary>What Jubao Residence brought: prisons, walls, clouds that react, a boss who runs after somebody, helpers who mend and friends who make stronger.</summary>
    static async Task Jails(CancellationToken stop)
    {
        Place P(double x, double y = 0, double z = 0) => new(99_999, x, y, z, 0);
        string Plan(string steps, string top = "") => "{\"boss\":9009,\"name\":\"x\"," + top + "\"phases\":[{\"name\":\"A\",\"steps\":[" + steps + "]}]}";
        string Wrong(string step) { try { Choreography.Read(Plan(step)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        const string Blow = "\"skill\":4101409,\"damage\":0,", Hits = "\"buff\":1490,\"every\":1,\"ratio\":0.1,";
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        Expect(Wrong("{\"at\":1," + Blow + "\"jails\":true}").Contains("jail") && Wrong("{\"at\":1," + Blow + "\"hunts\":[500,5]}").Contains("hunts") && Wrong("{\"at\":1," + Blow + "\"mends\":5}").Contains("mends")
            && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"box\":50}]}").Contains("box") && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"thing\":3,\"lasts\":5,\"reacts\":[4]}]}").Contains("reacts"), "Jails: mistakes in the new fields are named");

        await Task.WhenAll(
            // Only the first has enough layers. Once the prison is destroyed he is free.
            FoughtOn(Plan("{\"at\":1," + Blow + "\"jails\":true}", "\"jail\":{\"buff\":1621,\"from\":3,\"holds\":1630,\"npc\":11565},"), new() { [1] = P(200), [2] = P(300) }, stop, async (fight, boss, _, came) =>
            {
                for (int i = 0; i < 3; i++) fight.Bestow(1, boss.Npc.Uid, 1621);
                fight.Bestow(2, boss.Npc.Uid, 1621);
                Expect(await Soon(() => fight.HasBuffForTest(1, 1630), 8000) && came.Count == 1 && !fight.HasBuffForTest(1, 1621) && !fight.HasBuffForTest(2, 1630), "Jails: whoever has enough layers is locked up");
                fight.LoseForTest(came.First(), 2, 1e9);
                Expect(await Soon(() => !fight.HasBuffForTest(1, 1630), 3000), "Jails: and free once the prison is destroyed");
            }),
            FoughtOn(Plan("{\"at\":1," + Blow + "\"jails\":true}", "\"jail\":{\"buff\":1621,\"from\":1,\"holds\":1630,\"npc\":11565},"), new() { [1] = P(200) }, stop, async (fight, boss, _, _) =>
            {
                fight.Bestow(1, boss.Npc.Uid, 1621);
                Expect(await Soon(() => fight.HasBuffForTest(1, 1630), 8000), "Jails: one alone is locked up");
                fight.LoseForTest(boss, 1, 1e12);
                Expect(await Soon(() => !fight.HasBuffForTest(1, 1630), 1000), "Jails: and free when the boss dies");
            }),
            // Whoever stands still inside is safe
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{" + Hits + "\"on\":\"target\",\"box\":110,\"thing\":332096,\"inner\":150,\"radius\":151,\"lasts\":8}]}"), new() { [1] = P(300), [2] = P(300, 150) }, stop, async (fight, _, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(2, 1490), 4000) && !fight.HasBuffForTest(1, 1490), "Jails: walls hurt outside, not in the middle");
            }),
            // Miasma under the first one, mist beside it: both go, the blast reaches the second
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{\"on\":\"boss\",\"thing\":332086,\"radius\":300,\"lasts\":30,\"bound\":true,\"every\":1,\"ratio\":0.01},{\"on\":\"target\",\"at\":1,\"thing\":332093,\"radius\":300,\"lasts\":30,\"ratio\":0.01,\"reacts\":[332086],\"into\":[{" + Hits + "\"radius\":300}]}]}"), new() { [1] = P(200), [2] = P(300) }, stop, async (fight, boss, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490) && fight.HasBuffForTest(2, 1490), 6000), "Jails: miasma and mist blow up together");
                Expect(await Soon(() => boss.Run!.Clouds.Count == 0, 1000), "Jails: and both are gone");
            }),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{\"on\":\"boss\",\"thing\":332086,\"radius\":300,\"lasts\":30,\"bound\":true}]},{\"at\":3,\"skill\":4101249,\"damage\":0,\"clears\":[332086]}"), new() { [1] = P(200) }, stop, async (_, boss, _, _) =>
            {
                Expect(await Soon(() => boss.Run!.Clouds.Count == 1, 3000) && await Soon(() => boss.Run!.Clouds.Count == 0, 9000), "Jails: a boss takes in the mist");
            }),
            // He gets to somebody far away and falls at the end
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"target\":\"far\",\"busy\":9,\"hunts\":[500,3],\"zones\":[{" + Hits + "\"on\":\"boss\",\"radius\":100},{\"thing\":332095,\"radius\":100,\"lasts\":2},{\"radius\":3000,\"buff\":1489}]}"), new() { [1] = P(-300), [2] = P(1200) }, stop, async (fight, boss, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(2, 1490), 8000) && boss.Npc.X > 900 && !fight.HasBuffForTest(1, 1490), "Jails: he runs after his target");
                Expect(await Soon(() => fight.HasBuffForTest(1, 1489), 5000), "Jails: and what comes at the end reaches everybody");
            }),
            // Low things: the second one is in the air
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{" + Hits + "\"on\":\"boss\",\"turns\":[0],\"ahead\":800,\"row\":12,\"thing\":332078,\"shoots\":-700,\"radius\":50,\"lasts\":3,\"low\":true}]}"), new() { [1] = P(300), [2] = P(300, 200, 150) }, stop, async (fight, _, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490), 5000), "Jails: a row of toads rolls over somebody");
                await Task.Delay(800, stop);
                Expect(!fight.HasBuffForTest(2, 1490), "Jails: and under whoever jumps");
            }),
            // The mushroom stands wherever chance puts it, so the player stands right in it or far away
            Mended(false), Mended(true));

        async Task Mended(bool between)
        {
            var places = new Dictionary<long, Place> { [1] = P(200) };
            await FoughtOn(Plan("{\"at\":0.2,\"spawn\":10650,\"distance\":1000,\"idle\":true},{\"at\":3,\"every\":1,\"skill\":4101157,\"by\":10650,\"damage\":0,\"mends\":5}", "\"near\":{\"npcs\":[9010],\"buff\":1488},"), places, stop, async (fight, boss, _, came) =>
            {
                var friend = fight.Add(new(9010, 9_900_012, 100, 0, 0, 0, []) { Boss = true, Power = 0.0001 }, 99_999);
                fight.LoseForTest(boss, 1, boss.MaxHp / 2);
                fight.LoseForTest(friend, 1, friend.MaxHp / 2);
                double was = boss.Hp, his = friend.Hp;
                await Soon(() => came.Any(h => h.Npc.Tid == 10650), 4000);
                var mushroom = came.First(h => h.Npc.Tid == 10650);
                double turn = Math.Atan2(mushroom.Npc.Y, mushroom.Npc.X), far = between ? 150 : -400;
                lock (places) places[1] = P(Math.Cos(turn) * far, Math.Sin(turn) * far);
                if (between)
                {
                    lock (places) places[1] = P(mushroom.Npc.X, mushroom.Npc.Y);
                    await Task.Delay(5500, stop);
                    Expect(boss.Hp <= was && friend.Hp <= his, "Jails: whoever stands in between keeps a mushroom from mending");
                    return;
                }
                Expect(await Soon(() => boss.Hp > was && friend.Hp > his, 9000), "Jails: a mushroom mends the boss and its friend");
                Expect(fight.HasBuffForTest(boss.Npc.Uid, 1488), "Jails: and with a friend close by it gets stronger");
            });
        }
    }

    /// <summary>A boss of its own on an empty map follows this plan, and these players stand there.</summary>
    /// <summary>What the Heavenly Gate Labyrinth brought: a change of body one can stop, a guard that answers blows, places that outlast a stop, eggs, and blows that grow with a buff or a crowd.</summary>
    static async Task Elements(CancellationToken stop)
    {
        Place P(double x, double y = 0) => new(99_999, x, y, 0, 0);
        string Plan(string steps, string second = "") => "{\"boss\":9009,\"name\":\"x\",\"phases\":[{\"name\":\"A\",\"steps\":[" + steps + "]},{\"name\":\"B\",\"steps\":[" + second + "]}]}";
        string Wrong(string step) { try { Choreography.Read(Plan(step)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        const string Blow = "\"skill\":4101409,\"damage\":0,", Egg = "\"on\":\"boss\",\"thing\":100009,\"radius\":50,\"lasts\":2,\"hatches\":[12597]";
        Expect(Wrong("{\"at\":1," + Blow + "\"shifts\":\"B\"}").Contains("shifts") && Wrong("{\"at\":1," + Blow + "\"breakable\":true,\"shifts\":\"C\"}").Contains("shifts") && Wrong("{\"at\":1,\"afterBlow\":true,\"buff\":5}").Contains("afterBlow")
            && Wrong("{\"at\":1,\"buff\":5,\"parry\":{\"buff\":6,\"from\":1,\"lasts\":6}}").Contains("parry") && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"worse\":[5]}]}").Contains("worse") && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"hatches\":[5]}]}").Contains("hatches")
            && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"carries\":\"x\"}]}").Contains("carries") && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"crowded\":true,\"share\":true}]}").Contains("crowded"), "Elements: mistakes in the new fields are named");

        string change = Plan("{\"at\":0.3," + Blow + "\"breakable\":true,\"prepares\":2,\"stopped\":1663,\"shifts\":\"B\",\"zones\":[{\"on\":\"boss\",\"at\":2.2,\"radius\":2000,\"frees\":[1490]},{\"on\":\"boss\",\"at\":0.5,\"times\":20,\"pause\":0.5,\"radius\":2000,\"every\":0.25,\"buff\":1489,\"buffLasts\":1,\"stays\":true}]}", "{\"at\":0.1,\"buff\":1488}");
        Task Guarded(bool struck) => FoughtOn(Plan("{\"at\":0.3," + Blow + "\"busy\":5,\"parry\":{\"buff\":4109077,\"from\":1,\"lasts\":2.5,\"struck\":4109078}},{\"at\":0.1,\"afterBlow\":true,\"buff\":1488}"), new() { [1] = P(300) }, stop, async (fight, boss, _, _) =>
        {
            fight.LoseForTest(boss, 1, 1); // too early to be an answer
            Expect(await Soon(() => fight.HasBuffForTest(boss.Npc.Uid, 4109077), 5000) && !fight.HasBuffForTest(boss.Npc.Uid, 1488), "Elements: it waits for a blow");
            if (struck)
            {
                fight.LoseForTest(boss, 1, 1);
                Expect(!fight.HasBuffForTest(boss.Npc.Uid, 4109077) && fight.HasBuffForTest(boss.Npc.Uid, 4109078) && await Soon(() => fight.HasBuffForTest(boss.Npc.Uid, 1488), 3000), "Elements: and answers one");
                return;
            }
            Expect(await Soon(() => !fight.HasBuffForTest(boss.Npc.Uid, 4109077), 5000), "Elements: left alone it stops waiting");
            await Task.Delay(300, stop);
            fight.LoseForTest(boss, 1, 1);
            await Task.Delay(1500, stop);
            Expect(!fight.HasBuffForTest(boss.Npc.Uid, 1488), "Elements: and answers nothing later");
        });
        await Task.WhenAll(
            FoughtOn(change, new() { [1] = P(300) }, stop, async (fight, boss, _, _) =>
            {
                fight.Bestow(1, boss.Npc.Uid, 1490); fight.Bestow(boss.Npc.Uid, boss.Npc.Uid, 1663);
                Expect(await Soon(() => fight.HasBuffForTest(boss.Npc.Uid, 1488), 12000) && boss.Run!.Phase.Name == "B", "Elements: nobody stops it, so it changes");
                Expect(!fight.HasBuffForTest(boss.Npc.Uid, 1663) && !fight.HasBuffForTest(1, 1490), "Elements: and what came before is gone");
            }),
            FoughtOn(change, new() { [1] = P(300) }, stop, async (fight, boss, _, _) =>
            {
                fight.Bestow(1, boss.Npc.Uid, 1490);
                Expect(await Soon(() => fight.HasBuffForTest(1, 1489), 5000), "Elements: its places hurt");
                fight.BreakForTest(boss);
                Expect(fight.HasBuffForTest(boss.Npc.Uid, 1663), "Elements: stopped it grows stronger");
                await Task.Delay(3500, stop);
                Expect(boss.Run!.Phase.Name == "A" && fight.HasBuffForTest(1, 1490) && fight.HasBuffForTest(1, 1489), "Elements: stays as it is, and its places go on");
            }),
            Guarded(true), Guarded(false),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{" + Egg + "}]}"), new() { [1] = P(400) }, stop, async (_, _, _, came) => Expect(await Soon(() => came.Any(h => h.Npc.Tid == 12597), 8000), "Elements: an egg left alone hatches")),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{" + Egg + ",\"buff\":1490}]}"), new() { [1] = P(20) }, stop, async (fight, _, _, came) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490), 5000), "Elements: somebody steps on an egg");
                await Task.Delay(3000, stop);
                Expect(came.IsEmpty, "Elements: and nothing comes out");
            }),
            FoughtOn(Plan("{\"at\":60," + Blow + "\"zones\":[]}"), new() { [1] = P(300), [2] = P(400), [3] = P(1500) }, stop, (fight, boss, _, _) =>
            {
                Choreography.Zone near = new() { Radius = 500, Crowded = true }, worse = new() { Radius = 500, Worse = [1489, 0.5] };
                for (int i = 0; i < 2; i++) fight.Bestow(1, boss.Npc.Uid, 1489);
                Expect(fight.HarderForTest(boss, near, 1) == 2 && fight.HarderForTest(boss, near, 3) == 1, "Elements: those who stand together are hurt more");
                Expect(fight.HarderForTest(boss, worse, 1) == 1 + 0.5 * fight.StackForTest(1, 1489) && fight.HarderForTest(boss, worse, 3) == 1, "Elements: and those who were hit before");
                return Task.CompletedTask;
            }));
    }

    /// <summary>What the Firestone Grave of Dreams brought: a boss who hides until it is found, darkness, a burning line, a wall of fire, waves, stones that set each other off, slabs around the boss and skills it takes several to stop.</summary>
    static async Task Firestone(CancellationToken stop)
    {
        Place P(double x, double y = 0) => new(99_999, x, y, 0, 0);
        string Plan(string steps, string phase = "", string top = "") => "{\"boss\":9009,\"name\":\"x\"," + top + "\"phases\":[{\"name\":\"A\"," + phase + "\"steps\":[" + steps + "]},{\"name\":\"B\",\"steps\":[{\"at\":0.1,\"buff\":1490}]}]}";
        string Wrong(string step, string phase = "") { try { Choreography.Read(Plan(step, phase)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        const string Blow = "\"skill\":4101409,\"damage\":0,", Hits = "\"buff\":1490,\"ratio\":0.1,", Slab = "\"spawn\":11481,\"distance\":400,\"idle\":true";
        string Zone(string rest) => "{\"at\":1," + Blow + "\"zones\":[{\"radius\":50," + rest + "}]}";
        Expect(Wrong(Zone("\"on\":\"pair\"")).Contains("pair") && Wrong(Zone("\"grows\":500")).Contains("grows") && Wrong(Zone("\"swells\":500")).Contains("swells") && Wrong(Zone("\"feeds\":5")).Contains("feeds")
            && Wrong("{\"at\":1," + Blow + "\"together\":true}").Contains("together") && Wrong("{\"at\":1," + Blow + "\"as\":5}").Contains("as belongs") && Wrong("{\"at\":1,\"as\":5,\"zones\":[{\"on\":\"boss\",\"radius\":50}]}").Contains("stay")
            && Wrong("{\"at\":1," + Slab + "}", "\"found\":{\"npc\":11481,\"reach\":500},").Contains("found") && Wrong("{\"at\":1," + Slab + "},{\"at\":1," + Blow + "\"ring\":{\"npc\":11481,\"far\":850,\"speed\":12,\"lasts\":30,\"wind\":{\"on\":\"boss\",\"radius\":50}}}").Contains("ring"), "Firestone: mistakes in the new fields are named");

        string Hidden(int reach) => Plan("{\"at\":0.2," + Slab + "}", "\"untilSeconds\":60,\"immune\":true,\"quiet\":true,\"wears\":[1488],\"gloom\":{\"buff\":1619,\"npcs\":[11481],\"reach\":600},\"found\":{\"npc\":11481,\"reach\":" + reach + ",\"blast\":{\"radius\":3000,\"after\":0.2,\"buff\":1489}},");
        // The helper stands 400 away from the boss, whoever is right beside the boss has its light
        Task Sought(bool near) => FoughtOn(Hidden(near ? 500 : 200), new() { [1] = P(50), [2] = P(2000) }, stop, async (fight, boss, _, came) =>
        {
            Expect(await Soon(() => came.Count > 0 && fight.StackForTest(2, 1619) >= 2, 6000) && fight.HasBuffForTest(boss.Npc.Uid, 1488), "Firestone: it hides, and it gets darker");
            Expect(await Soon(() => !fight.HasBuffForTest(1, 1619), 3000), "Firestone: but not where a light is");
            fight.LoseForTest(came.First(), 1, 1e9);
            Expect(await Soon(() => fight.HasBuffForTest(1, 1489), 3000), "Firestone: what carried the light bursts");
            if (near) Expect(await Soon(() => boss.Run!.Phase.Name == "B" && !fight.HasBuffForTest(boss.Npc.Uid, 1488) && !fight.HasBuffForTest(2, 1619), 5000), "Firestone: close to the boss that ends the darkness");
            else { await Task.Delay(1500, stop); Expect(boss.Run!.Phase.Name == "A" && fight.HasBuffForTest(boss.Npc.Uid, 1488), "Firestone: farther away it does not"); }
        });
        string Lies(int thing, string rest) => "\"thing\":" + thing + ",\"radius\":100,\"lasts\":30,\"ratio\":0,\"meets\":900,\"bursts\":true,\"into\":[{" + Hits + "\"radius\":2500}]," + rest;
        await Task.WhenAll(Sought(true), Sought(false),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{\"on\":\"pair\",\"at\":0.5,\"after\":2,\"binds\":1488,\"width\":120,\"radius\":4200,\"thing\":332026,\"lasts\":30,\"every\":0.5,\"buffLasts\":1," + Hits[..^1] + "}]}"), new() { [1] = P(300), [2] = P(300, 800) }, stop, async (fight, _, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1488) && fight.HasBuffForTest(2, 1488), 4000) && !fight.HasBuffForTest(1, 1490), "Firestone: two are linked first");
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490) && fight.HasBuffForTest(2, 1490), 5000), "Firestone: then the line through both burns");
            }),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{\"on\":\"around\",\"within\":[2000,2000],\"width\":1300,\"radius\":5000,\"grows\":500,\"thing\":332027,\"lasts\":15,\"every\":0.5," + Hits[..^1] + "}]}"), new() { [1] = P(100) }, stop, async (fight, _, _, _) =>
            {
                await Task.Delay(1800, stop);
                Expect(!fight.HasBuffForTest(1, 1490), "Firestone: a wall of fire needs its time");
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490), 9000), "Firestone: and comes to where the boss was");
            }),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{\"on\":\"boss\",\"radius\":100,\"swells\":2000,\"lasts\":4,\"thing\":3324025,\"buffLasts\":1," + Hits[..^1] + "}]}"), new() { [1] = P(300), [2] = P(1800) }, stop, async (fight, _, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490), 4000) && !fight.HasBuffForTest(2, 1490), "Firestone: a wave runs outwards");
                Expect(await Soon(() => fight.HasBuffForTest(2, 1490), 6000) && !fight.HasBuffForTest(1, 1490), "Firestone: and has passed whoever is closer");
            }),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{\"on\":\"boss\"," + Lies(3324023, "\"feeds\":3333040,\"reacts\":[3324023]") + "}]},{\"at\":4,\"as\":4101126,\"zones\":[{\"on\":\"target\",\"radius\":100,\"wakes\":600}]}"), new() { [1] = P(400) }, stop, async (fight, boss, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(boss.Npc.Uid, 3333040), 3000) && fight.AttackForTest(boss.Npc.Uid) >= 1.5, "Firestone: the boss feeds on what it stands in, and hits harder");
                Expect(!fight.HasBuffForTest(1, 1490) && await Soon(() => fight.HasBuffForTest(1, 1490), 7000), "Firestone: a blow close by sets it off, not before");
            }),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"zones\":[{\"on\":\"boss\"," + Lies(3324023, "\"reacts\":[3332028]") + "},{\"on\":\"target\",\"at\":2.5," + Lies(3332028, "\"reacts\":[5]").Replace("1490", "1489") + "}]}"), new() { [1] = P(400) }, stop, async (fight, _, _, _) =>
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490) && fight.HasBuffForTest(1, 1489), 8000), "Firestone: two that meet both burst")),
            FoughtOn(Plan("{\"at\":0.3," + Blow + "\"breakable\":true,\"prepares\":6,\"together\":true},{\"at\":0.1,\"afterStop\":true,\"buff\":1488}"), new() { [1] = P(300), [2] = P(350), [3] = P(400), [4] = P(450) }, stop, async (fight, boss, _, _) =>
            {
                await Task.Delay(1500, stop);
                fight.BreakForTest(boss, 1); fight.BreakForTest(boss, 1);
                Expect(boss.SingsUntil > 0, "Firestone: one alone does not stop it");
                fight.BreakForTest(boss, 2);
                Expect(await Soon(() => fight.HasBuffForTest(boss.Npc.Uid, 1488), 4000), "Firestone: two of four do");
            }),
            FoughtOn(Plan("{\"at\":0.2," + Slab + ",\"count\":8},{\"at\":1," + Blow + "\"busy\":20,\"ring\":{\"npc\":11481,\"far\":850,\"speed\":12,\"lasts\":18,\"wind\":{\"on\":\"boss\",\"angle\":45,\"radius\":3000," + Hits[..^1] + "}}},{\"at\":1.5,\"alone\":600,\"buff\":1488}", top: "\"rooted\":true,"), new() { [1] = P(1500) }, stop, async (fight, boss, _, came) =>
            {
                Expect(await Soon(() => boss.Run!.Walls.Length == 8 && fight.HasBuffForTest(1, 1490), 6000), "Firestone: the slabs stand around it, and wind comes from them");
                Expect(fight.BlowForTest(boss, 1, 1000) <= 1, "Firestone: nothing gets past them");
                foreach (var s in came) fight.LoseForTest(s, 1, 1e9);
                Expect(fight.BlowForTest(boss, 1, 1000) > 1, "Firestone: destroyed they protect nobody");
                Expect(boss.Npc.X == 0 && boss.Npc.Y == 0, "Firestone: it stays at its place");
            }),
            FoughtOn(Plan("{\"at\":0.3,\"alone\":600,\"buff\":1488}"), new() { [1] = P(300) }, stop, async (fight, boss, _, _) => { await Task.Delay(2000, stop); Expect(!fight.HasBuffForTest(boss.Npc.Uid, 1488), "Firestone: somebody stands next to it"); }),
            FoughtOn(Plan("{\"at\":0.3,\"alone\":600,\"buff\":1488}", top: "\"rooted\":true,"), new() { [1] = P(1200) }, stop, async (fight, boss, _, _) => Expect(await Soon(() => fight.HasBuffForTest(boss.Npc.Uid, 1488), 4000), "Firestone: nobody does")));
    }

    static async Task FoughtOn(string plan, Dictionary<long, Place> places, CancellationToken stop, Func<Fight, Enemy, ConcurrentQueue<(long Who, int Type, byte[] Frame)>, ConcurrentQueue<Enemy>, Task> then, double power = 0.05)
    {
        var sent = new ConcurrentQueue<(long, int, byte[])>();
        var came = new ConcurrentQueue<Enemy>();
        var fight = new Fight((_, _, type, frame) => { if (type == World.MoveToPosition) sent.Enqueue((BinaryPrimitives.ReadInt64LittleEndian(frame), type, frame)); }, (_, _, _) => { }, (_, _) => { }, pid => { lock (places) return places.GetValueOrDefault(pid); }, (_, _, _) => { },
            _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => { lock (places) return [.. places.Keys]; });
        fight.Returned += came.Enqueue;
        var boss = fight.Add(new(9009, 9_900_010, 0, 0, 0, 0, []) { Boss = true, Power = power }, 99_999);
        boss.Run = new(Choreography.Read(plan), Environment.TickCount64);
        foreach (long pid in places.Keys) boss.Attackers.Add(pid);
        boss.Threat[1] = 100;
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        _ = fight.Run(end.Token);
        await then(fight, boss, sent, came);
        end.Cancel();
    }

    /// <summary>What Wuyu Hummock Forest brought: things that circle, fly out and chase, pushes, a flight in a spiral, wounds, and helpers nobody can hurt.</summary>
    static async Task Roams(CancellationToken stop)
    {
        Place P(double x, double y = 0) => new(99_999, x, y, 0, 0);
        string Plan(string steps, string top = "", string phase = "") => "{\"boss\":9009,\"name\":\"x\"," + top + "\"phases\":[{\"name\":\"A\"," + phase + "\"steps\":[" + steps + "]},{\"name\":\"B\",\"steps\":[]}]}";
        string Wrong(string step) { try { Choreography.Read(Plan(step)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        const string Blow = "\"skill\":4101409,\"damage\":0,";
        Expect(Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"circles\":50}]}").Contains("circles") && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"chases\":50}]}").Contains("chases") && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"shoots\":50}]}").Contains("shoots")
            && Wrong("{\"at\":1," + Blow + "\"zones\":[{\"radius\":5,\"push\":[0,1]}]}").Contains("push") && Wrong("{\"at\":1," + Blow + "\"spiral\":[500,1,1,9]}").Contains("spiral") && Wrong("{\"at\":1," + Blow + "\"safe\":true}").Contains("safe"), "Roams: mistakes in the new fields are named");

        Task Fought(string plan, Dictionary<long, Place> places, Func<Fight, Enemy, ConcurrentQueue<(long Who, int Type, byte[] Frame)>, ConcurrentQueue<Enemy>, Task> then, double power = 0.05) => FoughtOn(plan, places, stop, then, power);
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        string Zone(string rest) => "{\"at\":0.3," + Blow + "\"zones\":[{\"buff\":1490,\"every\":1,\"ratio\":0.1,\"thing\":332072," + rest + "}]}";

        await Task.WhenAll(
            // Around the place, 1000 away: it comes by everybody there and never at those in the middle
            Fought(Plan(Zone("\"on\":\"around\",\"within\":[1000,1000],\"circles\":1000,\"radius\":200,\"lasts\":12,\"push\":[300,0.5]")), new() { [1] = P(200), [2] = P(1000), [3] = P(-1000) }, async (fight, _, sent, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(2, 1490) && fight.HasBuffForTest(3, 1490), 11000) && !fight.HasBuffForTest(1, 1490), "Roams: a thing goes all the way around and leaves the middle alone");
                Expect(sent.Any(m => m.Who == 2) && sent.All(m => m.Who != 1), "Roams: and pushes whoever it touches");
            }),
            // Three ways out, nobody stands in the fourth
            Fought(Plan(Zone("\"on\":\"boss\",\"turns\":[0,90,180],\"shoots\":800,\"radius\":150,\"lasts\":3")), new() { [1] = P(200), [2] = P(0, 1500), [3] = P(0, -1500) }, async (fight, _, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(2, 1490) && fight.HasBuffForTest(1, 1490), 5000), "Roams: arrows fly away from the boss");
                await Task.Delay(1500, stop);
                Expect(!fight.HasBuffForTest(3, 1490), "Roams: only where they are aimed");
            }),
            // So fast or so thin that it would pass somebody between two looks: nobody on its way is left out
            Fought(Plan(Zone("\"on\":\"boss\",\"turns\":[0],\"shoots\":2000,\"radius\":50,\"lasts\":3")), Enumerable.Range(1, 8).ToDictionary(i => (long)i, i => P(i * 250)), async (fight, _, _, _) =>
                Expect(await Soon(() => Enumerable.Range(1, 8).All(i => fight.HasBuffForTest(i, 1490)), 5000), "Roams: a fast thing jumps over nobody")),
            Fought(Plan(Zone("\"on\":\"around\",\"within\":[1000,1000],\"circles\":1000,\"radius\":5,\"lasts\":9")), Enumerable.Range(1, 8).ToDictionary(i => (long)i, i => P(1000 * Math.Cos(i * Math.PI / 4), 1000 * Math.Sin(i * Math.PI / 4))), async (fight, _, _, _) =>
                Expect(await Soon(() => Enumerable.Range(1, 8).All(i => fight.HasBuffForTest(i, 1490)), 11000), "Roams: nor does one that goes around")),
            // The second wears more colours
            Fought(Plan(Zone("\"on\":\"boss\",\"chases\":400,\"scent\":1489,\"radius\":150,\"lasts\":14")), new() { [1] = P(-1500), [2] = P(1500) }, async (fight, boss, _, _) =>
            {
                for (int i = 0; i < 5; i++) fight.Bestow(2, boss.Npc.Uid, 1489);
                Expect(await Soon(() => fight.HasBuffForTest(2, 1490), 9000), "Roams: a light goes after whoever is easiest to see");
                await Task.Delay(1500, stop);
                Expect(!fight.HasBuffForTest(1, 1490), "Roams: and is gone when it has caught somebody");
            }),
            // As the client flies it: it never leaves the place and gets back to the fight
            Fought(Plan("{\"at\":0.3," + Blow + "\"busy\":9,\"spiral\":[500,18,0.1,6],\"zones\":[{\"on\":\"boss\",\"radius\":275,\"ratio\":0.1,\"buff\":1490}]}"), new() { [1] = P(200) }, async (fight, boss, _, _) =>
            {
                double far = 0, most = 0;
                (double X, double Y) was = (0, 0);
                for (int i = 0; i < 160; i++)
                {
                    await Task.Delay(50, stop);
                    (double X, double Y) now = (boss.Npc.X, boss.Npc.Y);
                    most += Math.Sqrt((now.X - was.X) * (now.X - was.X) + (now.Y - was.Y) * (now.Y - was.Y));
                    was = now;
                    far = Math.Max(far, Math.Sqrt(now.X * now.X + now.Y * now.Y));
                }
                Expect(most > 1500 && far is > 200 and < 1500, $"Roams: it flies in circles above its place ({most:0} long, {far:0} away)");
                Expect(fight.HasBuffForTest(1, 1490), "Roams: and hits whoever is in its way");
            }),
            // Nobody hurts the eye, and the boss itself only a fifth. The wound closes in full health, so the boss is too weak to scratch anybody. The last step waits for colours nobody wears.
            Fought(Plan("{\"at\":0.3,\"spawn\":11998,\"idle\":true,\"safe\":true},{\"at\":0.5,\"skill\":4101409,\"damage\":0,\"ifAll\":1490,\"zones\":[{\"on\":\"all\",\"radius\":300,\"buff\":1489}]}", "\"wounds\":[1500],", "\"taken\":0.2,"), new() { [1] = P(200) }, async (fight, boss, _, came) =>
            {
                fight.Bestow(1, boss.Npc.Uid, 1500);
                Expect(await Soon(() => came.Count == 1, 4000) && came.First().Safe, "Roams: a helper comes nobody can hurt");
                Expect(await Soon(() => !fight.HasBuffForTest(1, 1500), 5000), "Roams: a wound closes in full health");
                double whole = fight.BlowForTest(new(new(9009, 9_900_011, 0, 0, 0, 0, []), 99_999, 99_999), 1, 1000), part = fight.BlowForTest(boss, 1, 1000);
                Expect(fight.BlowForTest(came.First(), 1, 1000) <= 1 && part > whole * 0.05 && part < whole * 0.5, $"Roams: and nobody does, the boss takes a part ({part:0} of {whole:0})");
                await Task.Delay(1500, stop);
                Expect(!fight.HasBuffForTest(1, 1489), "Roams: what waits for everybody's colours does not come without them");
            }, power: 0),
            Fought(Plan(Zone("\"on\":\"boss\",\"radius\":900,\"lasts\":30,\"bound\":true"), "", "\"untilSeconds\":3,"), new() { [1] = P(300) }, async (fight, _, _, _) =>
            {
                Expect(await Soon(() => fight.HasBuffForTest(1, 1490), 3000), "Roams: a field lies there");
                await Task.Delay(3500, stop);
                int stacks = fight.StackForTest(1, 1490);
                await Task.Delay(2500, stop);
                Expect(fight.StackForTest(1, 1490) == stacks, "Roams: and goes with its phase");
            }));
    }

    /// <summary>What Wild Demon Isle brought: turned areas, lanes, somebody buried who is freed, two effects against each other and helpers who go.</summary>
    static async Task Turned(CancellationToken stop)
    {
        Place P(double x, double y = 0) => new(5, x, y, 0, 0);
        var back = Fight.Shifted(P(100), 180, 0, 0);
        var box = Fight.Shifted(P(0), 0, -800, 0);
        Expect(Fight.Covers(back, -900, 0, 0, 3, 3500, 90) && !Fight.Covers(back, 900, 0, 0, 3, 3500, 90) && Fight.Covers(box, -700, 0, 0, 4, 1600, 1600) && !Fight.Covers(box, 1300, 0, 0, 4, 1600, 1600)
            && Fight.Shifted(new(5, 0, 0, 0, 90), 0, 100, 50) is { X: > -51 and < -49, Y: > 99 and < 101 }, "Turned: an area lies behind, or begins somewhere else");
        Expect(Combat.HitsOf(4101438)!.Hits.Select(h => h.Turn).Order().SequenceEqual([0, 180]) && Combat.HitsOf(4101443)!.Hits.Select(h => h.Turn).Order().SequenceEqual([-90, 90]), "Turned: the client says so");
        string Plan(string steps, string top = "") => "{\"boss\":9009,\"name\":\"x\"," + top + "\"phases\":[{\"name\":\"A\",\"steps\":[" + steps + "]}]}";
        string Wrong(string step) { try { Choreography.Read(Plan(step)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Wrong("{\"at\":1,\"skill\":5,\"swings\":[1]}").Contains("swings") && Wrong("{\"at\":1,\"say\":\"x\",\"busy\":3}").Contains("busy") && Wrong("{\"at\":1,\"dismiss\":7}").Contains("7")
            && Wrong("{\"at\":1,\"skill\":5,\"zones\":[{\"radius\":5,\"width\":5}]}").Contains("lanes") && Wrong("{\"at\":1,\"skill\":5,\"splits\":[1,2],\"busy\":3}") == "", "Turned: mistakes in the new fields are named");

        // Looks at the fight at each of the moments and says who has which buff
        async Task<(Fight Fight, Enemy Boss, List<string> Seen, int Came)> Play(string plan, Dictionary<long, Place> places, int[] moments, params int[] buffs)
        {
            int came = 0;
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => places.GetValueOrDefault(pid), (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [.. places.Keys]);
            fight.Returned += _ => Interlocked.Increment(ref came);
            var boss = fight.Add(new(9009, 9_900_009, 0, 0, 0, 0, []) { Boss = true, Power = 0.3 }, 5);
            boss.Run = new(Choreography.Read(plan), Environment.TickCount64);
            foreach (long pid in places.Keys) boss.Attackers.Add(pid);
            boss.Threat[1] = 100;
            using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            _ = fight.Run(end.Token);
            var seen = new List<string>();
            int passed = 0;
            foreach (int ms in moments)
            {
                await Task.Delay(ms - passed, stop);
                passed = ms;
                seen.Add(string.Join(' ', buffs.Select(b => string.Concat(places.Keys.Where(p => fight.HasBuffForTest(p, b))))));
            }
            end.Cancel();
            return (fight, boss, seen, came);
        }
        const string Seen = "\"at\":0,\"skill\":3007228,\"damage\":0,";
        var four = new Dictionary<long, Place> { [1] = P(300), [2] = P(0, 1500), [3] = P(0, -1500), [4] = P(1100, 1100) };
        var lanes = Play(Plan("{" + Seen + "\"zones\":[{\"on\":\"boss\",\"at\":0.2,\"turns\":[90,-90],\"radius\":2000,\"width\":200,\"ratio\":1}]}"), four, [4500]);
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        var freed = FoughtOn(Plan("{" + Seen + "\"mark\":2077,\"markLasts\":30,\"zones\":[{\"on\":\"boss\",\"at\":2,\"radius\":1000,\"ratio\":0.1,\"frees\":[2077]}]}"), new() { [1] = new(99_999, 300, 0, 0, 0) }, stop, async (fight, _, _, _) =>
            Expect(await Soon(() => fight.HasBuffForTest(1, 2077), 5000) && await Soon(() => !fight.HasBuffForTest(1, 2077), 8000), "Turned: somebody buried is freed by the one who passes"));
        var split = Play(Plan("{\"at\":0,\"skill\":4101470,\"damage\":0,\"splits\":[2104,2105]}"), four, [5000], 2104, 2105);
        // 1 stands in front of it, 2 and 3 beside it. Nobody has the first effect, so whoever is hit gets the second
        var swings = Play(Plan("{\"at\":0,\"skill\":4101438,\"swings\":[2104,2105]}"), new() { [1] = P(300), [2] = P(0, 1500), [3] = P(0, -1500) }, [6000], 2104, 2105);
        var loses = Play(Plan("{" + Seen + "\"mark\":2104,\"markLasts\":30},{\"at\":3,\"skill\":4101438,\"swings\":[2104,2105]}"), new() { [1] = P(300) }, [1500, 11000], 2104, 2105);
        var full = Play(Plan("{" + Seen + "\"mark\":2105,\"markStacks\":100,\"markLasts\":30}", "\"full\":{\"2105\":2106},"), new() { [1] = P(300) }, [1500], 2105, 2106);
        var goes = Play(Plan("{\"at\":0,\"spawn\":13942,\"count\":2,\"distance\":900,\"idle\":true},{\"at\":2,\"dismiss\":13942},{\"at\":3,\"spawn\":13942,\"count\":1,\"distance\":900,\"idle\":true,\"ifAtMost\":0}"), new() { [1] = P(300) }, [6000]);
        await Task.WhenAll(lanes, freed, split, swings, loses, full, goes);
        double Life(long pid) => lanes.Result.Fight.LifeOf(pid);
        Expect(Life(1) == 1 && Life(2) < 1 && Life(3) < 1 && Life(4) == 1, $"Turned: lanes to both sides hit nobody in front or between them ({Life(1)} {Life(2)} {Life(3)} {Life(4)})");
        Expect(split.Result.Seen[0].Split(' ') is [{ Length: 2 }, { Length: 2 }] halves && halves[0].Intersect(halves[1]).Count() == 0, $"Turned: half of them get this and half of them that ({split.Result.Seen[0]})");
        Expect(swings.Result.Seen[0] == " 1", $"Turned: front and back give the second effect, the sides do not ({swings.Result.Seen[0]})");
        Expect(loses.Result.Seen.SequenceEqual(["1 ", " "]), $"Turned: whoever has the first loses it ({string.Join('|', loses.Result.Seen)})");
        Expect(full.Result.Seen[0] == " 1", $"Turned: as high as it can grow it turns into another one ({full.Result.Seen[0]})");
        Expect(goes.Result.Came == 3, $"Turned: helpers go when the plan says so, and new ones come ({goes.Result.Came})");
    }

    /// <summary>What Three-Legged Sea brought: cold and fires, moods, a shield before it falls, what follows a stopped skill, plants to melt. And nothing of a fight stays with a player.</summary>
    static async Task Senses(CancellationToken stop)
    {
        Place P(double x, double y = 0) => new(5, x, y, 0, 0);
        const string Cold = "\"cold\":{\"buff\":1879,\"frozen\":2028,\"fire\":13685,\"burning\":2016},";
        string Plan(string steps, string top = "") => "{\"boss\":9009,\"name\":\"x\"," + top + "\"phases\":[{\"name\":\"A\",\"steps\":[" + steps + "]}]}";
        string Wrong(string step) { try { Choreography.Read(Plan(step)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Wrong("{\"at\":1,\"skill\":5,\"cools\":10}").Contains("cold") && Wrong("{\"at\":1,\"skill\":5,\"drains\":true}").Contains("moods") && Wrong("{\"at\":1,\"say\":\"x\",\"afterStop\":true}").Contains("afterStop")
            && Wrong("{\"at\":1,\"skill\":5,\"prepares\":5}").Contains("breakable") && Wrong("{\"at\":1,\"skill\":5,\"zones\":[{\"radius\":5,\"melts\":50}]}").Contains("melts"), "Senses: mistakes in the new fields are named");

        (Fight Fight, Enemy Boss, ConcurrentQueue<Enemy> Came, CancellationTokenSource End) Start(string plan, Dictionary<long, Place> places)
        {
            var came = new ConcurrentQueue<Enemy>();
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => { lock (places) return places.GetValueOrDefault(pid); }, (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => { lock (places) return [.. places.Keys]; });
            fight.Returned += came.Enqueue;
            var boss = fight.Add(new(9009, 9_900_009, 0, 0, 0, 0, []) { Boss = true, Power = 0.05 }, 5);
            boss.Run = new(Choreography.Read(plan), Environment.TickCount64);
            foreach (long pid in places.Keys) boss.Attackers.Add(pid);
            boss.Threat[1] = 100;
            var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            _ = fight.Run(end.Token);
            return (fight, boss, came, end);
        }
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        const string Bite = "\"skill\":4101409,";

        async Task Friend()
        {
            // 1 freezes at the first bite, 2 stands beside, 3 far away
            var (fight, _, _, end) = Start(Plan("{\"at\":2," + Bite + "\"cools\":100}", Cold), new() { [1] = P(200), [2] = P(300), [3] = P(2000) });
            Expect(await Soon(() => fight.StackForTest(3, 1879) == 100, 1500), "Senses: everybody begins warm");
            Expect(await Soon(() => fight.HasBuffForTest(1, 2028), 6000), "Senses: without warmth one freezes");
            Expect(await Soon(() => !fight.HasBuffForTest(1, 2028) && fight.StackForTest(1, 1879) >= 20, 3000) && fight.StackForTest(2, 1879) < 85, "Senses: a friend beside gives warmth and loses it");
            Expect(fight.StackForTest(3, 1879) is > 85 and < 100, "Senses: far away it only cools down slowly");
            end.Cancel();
        }
        async Task Fire()
        {
            var places = new Dictionary<long, Place> { [1] = P(200), [2] = P(-200) };
            var (fight, boss, came, end) = Start(Plan("{\"at\":0,\"spawn\":13685,\"count\":1,\"distance\":1500,\"idle\":true},{\"at\":1.5," + Bite + "\"cools\":100}", Cold), places);
            Expect(await Soon(() => came.Count == 1 && fight.HasBuffForTest(came.First().Npc.Uid, 2016), 3000), "Senses: a fire burns");
            Expect(await Soon(() => fight.HasBuffForTest(1, 2028), 6000), "Senses: alone one freezes");
            await Task.Delay(1500, stop);
            Expect(fight.HasBuffForTest(1, 2028), "Senses: and stays frozen");
            var fire = came.First();
            boss.Threat[2] = 1e9; // it stays with somebody else
            lock (places) places[1] = P(fire.Npc.X, fire.Npc.Y);
            Expect(await Soon(() => !fight.HasBuffForTest(1, 2028), 5000), "Senses: a fire thaws");
            lock (places) places[2] = P(fire.Npc.X, fire.Npc.Y); // right in the fire, the boss stops at the edge of it
            Expect(await Soon(() => !fight.HasBuffForTest(fire.Npc.Uid, 2016), 6000), "Senses: the boss puts it out when it comes close");
            end.Cancel();
        }
        async Task Shatter()
        {
            var (fight, _, _, end) = Start(Plan("{\"at\":0.5," + Bite + "\"cools\":100}", Cold.Replace("},", ",\"shatters\":true},") + "\"basic\":4101409,"), new() { [1] = P(200) });
            Expect(await Soon(() => fight.HasBuffForTest(1, 2028), 5000) && fight.LifeOf(1) > 0.5, "Senses: freezing itself does not kill");
            Expect(await Soon(() => fight.LifeOf(1) == 0, 9000), "Senses: a later hit does on hard difficulty");
            end.Cancel();
        }
        async Task Stopped()
        {
            var (fight, boss, came, end) = Start(Plan("{\"at\":0,\"every\":7,\"skill\":4101405,\"breakable\":true,\"prepares\":5,\"quicker\":0.4,\"stopped\":2014},{\"at\":0.2,\"afterStop\":true,\"spawn\":13769,\"distance\":900,\"idle\":true,\"busy\":2},{\"at\":2.5,\"afterStop\":true,\"skill\":4101404,\"to\":13769,\"rush\":[0,1]}"), new() { [1] = P(200) });
            Expect(await Soon(() => boss.SingsUntil > 0, 3000), "Senses: it prepares");
            await Task.Delay(1000, stop);
            Expect(came.IsEmpty, "Senses: nothing falls before it is stopped");
            fight.BreakForTest(boss);
            Expect(await Soon(() => came.Count == 1, 2500) && fight.StackForTest(boss.Npc.Uid, 2014) == 1, "Senses: stopped it loses its head");
            var head = came.First().Npc;
            Expect(await Soon(() => Math.Abs(boss.Npc.X - head.X) + Math.Abs(boss.Npc.Y - head.Y) < 600, 6000), "Senses: and runs to it");
            Expect(await Soon(() => boss.SingsUntil > Environment.TickCount64, 6000) && boss.SingsUntil - Environment.TickCount64 is > 1000 and < 2500, "Senses: the next time it is faster");
            end.Cancel();
        }
        async Task Guard(bool broken)
        {
            var (fight, boss, _, end) = Start(Plan("{\"at\":60,\"say\":\"x\"}", "\"guard\":{\"skill\":4101414,\"buff\":2032,\"health\":10,\"damage\":3},"), new() { [1] = P(200), [2] = P(2500) });
            await Task.Delay(500, stop);
            double whole = boss.Hp;
            fight.DentForTest(boss, 1e9);
            Expect(boss.Guard > 0 && !boss.ShellBroken && fight.HasBuffForTest(boss.Npc.Uid, 2032), "Senses: it puts up a shield before it falls");
            fight.LoseForTest(boss, 1, boss.MaxHp * 0.06);
            Expect(boss.Hp == whole, "Senses: the shield takes the damage");
            if (broken)
            {
                fight.LoseForTest(boss, 1, boss.MaxHp * 0.06);
                Expect(boss.ShellBroken && boss.Hp < whole && boss.Hp > whole * 0.97 && !fight.HasBuffForTest(boss.Npc.Uid, 2032), "Senses: broken in time it falls");
                await Task.Delay(2000, stop);
                Expect(fight.LifeOf(2) == 1, "Senses: and hurts nobody");
            }
            else Expect(await Soon(() => fight.LifeOf(2) < 1, 13000) && !boss.ShellBroken && boss.Shell > 0 && boss.Guard == 0, "Senses: otherwise it hits everybody and its shell is whole again");
            end.Cancel();
        }
        async Task Feelings()
        {
            const string Moods = "\"moods\":{\"joy\":2045,\"worry\":2047,\"strength\":2055,\"others\":[2050]},";
            var (fight, boss, _, end) = Start(Plan("{\"at\":0,\"skill\":3007228,\"damage\":0,\"mark\":2050,\"markStacks\":30},{\"at\":14,\"skill\":4101392,\"damage\":0,\"drains\":true}", Moods), new() { [1] = P(200), [2] = P(2500) });
            Expect(await Soon(() => fight.HasBuffForTest(1, 2047), 13000), "Senses: wounds bring worry");
            Expect(await Soon(() => fight.HasBuffForTest(2, 2045), 13000), "Senses: health brings joy");
            Expect(await Soon(() => fight.StackForTest(boss.Npc.Uid, 2055) >= 20, 9000) && !fight.HasBuffForTest(1, 2050), "Senses: it feeds on them");
            end.Cancel();
        }
        async Task Plants(bool near)
        {
            var (_, _, came, end) = Start(Plan("{\"at\":0,\"skill\":3007228,\"damage\":0,\"zones\":[{\"on\":\"around\",\"within\":[600,600],\"at\":0.1,\"after\":2,\"stands\":13693,\"radius\":50,\"melts\":" + (near ? 1500 : 50) + "}]}"), new() { [1] = P(200) });
            await Task.Delay(5000, stop);
            Expect(near ? came.Count == 1 : came.Count == 2 && came.First().Idle && !came.Last().Idle, $"Senses: a plant {(near ? "melts when somebody is close" : "hatches when nobody is")} ({came.Count})");
            end.Cancel();
        }
        async Task Gone()
        {
            var places = new Dictionary<long, Place> { [1] = P(200) };
            var (fight, _, _, end) = Start(Plan("{\"at\":0,\"skill\":3007228,\"damage\":0,\"mark\":2104,\"markStacks\":30}"), places);
            Expect(await Soon(() => fight.HasBuffForTest(1, 2104), 4000), "Senses: an effect without an end");
            lock (places) places.Remove(1);
            Expect(await Soon(() => !fight.HasBuffForTest(1, 2104), 5000), "Senses: goes with the fight");
            end.Cancel();
        }
        async Task Sector()
        {
            var (fight, _, _, end) = Start(Plan("{\"at\":0,\"skill\":3007228,\"damage\":0,\"zones\":[{\"on\":\"boss\",\"at\":0.2,\"turns\":[90],\"angle\":60,\"radius\":2000,\"ratio\":5}]}"), new() { [1] = P(200), [2] = P(0, 1500), [3] = P(0, -1500) });
            Expect(await Soon(() => fight.LifeOf(2) < 1, 5000) && fight.LifeOf(3) == 1, "Senses: a sector to one side only");
            end.Cancel();
        }
        await Task.WhenAll(Friend(), Fire(), Shatter(), Stopped(), Guard(true), Guard(false), Feelings(), Plants(true), Plants(false), Gone(), Sector());
    }

    /// <summary>A boss who goes to other platforms: whoever follows, whoever does not, what comes out of a rift, a ball that floats through and the way back.</summary>
    static async Task Rifts(CancellationToken stop)
    {
        const int Empty = 99_999; // no map, so its floor is where the plan says
        const string Doors = "\"rifts\":{\"npc\":13035,\"places\":[[0,0,0,0],[4000,0,2000,180]],\"doors\":{\"0_1\":[1000,0,200,0],\"1_0\":[3000,0,2200,180]},\"hurt\":0.2,\"shocks\":{\"1809\":500},\"lures\":14178,\"lured\":2310},";
        string Plan(string steps, string top = "") => "{\"boss\":9009,\"name\":\"x\"," + top + "\"phases\":[{\"name\":\"A\",\"steps\":[" + steps + "]}]}";
        string Wrong(string step, string top = "") { try { Choreography.Read(Plan(step, top)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Wrong("{\"at\":1,\"skill\":5,\"rift\":true}").Contains("rift") && Wrong("{\"at\":1,\"skill\":5,\"zones\":[{\"radius\":5,\"sends\":true}]}").Contains("sends")
            && Wrong("{\"at\":1,\"say\":\"x\"}", Doors.Replace("1_0", "1_5")).Contains("0_1"), "Rifts: mistakes in the new fields are named");

        (Fight Fight, Enemy Boss, ConcurrentQueue<Enemy> Came, CancellationTokenSource End) Start(string plan, Dictionary<long, Place> places, bool goes = true, ConcurrentQueue<string>? told = null)
        {
            var came = new ConcurrentQueue<Enemy>();
            // The client of a player goes where it is told and reports that
            var fight = new Fight((_, who, type, frame) => { if (type == World.MoveToPosition && goes) lock (places) if (places.TryGetValue(who, out var at) && Carried(frame) is { } to) { places[who] = at with { X = to.X, Y = to.Y, Z = to.Z }; } },
                (_, _, m) => told?.Enqueue(string.Join(' ', m) + " "), (_, _) => { }, pid => { lock (places) return places.GetValueOrDefault(pid); }, (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => { lock (places) return [.. places.Keys]; });
            fight.Returned += came.Enqueue;
            var boss = fight.Add(new(9009, 9_900_010, 0, 0, 0, 0, []) { Boss = true, Power = 0.05 }, Empty);
            boss.Run = new(Choreography.Read(plan), Environment.TickCount64);
            foreach (long pid in places.Keys) boss.Attackers.Add(pid);
            boss.Threat[1] = 100;
            var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            _ = fight.Run(end.Token);
            return (fight, boss, came, end);
        }
        static (float X, float Y, float Z)? Carried(byte[] f) => (BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(31)), BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(39)), BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(47)));
        async Task<bool> Soon(Func<bool> what, int ms) { for (int i = 0; i < ms / 50 && !what(); i++) await Task.Delay(50, stop); return what(); }
        const string Leaves = "{\"at\":0,\"skill\":4101369,\"damage\":0,\"rift\":true}";
        Place P(double x, double z = 0) => new(Empty, x, 0, z, 0);

        async Task Through()
        {
            var places = new Dictionary<long, Place> { [1] = P(200), [2] = P(-300) };
            var (fight, boss, came, end) = Start(Plan(Leaves, Doors), places);
            Expect(await Soon(() => boss.Npc.X > 3900 && boss.Npc.Z > 1900, 6000) && came.Count(h => h.Npc.Tid == 13035) == 2, "Rifts: it leaves and two rifts stand there");
            lock (places) places[1] = P(1000);
            Expect(await Soon(() => { lock (places) return places[1].X > 3100 && places[1].Z > 1900; }, 2000), "Rifts: whoever goes in comes out on the other side");
            Expect(fight.LifeOf(1) < 1 && fight.LifeOf(2) == 1, "Rifts: and is hurt");
            await Task.Delay(2500, stop);
            lock (places) Expect(places[1].Z > 1900, "Rifts: and does not go back at once");
            // the other one stays behind
            Expect(await Soon(() => { lock (places) return places[2].Z > 1900; }, 24000), "Rifts: whoever stays behind is fetched after a while");
            fight.LoseForTest(boss, 1, 1e12);
            Expect(boss.Dead && await Soon(() => { lock (places) return places.Values.All(p => p.Z < 100); }, 5000), "Rifts: after its defeat everybody comes back to the ground");
            end.Cancel();
        }
        async Task Alone()
        {
            var places = new Dictionary<long, Place> { [1] = P(200) };
            var (fight, boss, _, end) = Start(Plan(Leaves, Doors), places);
            Expect(await Soon(() => boss.Npc.X > 3900, 6000), "Rifts: it leaves");
            await Task.Delay(3000, stop);
            Expect(boss.Npc.X > 3900 && fight.LifeOf(1) == 1, "Rifts: it does not walk through the air to its target");
            Expect(await Soon(() => { lock (places) return places[1].Z > 1900; }, 12000), "Rifts: if nobody follows it fetches somebody");
            lock (places) places.Remove(1);
            Expect(await Soon(() => boss.Npc.X == 0 && boss.Npc.Z == 0 && boss.Base is null, 4000), "Rifts: with nobody left it is back where it began");
            end.Cancel();
        }
        async Task Lured()
        {
            var places = new Dictionary<long, Place> { [1] = P(200), [2] = P(1400) };
            var (fight, boss, came, end) = Start(Plan(Leaves, Doors), places);
            Expect(await Soon(() => boss.Npc.X > 3900, 6000), "Rifts: open");
            Expect(await Soon(() => came.Any(h => h.Npc.Tid == 14178 && !h.Idle), 19000), "Rifts: beside a rift for long something comes out");
            end.Cancel();
        }
        async Task Ball()
        {
            // Ahead of the boss, into the rift and out on the other side
            var struck = new ConcurrentQueue<string>();
            var (_, _, _, end) = Start(Plan("{\"at\":0,\"skill\":3007228,\"damage\":0,\"zones\":[{\"on\":\"boss\",\"at\":0.1,\"thing\":100014,\"drifts\":100,\"radius\":200,\"lasts\":30,\"every\":0.5,\"ratio\":1}]},{\"at\":0.1,\"skill\":4101369,\"damage\":0,\"rift\":true}", Doors), new() { [1] = P(200), [2] = P(3700, 2000) }, false, struck);
            Expect(await Soon(() => struck.Any(m => m.StartsWith("348 ") && m.Contains(" 2 ") && m.Contains(" 3007228 ")), 22000), "Rifts: a ball floats through");
            end.Cancel();
            var (still, boss, _, over) = Start(Plan("{\"at\":0,\"skill\":3007228,\"damage\":0,\"zones\":[{\"on\":\"boss\",\"at\":0.1,\"thing\":100014,\"drifts\":600,\"radius\":200,\"lasts\":20,\"every\":0.5,\"ratio\":1}]}"), new() { [1] = P(200), [2] = new(Empty, 1500, 0, 0, 0), [3] = new(Empty, 1500, 900, 0, 0) }, false);
            Expect(await Soon(() => still.LifeOf(2) < 1, 6000) && still.LifeOf(3) == 1 && boss.Npc.X < 700, "Rifts: a ball floats ahead and only hurts who is in its way");
            over.Cancel();
        }
        async Task Sent()
        {
            // Somebody stays with the boss, otherwise it fetches the other one back at once
            var places = new Dictionary<long, Place> { [1] = P(200), [2] = P(900) };
            var (_, boss, _, end) = Start(Plan("{\"at\":0,\"skill\":3007228,\"damage\":0,\"zones\":[{\"on\":\"random\",\"after\":1,\"radius\":300,\"sends\":true}]}", Doors), places);
            Expect(await Soon(() => { lock (places) return places.Values.Count(p => p.Z > 1900) == 1; }, 6000) && boss.Npc.X < 1000, "Rifts: a circle takes somebody away");
            end.Cancel();
        }
        async Task Whirl()
        {
            var (fight, boss, _, end) = Start(Plan("{\"at\":60,\"say\":\"x\"}", "\"rises\":4101455,"), new() { [1] = P(100), [2] = P(900) });
            await Task.Delay(300, stop);
            fight.DentForTest(boss, 1e9);
            double before = fight.LifeOf(1);
            Expect(boss.ShellBroken, "Rifts: with its shell broken it falls apart");
            await Task.Delay(12000, stop);
            Expect(boss.ShellBroken && fight.LifeOf(1) >= before, "Rifts: and lies there for long");
            Expect(await Soon(() => !boss.ShellBroken && fight.LifeOf(1) < 1, 8000) && fight.LifeOf(2) == 1, "Rifts: it gets up in a whirl");
            end.Cancel();
        }
        await Task.WhenAll(Through(), Alone(), Lured(), Ball(), Sent(), Whirl());
    }

    /// <summary>Places on the ground, the shelter behind a pillar and helpers who join in, each with players who stand right and wrong.</summary>
    static async Task Zones(CancellationToken stop)
    {
        var at = new Place(5, 0, 0, 0, 0);
        Expect(Fight.Covers(at, 700, 0, 0, 6, 1000, 500) && Fight.Covers(at, -700, 0, 0, 6, 1000, 500) && !Fight.Covers(at, 300, 0, 0, 6, 1000, 500) && !Fight.Covers(at, 1200, 0, 0, 6, 1000, 500), "Zones: a ring hits all around, not inside and not outside");
        string Plan(string step) => "{\"boss\":9009,\"name\":\"x\",\"phases\":[{\"name\":\"A\",\"steps\":[" + step + "]}]}";
        string Wrong(string step) { try { Choreography.Read(Plan(step)); return ""; } catch (InvalidDataException e) { return e.Message; } }
        Expect(Wrong("{\"at\":1,\"skill\":5,\"zones\":[{\"on\":\"moon\",\"radius\":5}]}").Contains("moon") && Wrong("{\"at\":1,\"skill\":5,\"zones\":[{}]}").Contains("radius") && Wrong("{\"at\":1,\"skill\":5,\"zones\":[{\"on\":\"boss\",\"follow\":true,\"radius\":5}]}").Contains("follow")
            && Wrong("{\"at\":1,\"skill\":5,\"cover\":7}").Contains("7") && Wrong("{\"at\":1,\"say\":\"x\",\"zones\":[{\"radius\":5}]}").Contains("zones") && Wrong("{\"at\":1,\"skill\":5,\"cover\":7,\"zones\":[{\"radius\":5,\"leaves\":7}]}") == "", "Zones: mistakes in a file are named");

        async Task<(Dictionary<long, double> Life, Fight Fight, Enemy Boss, ConcurrentQueue<int> Frames, ConcurrentQueue<Enemy> Came)> Play(string step, Dictionary<long, Place> places, int ms, Action<Fight, Enemy, ConcurrentQueue<Enemy>>? meanwhile = null, int who = 9009, bool broken = false)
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
            await Task.Delay(ms / 2, stop);
            meanwhile?.Invoke(fight, boss, came);
            await Task.Delay(ms - ms / 2, stop);
            end.Cancel();
            return (places.Keys.ToDictionary(p => p, fight.LifeOf), fight, boss, frames, came);
        }
        Place P(double x, double y = 0) => new(5, x, y, 0, 0);
        const string Only = "\"at\":0,\"skill\":3007228,\"damage\":0,\"zones\":[{";
        // 1 is the tank and stands still, 2 far from him
        var still = Play("{" + Only + "\"at\":0.2,\"after\":1.2,\"shows\":100024,\"thing\":100039,\"radius\":300,\"ratio\":1}]}", new() { [1] = P(300), [2] = P(1500) }, 4800);
        var leaves = new Dictionary<long, Place> { [1] = P(300), [2] = P(1500) };
        var walked = Play("{" + Only + "\"at\":0.2,\"after\":2.5,\"radius\":300,\"ratio\":1}]}", leaves, 4800);
        _ = Task.Run(async () => { await Task.Delay(1700, stop); leaves[1] = P(-900); }, stop);
        var hunted = new Dictionary<long, Place> { [1] = P(300), [2] = P(1500) };
        var follows = Play("{" + Only + "\"at\":0.2,\"after\":2.5,\"follow\":true,\"radius\":300,\"ratio\":1}]}", hunted, 4800);
        _ = Task.Run(async () => { await Task.Delay(1700, stop); hunted[1] = P(1400); }, stop);
        var alone = Play("{" + Only + "\"at\":0.2,\"radius\":300,\"ratio\":10,\"share\":true}]}", new() { [1] = P(300), [2] = P(1500) }, 4400);
        var shared = Play("{" + Only + "\"at\":0.2,\"radius\":300,\"ratio\":10,\"share\":true}]}", Enumerable.Range(1, 5).ToDictionary(i => (long)i, i => P(300 + i)), 4400);
        var sword = "{" + Only + "\"on\":\"around\",\"within\":[500,500],\"at\":0.1,\"after\":2.5,\"stands\":14621,\"radius\":2000,\"ratio\":1}]}";
        var falls = Play(sword, new() { [1] = P(300) }, 4900);
        var broken = Play(sword, new() { [1] = P(300) }, 4900, broken: true);
        // The pillar stands at 600, whoever is behind it is safe, in front of it or beside it not
        var hides = Play("{\"at\":0,\"spawn\":14623,\"count\":1,\"distance\":0,\"idle\":true},{\"at\":6,\"skill\":3007250,\"cover\":14623}", new() { [1] = P(300), [2] = P(1000), [3] = P(0, 1000) }, 11800,
            (_, _, came) => { foreach (var o in came) o.Npc = o.Npc with { X = 600, Y = 0 }; }, 14620);
        await Task.Delay(700, stop);
        var joins = Play("{\"at\":0,\"spawn\":15040,\"count\":2,\"distance\":900,\"idle\":true},{\"at\":0.5,\"skill\":3007299,\"by\":15040,\"target\":\"random\"}", new() { [1] = P(100) }, 5500);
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
