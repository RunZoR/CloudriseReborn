using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>
/// Plays the main story over the connection, once with every class, and only on ways a player has: travel points, guides, portals of dungeons, and wherever the server brings somebody.
/// A fault does not stop it. The step is noted, taken by force, and the story goes on behind it, so one run finds them all.
/// </summary>
static partial class SelfTest
{
    /// <summary>What is known to be broken and for which classes, see QST-004. Anything else fails the test, and so does a line here that is no longer true.</summary>
    static readonly string[] KnownStoryFaults =
    [
        // Maps without a travel point. The server brings nobody there, except in a biography
        "259 no way to map 1023 (0,1,2,3,4,5,6,7,8,9)", "450 no way to map 1019 (0,1,2,3,4,5,6,7,8,9)", "467 no way to map 1030 (0,1,2,3,4,5,6,7,8,9)",
        "471 no way to map 1031 (0,1,2,3,4,5,6,7,8,9)", "472 no way to map 1031 (0,1,2,3,4,5,6,7,8,9)", "497 no way to map 1019 (0,1,2,3,4,5,6,7,8,9)",
        "505 no way to map 1031 (0,1,2,3,4,5,6,7,8,9)", "516 no way to map 1030 (0,1,2,3,4,5,6,7,8,9)", "1592 no way to map 1023 (0,1,2,3,4,5,6,7,8,9)",
        "1911 no way to map 1020 (0,1,2,3,4,5,8)", "1961 no way to map 1020 (0,1,2,3,4,5,8)", "2469 no way to map 2001 (2)", "2473 no way to map 2001 (3)",
        "2550 no way to map 2535 (1)", "2551 no way to map 2535 (1)", "2802 no way to map 20 (5)", "3856 no way to map 24 (6,7,8,9)",
        "4953 no way to map 2550 (0,1,2,3,4,5,6,7,8,9)",
        // Scenes on another map than the one where their quest ends
        "1845 scene cs_m62_04 (0,1,2,3,4,5,6,7,8,9)", "2643 scene cg_m35_01 (0,1,2,3,4,5,8)", "4325 scene cg_m35_01 (6,7,9)", "4325 scene cs_v07_02 (6,7,9)",
        // Class 8 plays the story of the first six, but their scenes are not for it. With that of 2956 it also misses the journey to map 1
        "791 no way to map 1 (8)", "791 scene cg_m13_01 (8)", "835 scene cs_m13_01_fyy (8)", "898 scene cs_m35_01_ybb (8)", "943 scene cg_m13_07 (8)",
        "1095 scene cs_m14_01_ybb (8)", "1096 scene cs_m14_02_ybb (8)", "1098 scene cg_m14_04_male (8)", "1098 scene cs_m14_02_fyy (8)", "1102 scene cg_m14_01 (8)",
        "1104 scene cg_m14_02 (8)", "1121 scene cg_m14_03 (8)", "1121 scene cs_m14_03_ybb (8)", "1588 scene cs_m14_03_fyy (8)", "1590 scene cg_m14_05_male (8)",
        "2664 scene cs_m14_05_fyy_male (8)", "2938 scene cg_g10_02_male (8)", "2955 scene cg_g10_04 (8)", "2956 scene cg_g10_05 (8)",
    ];

    sealed class Tale
    {
        public int Quests, Talks, Things, Places, Foes;
        public readonly SortedDictionary<string, SortedSet<int>> Faults = new(StringComparer.Ordinal); // with the classes that met them
        public readonly SortedSet<string> Led = new(StringComparer.Ordinal), Alone = new(StringComparer.Ordinal); // changes of the map after a quest: with the server's help and without
        public readonly SortedSet<int> Excluded = []; // the other side of a choice
        public readonly ConcurrentDictionary<long, (int Scene, int[] Tids)> Hunting = []; // who waits for which enemy. All classes come at the same time, so they share its defeat
        public void Fault(int vocation, string what) { lock (this) (Faults.TryGetValue(what, out var who) ? who : Faults[what] = []).Add(vocation); }
    }

    static async Task<bool> MainStoryPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        try
        {
            Directory.CreateDirectory(dir);
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            game.FightForTest.EnemiesReturn = 100;
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            _ = game.RunWorld(stop.Token);
            int[] classes = [.. Enumerable.Range(0, 10).Where(v => Combat.IsClass(v))];
            foreach (int v in classes) accounts.SetPassword("Teller" + v, "ein gutes Wort", true);
            var all = new Tale();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await Task.WhenAll(classes.Select(v => Tells(game, (IPEndPoint)listener.LocalEndpoint, accounts, v, all, stop.Token)));
            Console.WriteLine($"     Hauptgeschichte: {classes.Length} Klassen, {all.Quests} Quests in {clock.Elapsed.TotalSeconds:0} s: {all.Talks} Gespräche, {all.Things} Personen oder Dinge als Ziel, {all.Places} Orte, {all.Foes} Kämpfe, {all.Excluded.Count} Quests schließt eine andere aus");
            Console.WriteLine($"     Auf eine andere Karte nach einer Abgabe: {all.Led.Count} mit Hilfe des Servers ({string.Join(", ", all.Led)}), {all.Alone.Count} allein ({string.Join(", ", all.Alone)})");
            var found = all.Faults.Select(f => $"{f.Key} ({string.Join(",", f.Value)})").ToHashSet();
            foreach (var fault in found.Except(KnownStoryFaults).Order(StringComparer.Ordinal)) Console.WriteLine($"     neu: {fault}");
            foreach (var fault in KnownStoryFaults.Except(found)) Console.WriteLine($"     nicht mehr so, aus KnownStoryFaults streichen: {fault}");
            Console.WriteLine($"     {found.Count} Fehler in der Hauptgeschichte (mit ihren Klassen), davon {found.Intersect(KnownStoryFaults).Count()} bekannt");
            Expect(all.Quests > 1000, "Hauptgeschichte: alle Klassen haben sie gespielt");
            Expect(found.SetEquals(KnownStoryFaults), "Hauptgeschichte: keine anderen Fehler als die bekannten");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            Console.WriteLine("Teil Hauptgeschichte bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Hauptgeschichte FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    const string OutOfSight = "hidden";

    static async Task Tells(Game game, IPEndPoint at, Accounts accounts, int vocation, Tale all, CancellationToken stop)
    {
        string account = "Teller" + vocation;
        var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(account)!, IPAddress.Loopback), account, stop);
        using var closing = tcp;
        var walker = new Walker(game, p, stop);
        var c = await walker.Arrive(account, vocation);
        var s = c.Quests!;
        var mine = Quests.All.Where(q => q.Value.Main && s.ForMe(q.Value) && Biographies.Of(q.Key) == 0).Select(q => q.Key).ToHashSet();
        // Everything beside the main story is done, except what would shut a part of it
        var shut = mine.SelectMany(id => Quests.All[id].Mutex).ToHashSet();
        s.Active.Clear();
        s.Done.UnionWith(Quests.All.Keys.Where(id => !mine.Contains(id) && Biographies.Of(id) == 0 && !shut.Contains(id)));
        foreach (var x in Story.All) if (!x.Quests.Any(mine.Contains)) s.Seen.Add(x.Id);
        await game.GoForTest(c, Travel.BirthOf(vocation), stop); // what begins by itself begins now
        await walker.Until(() => c.InWorld);

        int last = 0;
        var begun = new HashSet<int>();
        var waiting = new HashSet<int>(); // somebody they need is not there, because another quest needs the same person under another number first
        bool again = false, moved = false;
        while (Pick() is var quest)
        {
            if (quest == 0 && waiting.Count > 0) // everything else is done, so now they have to be there
            {
                if (moved) { waiting.Clear(); moved = false; continue; }
                foreach (int id in waiting) { all.Fault(vocation, $"{id} somebody is not there"); await game.EndForTest(c, id, stop); }
                waiting.Clear();
                continue;
            }
            if (quest == 0)
            {
                if (again) break;
                again = true; // some begin on entering a map
                await game.GoForTest(c, c.Place with { Copy = null }, stop);
                await walker.Until(() => c.InWorld);
                continue;
            }
            again = false;
            string? fault = Biographies.StepOf(s, quest) is var (to, off) ? await Step(quest, to, off) : "nowhere to go on";
            if (fault == OutOfSight) { waiting.Add(quest); continue; }
            moved = true;
            if (fault is not null)
            {
                all.Fault(vocation, $"{quest} {fault}");
                await game.EndForTest(c, quest, stop);
            }
            await walker.Look(); // some scenes come now
            await walker.Sync();
            await walker.Until(() => c.InWorld && c.Watching is null);
            if (!s.Done.Contains(quest)) continue;
            last = quest;
            Interlocked.Increment(ref all.Quests);
            if (Quests.All[quest].SubmitNpc != 0 && fault is null && c.Place.Map != Quests.All[quest].SubmitMap) lock (all) all.Led.Add($"{quest}→{c.Place.Map}");
        }
        foreach (int id in mine.Where(id => !s.Done.Contains(id)))
            if (Quests.All[id].Mutex.Any(s.Done.Contains)) lock (all) all.Excluded.Add(id);
            else all.Fault(vocation, $"{id} never offered");
        // A class whose own first map is gone plays what all of the first six can, scenes included
        const int FirstClasses = 63;
        bool homeless = 1 << vocation > FirstClasses && Travel.BirthOf(vocation).Map == Place.Birth.Map;
        foreach (var x in Story.All.Where(x => ((x.Vocations & 1 << vocation) != 0 || homeless && (x.Vocations & FirstClasses) == FirstClasses) && x.Quests.Any(q => mine.Contains(q) && s.Done.Contains(q)) && !p.Films.Contains(x.Male)))
            all.Fault(vocation, $"{x.Quests.First(mine.Contains)} scene {x.Male}");

        // The one that follows on the last comes first, then in the order of their levels, then what is near
        int Pick() => mine.Where(id => !s.Done.Contains(id) && !waiting.Contains(id) && (s.Active.ContainsKey(id) || Quests.All[id].AcceptNpc != 0 && s.CanAccept(id)))
            .OrderByDescending(id => Quests.All[id].Pre.Contains(last) || id == last).ThenBy(id => Quests.All[id].Level).ThenByDescending(id => Quests.All[id].Map == c.Place.Map).ThenBy(id => id).FirstOrDefault();

        async Task<string?> Step(int quest, Place to, double off)
        {
            var q = Quests.All[quest];
            int status = s.Active.GetValueOrDefault(quest, -1), got = s.Got.GetValueOrDefault(quest);
            bool Moved() => s.Done.Contains(quest) || s.Active.GetValueOrDefault(quest, -1) != status || s.Got.GetValueOrDefault(quest) != got;
            bool first = begun.Add(quest);
            if (c.Place.Map != to.Map)
            {
                if (first && last != 0 && q.Pre.Contains(last) && c.Place.Map == Quests.All[last].SubmitMap) lock (all) all.Alone.Add($"{last}→{to.Map}");
                if (!await Travels(to.Map))
                {
                    all.Fault(vocation, $"{quest} no way to map {to.Map}");
                    await game.GoForTest(c, to, stop);
                    if (!await walker.Until(() => c.InWorld && c.Place.Map == to.Map)) return $"map {to.Map} does not load";
                }
            }
            var beside = Biographies.Beside(to, off == 0 ? 0 : 150);
            c.Place = c.Place with { X = beside.X, Y = beside.Y, Z = beside.Z, Face = beside.Face };
            if (status == -1) return await Speak(q.AcceptNpc, "giver");
            if (status == Quests.Ready) return await Speak(q.SubmitNpc, "taker");
            var goal = q.Goals.Index().First(g => !s.Has(quest, g.Index) && g.Item.Map == to.Map).Item;
            if (goal.Tids.Length == 0)
            {
                Interlocked.Increment(ref all.Places);
                return await walker.Until(Moved, walker.Look) ? null : "place";
            }
            if (goal.Kind != "TargetMonster")
            {
                Interlocked.Increment(ref all.Things);
                var thing = Quests.On(to.Map).First(n => goal.Tids.Contains(n.Tid));
                return !await Appears(thing) ? OutOfSight : await Clicks(thing.Uid, Moved) ? null : $"target {thing.Tid}";
            }
            Interlocked.Increment(ref all.Foes);
            all.Hunting[walker.Pid] = (c.Place.Scene, goal.Tids);
            bool won = await walker.Until(Moved, () =>
            {
                if (game.FightForTest.Find(c.Place.Scene, goal.Tids) is { } foe)
                {
                    c.Place = c.Place with { X = foe.Npc.X - 100, Y = foe.Npc.Y, Z = foe.Npc.Z };
                    game.FightForTest.Finish(c.Place.Scene, e => e == foe, [.. all.Hunting.Where(h => h.Value.Scene == foe.Scene && h.Value.Tids.Contains(foe.Npc.Tid)).Select(h => h.Key)]);
                }
                return walker.Look();
            }, 40_000); // it may have fallen a moment ago
            all.Hunting.TryRemove(walker.Pid, out _);
            return won ? null : $"enemy {string.Join("/", goal.Tids)}";

            Task<bool> Appears(Quests.Npc npc) => walker.Until(() => c.Sees(npc.Uid), patience: 1500);
            async Task<string?> Speak(int tid, string role)
            {
                var npc = Quests.On(to.Map).First(n => n.Tid == tid);
                if (!await Appears(npc)) return OutOfSight;
                Interlocked.Increment(ref all.Talks);
                return await Clicks(npc.Uid, Moved) ? null : $"{role} {tid}";
            }
        }

        // Clicks somebody and says yes to whatever is asked, until something has changed
        async Task<bool> Clicks(long uid, Func<bool> moved)
        {
            long next = 0;
            return await walker.Until(moved, async () =>
            {
                var asked = walker.Said.LastOrDefault(m => m is [356L, ..]);
                walker.Said.Clear();
                if (asked is [_, "quest_submit", long done, ..]) await walker.Say(172, done, 0, 0);
                else if (asked is [_, "quest_accept", long offered, ..]) await walker.Say(307, offered, 0);
                else if (Environment.TickCount64 < next) return;
                next = Environment.TickCount64 + 300;
                if (asked is null) await walker.Say(11, uid);
            });
        }

        // The ways a player has. False if none leads there
        async Task<bool> Travels(int map)
        {
            bool There() => c.InWorld && c.Place.Map == map;
            if (Dungeons.All.TryGetValue(map, out var dungeon))
            {
                if (dungeon.Door is null) return false;
                await walker.Say(115, 0, $"!dungeon {map} {dungeon.Modes.Keys.Min()}"); // the portal itself belongs to the test of the dungeons
                return await walker.Until(There);
            }
            if (Travel.Stations.FirstOrDefault(x => x.Value.Map == map) is { Value: not null } station)
            {
                await walker.Say(262, station.Key);
                return await walker.Until(There);
            }
            if (Dungeons.Portals.FirstOrDefault(g => Dungeons.LedBy(g.Npc.Uid)?.Map == map) is { Npc: not null } guide)
            {
                if (c.Place.Map != guide.Map && !await Travels(guide.Map)) return false;
                c.Place = c.Place with { X = guide.Npc.X + 100, Y = guide.Npc.Y, Z = guide.Npc.Z };
                await walker.Say(11, guide.Npc.Uid);
                return await walker.Until(There);
            }
            return await walker.Until(There, walker.Look, 700); // the server has to bring the player there
        }
    }
}
