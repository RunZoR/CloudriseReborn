using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>
    /// The dance of Madam Bei Li, with the programs of the client: fifty layers of her spell open the window with the arrows, whoever does well is free, whoever fails goes over to her side.
    /// Her great charm makes everybody dance, and a healer who is done can wake others.
    /// </summary>
    static async Task Dance()
    {
        if (Library.Open() is not { } library || library.Row("skill", 1148) is null || library.Row("buff", 3333283) is null) return; // a server without the programs
        string? file = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && file is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses"))) file = Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1048-14846-d4*.json").FirstOrDefault();
        if (file is null) return;
        Choreography.Open(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(file))!, "data"));
        const int Map = 1048, Mode = 4, Spell = 3333282, Dances = 3333283, Turned = 3333284, Charm = 1148, Wake = 1314;
        using var halt = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var stop = halt.Token;
        var plan = Choreography.Read(File.ReadAllText(file));
        var charm = plan.Phases.SelectMany(p => p.Steps).First(s => s.Skill == Charm);
        plan = plan with { Phases = [plan.Phases[0] with { UntilHealth = null, UntilSeconds = null, Steps = [charm with { At = 6, Every = 0 }] }] };
        long[] players = [1, 2, 3];
        var copy = new Instance(798, Map, Mode, "test", new(5, 0, 0, 0, 0));
        var places = players.ToDictionary(p => p, p => new Place(Map, -17363 + 250 * p, -26884, 148400, 180) { Copy = copy });
        var windows = new ConcurrentQueue<(long To, string What)>();
        void Hear(long to, int frame, byte[] body)
        {
            if (frame == World.ScriptFrame && Pickle.Unpack(body) is [long and World.InvokeClient, string window, string function, .. var with] && window is "MoreThanDance_beili" or "SHORTCUTS")
                windows.Enqueue((to, $"{function} {string.Join(' ', with)}"));
        }
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => places.GetValueOrDefault(pid), (_, _, _) => { }, _ => new Stats(1, Levels.Last, []), _ => null, Hear, (_, _, _) => { }, _ => players);
        fight.UsePrograms(true, library, enemies: true);
        var (healer, way) = Enumerable.Range(0, 22).Select(n => (n / 2, n % 2)).First(k => Combat.RoleOf(k.Item1, k.Item2) == Combat.Healer);
        fight.Know(1, new("H", healer, way, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        var boss = fight.Add(new(14846, 895_052, -17363, -26884, 148400, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = Mode }, Map, places[1].Scene);
        boss.Run = new(plan, Environment.TickCount64);
        foreach (long p in players) { boss.Threat[p] = 100 - p; fight.Provoke(boss, p); }
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var runs = fight.Run(end.Token);
        async Task<bool> Until(Func<bool> so, int ms)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) if (i++ > ms / 20) return false; // counted, not timed: while the computer is busy the fight waits as well
            return true;
        }
        bool Has(long who, int buff) => fight.HasBuffForTest(who, buff);
        bool Told(long who, string what) => windows.Contains((who, what));
        void Charmed(long who) { fight.GiveForTest(who, Spell, boss.Npc.Uid, 2); fight.GiveForTest(who, Spell, boss.Npc.Uid, 48); }

        Charmed(2);
        Expect(await Until(() => Has(2, Dances) && Told(2, "StartNewGameDance 1 1 False 6 0 14"), 1500) && !Has(2, Spell), $"Tanz: fünfzig Schichten, und wer sie hat, muss tanzen ({string.Join(" | ", windows)})");
        Expect(fight.DancesFor(2) is >= 0 && fight.DancesFor(3) is null, "Tanz: der Server weiß, wer tanzt");
        fight.DanceOver(2, true);
        Expect(await Until(() => !Has(2, Dances), 1000) && !Has(2, Turned) && !Told(2, "EndSequence "), "Tanz: wer es schafft, ist frei");
        bool turned = false;
        for (int n = 0; n < 10 && !turned; n++) // he runs to one of the others, and if she picks himself it is over at once
        {
            fight.Strip(3, Turned);
            Charmed(3);
            await Until(() => Has(3, Dances), 1500);
            fight.DanceOver(3, false);
            turned = Has(3, Turned) && !Has(3, Dances);
        }
        Expect(turned, "Tanz: wer es nicht schafft, geht zu ihr über");
        fight.Strip(3, Turned);
        Expect(await Until(() => players.All(p => Has(p, Dances)) && Told(1, "StartNewGameDance 1 1 False 6 0 24"), 12_000), $"Tanz: ihr großer Zauber lässt alle tanzen ({string.Join(' ', players.Where(p => Has(p, Dances)))})");
        fight.DanceOver(1, true);
        fight.DanceOver(2, true);
        Expect(await Until(() => Told(1, $"SetSpecialShortcuts 1 {Wake}"), 1000) && !Told(2, $"SetSpecialShortcuts 1 {Wake}"), "Tanz: ein Heiler darf danach andere wecken");
        fight.Strip(3, Dances);
        Expect(await Until(() => Told(3, "EndSequence ") && fight.DancesFor(3) is null, 1000), "Tanz: wer geweckt wird, dessen Fenster geht zu");
        end.Cancel();
        await runs.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
    }
}
