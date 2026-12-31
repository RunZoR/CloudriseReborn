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
        // Scenes on another map than the one where their quest ends
        "1845 scene cs_m62_04 (0,1,2,3,4,5,6,7,8,9)", "2643 scene cg_m35_01 (0,1,2,3,4,5,8)", "4325 scene cg_m35_01 (6,7,9)", "4325 scene cs_v07_02 (6,7,9)",
    ];

    sealed class Tale
    {
        public int Quests, Talks, Things, Places, Foes;
        public readonly SortedDictionary<string, SortedSet<int>> Faults = new(StringComparer.Ordinal); // with the classes that met them
        public readonly SortedSet<string> Led = new(StringComparer.Ordinal), Alone = new(StringComparer.Ordinal); // changes of the map after a quest: with the server's help and without
        public readonly SortedSet<string> Back = new(StringComparer.Ordinal); // to hidden maps again, with !story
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
            accounts.SetPassword("Wanderer", "ein gutes Wort", true);
            accounts.SetPassword("Listener", "ein gutes Wort", true);
            foreach (int v in classes) accounts.SetPassword("Teller" + v, "ein gutes Wort", true);
            var all = new Tale();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await Task.WhenAll([Ways(game, (IPEndPoint)listener.LocalEndpoint, accounts, stop.Token), ActedTalks(game, (IPEndPoint)listener.LocalEndpoint, accounts, stop.Token), .. classes.Select(v => Tells(game, (IPEndPoint)listener.LocalEndpoint, accounts, v, all, stop.Token))]);
            Console.WriteLine($"     Hauptgeschichte: {classes.Length} Klassen, {all.Quests} Quests in {clock.Elapsed.TotalSeconds:0} s: {all.Talks} Gespräche, {all.Things} Personen oder Dinge als Ziel, {all.Places} Orte, {all.Foes} Kämpfe, {all.Excluded.Count} Quests schließt eine andere aus");
            Console.WriteLine($"     Auf eine andere Karte nach einer Abgabe: {all.Led.Count} mit Hilfe des Servers ({string.Join(", ", all.Led)}), {all.Alone.Count} allein ({string.Join(", ", all.Alone)})");
            Console.WriteLine($"     Mit !story zurück auf eine versteckte Karte: {string.Join(", ", all.Back)}");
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

    /// <summary>The texts that are played without a window: they come once, right after their step, and only with the quests they are tried with.</summary>
    static async Task ActedTalks(Game game, IPEndPoint at, Accounts accounts, CancellationToken stop)
    {
        const int Tried = 3605; // seen in the client: a line after accepting, one at its goal
        string[] texts = [.. Quests.All.Values.SelectMany(q => new[] { q.Acts?.Accepted, q.Acts?.Finished, q.Acts?.Submitted }).OfType<string>()];
        Expect(texts.Length > 1000 && texts.All(t => t.StartsWith("L(\"") && t.Split('\n').All(line => line.Contains("[d_perform type="))), $"Gespielte Gespräche: {texts.Length} Texte, die der Client Zeile für Zeile lesen kann");
        var read = texts.Select(Quests.TalkOf).ToArray();
        Expect(read.All(t => t.Length is > 1000 and < 200_000) && read.Count(t => t.Speakers.Length > 0) > 100, $"Gespielte Gespräche: jedes hat eine Dauer, {read.Count(t => t.Speakers.Length > 0)} haben Figuren mit Spitznamen");
        var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find("Listener")!, IPAddress.Loopback), "Listener", stop);
        using var closing = tcp;
        var walker = new Walker(game, p, stop);
        var c = await walker.Arrive("Listener", 0);
        var s = c.Quests!;
        string[] Heard() => [.. walker.Said.Where(m => m is [643L, LText]).Select(m => ((LText)m[1]!).Code)];
        async Task Beside(int map, int tid)
        {
            var npc = Quests.On(map).First(n => n.Tid == tid);
            await game.GoForTest(c, new(map, npc.X + 100, npc.Y, npc.Z, 0), stop);
            await walker.Until(() => c.InWorld && c.Place.Map == map);
            c.Talks.Waiting.Clear();
            walker.Said.Clear();
        }
        var q = Quests.All[Tried];
        Expect(q.Acts is { Accepted: not null, Finished: not null }, "Gespielte Gespräche: die Quest dafür hat ihre Texte");
        await Beside(q.Map, q.AcceptNpc);
        c.Talks.Until = 0;
        await walker.Say(307, Tried, 0);
        Expect(await walker.Until(() => Heard().Length > 0, walker.Look) && Heard() is [var first] && first == q.Acts!.Accepted && s.Active.ContainsKey(Tried)
            && walker.Said.FindIndex(m => m is [636L, ..]) is >= 0 and var told && told < walker.Said.FindIndex(m => m is [643L, ..]), "Gespielte Gespräche: nach dem Annehmen kommt der erste Text");
        long over = c.Talks.Until, length = Quests.TalkOf(q.Acts!.Accepted!).Length;
        Expect(length == 5000 && over - Environment.TickCount64 is > 3000 and < 5600, "Gespielte Gespräche: der Server weiß, wann der erste vorbei ist");
        var goal = Quests.On(q.SubmitMap).First(n => n.Tid == q.SubmitNpc);
        c.Place = c.Place with { X = goal.X + 100, Y = goal.Y, Z = goal.Z };
        walker.Said.Clear();
        Expect(await walker.Until(() => s.Active.GetValueOrDefault(Tried) == Quests.Ready, walker.Look) && Environment.TickCount64 < over && Heard().Length == 0 && c.Talks.Waiting.Count == 1, "Gespielte Gespräche: am Ziel wartet der zweite, bis der erste vorbei ist");
        Expect(await walker.Until(() => Heard().Length > 0, walker.Look) && Environment.TickCount64 >= over && Heard() is [var second] && second == q.Acts.Finished, "Gespielte Gespräche: danach kommt er");

        // Nothing to do in it: ready at once, and both texts of it follow on each other
        var (id, idle) = Quests.All.First(x => x.Value is { Goals.Length: 0, AcceptNpc: > 0, Acts.Finished: not null } && Biographies.Of(x.Key) == 0 && s.ForMe(x.Value) && x.Value.Mutex.Length == 0 && !s.Done.Contains(x.Key)
            && Quests.On(x.Value.Map).Any(n => n.Tid == x.Value.AcceptNpc));
        s.Done.UnionWith(idle.Pre);
        await Beside(idle.Map, idle.AcceptNpc);
        c.Talks.Until = 0;
        await walker.Say(307, id, 0);
        Expect(await walker.Until(() => Heard().Contains(idle.Acts!.Finished) || c.Talks.Waiting.Any(t => t.Text == idle.Acts!.Finished), walker.Look), $"Gespielte Gespräche: auch ohne Ziel kommt der zweite Text (Quest {id})");

        // A figure the client looks up by its nickname
        const int Named = 4;
        var speakers = Quests.TalkOf(Quests.All[Named].Acts!.Finished!).Speakers;
        var (name, nick) = speakers.Single(x => x.Nick == "scene_58_14");
        var taker = Quests.On(3).Single(n => n.Tid == Quests.All[Named].SubmitNpc);
        Expect(World.EnterNpc(taker, nick: nick).AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(nick)) > 0 && World.EnterNpc(taker).AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes("scene_")) < 0, "Gespielte Gespräche: der Spitzname reist mit der Figur");
        s.Done.UnionWith(Quests.All.Keys.Where(k => k < Named));
        s.Active[Named] = Quests.Accepted;
        await Beside(3, taker.Tid);
        Expect(await walker.Until(() => c.Sees(taker.Uid), walker.Look) && c.Talks.Nicks.GetValueOrDefault(taker.Uid) == nick, $"Gespielte Gespräche: {name} hat den Spitznamen der laufenden Quest schon beim Betreten der Karte");
        Expect(c.Talks.Nicks.Values.Distinct().Count() == c.Talks.Nicks.Count, "Gespielte Gespräche: niemand teilt sich einen Spitznamen");
        var (later, needs) = Quests.All.SelectMany(x => new[] { x.Value.Acts?.Submitted }.OfType<string>().Select(t => (x.Key, t))).First(x => Quests.All[x.Key].SubmitMap == 3 && Quests.TalkOf(x.t).Speakers.Any(r => r.Name == name && r.Nick != nick));
        await walker.Sync();
        (c.Watching, c.Talks.Until) = (("test", Environment.TickCount64 + 60_000), 0);
        c.Talks.Waiting.Clear();
        c.Talks.Waiting.Enqueue((later, needs, 3));
        walker.Said.Clear();
        await walker.Until(() => false, walker.Look, 700);
        Expect(Heard().Length == 0 && c.Talks.Waiting.Count == 1, "Gespielte Gespräche: während einer Szene bleibt es still");
        c.Watching = null;
        Expect(await walker.Until(() => Heard().Length > 0, walker.Look) && c.Sees(taker.Uid) && Quests.TalkOf(needs).Speakers.Where(r => r.Name == name).Any(r => c.Talks.Nicks.ContainsValue(r.Nick)), $"Gespielte Gespräche: für eine andere Quest ({later}) wechselt er vorher");
        c.Talks.Waiting.Enqueue((later, needs, 3));
        walker.Said.Clear();
        var away = Quests.On(q.Map).First(n => n.Tid == q.AcceptNpc);
        await game.GoForTest(c, new(q.Map, away.X + 100, away.Y, away.Z, 0), stop);
        c.Talks.Until = 0;
        Expect(await walker.Until(() => c.InWorld && c.Place.Map == q.Map && !c.Talks.Waiting.Any(t => t.Map == 3), walker.Look) && !Heard().Contains(needs), "Gespielte Gespräche: auf einer anderen Karte wartet keines mehr");
    }

    /// <summary>When the server takes somebody to a place of the story without a travel point, and when it does not.</summary>
    static async Task Ways(Game game, IPEndPoint at, Accounts accounts, CancellationToken stop)
    {
        const int Touched = 496, Beyond = 1019, Core = 4262; // whoever touches the core of fire on map 17 is in the realm behind it
        var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find("Wanderer")!, IPAddress.Loopback), "Wanderer", stop);
        using var closing = tcp;
        p.WithWays = true;
        var walker = new Walker(game, p, stop);
        var c = await walker.Arrive("Wanderer", 0);
        var s = c.Quests!;
        var home = Travel.Command("!map 17", 0)!;
        bool There() => c.InWorld && c.Place.Map == Beyond;
        bool Told(string text) => walker.Said.Any(m => m.OfType<string>().Any(t => t.Contains(text)));
        async Task Home() { await game.GoForTest(c, home, stop); await walker.Until(() => c.InWorld && c.Place.Map == home.Map); walker.Said.Clear(); }
        async Task<bool> Stays() { for (int i = 0; i < 5; i++) await walker.Look(); await walker.Sync(); return c.InWorld && c.Place.Map == home.Map; }

        // Everything is done but the last steps before that realm and what comes after
        var after = new HashSet<int> { Touched };
        while (Quests.All.Where(q => q.Value.Pre.Any(after.Contains)).Count(q => after.Add(q.Key)) > 0) ;
        s.Active.Clear();
        s.Done.UnionWith(Quests.All.Keys.Except(after));
        foreach (var x in Story.All) s.Seen.Add(x.Id);
        c.Way = new();
        await Home();
        Expect(await Stays() && !Told("!story"), "Hinreise: ohne einen Schritt an einem verborgenen Ort geschieht nichts");
        c.Watching = ("", long.MaxValue);
        await game.EndForTest(c, Touched, stop);
        Expect(await Stays() && c.Way.Due is not null, "Hinreise: während einer Szene wartet sie");
        c.Watching = null;
        Expect(await walker.Until(There, walker.Look) && Told("!story brings you back"), "Hinreise: danach führt der Server hin und sagt, wie es zurückgeht");
        await Home();
        Expect(await Stays() && !Told("!story"), "Hinreise: wer dort weggeht, wird nicht wieder geholt");
        await walker.Say(115, 0, "!story 9");
        Expect(await Stays() && Told("Use a number"), "Hinreise: eine falsche Nummer führt nirgends hin");
        await walker.Say(115, 0, "!story");
        Expect(await walker.Until(There), "Hinreise: !story führt zurück");
        await walker.Say(115, 0, "!story");
        Expect(await walker.Until(() => Told("is on this map")) && There(), "Hinreise: wer schon dort ist, bleibt");
        await Home();
        var core = Quests.On(home.Map).First(n => n.Tid == Core);
        c.Place = c.Place with { X = core.X + 100, Y = core.Y, Z = core.Z };
        Expect(await walker.Until(There, () => walker.Say(11, core.Uid)), "Hinreise: auch der Kern führt zurück, wie es im Text der Quest steht");
        await Home();
        c.Way = new(); // as after signing in
        Expect(await Stays() && Told("!story brings you there"), "Hinreise: nach dem Anmelden gibt es nur einen Hinweis");
        // Once more, but the player travels on before the server can lead the way
        s.Done.ExceptWith(after);
        s.Active.Clear();
        await walker.Look();
        await walker.Sync();
        c.Watching = ("", long.MaxValue);
        await game.EndForTest(c, Touched, stop);
        bool planned = c.Way.Due is not null;
        await game.GoForTest(c, Travel.Command("!map 14", 0)!, stop);
        await walker.Until(() => c.InWorld && c.Place.Map == 14);
        c.Watching = null;
        walker.Said.Clear();
        for (int i = 0; i < 5; i++) await walker.Look();
        await walker.Sync();
        Expect(planned && c.InWorld && c.Place.Map == 14 && c.Way.Due is null && Told("!story brings you there"), "Hinreise: wer inzwischen selbst weitergereist ist, wird nicht geholt");
        await Home();
        s.Level--;
        c.Way = new() { Known = [], Done = s.Done.Count, Level = s.Level - 1 }; // as after a new level that opens the step
        walker.Said.Clear();
        Expect(await Stays() && Told("!story brings you there") && c.Way.Due is null, "Hinreise: nach einem Stufenaufstieg ebenso");
    }

    const string Hidden = "hidden";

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
        var visited = new HashSet<int>();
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
            if (fault == Hidden) { waiting.Add(quest); continue; }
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
            visited.Add(c.Place.Map); // the server may have led here before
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
            visited.Add(to.Map);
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
                return !await Appears(thing) ? Hidden : await Clicks(thing.Uid, Moved) ? null : $"target {thing.Tid}";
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
                if (!await Appears(npc)) return Hidden;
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
            if (await walker.Until(There, walker.Look, 700)) return true; // the server brings the player there
            var places = Story.Hidden(s).Where(x => x.At.Map != c.Place.Map).Select(x => x.At.Map).Distinct().ToList();
            if (!places.Contains(map)) return false;
            lock (all) all.Back.Add($"{last}→{map}"); // left before the story was done there
            if (!visited.Contains(map)) all.Fault(vocation, $"not led to map {map}");
            await walker.Say(115, 0, $"!story {places.IndexOf(map) + 1}");
            return await walker.Until(There);
        }
    }
}
