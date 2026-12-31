using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Companions of version 2.1: no skills any more, and the pearl that gives what they gave. Over the connection, with a new login and a save from before the pearl.</summary>
static partial class SelfTest
{
    static async Task<bool> PearlPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            Directory.CreateDirectory(dir);
            PearlRules();
            await PearlPlayed(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Begleiter bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Begleiter FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void PearlRules()
    {
        int[] classes = [.. Enumerable.Range(0, 16).Where(v => Combat.IsClass(v))];
        Expect(classes.Length > 0 && classes.All(v => Collectibles.State.From(Wallet.From(new()), null, v).Fits(Collectibles.Pearl)), $"Companion pearl: fits every class ({string.Join(' ', classes)})");
        var without = classes.Where(v => !Collectibles.PearlQuests.Any(q => Quests.All.TryGetValue(q, out var x) && new Quests.State(v) { Level = Levels.Last }.ForMe(x))).ToArray();
        Expect(without.SequenceEqual([10]), "Companion pearl: every class but the Fox Mage has a quest for it" + string.Concat(without.Select(v => $", not {v}")));
        bool ByLevel(int vocation, int level) { var bag = Bag.From(null, vocation); bag.SetLevel(level); return Collectibles.Earned(new Quests.State(vocation), bag, false).Contains(Collectibles.Pearl); }
        Expect(!ByLevel(10, Collectibles.PearlLevel - 1) && ByLevel(10, Collectibles.PearlLevel) && !ByLevel(1, Levels.Last), "Companion pearl: she gets it by her level, the others do not");
        foreach (int q in Collectibles.PearlQuests)
        {
            var s = new Quests.State(1);
            Expect(!Collectibles.Earned(s, Bag.From(null, 1), true).Contains(Collectibles.Pearl), "Companion pearl: not without the quest");
            s.Done.Add(q);
            Expect(Collectibles.Earned(s, Bag.From(null, 1), false).Contains(Collectibles.Pearl), $"Companion pearl: comes with quest {q}");
        }
    }

    static async Task PearlPlayed(string dir, Accounts accounts, CancellationToken all)
    {
        const string Account = "Perle";
        const int Meal = 1 << 24 | 1796; // ordinary herb
        accounts.SetPassword(Account, "ein gutes Wort", true);

        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<(List<object?[]> Said, List<byte[]> Frames)> Until(Peer p)
        {
            var (said, frames) = (new List<object?[]>(), new List<byte[]>());
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else if (p.LastType == World.SyncUpdate) frames.Add(f);
            }
        }
        static async Task<(List<object?[]> Said, List<byte[]> Frames)> Do(Peer p, params object?[] m) { await p.Send(0xFF, Pickle.Pack(m)); return await Until(p); }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static bool Listed(List<object?[]> said) => ((LuaTable)said.Single(m => m[0] is 587L)[1]!).Array.OfType<LuaTable>().Any(r => Equals(r.Array[0], (long)Collectibles.Pearl));

        // One server after the other on the same data, as after a restart
        async Task Play(long pid, Func<Game, Connection, Peer, long, List<object?[]>, Task> then)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            _ = game.RunWorld(stop.Token);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find(Account)!, IPAddress.Loopback), Account, all);
            p.WithMall = true; // hears the list of collections too
            using (tcp)
            {
                if (pid == 0)
                {
                    await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", "Perle").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1)));
                    pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
                }
                await p.Send(0xFF, Pickle.Pack(10, pid));
                await Get(p, 772);
                await p.Send(World.ClientEnter, new byte[21]);
                var (arrived, _) = await Until(p);
                await then(game, game.PlayerForTest(pid)!, p, pid, arrived);
            }
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
        }
        static int EnergyOf(Connection c) => Pets.EnergyIn(c.Selected![IStorage.PreferenceKey] as LuaTable);
        // How fast somebody is with a buff that ends again
        static double With(Game game, long pid, int buff)
        {
            Expect(game.FightForTest.Endow(pid, buff), $"Companion pearl: buff {buff} begins");
            double pace = game.FightForTest.PaceOf(pid);
            game.FightForTest.Strip(pid, buff);
            return pace;
        }
        static bool Near(double a, double b) => Math.Abs(a - b) < 0.0001;

        long me = 0;
        int energy = 0;
        double sprint = 0, travel = 0;
        await Play(0, async (game, c, p, pid, arrived) =>
        {
            me = pid;
            Expect(!Listed(arrived), "Companion pearl: a new character does not have it");
            await Do(p, 115, 0, $"!item {Meal} 5");
            Expect((await Do(p, Pets.Feed, Meal, 3, false)).Said.Any(m => m is [(long)Pets.Fed, Pets.Done]) && c.Items!.Count(Meal) == 2, "Companion: eats");
            energy = EnergyOf(c);
            Expect(energy > 0 && !(await Do(p, Pets.Feed, 999_999_999, 1, true)).Said.Any(m => Equals(m[0], (long)Pets.Fed)) && EnergyOf(c) == energy, "Companion: does not eat what is no food");
            Expect((await Do(p, Pets.Change, new LuaTable((long)Pets.First))).Said.Any(m => m is [(long)Pets.Changed, Pets.Done]), "Companion: a look");

            // Skills are gone in this version. No answer of success, nothing used up, whatever the message holds
            foreach (var m in new object?[][] { [Pets.Raise, 9], [Pets.Raise, 1], [Pets.Raise], [Pets.Raise, "x"], [Pets.Raise, long.MaxValue], [Pets.Apply, 9, true], [Pets.Apply, 0, false], [Pets.Apply] })
            {
                var (said, _) = await Do(p, m);
                Expect(Hears(said, "no skills") && !said.Any(x => x[0] is 110L or 273L or 442L) && EnergyOf(c) == energy, $"Companion: message {m[0]} is refused and costs nothing");
            }

            (sprint, travel) = (With(game, pid, Combat.SprintBuff), With(game, pid, Mounts.Navigation));
            double drops = game.DropsFor(c);
            Expect(sprint > 1 && travel == 1, "Companion pearl: the usual speed without it");
            await game.EndForTest(c, 1123, all);
            Expect((await Until(p)).Said.Any(m => m is [277L, (long)Collectibles.Pearl, LuaTable r, 0L] && r["clv"] is 1L), "Companion pearl: the quest gives it (277)");
            Expect(Near(With(game, pid, Combat.SprintBuff), sprint + 0.05) && Near(With(game, pid, Mounts.Navigation), travel + 0.05) && game.FightForTest.PaceOf(pid) == 1, "Companion pearl: faster while sprinting and travelling, not otherwise");
            Expect(Near(game.DropsFor(c), drops + Config.Now.Rates.Drops * 0.05), "Companion pearl: more fortune");
            Expect(Hears((await Do(p, 85, Collectibles.Pearl)).Said, "works by itself"), "Companion pearl: nothing to use");
            Expect(!(await Do(p, 115, 0, $"!collection {Collectibles.Pearl}")).Said.Any(m => m[0] is 277L) && Near(With(game, pid, Combat.SprintBuff), sprint + 0.05), "Companion pearl: only once");
        });
        await Play(me, (game, c, p, pid, arrived) =>
        {
            Expect(Listed(arrived) && EnergyOf(c) == energy && Pets.Shown(c.Selected![IStorage.PreferenceKey] as LuaTable)[0] == Pets.First, "Companion pearl: there after a new login, with energy and look");
            Expect(Near(With(game, pid, Combat.SprintBuff), sprint + 0.05), "Companion pearl: still works");
            return Task.CompletedTask;
        });
        // A save from before the pearl: the quest is done, the collections know nothing of it
        using (var db = new Database(dir)) { db.Save(me, IStorage.CollectionKey, new LuaTable()); Expect(db.Flush(TimeSpan.FromSeconds(5)), "Companion pearl: older save written"); }
        await Play(me, (game, c, p, pid, arrived) =>
        {
            Expect(Listed(arrived) && EnergyOf(c) == energy && Pets.Shown(c.Selected![IStorage.PreferenceKey] as LuaTable)[0] == Pets.First, "Companion pearl: an older save gets it on arrival and keeps energy and look");
            Expect(Near(With(game, pid, Combat.SprintBuff), sprint + 0.05) && Near(With(game, pid, Mounts.Navigation), travel + 0.05), "Companion pearl: works at once there too");
            return Task.CompletedTask;
        });
    }
}
