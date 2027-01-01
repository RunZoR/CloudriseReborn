using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// Parts of fights that the programs of the client run by themselves: the nightmare and the dream of Tao Pianxian (1009), the hibernation of the Giant Frost Beast (1049) and the breath of life the
/// Spring Plague General (1011) leaves. The files only say when they begin.
/// </summary>
static partial class SelfTest
{
    static async Task Dreams()
    {
        const int Eggs = 4108140, Nightmare = 4108082, Dream = 4108083, Anger = 4108081, Egg = 1285, Ghoul = 1296;
        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1009-1290-*.json").Length > 0) folder = up.FullName;
        if (folder is null || Library.Open() is not { } library) return; // a server without the shipped files or without the programs
        Choreography.Open(Path.Combine(folder, "data"));
        if (Choreography.Of(1290, 4) is not { } plan) return;
        using var halt = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        var stop = halt.Token;
        var places = new ConcurrentDictionary<long, Place>();
        var casts = new ConcurrentQueue<(long Who, int Skill)>();
        Fight fight = null!;
        fight = new Fight((_, _, type, frame) => { if (type == World.MoveCombat) casts.Enqueue((BinaryPrimitives.ReadInt64LittleEndian(frame), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31)))); },
            (_, _, _) => { }, (_, _) => { }, pid => places.TryGetValue(pid, out var p) ? p : null, (_, _, _) => { }, _ => new Stats(1, Levels.First, []), _ => null, (_, _, _) => { }, (_, _, _) => { },
            at => [.. places.Where(p => at is null || p.Value.Scene == at).Select(p => p.Key)]) { ShellReturns = 300 };
        fight.UsePrograms(true, library, enemies: true);
        var came = new ConcurrentQueue<Enemy>();
        fight.Returned += came.Enqueue;
        (Enemy Boss, int Scene) Begin(int number, int map, int mode, int tid, Choreography.Plan how)
        {
            places[number] = new Place(map, 400, 0, 0, 0) { Copy = new Instance(760 + number, map, mode, "test", new(5, 0, 0, 0, 0)) };
            int scene = places[number].Scene;
            var boss = fight.Add(new(tid, 895_000 + number, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = mode }, map, scene);
            boss.Run = new(how, Environment.TickCount64);
            boss.Attackers.Add(number); boss.Threat[number] = 100;
            return (boss, scene);
        }
        static Choreography.Plan Only(int boss, string steps) => Choreography.Read("{\"boss\":" + boss + ",\"name\":\"x\",\"phases\":[{\"name\":\"A\",\"waits\":true,\"steps\":[" + steps + "]}]}");
        var sleeps = plan with { Phases = [.. plan.Phases.Skip(1).Select((p, i) => i == 0 ? p with { Steps = [.. plan.Phases[0].Steps.Where(s => s.Spawn != 0), .. p.Steps.Where(s => s.Skill == 4109034).Select(s => s with { At = 0.6 })] } : p with { Steps = [.. p.Steps.Select(s => s with { At = Math.Min(s.At, 1) })] })] };
        var (her, garden) = Begin(1, 1009, 4, 1290, sleeps);
        var (beast, _) = Begin(2, 1049, 2, 13644, Only(13644, "{\"at\":0.1,\"buff\":2029}"));
        var (general, _) = Begin(3, 1011, 2, 2637, Only(2637, "{\"at\":0.1,\"skill\":4201046}"));
        bool hears = library.Row("buff", 2029) is not null; // tables that were read before a file named it do not have it
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        double least = 1;
        async Task<bool> Until(Func<bool> so, int ms = 15000)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) // counted, not timed: while the computer is busy the fight waits as well
            {
                fight.LifeForTest(1, 1); fight.LifeForTest(2, 1);
                least = Math.Min(least, fight.LifeOfTest(3));
                if (i++ > ms / 20) return false;
            }
            return true;
        }
        Enemy[] Of(int tid) => [.. came.Where(h => h.Scene == garden && h.Npc.Tid == tid && !h.Dead)];

        Expect(await Until(() => fight.HasBuffForTest(her.Npc.Uid, Nightmare)) && fight.HasBuffForTest(her.Npc.Uid, Eggs), "Träume: im Alptraum schützen sie ihre Eier");
        Expect(await Until(() => Of(Egg).Length >= 2), "Träume: ihre Schlangen spucken neue");
        Expect(fight.Finish(garden, e => e.Npc.Tid == Egg, 1) >= 2 && await Until(() => !fight.HasBuffForTest(her.Npc.Uid, Eggs), 2000), "Träume: jedes zerschlagene nimmt ihr eine Schicht davon");
        her.Hp = her.MaxHp * 0.39;
        Expect(await Until(() => her.Run?.Phase.Name == plan.Phases[2].Name && fight.HasBuffForTest(her.Npc.Uid, Dream)) && !fight.HasBuffForTest(her.Npc.Uid, Nightmare), "Träume: bei 40 % geht der Alptraum in den schönen Traum über");
        Expect(await Until(() => Of(Ghoul).Length > 0), "Träume: Mumien kommen vom Rand");
        foreach (var h in Of(Ghoul)) (h.Npc, h.Goal) = (h.Npc with { X = 700, Y = 0 }, null); // past the player, who does not stop them
        Expect(await Until(() => casts.Any(c => c.Who == her.Npc.Uid && c.Skill == 4109064)), "Träume: ist eine bei ihr, wacht sie auf");
        Expect(await Until(() => fight.HasBuffForTest(her.Npc.Uid, Anger) && her.Run?.Phase.Name == plan.Phases[3].Name) && !fight.HasBuffForTest(her.Npc.Uid, Dream), "Träume: und ist wütend");
        int shots = casts.Count(c => c.Who == her.Npc.Uid && c.Skill == 4109032);
        Expect(await Until(() => casts.Count(c => c.Who == her.Npc.Uid && c.Skill == 4109032) > shots), "Träume: die Schüsse aus ihrem Rücken halten sie von nichts anderem ab");

        Expect(await Until(() => least < 0.5) && least > 0, $"Träume: der Atemzug, den der General lässt, reicht zum Leben ({least:P2})");
        if (hears)
        {
            fight.DentForTest(beast, beast.Shell - beast.MostShell * 0.08);
            Expect(await Until(() => casts.Any(c => c.Who == beast.Npc.Uid && c.Skill == 4101414), 3000) && !beast.ShellBroken, "Träume: kurz bevor ihre Hülle zerbricht, rollt sich die Frostbestie ein");
            Expect(await Until(() => beast.Shell == beast.MostShell) && !beast.ShellBroken, "Träume: bricht niemand ihren Schild, ist die Hülle wieder ganz");
        }
        end.Cancel();
        await running.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
    }
}
