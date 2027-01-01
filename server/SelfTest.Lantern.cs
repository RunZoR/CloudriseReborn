using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The Underworld Lantern: the spirits, the way into their realm and back, rewards, their limits and the mission.</summary>
static partial class SelfTest
{
    static async Task<bool> LanternPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            Directory.CreateDirectory(dir);
            SpiritRules();
            await SpiritHunt(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Laterne bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Laterne FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); Fight.SpiritsReturn = null; if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void SpiritRules()
    {
        Expect(Spirits.All.Count > 80 && Spirits.Realms.Keys.All(m => Spirits.All.Any(s => s.Map == m)), $"Spirits: {Spirits.All.Count} on all ten maps");
        var off = Spirits.All.Select(s => (s.Tid, s.Map, Off: Floor.At(s.Map, s.Place[0], s.Place[1], s.Place[2]) - s.Place[2])).Where(s => Math.Abs(s.Off) > 150).ToArray();
        Expect(off.Length == 0, "Spirits: all stand on the ground" + string.Concat(off.Select(s => $", {s.Tid} on {s.Map} {s.Off:0}")));
        foreach (var s in Spirits.All)
            if (s.Levels.Length != 3 || s.Template.Count == 0 || s.Again.Items.Length == 0 || s.Kind != 4 && (s.Core.Items.Length != 3 || s.Core.Times != 3))
                Expect(false, $"Spirit {s.Tid} on {s.Map}: levels or rewards are wrong");
        Expect(Spirits.All.GroupBy(s => s.Map).All(g => g.All(a => g.All(b => a == b || Math.Sqrt(Math.Pow(a.Place[0] - b.Place[0], 2) + Math.Pow(a.Place[1] - b.Place[1], 2)) >= 1500))), "Spirits: none stands next to another");
        Expect(Spirits.Realms.All(r => Spirits.RealmOf(r.Value) == r.Key && !Mounts.CanFlyOn(r.Key)) && Spirits.RealmOf(14) == 0 && Spirits.BodyOf(16) == 0, "Spirits: every realm belongs to one open map, nobody flies there");

        var raid = Spirits.All.First(s => s.Tid == 5226);
        Expect(raid.Rates.SequenceEqual([0, 4000, 6000]) && Spirits.Roll(raid, 1) == 2 && Spirits.Roll(raid, 4000) == 2 && Spirits.Roll(raid, 4001) == 3 && Spirits.Roll(raid, 6000) == 3, "Spirits: the difficulty follows the shares of the client");
        // In full as often as lantern, difficulty and list allow, then the small one, then nothing
        Expect(Spirits.RewardOf(raid, 3, 1, 0, 0) is (_, true) && Spirits.RewardOf(raid, 3, 1, 1, 0) is (_, false) && Spirits.RewardOf(raid, 3, 9, 2, 0) is (_, true) && Spirits.RewardOf(raid, 3, 9, 3, 0) is (_, false)
            && Spirits.RewardOf(raid, 2, 9, 2, 0) is (_, false) && Spirits.RewardOf(raid, 2, 9, 2, 99) is null, "Spirits: the full reward and the small one as the client reckons");
        var everywhere = Spirits.All.First(s => s.Kind == 4);
        Expect(Spirits.RewardOf(everywhere, 3, 9, 0, 0) is (_, false) && Spirits.Step(raid.Again.Items, 50)!.Single() == new Spirits.Gift(Shops.SandalNote, 1) && Spirits.Step(raid.Core.Items, 1)!.Single().Count == 15, "Spirits: the last entry of a list counts from there on");
        Expect(Spirits.LanternLevel(0) == 1 && Spirits.LanternLevel(3000) == 2 && Spirits.LanternLevel(Spirits.MostExperience) == 10, "Lantern: ten levels, and the gifts of the mission exist");

        var bag = Bag.From(null, 1);
        bag.CountSpirit(2538, 5226, true, 700); bag.CountSpirit(2538, 5226, false, 700); bag.CountSpirit(2538, 5226, false, 700);
        bag.LanternExperience = 3100; bag.LanternGift = true;
        bag = Bag.From(bag.Save(), 1);
        Expect(bag.SpiritsOf(2538, 5226, true, 700) == 1 && bag.SpiritsOf(2538, 5226, false, 700) == 2 && bag.SpiritsOf(2538, 5226, true, 707) == 0 && bag.LanternExperience == 3100 && bag.LanternGift,
            "Lantern: counts, experience and the gift are saved, a new week begins at nothing");
        bag.LanternGift = false;
        Expect(!Bag.From(bag.Save(), 1).LanternGift, "Lantern: the gift can be taken back");
    }

    static async Task SpiritHunt(string dir, Accounts accounts, CancellationToken all)
    {
        const int Body = 16, Realm = 2538;
        Fight.SpiritsReturn = 300;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id, Func<object?[], bool>? matches = null)
        {
            while (true)
                if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id) && (matches is null || matches(m))) return m;
        }
        // Everything up to the answer to a time request
        static async Task<(List<object?[]> Said, List<(int Type, long Id, byte[] Body)> Frames)> Until(Peer p)
        {
            var said = new List<object?[]>();
            var frames = new List<(int, long, byte[])>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else if (f.Length >= 8) frames.Add((p.LastType, BitConverter.ToInt64(f), f));
            }
        }
        static async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return (await Until(p)).Said; }
        static async Task<(long Map, double[] At, List<object?[]> Said, List<(int Type, long Id, byte[] Body)> Frames)> Arrive(Peer p)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            var (said, frames) = await Until(p);
            return ((long)((LuaTable)m[2]!)["scene_tid"]!, [.. ((LuaTable)m[3]!).Array.Take(3).Select(Convert.ToDouble)], said, frames);
        }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static bool Loads(List<object?[]> said) => said.Any(m => m[0] is 772L);
        static Task Use(Peer p) => Say(p, 85, Spirits.Lantern);
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, bool admin = false, long pid = 0)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }

        var (a, tcpA, pidA) = await Join("Sucherin", true);
        var (b, tcpB, pidB) = await Join("Zuschauer");
        using var closingB = tcpB;
        a.WithBounties = a.WithMall = a.WithActivities = a.WithLight = true; // the countdown is told with the message of the light
        var first = await Arrive(a);
        await Arrive(b);
        static bool Lists(List<object?[]> said) => said.Any(m => m is [587L, LuaTable all, ..] && all.Array.Any(x => x is LuaTable t && t.Array is [long id, ..] && id == Spirits.Lantern));
        Expect(!Lists(first.Said) && first.Said.Any(m => m is [744L, _, LuaTable v, ..] && v["\0\0JambuSystem.tRewardRecord.5226.nCoreCount"] is 0L), "Lantern: not there at the beginning, the counts are at zero");
        await Say(a, 115, 0, $"!map {Body}");
        var body = await Arrive(a);
        await Say(a, 115, 0, "!summon Zuschauer");
        await Arrive(b);
        await Use(b);
        var none = (await Until(b)).Said;
        Expect(body.Map == Body && !Loads(none) && Hears(none, "do not have the lantern"), "Lantern: refused without it");
        Expect((await Do(a, 115, 0, "!lantern on")).Any(m => m is [277L, long id, ..] && id == Spirits.Lantern), "Lantern: the client hears of the new collection");
        await Do(a, 115, 0, "!level 73");

        // In and out again, the other one stays behind
        await Use(a);
        var realm = await Arrive(a);
        Expect(realm.Map == Realm && Lists(realm.Said) && Enumerable.Range(0, 3).All(i => Math.Abs(realm.At[i] - body.At[i]) < 1), "Lantern: into the spirit realm, at the same spot");
        var standing = Quests.Enemies.GetValueOrDefault(Realm, []);
        var spirits = realm.Frames.Where(f => f.Type == World.SyncEnter && Spirits.Of(f.Id) is not null).ToArray();
        Expect(spirits.Length == Spirits.All.Count(s => s.Map == Realm) && spirits.All(f => f.Body[9] is >= 1 and <= 3) && standing.All(n => Spirits.Of(n.Uid) is null), "Spirits: all of the map are shown, with their difficulty");
        Expect((await Until(b)).Frames.Any(f => f.Type == World.SyncLeave) && !realm.Frames.Any(f => f.Type == World.SyncEnter && f.Id == pidB), "Lantern: who stays behind sees nobody there and is not seen");
        for (int i = 0; i < 60 && Ask(dir, $"SELECT map FROM characters WHERE id = {pidA}") != Body; i++) await Task.Delay(50, all);
        Expect(Ask(dir, $"SELECT map FROM characters WHERE id = {pidA}") == Body, "Lantern: what is saved is the place of the body");
        await Use(a);
        var back = await Arrive(a);
        Expect(back.Map == Body && Math.Abs(back.At[0] - body.At[0]) < 1 && Math.Abs(back.At[1] - body.At[1]) < 1, "Lantern: back to the body");
        await Say(a, 115, 0, "!map 14");
        await Arrive(a);
        await Use(a);
        var nowhere = (await Until(a)).Said;
        Expect(!Loads(nowhere) && Hears(nowhere, "no spirit realm"), "Lantern: nothing on a map without a realm");

        // A spirit for one player falls three times: once in full, as the lantern is new, then the small reward. The mission is complete with the third
        var prey = Spirits.All.First(s => s.Map == Realm && s.Kind == 0);
        long uid = 7_500_000 + 1 + Spirits.All.ToList().IndexOf(prey);
        await Say(a, 115, 0, $"!lantern {prey.Tid}");
        var hunt = await Arrive(a);
        Expect(hunt.Map == Realm, "Lantern: the command leads to a spirit");
        var position = new LuaTable().Set("x", hunt.At[0]).Set("y", hunt.At[1]).Set("z", hunt.At[2]);
        long Notes() => Ask(dir, $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {pidA} AND item_id = {Shops.SandalNote}");
        long Wallet() => Ask(dir, $"SELECT money FROM characters WHERE id = {pidA}");
        long before = Wallet();
        var heard = new List<object?[]>();
        var seen = new List<(int Type, long Id, byte[] Body)>();
        string record = $"\0\0JambuSystem.tRewardRecord.{prey.Tid}.";
        bool IsReward(object?[] m) => m is [744L, _, LuaTable values, ..] && values[record + "nCoreCount"] is long;
        int Rewards() => heard.Count(IsReward);
        int Returns() => seen.Count(f => f.Type == World.SyncEnter && f.Id == uid);
        // Exercise the real defeat and reward path without depending on combat damage or how long the spirit lives.
        for (int defeat = 1; defeat <= 3; defeat++)
        {
            game.FightForTest.Slay(uid, pidA);
            for (int i = 0; i < 200 && (Rewards() < defeat || defeat < 3 && Returns() < defeat); i++)
            {
                await Say(a, 97, position); // the regular position message processes pending rewards
                var (said, frames) = await Until(a);
                heard.AddRange(said);
                seen.AddRange(frames);
                if (Rewards() < defeat || defeat < 3 && Returns() < defeat) await Task.Delay(50, all);
            }
            Expect(Rewards() == defeat, $"Spirits: reward after defeat {defeat}");
            if (defeat < 3) Expect(Returns() == defeat, $"Spirits: return after defeat {defeat}");
        }
        var told = heard.Where(IsReward).Select(m => (LuaTable)m[2]!).ToArray();
        Expect(told.Length == 3 && told[0][record + "nCoreCount"] is 1L && told[2][record + "nCoreCount"] is 1L && told[2][record + "nRepeatCount"] is 2L, "Spirits: once in full with a new lantern, then the small reward");
        Expect(heard.Any(m => m is [490L, (long)Realm, LuaTable v] && v[$"JambuBossReviveInfo.{prey.Tid}.qwReviveTimeStamp"] is long && Equals(v[$"JambuBossReviveInfo.{prey.Tid}.fX"], (double)prey.Place[0])), "Spirits: the map counts down to the return");
        Expect(heard.Any(m => m is [558L, long lantern, 1L, long grown] && lantern == Spirits.Lantern && grown == prey.Core.Lantern[0]), "Lantern: it gathers experience");
        var mission = Activities.All.Single(x => x.Kind == Activities.Spirit && x.IsFor(Levels.Last));
        long task = mission.Quests[0].Id;
        for (int i = 0; i < 40 && heard.Count(m => m is [100L, LuaTable t] && Equals(t["ID"], task)) < 3; i++) { await Task.Delay(50, all); heard.AddRange((await Until(a)).Said); }
        Expect(heard.Where(m => m is [100L, LuaTable t] && Equals(t["ID"], task)).Select(m => (long)((LuaTable)m[1]!)["status"]!).SequenceEqual([3, 3, 4]), "Lantern: three spirits fulfil the activity of the half week");
        Expect((await Do(a, 172, task)).Any(m => m is [480L, long id] && id == task), "Lantern: its reward is taken from the window");
        int expected = prey.Core.Items[0][0].Count + prey.Again.Items[0][0].Count + prey.Again.Items[1][0].Count + 185;
        for (int i = 0; i < 60 && Notes() != expected; i++) await Task.Delay(50, all);
        Expect(Notes() == expected && Wallet() >= before + mission.Money, $"Spirits: the notes of all three and of the mission are saved ({Notes()} of {expected})");
        Expect(Ask(dir, $"SELECT points FROM character_reputations WHERE character_id = {pidA} AND faction_id = {Spirits.Faction}") >= prey.Core.Reputation[0], "Spirits: reputation with those who carry the lantern");

        // Falling there means standing up there, at the travel point. After a new login the player is with its body
        await Say(a, World.Unstuck);
        await Get(a, 714, m => m is [714L, "RevivePanel", "Open", ..]);
        await Say(a, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 3));
        var risen = await Arrive(a);
        var station = Travel.Command($"!map {Body}", 0)!;
        Expect(risen.Map == Realm && Math.Abs(risen.At[0] - station.X) < 1 && Math.Abs(risen.At[1] - station.Y) < 1, "Lantern: revival at the travel point, still in the realm");
        await Use(a);
        Expect((await Arrive(a)).Map == Body, "Lantern: back without a known place of the body");
        await Use(a);
        await Arrive(a);
        await Closes(game, tcpA);
        var (again, tcpAgain, _) = await Join("Sucherin", true, pidA);
        using var closingA = tcpAgain;
        again.WithBounties = again.WithMall = true;
        var returned = await Arrive(again);
        Expect(returned.Map == Body && Lists(returned.Said) && returned.Said.Any(m => m is [744L, _, LuaTable v, ..] && v[record + "nCoreCount"] is 1L), "Lantern: after a new login with the body, lantern and counts are kept");
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
    }
}
