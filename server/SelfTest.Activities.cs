using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The daily and weekly activities: their window, what counts, the reward and the reset.</summary>
static partial class SelfTest
{
    static async Task<bool> ActivityPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            Directory.CreateDirectory(dir);
            ActivityRules();
            await DailyLife(dir, new Accounts(dir), stop.Token);
            SignInRules();
            TitleRules();
            await TitleLife(Directory.CreateDirectory(Path.Combine(dir, "titles")).FullName, stop.Token);
            await SignInLife(Directory.CreateDirectory(Path.Combine(dir, "calendar")).FullName, stop.Token);
            ElixirRules();
            await ElixirLife(Directory.CreateDirectory(Path.Combine(dir, "elixirs")).FullName, stop.Token);
            Console.WriteLine("Teil Taten bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Taten FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static Activities.Activity ActivityFor(string kind, int level, int refresh = 0) => Activities.All.First(a => a.Kind == kind && a.IsFor(level) && (refresh == 0 || a.Refresh == refresh));

    static void ActivityRules()
    {
        Expect(Activities.All.Select(a => a.Scheme).Order().SequenceEqual([101, 187, 254, 274, 444, 445, 446, 453, 544, 545, 546]), "Activities: all eleven are there");
        foreach (var a in Activities.All)
            Expect(a.Money > 0 && a.Gifts.Length >= (a.Kind == Activities.Event ? 1 : 2) && a.Gifts.All(g => Items.Of(g.Item) is not null && g.Count > 0) && Activities.Given(a).Any() && a.Quests.All(q => q.Name.Length > 0 && q.Goals.Length <= 3)
                && a.Quests.All(q => q.Level <= Levels.Last) && a.Min <= a.Max && a.Refresh is >= 1 and <= 4, $"Activity {a.Key}: levels, reset and reward");
        var spirits = ActivityFor(Activities.Spirit, 74);
        Expect(spirits.Money == 12_540 && Activities.Given(spirits).Any(g => g == new Activities.Gift(Shops.SandalNote, 185)), "Activities: the reward is what the client says");
        foreach (var a in Activities.All)
            for (int level = a.Min; level <= a.Max; level++)
                for (long day = 739_000; day < 739_030; day++)
                {
                    var s = new Activities.State(day, Activities.Choose(a, day, level), 0);
                    if (a.Kind == Activities.Dungeon && !Dungeons.All.ContainsKey(Activities.MapOf(s)) || Activities.Full(a, s) is < 1 or >= Activities.Paid)
                        Expect(false, $"Activity {a.Key}: no goal at level {level}");
                }
        int[] Maps(int level) => [.. Enumerable.Range(739_000, 60).Select(d => Activities.MapOf(new(d, Activities.Choose(ActivityFor(Activities.Dungeon, level), d, level), 0))).Distinct().Order()];
        Expect(Maps(Levels.Last).SequenceEqual([1042, 1049]) && Maps(73).SequenceEqual([1001, 1002, 1028]) && Maps(49).SequenceEqual([1028]) && Maps(80) is { Length: > 2 } middle && !middle.Contains(1042),
            "Activities: the dungeons the client names, only those one may enter");
        var bag = Bag.From(null, 1);
        bag.SetActivity(187, new(739_250, 17, 5)); bag.SetActivity(274, new(739_250, 59, 9));
        bag = Bag.From(bag.Save(), 1);
        Expect(bag.ActivityOf(187) == new Activities.State(739_250, 17, 5) && bag.ActivityOf(274) == new Activities.State(739_250, 59, 9) && bag.ActivityOf(101) == default, "Activities: saved with the character");
    }

    static async Task DailyLife(string dir, Accounts accounts, CancellationToken all)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<List<object?[]>> Until(Peer p)
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
            }
        }
        static async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static async Task<List<object?[]>> Arrive(Peer p) { await Get(p, 772); await p.Send(World.ClientEnter, new byte[21]); return await Until(p); }
        static bool Began(List<object?[]> said, long quest) => said.Any(m => m is [636L, LuaTable t] && Equals(t["ID"], quest) && Equals(t["status"], 3L));
        static long[] Steps(List<object?[]> said, long quest) => [.. said.Where(m => m is [100L, LuaTable t] && Equals(t["ID"], quest)).Select(m => (long)((LuaTable)m[1]!)["status"]!)];
        static bool Over(List<object?[]> said, long quest) => said.Any(m => m is [480L, long id] && id == quest) && said.Any(m => m is [231L, long id, true] && id == quest);
        async Task<(Peer P, TcpClient Tcp)> Join()
        {
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Fleissig")!, IPAddress.Loopback), "Fleissig", all);
            p.WithActivities = p.WithBounties = true;
            return (p, tcp);
        }

        accounts.SetPassword("Fleissig", "ein gutes Wort", true);
        var (a, tcp) = await Join();
        await Say(a, 304, new LuaTable().Set("prop_base_name", "Fleissig").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
        long pid = (long)((LuaTable)(await Get(a, 628))[1]!)["pid"]!;
        await Say(a, 10, pid);
        var first = await Arrive(a);
        Expect(!first.Any(m => m is [154L, LuaTable t, ..] && t.Array.Any(q => Activities.Knows((long)((LuaTable)q!)["ID"]!))), "Activities: none at the beginning");
        var c = game.PlayerForTest(pid)!;
        var (hunt, dungeon, story, ghosts) = (ActivityFor(Activities.Bounty, 73), ActivityFor(Activities.Dungeon, 73), ActivityFor(Activities.Biography, 73), ActivityFor(Activities.Spirit, 73));
        Activities.Quest Now(Activities.Activity x) => Activities.QuestOf(x, c.Items!.ActivityOf(x.Scheme));
        Task<List<object?[]>> Open() => Do(a, 467, "scripts/common/shedule/activity_recommend.lua", "SendTableToClient");
        static bool Fills(object?[] m) => m is [714L, "PracticeRouteNew", "SetActivitiesTables", LuaTable];
        Task<List<object?[]>> Move() => Do(a, 97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z));

        var grown = await Do(a, 115, 0, "!level 37");
        Expect(new[] { hunt, dungeon, story, ghosts }.All(x => Began(grown, Now(x).Id)), "Activities: they begin with the level");
        var window = await Open();
        var templates = window.FirstOrDefault(m => m[0] is 67L)?[1] as LuaTable;
        var schemes = window.FirstOrDefault(m => m is [714L, "PracticeRouteNew", "SetActivitiesTables", LuaTable])?[3] as LuaTable;
        Expect(templates is not null && schemes?.Hash.Count(s => s.Value is LuaTable { Array.Count: > 0 }) == 4 + Activities.OnlyDescribed.Count(x => x.IsFor(73)) && new[] { hunt, dungeon, story, ghosts }.All(x => schemes[(long)x.Scheme] is LuaTable l && Equals(l.Array.Single(), (long)Now(x).Id) && templates[(long)Now(x).Id] is LuaTable)
            && window.Any(m => m is [744L, _, LuaTable v, ..] && v["\0\0PracticeRoute.Activity.world_boss.nFinishNumber"] is 0L), "Activities: the window gets its quests, their goals and the world bosses");
        Expect(first.Any(Fills) && grown.Any(Fills) && !(await Move()).Any(Fills) && Agenda.QuestsOfTheDay().Hash.All(p => schemes![p.Key] is LuaTable), "Activities: the list comes by itself on arrival and with a new level, with every group the client looks for");
        Expect(templates!.Hash.All(t => ((LuaTable)t.Value!)["Repeat"] is 2L), "Activities: they stay out of the list of quests, the window shows them");
        Expect(Activities.OnlyDescribed.Length >= 10 && Activities.OnlyDescribed.All(x => x.Money == 0 && x.Gifts.Length == 0 && x.Quests.Single().Description.Length > 10) && Activities.OnlyDescribed.Where(x => x.IsFor(73)).All(x =>
            schemes![(long)x.Scheme] is LuaTable { Array: [long told] } && templates[told] is LuaTable t && t["RewardMoney"] is 0L && t["Description"] is LText && t["TargetCustom1"] is null && !Began(grown, (int)told)),
            "Activities: the window tells what the arenas and the others are about, without a quest for them");
        Expect(((LuaTable)templates![(long)Now(hunt).Id]!)["TargetMonster3"] is LuaTable { } line && line["IDs"] is LuaTable && ((LuaTable)templates[(long)Now(ghosts).Id]!)["TargetCustom1"] is LuaTable three && three["Max"] is 3L,
            "Activities: the goals of the bounties and of the spirits");

        // The bounties: an enemy counts once, the reward comes once and only at the end
        long money = c.Items!.Money;
        Expect(!(await Do(a, 172, (long)Now(hunt).Id)).Any(m => m[0] is 480L) && c.Items.Money == money, "Activities: nothing for an unfinished one");
        var goals = Now(hunt).Goals;
        var trace = await Do(a, 382, (long)Now(hunt).Id, (long)goals[0].Map);
        Expect(trace.FirstOrDefault(m => m[0] is 528L) is [_, _, _, LuaTable where] && ((LuaTable)where["points"]!).Array.Count == goals.Count(g => g.Map == goals[0].Map), "Activities: the map shows the way");
        foreach (var g in new[] { goals[0], goals[0], goals[1], goals[2] }) c.Defeated.Enqueue((g.Tid, 60, 1));
        Expect(Steps(await Move(), Now(hunt).Id) is [3, 3, 4], "Activities: every enemy of a bounty counts once");
        money = c.Items.Money;
        int coins = c.Items.Count(Shops.DewCoin), tokens = c.Items.Count(Shops.Token);
        Expect(Over(await Do(a, 172, (long)Now(hunt).Id), Now(hunt).Id) && c.Items.Money == money + Config.Now.Money(hunt.Money) && c.Items.Count(Shops.DewCoin) == coins + 140 && c.Items.Count(Shops.Token) == tokens + 60, "Activities: the reward of the client");
        money = c.Items.Money;
        Expect(!(await Do(a, 172, (long)Now(hunt).Id)).Any(m => m[0] is 480L) && c.Items.Money == money, "Activities: only once");

        // The dungeon of the day and a biography
        int map = Activities.MapOf(c.Items.ActivityOf(dungeon.Scheme));
        c.Achieved.Enqueue((Activities.Dungeon, 1012));
        Expect(Steps(await Move(), Now(dungeon).Id).Length == 0, "Activities: another dungeon does not count");
        c.Achieved.Enqueue((Activities.Dungeon, map));
        c.Achieved.Enqueue((Activities.Biography, 1));
        var both = await Move();
        Expect(Steps(both, Now(dungeon).Id) is [4] && Steps(both, Now(story).Id) is [4], "Activities: the dungeon of the day and a biography");
        Expect(Over(await Do(a, 172, (long)Now(story).Id), Now(story).Id), "Activities: the biography is handed in");

        // The reset: what was taken begins anew, what nobody took is paid
        foreach (var x in new[] { hunt, dungeon }) c.Items.SetActivity(x.Scheme, c.Items.ActivityOf(x.Scheme) is var s ? s with { Period = s.Period - 7 } : default);
        long done = Now(hunt).Id;
        money = c.Items.Money;
        var renewed = await Open();
        Expect(renewed.Any(m => m is [231L, long id, false] && id == done) && Began(renewed, Now(hunt).Id) && Began(renewed, Now(dungeon).Id) && c.Items.Money == money + Config.Now.Money(dungeon.Money)
            && renewed.Any(m => m[0] is 378L && m[3] is string t && t.Contains("before the reset", StringComparison.Ordinal)), "Activities: after the reset they begin anew, a forgotten reward is paid");

        // Grown: other activities, and the biography stays done
        var older = await Do(a, 115, 0, "!level 38");
        Expect(older.Any(m => m is [372L, long id] && id == Now(ghosts).Id) && Began(older, Now(ActivityFor(Activities.Spirit, 74)).Id) && Began(older, Now(ActivityFor(Activities.Bounty, 74, 3)).Id)
            && !Began(older, Now(story).Id) && Activities.IsPaid(c.Items.ActivityOf(ActivityFor(Activities.Biography, 74).Scheme)), "Activities: a new level changes them, the same quest is not given twice");
        await Closes(game, tcp);
        (a, tcp) = await Join();
        using var closing = tcp;
        await Say(a, 10, pid);
        var back = await Arrive(a);
        c = game.PlayerForTest(pid)!;
        long told = Now(story).Id;
        Expect(back.FirstOrDefault(m => m[0] is 154L) is [_, LuaTable open, LuaTable bits] && open.Array.Count(q => Activities.Knows((long)((LuaTable)q!)["ID"]!)) == 4 && ((long)bits.Array[(int)((told - 1) / 64)]! >> (int)((told - 1) % 64) & 1) == 1,
            "Activities: after a new login the open ones and the finished one are known");
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
