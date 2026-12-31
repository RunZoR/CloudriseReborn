using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>
/// Two long parts that only run when somebody asks for them. "rundgang" lets a player walk through every dungeon on every difficulty and defeat all that stands there. "kaempfe" lets five
/// players who never fall fight every boss with his programs and his file until he is down. Both take maps behind a colon: --selftest rundgang:1003,1028
/// They tell whether something hangs, not whether it is like the original or too hard.
/// </summary>
static partial class SelfTest
{
    static int[] MapsOf(string part) => part.Split(':') is [_, var maps] ? [.. maps.Split(',').Select(int.Parse)] : [];

    static (int Map, int Mode)[] RoundsOf(int[] maps) =>
        [.. Dungeons.All.Where(d => maps.Length == 0 || maps.Contains(d.Key)).OrderBy(d => d.Key).SelectMany(d => d.Value.Modes.Keys.Order().Select(m => (d.Key, m)))];

    static string? RootOfBosses()
    {
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null; up = up.Parent) if (Directory.Exists(Path.Combine(up.FullName, "bosses"))) return up.FullName;
        return null;
    }

    /// <summary>One line for each round. False if one of them has not come to its end.</summary>
    static async Task<bool> Rounds<T>(string part, T[] jobs, int many, Func<T, int, Task<(bool Ok, string What)>> run)
    {
        using var gate = new SemaphoreSlim(many);
        int bad = 0;
        await Task.WhenAll(jobs.Select(async (job, n) =>
        {
            await gate.WaitAsync();
            var (ok, what) = (false, $"{job}");
            try { (ok, what) = await run(job, n); }
            catch (Exception e) { what += $": {e.GetType().Name} {e.Message}"; }
            finally { gate.Release(); }
            if (!ok) Interlocked.Increment(ref bad);
            Console.WriteLine((ok ? "ok   " : "FEHL ") + part + ": " + what);
        }));
        Console.WriteLine(bad == 0 ? $"Teil {part} bestanden, {jobs.Length}" : $"Teil {part} FEHLGESCHLAGEN: {bad} von {jobs.Length}");
        return bad == 0;
    }

    /// <summary>All ordinary enemies, then the bosses in their order, then the secret one. In the end there are 100 percent, a chest and the ways out.</summary>
    static async Task<bool> EveryDungeon(string part)
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        if (RootOfBosses() is { } root) Choreography.Open(Path.Combine(root, "data"));
        using var stop = new CancellationTokenSource();
        var all = stop.Token;
        var accounts = new Accounts(dir);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        _ = Program.Serve(listener, game, all);
        _ = game.RunWorld(all);
        var at = (IPEndPoint)listener.LocalEndpoint;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task Hear(Peer p, HashSet<long> seen)
        {
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (await p.Next() is var f && p.LastType != World.TimeSync)
                if (p.LastType == 0) { if (Pickle.Unpack(f) is [289L, ..]) await Say(p, 303, true); } // skips every cutscene
                else if (p.LastType == World.SyncEnter && f.Length >= 8) seen.Add(BinaryPrimitives.ReadInt64LittleEndian(f));
        }
        static async Task<long> Arrive(Peer p, HashSet<long> seen)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            await Hear(p, seen);
            return (long)((LuaTable)m[2]!)["scene_tid"]!;
        }
        static Task Go(Peer p, double x, double y, double z) => Say(p, 97, new LuaTable().Set("x", x).Set("y", y).Set("z", z));

        try
        {
            return await Rounds("Rundgang", RoundsOf(MapsOf(part)), 6, async (job, n) =>
            {
                string name = $"Rund{n}";
                accounts.SetPassword(name, "ein gutes Wort", true);
                var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
                using var closing = tcp;
                var seen = new HashSet<long>();
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                long pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
                await Say(p, 10, pid);
                await Arrive(p, seen);
                await Say(p, 115, 0, "!level 73");
                await Say(p, 115, 0, $"!dungeon {job.Map} {job.Mode}");
                if (await Arrive(p, seen) != job.Map || game.PlayerForTest(pid)?.Place.Copy is not { Progress: { } progress } copy) return (false, $"{job.Map} auf {job.Mode}: nicht hineingekommen");

                var fight = game.FightForTest;
                Enemy[] Standing() => [.. fight.On(copy.Uid).Where(e => !e.Dead && !e.Airy && e.CalledBy == 0)];
                if (Barriers.Of(job.Map, job.Mode) is { } gate) // a gate whose switches take two seconds each
                    foreach (var (i, s) in gate.Switches.Index())
                    {
                        await Go(p, s[0] + 100, s[1], s[2]);
                        await Hear(p, seen);
                        foreach (var e in Standing().Where(e => !e.Npc.Boss && Math.Abs(e.Npc.X - s[0]) + Math.Abs(e.Npc.Y - s[1]) < 2500)) fight.Slay(e.Npc.Uid, pid);
                        await Say(p, 11, Barriers.Piece(job.Map, gate, i + 1).Uid);
                        await Task.Delay(2600, all);
                    }
                int[] order = [.. progress.Stops.SelectMany(s => s.Bosses).Select(b => b.Tid)];
                int[] due = [.. order, .. Dungeons.All[job.Map].Finale(job.Mode)?.Bosses.Where(b => b.Difficulties.Contains(job.Mode)).Select(b => b.Tid) ?? []];
                var fallen = new List<int>();
                int ordinary = 0;
                bool Out() => seen.Any(uid => Dungeons.LeadsOut(job.Map, uid, job.Mode));
                bool Chest() => Dungeons.IsRaid(job.Map) || seen.Any(uid => uid is > 4_500_000 and < 5_000_000);
                for (long last = Environment.TickCount64; Environment.TickCount64 - last < 20_000 && !(due.All(fallen.Contains) && Out() && Chest()); await Hear(p, seen))
                {
                    var here = Standing();
                    Enemy[] next = [.. here.Where(e => !e.Npc.Boss).Take(4)];
                    if (next.Length == 0) next = [.. here.OrderBy(e => Array.IndexOf(order, e.Npc.Tid) is >= 0 and var i ? i : 99).Take(1)];
                    foreach (var e in next)
                    {
                        await Go(p, e.Npc.X - 150, e.Npc.Y, e.Npc.Z);
                        if (e.Npc.Boss) await Hear(p, seen);
                        fight.Slay(e.Npc.Uid, pid);
                        if (e.Npc.Boss) fallen.Add(e.Npc.Tid); else ordinary++;
                        last = Environment.TickCount64;
                    }
                    await Task.Delay(next.Length > 0 ? 40 : 250, all);
                }
                int[] missing = [.. due.Where(b => !fallen.Contains(b))];
                return (missing.Length == 0 && progress.Percent == 100 && Out() && Chest(), $"{job.Map} auf {job.Mode}: {progress.Percent} %, {ordinary} Gegner, Bosse {string.Join(' ', fallen)}"
                    + (missing.Length > 0 ? $", es fehlen {string.Join(' ', missing)}" : "") + (Out() ? "" : ", kein Weg hinaus") + (Chest() ? "" : ", keine Truhe"));
            });
        }
        finally
        {
            stop.Cancel();
            Choreography.Open(Path.Combine(Path.GetTempPath(), "none"));
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    /// <summary>Every boss on every difficulty. The five stay close, hit without a pause for two and a half minutes' worth of his health, and clear away what he calls.</summary>
    static async Task<bool> EveryFight(string part)
    {
        if (Library.Open() is not { } library || RootOfBosses() is not { } root) { Console.WriteLine("Teil Kämpfe übersprungen: die Programme des Clients oder die Bossdateien fehlen"); return true; }
        Choreography.Open(Path.Combine(root, "data"));
        const double Seconds = 150, Most = 420; // of blows that get through, and of the whole fight
        var jobs = RoundsOf(MapsOf(part)).SelectMany(r => Dungeons.All[r.Map].Stops.SelectMany(s => s.Bosses).Concat(Dungeons.All[r.Map].Hidden?.Bosses ?? [])
            .Where(b => b.Difficulties.Contains(r.Mode) && Choreography.Of(b.Tid, r.Mode) is not null).Select(b => (r.Map, r.Mode, Boss: b))).ToArray();
        try
        {
            return await Rounds("Kampf", jobs, Environment.ProcessorCount * 8, async (job, n) =>
            {
                var (map, mode, chosen) = job;
                var plan = Choreography.Of(chosen.Tid, mode)!;
                var dungeon = Dungeons.All[map];
                var npc = Dungeons.Spawn(dungeon.Modes[mode], mode, chosen, dungeon.Raid) with { Power = 0.02 };
                var copy = new Instance(2000 + n, map, mode, "test", new(5, 0, 0, 0, 0));
                long[] players = [1, 2, 3, 4, 5];
                var places = new ConcurrentDictionary<long, Place>(players.Select(p => KeyValuePair.Create(p, new Place(map, npc.X + 250 * p, npc.Y, npc.Z, 0) { Copy = copy })));
                var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, pid => places.GetValueOrDefault(pid), (_, _, _) => { }, _ => new Stats(1, Levels.Last, []), _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => players);
                fight.UsePrograms(true, library, enemies: true);
                var boss = fight.Add(npc, map, places[1].Scene);
                foreach (long p in players) { boss.Threat[p] = 100 - p; fight.Provoke(boss, p); }
                using var end = new CancellationTokenSource();
                var runs = fight.Run(end.Token);
                long start = Environment.TickCount64;
                string how = "";
                for (int tick = 0; !boss.Dead && Environment.TickCount64 - start < Most * 1000; tick++)
                {
                    await Task.Delay(100, CancellationToken.None);
                    foreach (long p in players)
                    {
                        fight.LifeForTest(p, 1);
                        if (tick % 15 != 0) continue;
                        double way = p == 1 ? 250 : p < 4 ? 350 : 1000, turn = (boss.Npc.Face + (p - 1) * 73) * Math.PI / 180;
                        places[p] = places[p] with { X = boss.Npc.X + Math.Cos(turn) * way, Y = boss.Npc.Y + Math.Sin(turn) * way, Z = boss.Npc.Z };
                    }
                    if (tick % 5 != 0) continue;
                    if (boss.Attackers.Count == 0) foreach (long p in players) fight.Provoke(boss, p);
                    how = fight.StruckForTest(2 + tick % 4, boss, 0.5 / Seconds);
                    // what he has called falls within ten seconds, but of the signs that carry a blessing (swaps) only the right ones
                    foreach (var h in fight.On(copy.Uid).Where(h => h != boss && !h.Airy && (!plan.Swaps.TryGetValue(h.Npc.Tid, out int blessing) || fight.HasBuffForTest(boss.Npc.Uid, blessing)))) fight.StruckForTest(3, h, 0.05);
                }
                end.Cancel();
                await runs.ContinueWith(_ => { }, CancellationToken.None);
                return (boss.Dead, $"{map} auf {mode}, {plan.Name} ({chosen.Tid}): " + (boss.Dead ? $"besiegt nach {(Environment.TickCount64 - start) / 1000} s" : $"steht noch mit {boss.Hp / boss.MaxHp:P0} in \"{boss.Run?.Phase.Name}\" ({how})"));
            });
        }
        finally { Choreography.Open(Path.Combine(Path.GetTempPath(), "none")); }
    }
}
