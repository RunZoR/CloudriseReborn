using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>
    /// The Heart Demon takes the souls of the group (4003570) and lets each of them fight for himself (4003571), with the programs of the client: fragments give the soul its strength, at a hundred
    /// it finds back into the body that lies somewhere else. In the other game a claw rushes through each player, and Baizu costs all of his health whoever has no shield.
    /// </summary>
    static async Task Stolen()
    {
        const int Thief = 14185, Stolen = 4109368, Strength = 4109371, Waits = 4109378, Fragment = 40011306, Body = 14490, Claw = 14230, Baizu = 14231, Shield = 4109357, Player = 1;
        if (Library.Open() is not { } library || library.Row("buff", Stolen) is null || library.Row("projectile", Fragment) is null) return; // a server without the programs
        string? folder = null;
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null && folder is null; up = up.Parent)
            if (Directory.Exists(Path.Combine(up.FullName, "bosses")) && Directory.GetFiles(Path.Combine(up.FullName, "bosses"), "1057-14230-*.json").Length > 0) folder = up.FullName;
        if (folder is null) return;
        Choreography.Open(Path.Combine(folder, "data"));
        using var halt = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        var stop = halt.Token;
        var place = new Place(1057, 10300, 7814, 1260, 0) { Copy = new Instance(772, 1057, 4, "test", new(5, 0, 0, 0, 0)) };
        var stats = new Stats(1, Levels.Last, []);
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => pid == Player ? place : null, (_, _, _) => { }, _ => stats, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [Player])
            { LooksOf = pid => new LuaTable().Set("of", pid) };
        fight.UsePrograms(true, library, enemies: true);
        fight.Know(Player, new("Anna", 3, 1, Levels.Last, 1, new Dictionary<long, int>(), new(), new Dictionary<(int, bool), int>()));
        var came = new ConcurrentQueue<Enemy>();
        fight.Returned += came.Enqueue;
        var boss = fight.Add(new(Thief, 895_021, 9978, 7814, 1260, 0, []) { Boss = true, Size = 1000, Power = 0.0001, Mode = 4 }, 1057, place.Scene);
        boss.Run = new(Choreography.Read("""
            { "boss": 14185, "name": "x", "names": ["boss_7"], "phases": [
              { "name": "A", "untilWithout": 4109378, "waits": true, "steps": [ { "at": 0.1, "skill": 4003570 } ] },
              { "name": "B", "waits": true, "steps": [ { "at": 6, "skill": 4003571 } ] } ] }
            """), Environment.TickCount64);
        boss.Threat[Player] = 100;
        fight.Provoke(boss, Player);
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        async Task<bool> Until(Func<bool> so, int ms, Action? meanwhile = null)
        {
            for (int i = 0; !so(); await Task.Delay(20, stop)) { meanwhile?.Invoke(); if (i++ > ms / 20) return false; } // counted, not timed: while the computer is busy the fight waits as well
            return true;
        }
        void Go(double x, double y) => place = place with { X = x, Y = y };

        // ---- The souls ----
        Expect(await Until(() => fight.HasBuffForTest(Player, Stolen), 6000) && fight.LifeOfTest(Player) * stats.Health < 1.5, "Seelen: der Herzdämon nimmt die Seele und lässt ihr einen Punkt Leben");
        // The program chooses one of about twenty places, the nearest is 1417 away.
        Expect(await Until(() => came.FirstOrDefault(h => h.Npc.Tid == Body)?.Seen.ContainsKey(Visible.AsPlayer) == true, 2000) && came.First(h => h.Npc.Tid == Body) is var body && Way(body, 9978, 7814) > 1400
            && body.Seen.GetValueOrDefault(Visible.AsPlayer) is LuaTable looks && Equals(looks["of"], (long)Player), "Seelen: sein Körper liegt am Rand und sieht aus wie er");
        var lies = came.First(h => h.Npc.Tid == Body);
        var visited = new HashSet<(double, double)>(); long next = 0;
        bool full = await Until(() => fight.StacksForTest(Player, Strength) >= 100, 14_000, () =>
        {
            if (Environment.TickCount64 < next) return;
            foreach (var piece in fight.ShotsForTest(boss.Npc.Uid, Fragment)) if (visited.Add((Math.Round(piece.X), Math.Round(piece.Y)))) { Go(piece.X, piece.Y); next = Environment.TickCount64 + 450; return; }
        });
        Expect(full && fight.LifeOfTest(Player) > 0.3, $"Seelen: zehn Bruchstücke geben ihr die Kraft und etwas Leben (Kraft {fight.StacksForTest(Player, Strength)}, Leben {fight.LifeOfTest(Player):0.00})");
        Go(lies.Npc.X + 100, lies.Npc.Y);
        Expect(await Until(() => !fight.HasBuffForTest(Player, Stolen), 6000), "Seelen: am Körper findet sie wieder hinein");
        Expect(await Until(() => !fight.HasBuffForTest(boss.Npc.Uid, Waits) && boss.Run!.Phase.Name == "B", 6000), "Seelen: sind alle zurück, geht der Kampf weiter");

        // ---- Claw and shield ----
        Go(10300, 7814);
        Expect(await Until(() => came.Any(h => h.Npc.Tid == Claw) && came.Any(h => h.Npc.Tid == Baizu), 16_000) && came.First(h => h.Npc.Tid == Claw).Locked == Player, "Klauen: jeder bekommt seine eigene, dazu kommt ein Baizu");
        Expect(await Until(() => fight.HasBuffForTest(Player, 4109333), 6000), "Klauen: die Leiste zum Abwehren passt zum Körper");
        fight.LifeForTest(Player, 1);
        var claw = came.First(h => h.Npc.Tid == Claw);
        Go(claw.Npc.X + 600, claw.Npc.Y);
        bool hit = false; double least = 1, far = 0;
        await Until(() => false, 11_000, () =>
        {
            // The shield is up all the time.
            fight.Bestow(Player, Player, Shield);
            double life = fight.LifeOfTest(Player);
            hit |= life < 1;
            far = Math.Max(far, Way(claw, 10300, 7814));
            least = Math.Min(least, life);
            fight.LifeForTest(Player, 1);
        });
        Expect(hit && far > 2000 && least > 0.9, $"Klauen: seine rast durch ihn hindurch, und hinter dem Schild nimmt der Baizu niemandem alles (weit {far:0}, übrig {least:0.00})");
        end.Cancel();
        await running.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, CancellationToken.None);

        static double Way(Enemy e, double x, double y) => Math.Sqrt((e.Npc.X - x) * (e.Npc.X - x) + (e.Npc.Y - y) * (e.Npc.Y - y));
    }
}
