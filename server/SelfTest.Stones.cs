using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>
    /// The trigrams of Cen Ying, with the programs of the client and her own file: a sign at each of the eight stones and a blessing for her. Whoever destroys the right sign takes it from her,
    /// a wrong one gives her another. The stones are places no client hears of.
    /// </summary>
    static async Task Stones()
    {
        if (Library.Open() is not { } library || library.Row("skill", 4003437) is null) return; // a server without the programs
        string? file = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && file is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses"))) file = Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1050-13914-*.json").FirstOrDefault();
        if (file is null) return;
        const int Map = 1050, Guarded = 4109474;
        int[] blessings = [4109274, 4109275, 4109276, 4109277, 4109278, 4109279, 4109280, 4109281];
        using var halt = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var stop = halt.Token;
        var plan = Choreography.Read(File.ReadAllText(file));
        // Only what this is about, and the second change soon after the first one
        plan = plan with { Phases = [plan.Phases[0] with { Steps = [.. plan.Phases[0].Steps.Where(s => s.Spawn != 0 || s.Skill == 4003437).Select(s => s.Skill != 0 ? s with { Every = 12 } : s)] }] };
        await Task.WhenAll(Changes(), Hard());

        async Task<bool> Until(Func<bool> so, int ms)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) if (i++ > ms / 20) return false; // counted, not timed: while the computer is busy the fight waits as well
            return true;
        }

        (Fight Fight, Enemy Boss, ConcurrentQueue<Enemy> Came, Func<Enemy[]> Signs, Func<int[]> Blessed, Task Runs, CancellationTokenSource End) Begin(int mode)
        {
            var place = new Place(Map, -12319 + 300, -17543, -310, 0) { Copy = new Instance(790 + mode, Map, mode, "test", new(5, 0, 0, 0, 0)) };
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => pid == 1 ? place : null, (_, _, _) => { }, _ => new Stats(1, Levels.Last, []), _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [1]);
            fight.UsePrograms(true, library, enemies: true);
            var came = new ConcurrentQueue<Enemy>();
            fight.Returned += came.Enqueue;
            var boss = fight.Add(new(13914, 895_040 + mode, -12319, -17543, -310, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = mode }, Map, place.Scene);
            boss.Run = new(plan, Environment.TickCount64);
            boss.Threat[1] = 100;
            fight.Provoke(boss, 1);
            var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            return (fight, boss, came, () => [.. came.Where(h => !h.Unseen && plan.Swaps.ContainsKey(h.Npc.Tid) && fight.On(place.Scene).Contains(h))], () => [.. blessings.Where(b => fight.HasBuffForTest(boss.Npc.Uid, b))], fight.Run(end.Token), end);
        }

        async Task Hard()
        {
            var (fight, boss, _, signs, blessed, runs, end) = Begin(5);
            bool two = await Until(() => signs().Length == 8 && blessed().Length == 2 && fight.StacksForTest(boss.Npc.Uid, Guarded) == 2, 12_000);
            Expect(two, $"Steine: auf Schwer hat sie zwei, und beide schützen sie ({string.Join(' ', blessed())}, {fight.StacksForTest(boss.Npc.Uid, Guarded)})");
            foreach (int one in blessed()) if (signs().FirstOrDefault(s => plan.Swaps[s.Npc.Tid] == one) is { } right) fight.Slay(right.Npc.Uid, 1);
            Expect(await Until(() => blessed().Length == 0 && !fight.HasBuffForTest(boss.Npc.Uid, Guarded), 1500), $"Steine: ohne Segen ist sie auch nicht mehr geschützt ({string.Join(' ', blessed())}, {fight.StacksForTest(boss.Npc.Uid, Guarded)})");
            end.Cancel();
            await runs.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
        }

        async Task Changes()
        {
            var (fight, boss, came, Signs, Blessed, runs, end) = Begin(4);
            bool all = await Until(() => Signs().Length == 8 && Blessed().Length > 0, 12_000);
            var stones = came.Where(h => h.Unseen).ToArray();
            Expect(all && stones.Length == 8 && Signs().All(s => stones.Count(o => Math.Abs(o.Npc.X - s.Npc.X) + Math.Abs(o.Npc.Y - s.Npc.Y) < 60) == 1) && Signs().Select(s => s.Npc.Tid).Distinct().Count() == 8,
                $"Steine: an jedem der acht Steine steht ein anderes Zeichen ({Signs().Length} an {stones.Length})");
            Expect(Blessed().Length == 1 && !fight.HasBuffForTest(boss.Npc.Uid, Guarded), $"Steine: Cen Ying hat einen Segen ({string.Join(' ', Blessed())})");
            int first = Blessed().FirstOrDefault();
            fight.Slay(Signs().First(s => plan.Swaps[s.Npc.Tid] != first).Npc.Uid, 1);
            Expect(await Until(() => Blessed().Length == 2, 1500), $"Steine: der falsche gibt ihr noch einen ({string.Join(' ', Blessed())})");
            foreach (int one in Blessed()) if (Signs().FirstOrDefault(s => plan.Swaps[s.Npc.Tid] == one) is { } right) fight.Slay(right.Npc.Uid, 1);
            Expect(await Until(() => !Blessed().Contains(first), 1500), $"Steine: der richtige nimmt ihn ihr ({string.Join(' ', Blessed())})");
            var before = Signs();
            Expect(await Until(() => before.All(s => !Signs().Contains(s)) && Signs().Length == 8, 16_000) && Blessed().Length >= 1, $"Steine: beim nächsten Wechsel stehen acht neue da ({Signs().Length}, {string.Join(' ', Blessed())})");
            end.Cancel();
            await runs.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
        }
    }
}
