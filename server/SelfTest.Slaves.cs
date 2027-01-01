using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>The Undead Daoist and his two slaves, with the shipped files and the programs of the client. The programs know the three by their names, and only then one leads to the other.</summary>
    static async Task Slaves()
    {
        const int Hunted = 3333312, Guarded = 3333313, Fuel = 3333335, Spray = 3500031, Flame = 3500030;
        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1010-197-*.json").Length > 0) folder = up.FullName;
        if (folder is null || Library.Open() is not { } library || library.Row("buff", Fuel) is null) return; // a server without the shipped files or without the programs
        Choreography.Open(Path.Combine(folder, "data"));
        using var halt = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var stop = halt.Token;
        var place = new Place(1010, 400, 0, 0, 0) { Copy = new Instance(771, 1010, 2, "test", new(5, 0, 0, 0, 0)) };
        var casts = new ConcurrentQueue<(long Who, int Skill)>();
        var fight = new Fight((_, _, type, frame) => { if (type == World.MoveCombat) casts.Enqueue((BinaryPrimitives.ReadInt64LittleEndian(frame), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31)))); },
            (_, _, _) => { }, (_, _) => { }, pid => pid == 1 ? place : null, (_, _, _) => { }, _ => new Stats(1, Levels.First, []), _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [1]);
        fight.UsePrograms(true, library, enemies: true);
        var came = new ConcurrentQueue<Enemy>();
        fight.Returned += came.Enqueue;
        var boss = fight.Add(new(197, 895_011, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = 2 }, 1010, place.Scene);
        boss.Run = new(Choreography.Read("""{"boss":197,"name":"x","names":["JinLaoShi"],"phases":[{"name":"A","waits":true,"steps":[{"at":0.1,"spawn":185,"distance":300},{"at":0.2,"spawn":183,"distance":300},{"at":1,"skill":3002069},{"at":9,"skill":3002068}]}]}"""), Environment.TickCount64);
        boss.Attackers.Add(1); boss.Threat[1] = 100;
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        long Who(int tid) => came.FirstOrDefault(h => h.Npc.Tid == tid)?.Npc.Uid ?? 0;
        async Task<bool> Until(Func<bool> so, int ms = 20000)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) { fight.LifeForTest(1, 1); if (i++ > ms / 20) return false; } // counted, not timed: while the computer is busy the fight waits as well
            return true;
        }
        Expect(await Until(() => casts.Any(c => c.Who == Who(183) && c.Skill == Spray)), "Sklaven: der dunkle speit auf den Boden");
        Expect(await Until(() => fight.HasBuffForTest(Who(185), Fuel)), "Sklaven: der feurige nimmt auf, was dort liegt");
        Expect(await Until(() => new[] { boss.Npc.Uid, Who(183), Who(185) }.Any(w => fight.HasBuffForTest(w, Guarded))), "Sklaven: der Schutz des Daoisten geht an einen der drei");
        Expect(await Until(() => fight.HasBuffForTest(1, Hunted)), "Sklaven: wen seine dunkle Kugel trifft, den jagt der dunkle");
        Expect(await Until(() => casts.Any(c => c.Who == Who(185) && c.Skill == Flame)), "Sklaven: nach drei Pfützen bricht das Feuer aus");
        end.Cancel();
        await running.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
    }
}
