using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>
    /// The mirror of Yuanji, with the programs of the client and her own file: she is out of reach, half of the players lose a phantom, and their own blows at it come back. Each phantom that falls
    /// takes health from her, and without any she comes out again.
    /// </summary>
    static async Task Mirror()
    {
        if (Library.Open() is not { } library || library.Row("skill", 512) is null || library.Row("buff", 3333154) is null) return; // a server without the programs
        string? file = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && file is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses"))) file = Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1033-11986-d4*.json").FirstOrDefault();
        if (file is null) return;
        Choreography.Open(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(file))!, "data"));
        const int Map = 1033, Mode = 4, Gone = 3333134, Shadows = 3333154, Own = 3333185;
        using var halt = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var stop = halt.Token;
        var plan = Choreography.Read(File.ReadAllText(file));
        plan = plan with { Phases = [plan.Phases[0] with { UntilHealth = null, UntilSeconds = 0.5, Steps = [] }, .. plan.Phases[1..]] };
        long[] players = [1, 2, 3, 4];
        var copy = new Instance(797, Map, Mode, "test", new(5, 0, 0, 0, 0));
        var places = players.ToDictionary(p => p, p => new Place(Map, -17363 + 250 * p, -26884, 148400, 180) { Copy = copy });
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => places.GetValueOrDefault(pid), (_, _, _) => { }, _ => new Stats(1, Levels.Last, []), _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => players);
        fight.UsePrograms(true, library, enemies: true);
        var came = new ConcurrentQueue<Enemy>();
        fight.Returned += came.Enqueue;
        var boss = fight.Add(new(11986, 895_051, -17363, -26884, 148400, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = Mode }, Map, places[1].Scene);
        boss.Run = new(plan, Environment.TickCount64);
        foreach (long p in players) { boss.Threat[p] = 100 - p; fight.Provoke(boss, p); }
        fight.BlowForTest(1, boss, 0.3);
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var runs = fight.Run(end.Token);
        async Task<bool> Until(Func<bool> so, int ms)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) if (i++ > ms / 20) return false; // counted, not timed: while the computer is busy the fight waits as well
            return true;
        }
        Enemy[] Phantoms() => [.. came.Where(h => h.Npc.Tid is >= 12461 and <= 12468 && !h.Dead)];
        double Health() => Math.Round(boss.Hp / boss.MaxHp, 2);

        bool two = await Until(() => Phantoms().Length == 2, 20_000);
        Expect(two && fight.HasBuffForTest(boss.Npc.Uid, Gone) && fight.StacksForTest(boss.Npc.Uid, Shadows) == 2, $"Spiegel: Yuanji ist fort, und zwei von vieren verlieren ihr Spiegelbild ({Phantoms().Length}, {fight.StacksForTest(boss.Npc.Uid, Shadows)})");
        long[] theirs = [.. players.Where(p => fight.HasBuffForTest(p, Own))];
        Expect(theirs.Length == 2 && Health() == 0.7, $"Spiegel: sie hat noch 70 % ({string.Join(' ', theirs)}, {Health()})");
        fight.Slay(Phantoms()[0].Npc.Uid, players.First(p => !theirs.Contains(p)));
        Expect(await Until(() => fight.StacksForTest(boss.Npc.Uid, Shadows) == 1 && players.Count(p => fight.HasBuffForTest(p, Own)) == 1, 2000), $"Spiegel: fällt eines, ist sein Spieler frei ({fight.StacksForTest(boss.Npc.Uid, Shadows)}, {players.Count(p => fight.HasBuffForTest(p, Own))})");
        fight.Slay(Phantoms()[0].Npc.Uid, players.First(p => !theirs.Contains(p)));
        Expect(await Until(() => boss.Run!.Phase.Name == "End" && !fight.HasBuffForTest(boss.Npc.Uid, Gone), 4000) && Health() == 0.4, $"Spiegel: nach dem letzten ist sie wieder da, mit 40 % ({boss.Run!.Phase.Name}, {Health()})");
        end.Cancel();
        await runs.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
    }
}
