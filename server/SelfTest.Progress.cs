using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The progress of a dungeon, its window, the last chest, the secret encounter, and how a raid shares equipment.</summary>
static partial class SelfTest
{
    static async Task<bool> ProgressPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            ProgressRules();
            GearPath();
            var beginners = Directory.CreateDirectory(Path.Combine(dir, "hints")).FullName;
            await Task.WhenAll(Completing(dir, new Accounts(dir), stop.Token), Hinting(beginners, new Accounts(beginners), stop.Token));
            Console.WriteLine("Teil Fortschritt bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Fortschritt FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void ProgressRules()
    {
        foreach (var (map, d) in Dungeons.All)
            foreach (var (difficulty, mode) in d.Modes)
            {
                var stops = Dungeons.StopsOf(map, difficulty);
                Expect(mode.Targets.Length == stops.Length + (d.Raid ? 0 : 1) && (d.Finale(difficulty) is null || mode.Secret is not null), $"Progress {map}/{difficulty}: the lines of the client fit the bosses");
                foreach (int packs in new[] { 0, 1, 3, 6 })
                {
                    var all = Dungeons.Enemies(map, difficulty, packs, 3).ToArray();
                    var p = new Progress(map, difficulty, all.Where(n => !n.Boss).Select(n => n.Uid), Dungeons.Crowd(map, difficulty, packs, 3));
                    foreach (var n in all.Where(n => !n.Boss)) p.Defeated(n.Uid, false, new HashSet<int>(), []);
                    bool early = p.Complete;
                    p.Defeated(0, true, new HashSet<int>(), [1]);
                    if (early || !p.Complete || p.Percent != 100 || !d.Raid && p.Needed > 0 && p.Needed >= Dungeons.Crowd(map, difficulty, packs, 3) && p.Needed > 4)
                        throw new Exception($"Progress {map}/{difficulty} with {packs} groups cannot be completed as intended: {p.Percent} percent, {p.Needed} needed");
                }
            }
        var gone = new Progress(1001, 1, [1, 2, 3, 4, 5], 5);
        Expect(gone.Needed == 4 && !gone.Settle(4, 0) && !gone.Settle(2, 0) && gone.Settle(2, 500) && gone.Needed == 2 && gone.Defeated(1, false, new HashSet<int>(), []) && !gone.Settle(0, 1000) && gone.Settle(0, 1500) && gone.Needed == 1, "Progress: never asks for more enemies than there are");
        var burst = new Progress(1001, 1, [1, 2, 3, 4, 5], 5); // three fall in one blow and are counted while somebody looks
        bool Falls(long uid) => burst.Defeated(uid, false, new HashSet<int>(), []);
        Expect(!burst.Settle(2, 0) && Falls(1) && !burst.Settle(2, 600) && Falls(2) && Falls(3) && !burst.Settle(2, 1200) && burst.Needed == 4 && !burst.Complete, "Progress: enemies that fall together do not lower the number needed");
        Expect(true, "Progress: 100 percent can be reached in every dungeon, with many, few and no ordinary enemies");
        var yemo = new Progress(1028, 3, [1, 2, 3], 3);
        Expect(yemo.Needed == 3 && yemo.Percent == 0 && yemo.Defeated(2, false, new HashSet<int>(), []) && !yemo.Defeated(2, false, new HashSet<int>(), []) && !yemo.Defeated(9, false, new HashSet<int>(), []) && yemo.Percent == 15,
            "Progress: every ordinary enemy of the copy counts once");
        Expect(yemo.Begin(1000, 30) && !yemo.Begin(5000, 30) && yemo.EndsAt == 1_801_000 && !yemo.Expire(1_801_000) && yemo.Expire(1_801_001) && !yemo.Expire(1_900_000) && yemo.EndsAt == 0, "Progress: the time runs from the first fight and ends once");

        static bool Refused(string text) { try { Loot.Parse(text); return false; } catch (InvalidDataException) { return true; } }
        var old = Loot.Parse("{\"listed\":{\"chance\":30},\"common\":{\"chance\":10},\"enemies\":{},\"rollSeconds\":60,\"assignSeconds\":120}");
        var mine = Loot.Parse(Loot.Example);
        foreach (var l in new[] { old, mine })
            Expect(l is { Progress: { BossWeight: 18, EnemyShare: 80, SecretMinutes: 30, GatherMinutes: 0 }, Fairness: { SureAfter: 4, ClassLimits: true, NewPieces: 75 }, Tokens: { Dungeon: 10, Raid: 60 } } && l.Progress.MinutesFor(1001) == 45 && l.Progress.MinutesFor(1002) == 30
                && l.Fairness.SureGear.SequenceEqual([1048, 1050, 1056, 1057]), "loot.json: an older file and the new one have the same rules");
        Expect(Refused("{\"progress\":{\"bossWeight\":0}}") && Refused("{\"progress\":{\"secretMinutesByMap\":null}}") && Refused("{\"progress\":{\"gatherMinutes\":-1}}") && Refused("{\"fairness\":null}") && Refused("{\"fairness\":{\"newPieces\":101}}") && Refused("{\"tokens\":{\"raid\":0}}"), "loot.json: wrong new rules are reported");

        var never = new Loot { Gear = new() { Chance = 0 }, Extra = new() { Chance = 0 } };
        int Source(int map, int mode) => Dungeons.StopsOf(map, mode)[0] is var s ? Dungeons.ChestAt(s.Chests, mode, map)?.Tid ?? s.Direct : 0;
        bool Gear(Loot l, int map, int mode, double crowd = 1, bool gear = true, bool sure = false) => l.Personal(map, mode, Source(map, mode), 1, 1, crowd, gear, sure).Any(f => Loot.IsGear(f.Tid));
        Expect(never.Fairness.SureGear.All(m => Gear(never, m, 4) && Gear(never, m, 5) && !Gear(never, m, 4, 0) && !never.CountsMisses(m, 4, Source(m, 4))), "Raids of 2.1: equipment for everybody, whatever the chance");
        Expect(!Gear(never, 1010, 1) && Gear(never, 1010, 1, 1, true, true) && !Gear(never, 1010, 1, 1, false, true) && never.CountsMisses(1010, 1, Source(1010, 1)) && !never.CountsMisses(1001, 1, Source(1001, 1)), "Older raids: only luck, or the guarantee after bad luck");
        Expect(never.Personal(1009, 6, Source(1009, 6), 1, 1).Any(f => f == (33554593, 60)) && never.Personal(1001, 7, Source(1001, 7), 1, 1).Any(f => f == (33554575, 10)), "Tokens: the numbers of the file");
        Expect(Loot.CrowdFactor(10, 3, 5) == 1 && Loot.CrowdFactor(10, 4, 4) == 0.75 && Loot.CrowdFactor(14, 4, 6) == 1 && Loot.CrowdFactor(20, 5, 10) == 0.8 && Loot.CrowdFactor(1, 1, 1) == 1, "Raids: too many of one class lower their chance");
        Expect(new[] { 2, 5, 10, 13, 14, 17, 20 }.Select(Loot.PiecesFor).SequenceEqual([1, 2, 3, 3, 4, 5, 6]), "Raids: pieces to share by the number of players");
        Expect(Dungeons.All.Values.SelectMany(d => d.Modes.Values).Where(m => m.Token > 0).All(m => m.Refresh == 3), "Practice and tokens: once a week, from Sunday");

        var bag = Bag.From(null, 1);
        for (int i = 1; i <= 3; i++) bag.Miss(75, bag.Misses(75) + 1);
        bag.Claim(1010, 1, -197, 54);
        var loaded = Bag.From(bag.Save(), 1);
        Expect(loaded.Misses(75) == 3 && loaded.Misses(90) == 0 && loaded.Claimed(1010, 1, -197, 54) && !loaded.Claimed(1010, 1, 197, 54), "Bad luck and shared equipment are saved");
        loaded.Miss(75, 0);
        Expect(Bag.From(loaded.Save(), 1).Misses(75) == 0, "Bad luck ends with a piece");
        var before = Loot.Now;
        try
        {
            Loot.Now = new() { Fairness = new() { NewPieces = 100 } };
            int[] choices = [.. Enumerable.Range(0, 300).Select(_ => Equips.Piece(60, 1, 73, true)).Distinct()];
            var full = Bag.From(null, 1);
            foreach (int piece in choices.Skip(1)) full.Give(piece, 1);
            Expect(choices.Length > 5 && Enumerable.Range(0, 20).All(_ => Equips.Piece(60, 1, 73, true, id => !full.Owns(id)) is var k && !full.Owns(k)), "New pieces come before those the player has");
            Expect(Equips.Piece(60, 1, 73, true, _ => false) == 0, "Nothing new left: the box falls back to all pieces");
        }
        finally { Loot.Now = before; }
    }

    static async Task Completing(string dir, Accounts accounts, CancellationToken all)
    {
        const int Small = 1001, Raid = 1010, Apart = 1022;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<(List<object?[]> Said, List<(int Type, long Id)> Frames)> Until(Peer p)
        {
            var said = new List<object?[]>();
            var frames = new List<(int, long)>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
                else if (f.Length >= 8) frames.Add((p.LastType, BinaryPrimitives.ReadInt64LittleEndian(f)));
            }
        }
        static async Task<(List<object?[]> Said, List<(int Type, long Id)> Frames, LuaTable Place, long Copy)> Arrive(Peer p)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            var (said, frames) = await Until(p);
            return (said, frames, (LuaTable)m[3]!, (long)((LuaTable)m[2]!)["scene_uid"]!);
        }
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, bool admin)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            await Say(p, 10, pid);
            await Arrive(p);
            return (p, tcp, pid);
        }
        static LuaTable? Opened(List<object?[]> said) => said.LastOrDefault(m => m[0] is 582L)?[1] as LuaTable;
        // As modules/pubquest reads them: numbered keys, and one number of the progress for each.
        static LuaTable[] Lines(LuaTable window) => [.. Enumerable.Range(1, 8).Select(i => ((LuaTable)window["templ"]!)[$"TargetMonster{i}"]).OfType<LuaTable>()];
        static long[]? News(List<object?[]> said, long list) => said.LastOrDefault(m => m is [301L, LuaTable t] && Equals(t["ID"], list)) is { } m ? [.. ((LuaTable)((LuaTable)((LuaTable)m[1]!)["progress"]!)["TargetMonster"]!).Array.Cast<long>()] : null;
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static bool Box(List<(int Type, long Id)> frames) => frames.Any(f => f.Type == World.SyncEnter && f.Id is > 4_500_000 and < 5_000_000);

        var (a, tcpA, pidA) = await Join("Erste", true);
        var (b, tcpB, pidB) = await Join("Zweiter", true);
        using var closingA = tcpA; using var closingB = tcpB;
        await Say(a, 195, pidB);
        var box = (LuaTable)((LuaTable)(await Get(b, 656))[1]!).Array[0]!;
        await Say(b, 24, box["msg_id"], 0);
        await Get(a, 572);
        foreach (var name in new[] { "Erste", "Zweiter" }) await Say(a, 115, 0, $"!level 73 {name}");

        object?[] Go(int map, long difficulty) => [467, "scripts/system_modules/system_utilities/dungeon_enter.lua", "PlayerEnterDungens", map, difficulty, Quests.On(Dungeons.All[map].Door!.Map).First(n => Dungeons.Behind(n.Uid) == map).Uid];
        async Task Before(int map)
        {
            await Say(a, 115, 0, $"!dungeon {map}");
            await Arrive(a);
            await Say(a, 115, 0, "!summon Zweiter");
            await Arrive(b);
        }
        int Beat(long copy, Func<Enemy, bool> which) => game.FightForTest.Finish((int)copy, which, pidA, pidB);

        // The window with the bosses of the week: an icon for it at the highest level, its values, and it opens by a click
        await Say(a, 115, 0, "!karte 14");
        var home = await Arrive(a);
        bool agenda = Agenda.All.Lines.Count > 0;
        Expect(!agenda || home.Said.Any(m => m is [(long)World.InvokeClient, Agenda.Icons, "SetIconVisible", Agenda.Window, true]) && home.Said.Any(m => m is [(long)Agenda.Values, long who, LuaTable v, ..] && who == pidA && v["\0\0PracticeRouteNew.GuideActivity.22.Finish"] is 1L),
            "Ziele: das Zeichen neben der kleinen Karte und was das Fenster wissen muss (714, 744)");
        await Say(a, Agenda.Icon, Agenda.Window);
        Expect(!agenda || (await Until(a)).Said.Any(m => m is [(long)World.InvokeClient, Agenda.Window, "Open"]), "Ziele: ein Klick öffnet das Fenster (118)");

        // The window opens with the lines of the client
        await Before(Small);
        await Say(a, Go(Small, 3));
        var ia = await Arrive(a);
        await Say(b, Go(Small, 3));
        var ib = await Arrive(b);
        var stops = Dungeons.StopsOf(Small, 3);
        var window = Opened(ia.Said);
        var lines = Lines(window!);
        Expect(((LuaTable)((LuaTable)window!["progress"]!)["TargetMonster"]!).Array.Count == lines.Length, "Progress: the window has a number for each line");
        Expect(Dungeons.All.All(d => d.Value.Modes.Keys.All(m => Dungeons.StopsOf(d.Key, m).Length + (Dungeons.IsRaid(d.Key) ? 0 : 1) <= 8)), "Progress: no dungeon has more lines than the client shows");
        long needed = (long)lines[^1]["Max"]!;
        Expect(ia.Copy == ib.Copy && Equals(window["ID"], 10013L) && Equals(window["endtime"], 0L) && lines.Length == stops.Length + 1 && lines.All(l => l["Description"] is LText) && lines.Sum(l => (long)l["Weight"]!) == 100
            && needed > 5 && ((LuaTable)window["templ"]!)["Name"] is LText && Opened(ib.Said) is not null, $"Progress: the window lists {stops.Length} bosses and {needed} ordinary enemies");

        Expect(lines[..^1].All(l => Equals(l["IsBar"], 0L)) && Equals(lines[^1]["IsBar"], 1L) && lines.All(l => l["RewardNpc"] is > 0L), "Progress: the ordinary enemies have a bar, and a gift stands beside every line with a chest");

        // The first boss starts the clock
        Beat(ia.Copy, e => e.Npc.Tid == stops[0].Bosses[0].Tid);
        var step = await Until(a);
        Expect(Opened(step.Said) is { } timed && timed["endtime"] is long end && end > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 44 * 60_000 && step.Said.Any(m => m is [208L, 10013L, false])
            && News(step.Said, 10013) is [1, 0, 0, 0] && News((await Until(b)).Said, 10013) is [1, 0, 0, 0], "Progress: the first fight starts the time, both players see the boss");

        // All bosses, but too few of the others
        Beat(ia.Copy, e => e.Npc.Boss);
        step = await Until(a);
        Expect(News(step.Said, 10013) is [1, 1, 1, 0] && Hears(step.Said, "The dungeon is at 54 percent") && step.Frames.Any(f => f.Type == World.SyncEnter && Dungeons.LeadsOut(Small, f.Id, 3)), "Progress: without the ordinary enemies it stays below 100 percent, the way out is open");
        await Say(a, 115, 0, "!leave");
        Expect((await Until(a)).Said is var leaving && leaving.FindIndex(m => m is [208L, 10013L, false]) is >= 0 and var closed && closed < leaving.FindIndex(m => m[0] is 772L), "Progress: the window closes before the map changes");
        await a.Send(World.ClientEnter, new byte[21]);
        Expect(Opened((await Until(a)).Said) is null, "Progress: no window outside");
        await Say(a, Go(Small, 3));
        var again = await Arrive(a);
        Expect(again.Copy == ia.Copy && Equals(again.Place.Array[0], (double)stops[0].Enter[0]) | Math.Abs(Convert.ToDouble(again.Place.Array[0]) - stops[0].Enter[0]) < 1 && Opened(again.Said) is { } same && ((LuaTable)((LuaTable)same["progress"]!)["TargetMonster"]!).Array[2] is 1L,
            "Progress: whoever comes back for the missing enemies begins at the start");
        await Until(b);

        // The missing ones: chest, secret encounter and the activity of the day
        var daily = Activities.All.Single(x => x.Kind == Activities.Dungeon && x.IsFor(Levels.Last));
        var hero = game.PlayerForTest(pidA)!;
        hero.Items!.SetActivity(daily.Scheme, new(daily.Period(DateTime.Now), Enumerable.Range(0, 60).First(i => Activities.MapOf(new(0, i, 0)) == Small), 0));
        int left = (int)needed - 1;
        Beat(ia.Copy, e => !e.Npc.Boss && left-- > 0);
        step = await Until(a);
        Expect(News(step.Said, 10013) is [1, 1, 1, var most] && most == needed - 1 && !Box(step.Frames) && step.Said.All(m => m[0] is not 252L), "Progress: one enemy is missing, no chest yet");
        left = 1;
        Beat(ia.Copy, e => !e.Npc.Boss && left-- > 0);
        step = await Until(a);
        var secret = Dungeons.All[Small].Finale(3)!;
        Expect(step.Said.Any(m => m is [252L, 10013L, ..]) && Box(step.Frames) && Box((await Until(b)).Frames), "Progress: at 100 percent the last chest stands there for both");
        await Say(a, 97, new LuaTable().Set("x", hero.Place.X).Set("y", hero.Place.Y).Set("z", hero.Place.Z));
        await Until(a);
        Expect(Activities.IsReady(daily, hero.Items.ActivityOf(daily.Scheme)), "Progress: 100 percent counts for the activity of the day");
        Expect(Opened(step.Said) is { } last && Equals(last["ID"], 100131L) && game.FightForTest.On((int)ia.Copy).Any(e => e.Npc.Tid == secret.Bosses[0].Tid), "Progress: in time the secret encounter appears with its own line");
        Beat(ia.Copy, e => e.Npc.Boss);
        Expect(News((await Until(a)).Said, 100131) is [1], "Progress: the secret encounter is done");
        await Until(a);
        if (agenda && Agenda.All.Lines.GetValueOrDefault(Small)?.GetValueOrDefault(3) is { Length: 5 })
        {
            LuaTable? marks = null;
            var stands = game.PlaceForTest(pidA)!; // victories arrive with the next step
            await Say(a, 97, new LuaTable().Set("x", stands.X).Set("y", stands.Y).Set("z", stands.Z));
            for (int i = 0; i < 40 && marks?[3L << 32 | Small] is not 31L; i++) { await Task.Delay(50, all); marks = game.BagForTest(pidA) is { } bag ? Agenda.BeatenBy(bag) : null; }
            Expect(marks?[3L << 32 | Small] is 31L, $"Ziele: alle fünf Zeilen der Instanz sind für diese Woche abgehakt ({(marks is null ? "-" : Pickle.Dump(marks))})");
        }

        // Nobody finds the missing ones: they come to the last arena, until it is done
        foreach (var p in new[] { a, b }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
        await Say(a, Go(Small, 1));
        ia = await Arrive(a);
        await Say(b, Go(Small, 1));
        await Arrive(b);
        Beat(ia.Copy, e => e.Npc.Boss);
        float[] arena = Dungeons.StopsOf(Small, 1)[^1].Bosses[0].Place;
        Expect(!(await Until(a)).Said.Any(m => m[0] is 252L), "Progress: only the bosses are not enough");
        Game.GatherTime = 50;
        try
        {
            bool came = false, full = false, seen = false;
            for (int i = 0; i < 150 && !full; i++)
            {
                int near = Beat(ia.Copy, e => !e.Npc.Boss && Math.Abs(e.Home.X - arena[0]) + Math.Abs(e.Home.Y - arena[1]) < 3500);
                step = await Until(a);
                came |= near > 0;
                seen |= Hears(step.Said, "have come to the place of the last boss") && step.Frames.Any(f => f.Type == World.SyncEnter && f.Id > 6_000_000);
                full = step.Said.Any(m => m is [252L, 10011L, ..]);
                if (!full) await Task.Delay(200, all);
            }
            Expect(came && seen && full, "Progress: enemies that nobody finds come to the last arena, up to 100 percent");
        }
        finally { Game.GatherTime = null; }

        // Too late
        foreach (var p in new[] { a, b }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
        Game.SecretTime = 300;
        try
        {
            await Say(a, Go(Small, 7));
            ia = await Arrive(a);
            await Say(b, Go(Small, 7));
            await Arrive(b);
            Beat(ia.Copy, e => e.Npc.Tid == stops[0].Bosses[0].Tid);
            var told = new List<object?[]>();
            for (int i = 0; i < 40 && !Hears(told, "The time is over"); i++) { await Task.Delay(100, all); told.AddRange((await Until(a)).Said); }
            Expect(Hears(told, "The time is over") && Opened(told) is { } without && Equals(without["endtime"], 0L), "Progress: when the time is over the clock disappears");
            Beat(ia.Copy, e => !e.Npc.Boss);
            Beat(ia.Copy, e => e.Npc.Boss);
            step = await Until(a);
            Expect(step.Said.Any(m => m is [252L, 10017L, ..]) && game.FightForTest.On((int)ia.Copy).All(e => !e.Npc.Boss) && step.Frames.Any(f => f.Type == World.SyncEnter && Dungeons.LeadsOut(Small, f.Id, 7)),
                "Progress: too late there is no secret encounter, but the way out");
        }
        finally { Game.SecretTime = null; }

        // The secret enemy lives far below the last arena: the last portal leads there
        foreach (var p in new[] { a, b }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
        await Before(Apart);
        await Say(a, Go(Apart, 3));
        ia = await Arrive(a);
        var labyrinth = Dungeons.All[Apart];
        long lower = Quests.On(Apart).First(n => Dungeons.StopOf(Apart, n.Uid) == labyrinth.Stops.Length - 1).Uid, up = Quests.On(Apart).First(n => Dungeons.IsExit(Apart, n.Uid) && Math.Abs(n.Z - labyrinth.Hidden!.Gate[2]) < 1).Uid;
        Beat(ia.Copy, e => !e.Npc.Boss);
        Beat(ia.Copy, e => e.Npc.Boss);
        var shown = new List<(int Type, long Id)>();
        for (int i = 0; i < 100 && !shown.Contains((World.SyncEnter, lower)); i++) { await Task.Delay(100, all); shown.AddRange((await Until(a)).Frames); }
        Expect(shown.Contains((World.SyncEnter, lower)) && !shown.Contains((World.SyncEnter, up)) && game.FightForTest.On((int)ia.Copy).Count(e => e.Npc.Boss) == 1, "Lair: the way to the secret enemy opens, not yet the one out");
        async Task Near(float[] spot) { await Say(a, 97, new LuaTable().Set("x", (double)spot[0]).Set("y", (double)spot[1]).Set("z", (double)spot[2])); await Until(a); }
        await Near(labyrinth.Stops[^1].Gate);
        await Say(a, 11, lower);
        ib = await Arrive(a);
        Expect(ib.Copy == ia.Copy && Math.Abs(game.PlayerForTest(pidA)!.Place.Z - labyrinth.Hidden!.Arrive[2]) < 50, "Lair: the last portal leads to it");
        Beat(ia.Copy, e => e.Npc.Boss);
        shown.Clear();
        for (int i = 0; i < 50 && !shown.Contains((World.SyncEnter, up)); i++) { await Task.Delay(100, all); shown.AddRange((await Until(a)).Frames); }
        Expect(shown.Contains((World.SyncEnter, up)), "Lair: afterwards a portal of its own leads out");
        await Near(labyrinth.Hidden!.Gate);
        await Say(a, 11, up);
        await Arrive(a);
        Expect(game.PlayerForTest(pidA)!.Place.Map != Apart, "Lair: and one gets out");
        await Before(Small);
        foreach (var p in new[] { a, b }) { await Say(p, Go(Small, 3)); await Arrive(p); }

        // A raid that rolls for the equipment
        foreach (var p in new[] { a, b }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
        await Say(a, 181, 2);
        await Say(a, 263, 2);
        await Before(Raid);
        var first = Dungeons.StopsOf(Raid, 1)[0];
        int from = Dungeons.ChestAt(first.Chests, 1, Raid)?.Tid ?? first.Direct;
        long Shared() => Ask(dir, $"SELECT count(*) FROM character_dungeon_loot WHERE character_id IN ({pidA}, {pidB}) AND map = {Raid} AND source = {-from}");
        async Task<List<object?[]>> Raiding()
        {
            await Say(a, Go(Raid, 1));
            ia = await Arrive(a);
            await Say(b, Go(Raid, 1));
            await Arrive(b);
            Beat(ia.Copy, e => first.Bosses.Any(x => x.Tid == e.Npc.Tid));
            return (await Until(a)).Said;
        }
        var rolls = await Raiding();
        Expect(rolls.Count(m => m[0] is 37L) == 1 && (await Until(b)).Said.Any(m => m[0] is 37L), "Raid: need before greed opens one roll for two players");
        for (int i = 0; i < 40 && Shared() != 2; i++) await Task.Delay(100, all);
        Expect(Shared() == 2, "Raid: shared equipment counts for the week");
        foreach (var p in new[] { a, b }) { await Say(p, 115, 0, "!leave"); await Arrive(p); }
        await Say(a, 467, "scripts/system_modules/system_utilities/dungeon_enter.lua", "PlayerResetDungens", Raid, "x");
        await Until(a);
        long old = ia.Copy;
        Expect((await Raiding()).All(m => m[0] is not 37L) && ia.Copy != old, "Raid: whoever has had this boss gets no second roll");

        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
