using System.Collections.Concurrent;
using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>The fights of Flight from the Heart Demon I, with everything they do once, one step right after the other. All at the same time, each on a copy of its own.</summary>
static partial class SelfTest
{
    static async Task HeartDemon(CancellationToken stop)
    {
        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1047-*.json").Length > 0) folder = Path.Combine(up.FullName, "bosses");
        if (folder is null) return; // a server without the shipped files
        const int Map = 1047;
        var plans = Directory.GetFiles(folder, "1047-*.json").Select(f => Choreography.Read(File.ReadAllText(f))).ToArray();
        Expect(plans.SelectMany(p => p.Modes.Select(m => (p.Boss, m))).Order().SequenceEqual(new[] { 14811, 14812, 14813, 14814 }.SelectMany(b => new[] { (b, 2), (b, 3) })), "Heart Demon: every boss on both difficulties");
        var steps = plans.SelectMany(p => p.Phases).SelectMany(p => p.Steps).ToArray();
        Expect(steps.Where(s => s is { Skill: > 0, Damage: > 0 }).All(s => Combat.HitsOf(s.Skill)?.Hits.Length > 0 || s.Mark > 0), "Heart Demon: every skill hits or does something to its target");
        Expect(steps.Where(s => s.Mark > 0).All(s => Combat.BuffOf(s.Mark) is not null) && steps.Where(s => s.Buff > 0).All(s => Combat.BuffOf(s.Buff) is not null), "Heart Demon: the server knows what they give");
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
        foreach (var (i, plan) in plans.Index()) Begin(plan, i + 1);
        // The same king, but nobody has called a cocoon
        var king = plans.First(p => p is { Boss: 14812, Modes: [3] });
        Begin(king with { Phases = [.. king.Phases.Select(p => p with { Steps = [.. p.Steps.Where(s => s.Spawn != 14907)] })] }, 99);

        var marks = new HashSet<(long, int)>();
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        bool Done((Choreography.Plan Plan, Enemy Boss, long Pid) f) => f.Plan.Phases[0].Steps.Where(s => s.Skill > 0).All(s => casts.Any(c => c.Who == f.Boss.Npc.Uid && c.Skill == s.Skill)) && f.Plan.Phases[0].Steps.Where(s => s.Mark > 0).All(s => marks.Contains((f.Pid, s.Mark)));
        for (int i = 0; i < 1000 && !fights.All(Done); i++)
        {
            await Task.Delay(50, stop);
            foreach (var f in fights) foreach (var s in f.Plan.Phases[0].Steps) if (s.Mark > 0 && fight.HasBuffForTest(f.Pid, s.Mark)) marks.Add((f.Pid, s.Mark));
        }
        string late = string.Join(", ", fights.Where(f => !Done(f)).Select(f => $"{f.Plan.Boss} d{f.Plan.Modes[0]}: {string.Join(' ', casts.Where(c => c.Who == f.Boss.Npc.Uid).Select(c => c.Skill))}"));
        Expect(late == "", $"Heart Demon: all of them use every skill and reach their target {late}");
        Expect(fights.All(f => hurt.GetValueOrDefault(f.Boss.Scene) > 0), "Heart Demon: they hurt");
        Expect(fights.SkipLast(1).All(f => f.Plan.Phases[0].Steps.Where(s => s.Spawn > 0).All(s => came.Count(h => h.Scene == f.Boss.Scene && h.Npc.Tid == s.Spawn) == f.Plan.Phases[0].Steps.Where(o => o.Spawn == s.Spawn).Sum(o => o.Count))), "Heart Demon: their helpers come, as many as the file says");
        var cocoons = came.Where(h => h.Npc.Tid == 14907).ToArray();
        Expect(cocoons.Length == 3 && cocoons.All(k => k.Npc.X == k.Home.X && k.Npc.Y == k.Home.Y && casts.All(c => c.Who != k.Npc.Uid)), "Heart Demon: cocoons only lie there");
        Expect(came.Where(h => h.Npc.Tid is 14906 or 15218).All(h => cocoons.Any(k => k.Scene == h.Scene && Math.Abs(k.Home.X - h.Home.X) + Math.Abs(k.Home.Y - h.Home.Y) < 500)), "Heart Demon: larvae and moths come out of one");
        Expect(came.All(h => h.Scene != fights[^1].Boss.Scene), "Heart Demon: and without one none come");
        end.Cancel();
    }
}
