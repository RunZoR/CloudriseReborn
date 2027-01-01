using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>
    /// Two bosses who lose something, with the programs of the client: Shunwang his head when somebody interrupts him, until he lands on it again, and the giant of Changheshan his slabs. A broken
    /// one stays, because the programs count all eight, and leaves a gap in the ring of those that blow everybody away.
    /// </summary>
    static async Task Pieces()
    {
        if (Library.Open() is not { } library || library.Row("skill", 4101405) is null || library.Row("skill", 4101105) is null) return; // a server without the programs
        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1049-13769-*.json").Length > 0) folder = up.FullName;
        if (folder is null) return;
        Choreography.Open(Path.Combine(folder, "data"));
        using var halt = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var stop = halt.Token;
        await Task.WhenAll(Head(), Slabs());

        (Fight Fight, Enemy Boss, ConcurrentQueue<Enemy> Came, Action<double, double> Go, Task Runs, CancellationTokenSource End) Begin(int map, int mode, int tid, double x, double y, double z, string plan)
        {
            var place = new Place(map, x + 300, y, z, 0) { Copy = new Instance(780 + tid % 10, map, mode, "test", new(5, 0, 0, 0, 0)) };
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => pid == 1 ? place : null, (_, _, _) => { }, _ => new Stats(1, Levels.Last, []), _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [1]);
            fight.UsePrograms(true, library, enemies: true);
            var came = new ConcurrentQueue<Enemy>();
            fight.Returned += came.Enqueue;
            var boss = fight.Add(new(tid, 895_030 + tid % 10, (float)x, (float)y, (float)z, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = mode }, map, place.Scene);
            boss.Run = new(Choreography.Read(plan), Environment.TickCount64);
            boss.Threat[1] = 100;
            fight.Provoke(boss, 1);
            var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            return (fight, boss, came, (toX, toY) => place = place with { X = toX, Y = toY }, fight.Run(end.Token), end);
        }
        async Task<bool> Until(Func<bool> so, int ms)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) if (i++ > ms / 20) return false; // counted, not timed: while the computer is busy the fight waits as well
            return true;
        }

        async Task Head()
        {
            const int Lost = 2036, Carries = 1802, Skull = 13769;
            var (fight, boss, came, go, runs, end) = Begin(1049, 2, 13645, 1049, 12256, -2820, """
                { "boss": 13645, "name": "x", "phases": [
                  { "name": "A", "untilWith": 2036, "waits": true, "steps": [ { "at": 0.2, "skill": 4101405, "breakable": true } ] },
                  { "name": "B", "untilWithout": 2036, "waits": true, "steps": [ { "at": 0.5, "every": 4, "skill": 4101403 } ] },
                  { "name": "C", "waits": true, "steps": [] } ] }
                """);
            fight.Keep(1, true); // who carries the head bleeds, and it can lie so far away that he would fall before the boss is there
            await Until(() => boss.SingsUntil > 0, 5000);
            await Task.Delay(700, stop);
            fight.Break(boss);
            Expect(await Until(() => boss.Run!.Phase.Name == "B" && came.Any(h => h.Npc.Tid == Skull), 3000) && fight.HasBuffForTest(boss.Npc.Uid, Lost), "Kopf: wer Shunwang unterbricht, schlägt ihm den Kopf ab");
            var skull = came.First(h => h.Npc.Tid == Skull);
            await Task.Delay(1500, stop); // it flies
            go(skull.Npc.X + 100, skull.Npc.Y);
            bool shown = skull.Seen.GetValueOrDefault(51) is true, taken = fight.Take(1, skull.Npc.Uid);
            Expect(shown && taken && await Until(() => fight.HasBuffForTest(1, Carries) && fight.CarrierOf(skull.Npc.Uid) == 1, 2000), $"Kopf: ein Spieler hebt ihn auf ({shown}, {taken}, {fight.HasBuffForTest(1, Carries)}, {fight.CarrierOf(skull.Npc.Uid)})");
            Expect(await Until(() => boss.Run!.Phase.Name == "C", 25_000) && !fight.HasBuffForTest(1, Carries) && !fight.HasBuffForTest(boss.Npc.Uid, Lost), "Kopf: hat er ihn eingeholt, sitzt der Kopf wieder");
            end.Cancel();
            await runs.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
        }

        async Task Slabs()
        {
            const int Slab = 1487, Stuck = 3324017, Hidden = 3324018, Stands = 3324015, Wind = 3332025;
            var (fight, boss, came, _, runs, end) = Begin(2525, 2, 1474, 0, 0, 0, """
                { "boss": 1474, "name": "x", "stays": true, "phases": [ { "name": "A", "waits": true, "steps": [ { "at": 0.1, "skill": 4101104 }, { "at": 7, "skill": 4101105 } ] } ] }
                """);
            Enemy[] All() => [.. came.Where(h => h.Npc.Tid == Slab)];
            Expect(await Until(() => All().Length == 8 && All().All(h => fight.HasBuffForTest(h.Npc.Uid, Stuck)), 6000), $"Platten: acht fallen herunter und stecken im Boden ({All().Length})");
            var first = All()[0];
            fight.BlowForTest(1, first, 2);
            Expect(await Until(() => fight.HasBuffForTest(first.Npc.Uid, Hidden), 2000) && !first.Dead && !fight.HasBuffForTest(first.Npc.Uid, Stuck), "Platten: eine zerschlagene bleibt für die Programme da");
            Expect(await Until(() => All().Count(h => fight.HasBuffForTest(h.Npc.Uid, Stands)) == 7, 12_000), $"Platten: die anderen sieben richten sich auf ({All().Count(h => fight.HasBuffForTest(h.Npc.Uid, Stands))})");
            Expect(await Until(() => All().Count(h => fight.HasThingForTest(h.Npc.Uid, Wind)) == 7, 15_000), $"Platten: hinter jeder von ihnen bläst der Wind ({All().Count(h => fight.HasThingForTest(h.Npc.Uid, Wind))})");
            Expect(boss.Busy > Environment.TickCount64 + 10_000, "Platten: der Riese bleibt dabei, bis der lange Zauber vorbei ist");
            end.Cancel();
            await runs.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
        }
    }
}
