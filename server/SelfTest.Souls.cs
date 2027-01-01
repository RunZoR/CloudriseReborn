using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// Horror of Huaixiu (1008) and what it needed: a shell that holds while somebody lives, parts of a fight that end with the fallen or with the shell, helpers who only walk to somebody, and a boss who reaches
/// for whoever stays too far away. The files are the real ones, only their clock is faster.
/// </summary>
static partial class SelfTest
{
    static async Task Souls()
    {
        const int Ghost = 313, Vampire = 320, Soul = 323, Locked = 3009010, Bare = 4001026, Anger = 4001028, Reach = 4001047;
        string Wrong(string more) { try { Choreography.Read("{\"boss\":1,\"name\":\"x\"," + more + "}"); return ""; } catch (InvalidDataException e) { return e.Message; } }
        const string One = "\"phases\":[{\"name\":\"A\",\"steps\":[]}]";
        Expect(Wrong("\"farFrom\":900," + One).Contains("farFrom") && Wrong("\"seeks\":{\"to\":\"nobody\"}," + One).Contains("seeks") && Wrong("\"phases\":[{\"name\":\"A\",\"untilFallen\":2,\"steps\":[]}]").Contains("untilFallen")
            && Wrong("\"far\":5,\"farFrom\":900,\"seeks\":{\"to\":\"boss\",\"feeds\":5}," + One) == "", "Seelen: Fehler in den neuen Feldern werden genannt");

        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1008-324-*.json").Length > 0) folder = up.FullName;
        if (folder is null) return; // a server without the shipped files
        Choreography.Open(Path.Combine(folder, "data"));
        if (Choreography.Of(324, 1) is not { } plan || Library.Open() is not { } library) return; // her shell is held by a program of the client
        Expect(Choreography.Of(Ghost, 1) is not null && Choreography.Of(Vampire, 1) is not null && Choreography.Of(Soul, 1)?.Seeks?.To == "boss", "Seelen: jeder von ihnen hat seine eigene Datei");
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
        (Enemy Boss, int Scene) Begin(int number, Choreography.Plan how, params double[] away)
        {
            var copy = new Instance(700 + number, 1008, 1, "test", new(5, 0, 0, 0, 0));
            for (int i = 0; i < away.Length; i++) places[number * 10 + i] = new Place(1008, away[i], 0, 0, 0) { Copy = copy };
            int scene = places[number * 10].Scene;
            var boss = fight.Add(new(324, 890_000 + number, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = 1 }, 1008, scene);
            boss.Run = new(how, Environment.TickCount64);
            for (int i = 0; i < away.Length; i++) { boss.Attackers.Add(number * 10 + i); boss.Threat[number * 10 + i] = 100 - i; }
            return (boss, scene);
        }
        // Forty times as fast, and only what matters here
        Choreography.Plan Fast(Func<Choreography.Step, bool> which) => plan with { Phases = [.. plan.Phases.Select(p => p with { UntilSeconds = p.UntilSeconds is null ? null : 60, Steps = [.. p.Steps.Where(which).Select(s => s with { At = s.At / 40, Every = s.Every > 0 ? Math.Max(1, s.Every / 40) : 0 })] })] };
        var (boss, scene) = Begin(1, Fast(s => s.Skill is 0 or 4001032) with { Rises = Reach }, 200, 300);
        var (call, there) = Begin(2, Fast(s => s.Spawn == 0 && s.Skill == 0) with { Phases = [plan.Phases[1] with { UntilSeconds = 60, Steps = [.. plan.Phases[1].Steps.Select(s => s with { At = Math.Min(s.At, 0.5), Every = 0 })] }] }, 260, 5000);
        var (shy, _) = Begin(3, Fast(s => false), 1800);
        // A skill of the second boss of 1010 leaves balls beside him. Their program looks for somebody and they jump there.
        places[40] = new Place(1010, 1500, 0, 0, 0) { Copy = new Instance(740, 1010, 2, "test", new(5, 0, 0, 0, 0)) };
        var caller = fight.Add(new(5278, 890_004, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = 2 }, 1010, places[40].Scene);
        caller.Run = new(Choreography.Read("{\"boss\":5278,\"name\":\"Balls\",\"names\":[\"yinxieshizhe\"],\"stays\":true,\"phases\":[{\"name\":\"A\",\"waits\":true,\"steps\":[{\"at\":0.5,\"skill\":4104012}]}]}"), Environment.TickCount64);
        caller.Attackers.Add(40); caller.Threat[40] = 100;
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        async Task<bool> Until(Func<bool> so, int ms = 15000)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) // counted, not timed: while the computer is busy the fight waits as well
            {
                foreach (long pid in places.Keys) fight.LifeForTest(pid, 1); // the ghosts are as strong as ever
                if (i++ > ms / 20) return false;
            }
            return true;
        }
        int Called(int tid, int where) => came.Count(h => h.Scene == where && h.Npc.Tid == tid);

        Expect(await Until(() => fight.HasBuffForTest(boss.Npc.Uid, Locked)) && boss.MostShell > 0, "Seelen: solange ihre Geister leben, hält ihre Hülle");
        fight.DentForTest(boss, 1e9);
        Expect(!boss.ShellBroken && boss.Shell > 0, "Seelen: und kein Schlag nutzt sie ab");
        string first = boss.Run!.Phase.Name;
        for (int n = 1; n <= 3; n++)
        {
            Expect(await Until(() => Called(Ghost, scene) == n) && boss.Run.Phase.Name == first, $"Seelen: Geist {n} kommt");
            fight.Finish(scene, e => e.Npc.Tid == Ghost, 10);
        }
        Expect(await Until(() => boss.Run.Phase.Name != first) && Called(Ghost, scene) == 3 && Called(Vampire, scene) is 2 or 3, "Seelen: nach dem dritten beginnt der nächste Teil");
        Expect(await Until(() => boss.Hp / boss.MaxHp is < 0.76 and > 0.7) && fight.HasBuffForTest(boss.Npc.Uid, Bare) && !fight.HasBuffForTest(boss.Npc.Uid, Locked), $"Seelen: der Ruf kostet sie ein Viertel und ihren Schutz ({boss.Hp / boss.MaxHp:P0})");
        Expect(await Until(() => casts.Any(c => c.Who == boss.Npc.Uid && c.Skill == 4001032)) && await Until(() => Called(Soul, scene) >= 3), "Seelen: während sie eine Minute lang ruft, kommen die Seelen schon");
        fight.DentForTest(boss, 1e9);
        Expect(boss.ShellBroken && await Until(() => boss.Run.Phase.Name == plan.Phases[2].Name) && !boss.ShellBroken && await Until(() => !fight.HasBuffForTest(boss.Npc.Uid, Bare)), "Seelen: zerbricht ihre Hülle, steht sie danach wieder auf und es geht von vorn los");
        Expect(await Until(() => casts.Any(c => c.Who == boss.Npc.Uid && c.Skill == Reach)), "Seelen: und wer sich dafür etwas vorgenommen hat, tut es gleich danach");
        boss.Run.Enter(plan.Phases.Length - 1, Environment.TickCount64);
        Expect(await Until(() => fight.HasBuffForTest(boss.Npc.Uid, Anger)), "Seelen: am Ende rast sie");

        // On their way: one meets a player, the others reach her
        Expect(await Until(() => Called(Soul, there) == 3), "Seelen: sie kommen vom Rand");
        var souls = came.Where(h => h.Scene == there && h.Npc.Tid == Soul).ToArray();
        Expect(souls.All(h => h.Airy && Math.Sqrt(h.Home.X * h.Home.X + h.Home.Y * h.Home.Y) is > 2000 and < 2400), "Seelen: niemand kann sie treffen");
        Expect(await Until(() => souls.All(h => Math.Sqrt(h.Npc.X * h.Npc.X + h.Npc.Y * h.Npc.Y) < 2150), 6000), "Seelen: sie gehen auf sie zu");
        fight.DentForTest(call, call.MostShell / 2);
        double half = call.Shell;
        foreach (var h in souls) (h.Npc, h.Goal) = (h.Npc with { X = 0, Y = h == souls[0] ? 340 : -600 }, null);
        places[20] = places[20] with { X = 0, Y = 400 }; // in the way of the first
        Expect(await Until(() => casts.Any(c => c.Who == souls[0].Npc.Uid && c.Skill == 4001033)), "Seelen: wer einer im Weg steht, bringt sie zum Platzen");
        Expect(await Until(() => call.Shell > half * 1.1, 8000) && casts.All(c => c.Who != souls[1].Npc.Uid && c.Who != souls[2].Npc.Uid), $"Seelen: die anderen flicken ihre Hülle ({half:0} → {call.Shell:0} von {call.MostShell:0})");
        Expect(await Until(() => casts.Any(c => c.Who == shy.Npc.Uid && c.Skill == Reach)), "Seelen: wer zu weit weg bleibt, den holt der Blitz");
        Expect(await Until(() => fight.HasBuffForTest(40, 4104045)), "Seelen: eine Kugel, die ein Angriff hinlegt, springt zu jemandem");
        end.Cancel();
        await running.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);
    }
}
