using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>
/// Plays every biography from its first quest to its last over the connection, the way a client does: talks to each person, uses each thing, goes to each place and fights each enemy.
/// What cannot be done stops the test and is named.
/// </summary>
static partial class SelfTest
{
    sealed class Played
    {
        public int Quests, Talks, Things, Places, Foes, Struck, Dungeon;
        public readonly HashSet<string> Films = [];
        public readonly List<string> Faults = [], Silent = [];
        public readonly HashSet<int> Told = [];
    }

    static async Task<bool> StoryPart()
    {
        const int Players = 8;
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            _ = game.RunWorld(stop.Token);
            var rules = Config.Now.Enemies;
            Expect(Quests.Enemies[17].First(n => n.Tid == 5235).Size == rules.Boss && Quests.Enemies[3].First(n => n.Tid == 10681).Size == rules.Elite && Quests.Enemies[2].First(n => n.Tid == 1438).Size == 1
                && Dungeons.Wanted(Quests.Enemies[1028].First(n => n.Tid == 5665), 1).Size == 1, "Bosse und Elite außerhalb der Dungeons haben mehr Leben");
            for (int n = 0; n < Players; n++) accounts.SetPassword("Reader" + n, "ein gutes Wort", true);
            // Each player is of one class and takes what is left for it. Those for a few classes only go first
            int[] classes = [.. Enumerable.Range(0, 10).Where(v => Combat.IsClass(v))];
            var open = Biographies.List.OrderBy(b => classes.Count(v => (b.Value.Vocations & 1 << v) != 0)).ThenByDescending(b => b.Value.Playable.Length).Select(b => b.Key).ToList();
            var all = new Played();
            async Task Player(int n)
            {
                while (true)
                {
                    int vocation;
                    var mine = new List<int>();
                    lock (open)
                    {
                        if (open.Count == 0) return;
                        vocation = classes.OrderBy(v => (v + n) % classes.Length).First(v => (Biographies.List[open[0]].Vocations & 1 << v) != 0);
                        foreach (int id in open.Where(id => (Biographies.List[id].Vocations & 1 << vocation) != 0).Take(4).ToArray()) { mine.Add(id); open.Remove(id); }
                    }
                    await Reads(game, (IPEndPoint)listener.LocalEndpoint, accounts, "Reader" + n, vocation, mine, all, stop.Token);
                }
            }
            await Task.WhenAll(Enumerable.Range(0, Players).Select(Player));
            foreach (var fault in all.Faults.Order()) Console.WriteLine("     " + fault);
            Console.WriteLine($"     {all.Quests} Aufgaben gespielt: {all.Talks} Gespräche, {all.Things} Personen oder Dinge als Ziel, {all.Places} Orte, {all.Foes} Kämpfe ({all.Struck} Gegner schlagen zurück), davon {all.Dungeon} Schritte in Dungeons, {all.Films.Count} Szenen");
            var unseen = Story.All.Where(x => x.Quests.Any(q => Biographies.Of(q) != 0) && !new[] { x.Male, x.Female, x.Small }.Any(all.Films.Contains)).ToArray();
            foreach (var x in unseen)
                Console.WriteLine($"     Szene {x.Male} fehlt: {string.Join(", ", x.Quests.Select(q => $"{q} (Biografie {Biographies.Of(q)}, {Quests.All[q].AcceptNpc}@{Quests.All[q].Map} bis {Quests.All[q].SubmitNpc}@{Quests.All[q].SubmitMap}, Ziele {string.Join("+", Quests.All[q].Goals.Select(g => g.Kind + "@" + g.Map))})"))}, Karten {string.Join("/", x.Maps)}, Ort {x.Place is not null}, Klassen {x.Vocations}");
            if (all.Silent.Count > 0) Console.WriteLine($"     ohne Text im Client: {string.Join(", ", all.Silent.Distinct().Order())}");
            Expect(all.Faults.Count == 0 && all.Told.Count == Biographies.List.Count, $"Biografien: {all.Told.Count} von {Biographies.List.Count} über die Verbindung zu Ende gespielt");
            Expect(all.Struck == all.Foes, "Biografien: jeder Gegner nimmt Schaden und wehrt sich");
            Expect(unseen.Length == 0, "Biografien: jede ihrer Szenen spielt");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            Console.WriteLine("Teil Geschichten bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Geschichten FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static async Task Reads(Game game, IPEndPoint at, Accounts accounts, string account, int vocation, List<int> stories, Played all, CancellationToken stop)
    {
        var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(account)!, IPAddress.Loopback), account, stop);
        using var closing = tcp;
        var said = new List<object?[]>();
        var struck = new HashSet<object?>(); // the enemies that have hit this player
        Task Say(params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        long pid = 0;
        bool calm = true;
        async Task Sync() // everything the server has sent so far. Another map is entered at once
        {
            for (bool more = true; more;)
            {
                more = false;
                await p.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var f = await p.Next();
                    if (p.LastType == World.TimeSync) break;
                    if (p.LastType == World.ScriptFrame && Pickle.Unpack(f) is [348L, var from, var whom, ..] && Equals(whom, pid)) struck.Add(from);
                    if (p.LastType != 0 || Pickle.Unpack(f) is not { Length: > 0 } m) continue;
                    said.Add(m);
                    if (m[0] is (long)World.CutsceneStart) await p.Send(0xFF, Pickle.Pack(World.CutsceneEnded, true)); // a lift
                    if (m[0] is 772L) { await p.Send(World.ClientEnter, new byte[21]); more = true; }
                }
            }
        }
        async Task<bool> Until(Func<bool> done, Func<Task>? again = null, int patience = 8000)
        {
            for (long end = Environment.TickCount64 + patience; ; await Task.Delay(15, stop))
            {
                if (calm) game.FightForTest.Appease(pid); // others attack on the way, and nothing goes on during a fight
                await Sync();
                if (done()) return true;
                if (Environment.TickCount64 > end) return false;
                if (again is not null) await again();
            }
        }

        string name = account + (char)('A' + vocation) + stories[0];
        await Say(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", vocation).Set("prop_base_skeleton", 1));
        await Until(() => said.Any(m => m[0] is 628L));
        pid = (long)((LuaTable)said.First(m => m[0] is 628L)[1]!)["pid"]!;
        await Say(10, pid);
        await Until(() => game.PlayerForTest(pid) is { InWorld: true });
        var c = game.PlayerForTest(pid)!;
        await Say(115, 0, "!level 73");
        await Until(() => c.Quests!.Level == Levels.Last);
        var s = c.Quests!;
        s.Done.UnionWith(Quests.All.Keys.Where(q => Biographies.Of(q) == 0));
        s.Active.Clear();
        foreach (var x in Story.All) if (!x.Quests.Any(q => Biographies.Of(q) != 0)) s.Seen.Add(x.Id);
        foreach (int id in Biographies.List.Keys.Except(stories)) s.Told[id] = 1;

        async Task<bool> Go(Place to)
        {
            if (c.Place.Map != to.Map || !c.InWorld)
            {
                if (Dungeons.All.TryGetValue(to.Map, out var d)) await Say(115, 0, $"!dungeon {to.Map} {d.Modes.Keys.Min()}");
                else if (Biographies.IsHidden(to.Map)) // the server has to bring the player there
                {
                    if (!await Until(() => c.InWorld && c.Place.Map == to.Map, Look)) return false;
                }
                else await game.GoForTest(c, to, stop);
                if (!await Until(() => c.InWorld && c.Place.Map == to.Map)) return false;
            }
            c.Place = c.Place with { X = to.X, Y = to.Y, Z = to.Z, Face = to.Face };
            return true;
        }
        Task Look() { c.LookedAround = 0; return Say(97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z)); }

        foreach (int story in stories)
        {
            foreach (int before in Biographies.List[story].Before) s.Told.TryAdd(before, 1);
            s.Biography = 0;
            s.Round.Clear();
            s.Active.Clear();
            string? fault = null;
            var count = new Played();
            await Say(Biographies.Start, story);
            await Until(() => s.Biography == story || s.Told.ContainsKey(story));
            if (s.Biography != story) fault = "does not begin";
            while (fault is null && s.Biography == story)
            {
                if (Biographies.Next(s) is not var (quest, to, off)) { fault = $"stops with {string.Join(", ", s.Active.Keys)}"; break; }
                var q = Quests.All[quest];
                int status = s.Active.GetValueOrDefault(quest, -1), got = s.Got.GetValueOrDefault(quest);
                bool dungeon = Dungeons.All.ContainsKey(to.Map);
                if (dungeon) count.Dungeon++;
                if (!await Go(Biographies.Beside(to, off == 0 ? 0 : 150))) { fault = $"quest {quest}: map {to.Map} cannot be reached"; break; }
                bool Moved() => s.Biography != story || s.Round.Contains(quest) || s.Active.GetValueOrDefault(quest, -1) != status || s.Got.GetValueOrDefault(quest) != got;
                async Task<bool> Speak(int tid, string action) // the window opens and names the quest
                {
                    var npc = Quests.On(to.Map).First(n => n.Tid == tid);
                    if (!await Until(() => c.Sees(npc.Uid) || Dungeons.ComesAfter(to.Map, npc) >= 0)) return false; // one of several numbers of a person has to come when a quest needs it. Here nobody defeats the bosses others wait for
                    said.Clear();
                    await Say(11, npc.Uid);
                    // The same person may have more to say. The client answers that first and asks again
                    if (!await Until(() => said.Any(m => m is [356L, string a, long id, ..] && a == action && id == quest), async () =>
                    {
                        if (said.LastOrDefault(m => m is [356L, ..]) is not [_, "quest_submit", long other, ..]) return;
                        said.Clear();
                        await Say(172, other, 0, 0);
                        await Say(11, npc.Uid);
                    })) return false;
                    if (said.Last(m => m is [356L, ..])[7] is not LText { }) lock (all) all.Silent.Add($"{quest} {action}");
                    count.Talks++;
                    return true;
                }
                if (status == -1)
                {
                    if (!await Speak(q.AcceptNpc, "quest_accept")) { fault = $"quest {quest}: {q.AcceptNpc} does not offer it"; break; }
                    await Say(307, quest, 0);
                }
                else if (status == Quests.Ready)
                {
                    if (!await Speak(q.SubmitNpc, "quest_submit")) { fault = $"quest {quest}: {q.SubmitNpc} does not take it"; break; }
                    await Say(172, quest, 0, 0);
                }
                else
                {
                    var goal = q.Goals.Index().First(g => !s.Has(quest, g.Index)).Item;
                    if (goal.Tids.Length == 0) { count.Places++; if (!await Until(Moved, Look)) { fault = $"quest {quest}: the place does not count"; break; } }
                    else if (goal.Kind != "TargetMonster")
                    {
                        count.Things++;
                        var thing = Quests.On(to.Map).First(n => goal.Tids.Contains(n.Tid));
                        if (Dungeons.IsExit(to.Map, thing.Uid) || Dungeons.StopOf(to.Map, thing.Uid) >= 0) c.Place.Copy?.See("way-out"); // the way out of a dungeon (2995), as if the others there were defeated as well
                        await Say(11, thing.Uid);
                    }
                    else
                    {
                        int scene = c.Place.Scene;
                        if (!await Until(() => game.FightForTest.Find(scene, goal.Tids) is not null, patience: 25000)) { fault = $"quest {quest}: enemy {string.Join("/", goal.Tids)} is not there"; break; }
                        var foe = game.FightForTest.Find(scene, goal.Tids)!;
                        c.Place = c.Place with { X = foe.Npc.X - 100, Y = foe.Npc.Y, Z = foe.Npc.Z };
                        count.Foes++;
                        calm = false;
                        if (await Until(() => struck.Contains(foe.Npc.Uid), () => { game.FightForTest.Provoke(foe, pid); return Task.CompletedTask; }, patience: 25000)) count.Struck++; // another reader may have just defeated it
                        else lock (all) all.Silent.Add($"enemy {foe.Npc.Tid} of {quest} does not strike");
                        calm = true;
                        if (!await Until(Moved, () => { game.FightForTest.Finish(scene, e => goal.Tids.Contains(e.Npc.Tid), pid); return Look(); })) { fault = $"quest {quest}: the defeat does not count"; break; }
                    }
                }
                if (!await Until(Moved)) fault = $"quest {quest}: nothing happens at {status}";
                await Look(); // some scenes come now
                await Sync();
                if (!s.Active.ContainsKey(quest)) count.Quests++;
            }
            if (fault is not null) fault += $" (at {c.Place}, in world {c.InWorld}, fighting {game.FightForTest.IsFighting(pid)}, fallen {game.FightForTest.DeathOf(pid)}, scene {c.Watching}, brought {c.Brought}, active {string.Join("+", s.Active.Keys)}, last {string.Join(" ", said.TakeLast(6).Select(m => m[0] + ":" + m.ElementAtOrDefault(1)))})";
            lock (all)
            {
                if (fault is null && s.Told.ContainsKey(story)) all.Told.Add(story); else all.Faults.Add($"Biography {story}: {fault}");
                all.Quests += count.Quests; all.Talks += count.Talks; all.Things += count.Things; all.Places += count.Places; all.Foes += count.Foes; all.Struck += count.Struck; all.Dungeon += count.Dungeon;
            }
        }
        lock (all) all.Films.UnionWith(p.Films);
    }
}
