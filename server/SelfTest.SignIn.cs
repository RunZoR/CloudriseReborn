using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The calendar: signing in, its blessing, the extra rewards of a round, the bell and the next day.</summary>
static partial class SelfTest
{
    static void SignInRules()
    {
        Expect(SignIn.BoxOf(new(2026, 12, 30, 12, 0, 0)) != SignIn.BoxOf(new(2027, 1, 2, 12, 0, 0)) && SignIn.BoxOf(new(2027, 1, 2, 5, 0, 0)) == SignIn.BoxOf(new(2026, 12, 30, 12, 0, 0)), "Calendar: another box on weekends, the day begins at six");
        foreach (var day in new DateTime[] { new(2026, 12, 30, 12, 0, 0), new(2027, 1, 2, 12, 0, 0) })
            Expect(Items.UseOf(SignIn.BoxOf(day)) is { } box && box.Gives.Any(g => g[0] == Shops.Attendance) && box.Gives.All(g => g[0] != 16794217), "Calendar: the boxes hold its currency and nothing without a use");
        Expect(SignIn.Extras.All(x => Items.Of(x.Item) is not null && x.Day is >= 1 and <= SignIn.Days), "Calendar: the extra rewards exist");
        Expect(SignIn.Blessings.All(b => Combat.BuffOf(b) is { Time: (int)SignIn.LuckTime, Changes.Length: 1 }), "Calendar: the blessings last a day and change something");
        Expect(Enumerable.Range(0, 200).All(_ => SignIn.Draw(SignIn.Cook, Random.Shared) != SignIn.Cook), "Calendar: the bell brings another blessing");
        var bag = Bag.From(null, 1);
        bag.BeginSignRound(1_800_000_000_000); bag.Sign(739_250); bag.Sign(739_252); bag.Bless(SignIn.Cook, 1_800_000_000_001); bag.TakeSignExtra(3);
        bag = Bag.From(bag.Save(), 1);
        Expect(bag is { SignRound: 1_800_000_000_000, SignedOn: 739_252, SignCount: 2, Blessing: SignIn.Cook, BlessedAt: 1_800_000_000_001 } && bag.HasSignExtra(3) && !bag.HasSignExtra(5), "Calendar: saved with the character");
        Expect(Enumerable.Range(-20, 41).All(id => bag.LessonOf(id) == 0), "Calendar: a sign-in does not count as a lesson");
        foreach (int id in Enumerable.Range(0, 5)) bag.SetLesson(id, 2);
        Expect(bag is { SignRound: 1_800_000_000_000, SignedOn: 739_252, SignCount: 2, Blessing: SignIn.Cook, BlessedAt: 1_800_000_000_001 }, "Calendar: lessons leave the sign-in alone");
        bag.BeginSignRound(1_900_000_000_000);
        Expect(bag.SignCount == 0 && !bag.HasSignExtra(3), "Calendar: a new round begins empty");
    }

    static async Task SignInLife(string dir, CancellationToken all)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var accounts = new Accounts(dir);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        const string script = "scripts/common/shedule/play_somethings_scheduler.lua", signed = "\0\0SignDaily.bTodaySign", round = "\0\0ActivityRun.DailySign_1.";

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
        static LuaTable? Values(List<object?[]> said) => said.LastOrDefault(m => m is [744L, _, LuaTable v, ..] && v[signed] is not null)?[2] as LuaTable;
        static bool Opens(List<object?[]> said) => said.Any(m => m is [714L, "ActivityRun", "OpenUI", 1L]);
        static (long Place, long Slot, long Uid) BellIn(Bag bag) => ((LuaTable)bag.Save()["items"]!).Array.Select(i => ((LuaTable)i!).Array).Where(i => i[3] is (long)SignIn.Bell).Select(i => ((long)i[0]!, (long)i[1]!, (long)i[2]!)).First();
        async Task<(Peer P, TcpClient Tcp)> Join()
        {
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Kalender")!, IPAddress.Loopback), "Kalender", all);
            p.WithBounties = p.WithCalendar = true;
            return (p, tcp);
        }

        accounts.SetPassword("Kalender", "ein gutes Wort", true);
        var (a, tcp) = await Join();
        await Say(a, 304, new LuaTable().Set("prop_base_name", "Kalender").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
        long pid = (long)((LuaTable)(await Get(a, 628))[1]!)["pid"]!;
        await Say(a, 10, pid);
        var first = await Arrive(a);
        Expect(Values(first)?[signed] is false && !Opens(first), "Calendar: a beginner is not asked");
        var c = game.PlayerForTest(pid)!;
        Task<List<object?[]>> Sign() => Do(a, 467, script, "OnPlaySomethingsSigninRequesting", new LuaTable());
        Task<List<object?[]>> Take(object? day) => Do(a, 467, "scripts/activities/activity_run.lua", "GetActivityRunReward", "DailySign_1", day);

        await Sign();
        Expect(c.Items!.SignedOn == 0, "Calendar: not before its level");
        await Do(a, 115, 0, "!level 20");
        var list = (await Do(a, 467, script, "RefreshRewardItem")).FirstOrDefault(m => m is [714L, "ActivityRun", "SetSignRewardTables", LuaTable])?[3] as LuaTable;
        Expect(list?.Array is [LuaTable one] && one["tSignRewards"] is LuaTable { Array.Count: SignIn.Days } days && SignIn.Extras.All(x => ((LuaTable)days.Array[x.Day - 1]!)["tid"] is long tid && tid == x.Item)
            && days.Array.Count(d => ((LuaTable)d!)["tid"] is 0L) == SignIn.Days - SignIn.Extras.Length, "Calendar: the window gets its list");

        // One sign-in a day, with a box and a blessing
        int Boxes() => c.Items!.Count(SignIn.BoxOf(DateTime.Now));
        var done = await Sign();
        var blessing = c.Items.Blessing;
        Expect(Values(done) is { } v && v[signed] is true && v[round + "State"] is 1L && v["\0\0SignDaily.FirstSignTime"] is long && v["\0\0Almanac.good1.dwBuffTID"] is long luck && luck == blessing
            && done.Any(m => m is [744L, _, _, false, LuaTable news] && news["AR_SignUpdate|" + signed] is true), "Calendar: signed in, the window is told");
        Expect(Boxes() == 1 && done.Any(m => m[0] is (long)Buffs.Begin && m.Contains((long)blessing)), "Calendar: the box and the blessing");
        await Sign();
        Expect(Boxes() == 1 && c.Items.SignCount == 1, "Calendar: only once a day");

        // The extra rewards: only for days that were reached, once
        int Slips() => c.Items!.Count(Shops.Attendance);
        int slips = Slips();
        foreach (var bad in new object?[] { 3L, 4L, -1L, "3", null }) await Take(bad);
        Expect(Slips() == slips, "Calendar: nothing for days that were not reached");
        for (int i = 2; i <= 5; i++) { c.Items.Sign(SignIn.Today(DateTime.Now) - 1); await Sign(); }
        Expect(c.Items.SignCount == 9, "Calendar: the days are counted");
        slips = Slips();
        var taken = await Take(3L);
        await Take(3L);
        Expect(Slips() == slips + 3 && Values(taken)?[round + "GetReward.3"] is true, "Calendar: an extra reward comes once");

        // The bell
        await Take(5L);
        Expect(c.Items.Count(SignIn.Bell) == 1, "Calendar: the bell is a reward");
        var (place, slot, uid) = BellIn(c.Items);
        blessing = c.Items.Blessing;
        var rung = await Do(a, 502, uid, place, slot);
        Expect(c.Items.Blessing != blessing && c.Items.Count(SignIn.Bell) == 0 && Values(rung)?["\0\0Almanac.good1.dwBuffTID"] is long other && other == c.Items.Blessing
            && rung.Any(m => m[0] is (long)Buffs.End) && rung.Any(m => m[0] is (long)Buffs.Begin && m.Contains((long)c.Items.Blessing)), "Calendar: the bell changes the blessing");

        game.FightForTest.HurtForTest(pid, pid, 1e9);
        Expect(game.FightForTest.DeathOf(pid) is not null && game.FightForTest.HasBuffForTest(pid, c.Items.Blessing), "Calendar: the blessing outlasts a defeat");

        // After a new login the blessing is there again, the window stays closed until the next day
        blessing = c.Items.Blessing;
        tcp.Close();
        await Task.Delay(300, all);
        (a, tcp) = await Join();
        await Say(a, 10, pid);
        var back = await Arrive(a);
        c = game.PlayerForTest(pid)!;
        Expect(!Opens(back) && Values(back)?[signed] is true && game.FightForTest.HasBuffForTest(pid, blessing), "Calendar: the blessing survives a new login");
        c.Items!.Bless(blessing, c.Items.BlessedAt - SignIn.LuckTime);
        c.Items.Sign(SignIn.Today(DateTime.Now) - 1);
        c.Items.BeginSignRound(c.Items.SignRound - SignIn.RoundTime);
        for (int i = 0; i < 7; i++) c.Items.Sign(SignIn.Today(DateTime.Now) - 1);
        c.Items.TakeSignExtra(3);
        await Do(a, 97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z));
        await Do(a, 115, 0, "!item 16778477 1"); // anything that saves the character
        tcp.Close();
        await Task.Delay(300, all);
        (a, tcp) = await Join();
        using var closing = tcp;
        await Say(a, 10, pid);
        var next = await Arrive(a);
        c = game.PlayerForTest(pid)!;
        Expect(Opens(next) && Values(next) is { } fresh && fresh[signed] is false && fresh[round + "State"] is 0L && fresh["\0\0SignDaily.FirstSignTime"] is false && !game.FightForTest.HasBuffForTest(pid, blessing), "Calendar: the next day it opens by itself, the round is over");
        (place, slot, uid) = BellIn(c.Items!);
        await Do(a, 502, uid, place, slot);
        Expect(c.Items!.Count(SignIn.Bell) == 1, "Calendar: the bell is not wasted without a blessing");
        slips = Slips();
        Expect(Values(await Sign())?[round + "State"] is 1L && Slips() == slips + 5 && c.Items.Count(SignIn.Bell) == 2, "Calendar: a new round, what was left of the old one is paid");
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
