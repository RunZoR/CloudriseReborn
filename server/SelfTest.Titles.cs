using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Titles: from an item, a quest and a merchant, wearing and taking off, what others see, the end of one that lasts a while.</summary>
static partial class SelfTest
{
    static void TitleRules()
    {
        Expect(Titles.All.Count > 500 && Titles.ByItem.Count > 300 && Titles.All.Values.Select(t => t.Place).Distinct().Order().SequenceEqual([1, 2]) && Titles.ByItem.Values.Concat(Titles.ByQuest.Values).All(Titles.All.ContainsKey), "Titles: read from the client");
        Expect(Titles.ByItem.All(i => Items.UseOf(i.Key)?.Title == i.Value), "Titles: every item that gives one can be used");
        var rewards = Items.AllRewards.Where(i => Titles.Of(i) != 0).Distinct().Count();
        Expect(rewards > 60, $"Titles: quests give {rewards}");
        int[] sold = [.. new[] { 21, 22, 23, 24, 25, 26, 33, 35, 38, 42, 43, 47, 48, 61, 11, 37, 51 }.SelectMany(Shops.GoodsOf).Where(g => Titles.Of(g) != 0)];
        Expect(sold.Length == 17 && sold.Distinct().Count() == 17, $"Titles: {sold.Length} merchants sell one");

        // Every kind of claim needs a number of its own. Two features written side by side have taken the same one before.
        int[] kinds = [.. typeof(Bag).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(int)).Select(f => (int)f.GetRawConstantValue()!).Where(n => n <= -10)];
        Expect(kinds.Length > 15 && kinds.Distinct().Count() == kinds.Length, "Claims: no two features share a number");
        var bag = Bag.From(null, 1);
        bag.AddTitle(24, Bag.ForGood); bag.AddTitle(201, 1_900_000_000_000); bag.WearTitle(1, 24); bag.SetLesson(24, 2); bag.Sign(739_250);
        bag = Bag.From(bag.Save(), 1);
        Expect(bag.TitleEnds(24) == Bag.ForGood && bag.TitleEnds(201) == 1_900_000_000_000 && bag.TitleAt(1) == 24 && bag.TitleAt(2) == 0 && bag.Titles().Count() == 2 && bag.LessonOf(24) == 2 && bag.SignedOn == 739_250, "Titles: saved with the character, apart from lessons and the calendar");
        bag.LoseTitle(24);
        Expect(bag.TitleEnds(24) == 0 && bag.TitleAt(1) == 0 && bag.TitleEnds(201) != 0, "Titles: a lost one is not worn any more");
    }

    static async Task TitleLife(string dir, CancellationToken all)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var accounts = new Accounts(dir);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Shown)> Until(Peer p)
        {
            var said = new List<object?[]>();
            var shown = new List<(int, byte[])>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, shown);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else shown.Add((p.LastType, f));
            }
        }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Shown)> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Shown)> Arrive(Peer p) { await Get(p, 772); await p.Send(World.ClientEnter, new byte[21]); return await Until(p); }
        static LuaTable Wearing(params int[] titles) { var t = new LuaTable(); foreach (int id in titles) t.Set((long)id, new LText(Titles.All[id].Name)); return t; }
        // The frame of an arrival has the same notation of the property inside, its number and all.
        static byte[] Inside(int[] titles) { var p = new Props(); p.Add(Titles.Worn, Wearing(titles)); return p.ToArray(); }
        static bool Told(List<(int Type, byte[] Frame)> shown, long pid, params int[] titles) => shown.Any(s => s.Type == World.SyncUpdate && s.Frame.AsSpan().SequenceEqual(World.Titled(pid, Wearing(titles))));
        static bool Tells(List<(int Type, byte[] Frame)> shown, long pid, params int[] titles) => shown.Any(s => s.Type == World.SyncEnter && BinaryPrimitives.ReadInt64LittleEndian(s.Frame) == pid && s.Frame.AsSpan().IndexOf(Inside(titles)) >= 0);
        static (long Uid, long Place, long Slot) In(Bag bag, int tid) => ((LuaTable)bag.Save()["items"]!).Array.Select(i => ((LuaTable)i!).Array).Where(i => i[3] is long t && t == tid).Select(i => ((long)i[2]!, (long)i[0]!, (long)i[1]!)).First();

        async Task<(Peer P, TcpClient Tcp)> Join(string name)
        {
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            p.WithTitles = true;
            return (p, tcp);
        }
        async Task<long> Make(Peer p, string name)
        {
            await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
            return (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
        }
        accounts.SetPassword("Titel", "ein gutes Wort", true);
        accounts.SetPassword("Zuschauer", "ein gutes Wort", true);
        var (a, tcp) = await Join("Titel");
        long pid = await Make(a, "Titel");
        await Say(a, 10, pid);
        var first = await Arrive(a);
        Expect(first.Said.Any(m => m is [(long)Titles.Whole, LuaTable { Hash.Count: 0 }]) && Tells(first.Shown, pid), "Titles: a beginner has none");
        var c = game.PlayerForTest(pid)!;
        var (b, other) = await Join("Zuschauer");
        using var watching = other;
        long viewer = await Make(b, "Zuschauer");
        await Say(b, 10, viewer);
        await Arrive(b);

        async Task<(List<object?[]> Said, List<(int Type, byte[] Frame)> Shown)> Use(int tid) { var (uid, place, slot) = In(c.Items!, tid); return await Do(a, 502, uid, place, slot); }
        const int PortraitVoucher = 16786986, Avatar = 357, FrameVoucher = 16844321, Frame = 105, FrameShop = 33;
        int originalIcon = (int)((long)c.Selected![Portraits.Property]! >> 16);
        Expect(originalIcon > 0 && Portraits.All[0].Frame && Items.UseOf(PortraitVoucher)?.Portrait == Avatar, "Portraits: starter icon, base frame and voucher come from the client tables");
        long packed = Portraits.Pack(Avatar, 0);

        // Another line of this server kept them with the settings of the character
        var moved = game.PlayerForTest(viewer)!;
        var settings = moved.Selected![IStorage.PreferenceKey] as LuaTable;
        moved.Selected = PlayerPreferences.With(moved.Selected, IStorage.PreferenceKey, PlayerPreferences.With(settings, "honors",
            new LuaTable().Set("portraits", new LuaTable().Set((long)Avatar, true).Set(65000L, true)).Set("portrait", Portraits.Pack(Avatar, Frame))));
        game.MovePortraits(moved);
        Expect(moved.Mall!.Wallet.PortraitIds.SequenceEqual([Frame, Avatar]) && moved.Items!.ChosenPortrait == Portraits.Pack(Avatar, Frame) && Equals(moved.Selected[Portraits.Property], Portraits.Pack(Avatar, Frame))
            && Honors.OldPortraits(moved.Selected[IStorage.PreferenceKey] as LuaTable) is null, "Portraits: those kept with the settings move to the account, the one shown stays, unknown ones are left out");
        await Do(a, Portraits.Select, Avatar, 0);
        await Do(a, Portraits.Select, originalIcon, Avatar);
        Expect(c.Items!.ChosenPortrait is null, "Portraits: locked and wrong-slot choices are refused");
        await Do(a, 115, 0, $"!item {PortraitVoucher} 2");
        var reward = await Use(PortraitVoucher);
        Expect(reward.Said.Any(m => m is [(long)Portraits.Unlocked, (long)Avatar]) && c.Items.Count(PortraitVoucher) == 1, "Portraits: a voucher is consumed and announces its unlock");
        Expect((await Use(PortraitVoucher)).Said.All(m => m is not [(long)Portraits.Unlocked, ..]) && c.Items.Count(PortraitVoucher) == 1, "Portraits: a duplicate voucher is retained");
        var savedPlace = c.Place;
        var frameSeller = Shops.On(3).First(s => s.Shop == FrameShop).Npc;
        int frameSlot = Array.IndexOf(Shops.GoodsOf(FrameShop), FrameVoucher) + 1;
        Expect(frameSlot > 0 && Items.UseOf(FrameVoucher)?.Portrait == Frame, "Portraits: the faction merchant offers a frame voucher");
        c.Place = savedPlace with { Map = 3, X = frameSeller.X, Y = frameSeller.Y, Z = frameSeller.Z };
        c.Items.Pay(10_000_000);
        await Do(a, 115, 0, $"!reputation {Shops.FactionOf(FrameShop)} 100000");
        Expect(Shops.Buy(c, frameSeller.Uid, FrameShop, frameSlot, 1) is null && c.Items.Count(FrameVoucher) == 1, "Portraits: the merchant sells the frame");
        c.Place = savedPlace;
        Expect((await Use(FrameVoucher)).Said.Any(m => m is [(long)Portraits.Unlocked, (long)Frame]), "Portraits: the frame voucher unlocks its frame");
        await Do(a, Portraits.Select, Avatar, 0);
        bool PortraitInUpdate(List<(int Type, byte[] Frame)> frames, long value) => frames.Any(f => f.Type == World.SyncUpdate && f.Frame.AsSpan().SequenceEqual(World.Portrait(pid, value)));
        Expect(c.Items.ChosenPortrait == packed && PortraitInUpdate((await Until(b)).Shown, packed), "Portraits: the peer receives the new icon");
        await Do(a, Portraits.Select, originalIcon, 0);
        Expect(PortraitInUpdate((await Until(b)).Shown, Portraits.Pack(originalIcon, 0)), "Portraits: the peer receives the starter icon again");
        packed = Portraits.Pack(Avatar, Frame);
        await Do(a, Portraits.Select, Avatar, Frame);
        Expect(PortraitInUpdate((await Until(b)).Shown, packed), "Portraits: icon and frame are selected together");
        const int Reward = 16782234, OfReward = 24, Weekly = 16778616, OfWeekly = 118, Womans = 16778052;
        int beside = Titles.ByItem.First(i => Titles.All[i.Value] is { Place: 2, Time: 0 } t && t.Fits(1)).Key, atSide = Titles.Of(beside);

        // From an item
        await Do(a, Titles.Wear, OfReward);
        Expect(c.Items!.TitleAt(1) == 0, "Titles: one that is not there cannot be worn");
        await Do(a, 115, 0, $"!item {Reward} 2");
        var got = await Use(Reward);
        Expect(got.Said.Any(m => m is [(long)Titles.Added, (long)OfReward, LuaTable { Hash.Count: 0 }]) && c.Items.TitleEnds(OfReward) == Bag.ForGood && c.Items.Count(Reward) == 1, "Titles: an item gives one for good");
        await Use(Reward);
        Expect(c.Items.Count(Reward) == 1, "Titles: a second one is not used up");
        await Do(a, 115, 0, $"!item {Womans} 1");
        await Use(Womans);
        Expect(c.Items.Count(Womans) == 1 && c.Items.TitleEnds(Titles.Of(Womans)) == 0, "Titles: one for another body is refused");

        // Worn, seen by others, one for each place
        await Until(b);
        await Do(a, Titles.Wear, OfReward);
        Expect(c.Items.TitleAt(1) == OfReward && Told((await Until(b)).Shown, pid, OfReward), "Titles: others see it");
        await Do(a, 115, 0, $"!item {beside} 1");
        await Use(beside);
        await Do(a, Titles.Wear, atSide);
        Expect(Told((await Until(b)).Shown, pid, OfReward, atSide), "Titles: one over the head and one beside the name");
        foreach (var bad in new object?[] { 0L, 3L, -1L, 1L << 40, "1", null }) { await Do(a, Titles.TakeOff, bad); await Do(a, Titles.Wear, bad); }
        Expect(c.Items.TitleAt(1) == OfReward && c.Items.TitleAt(2) == atSide, "Titles: senseless numbers change nothing");
        await Do(a, Titles.TakeOff, 2L);
        Expect(Told((await Until(b)).Shown, pid, OfReward) && c.Items.TitleAt(2) == 0 && c.Items.TitleEnds(atSide) != 0, "Titles: taken off, still owned");

        // For a week, longer with a second one, then over
        await Do(a, 115, 0, $"!item {Weekly} 2");
        long week = Titles.All[OfWeekly].Time, now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        got = await Use(Weekly);
        long ends = c.Items.TitleEnds(OfWeekly);
        Expect(got.Said.Any(m => m is [(long)Titles.Added, (long)OfWeekly, LuaTable about] && about["start_time"] is long from && about["exist_time"] is long lasts && from + lasts == ends) && Math.Abs(ends - now - week) < 30_000, "Titles: one for a week says until when");
        await Task.Delay((Items.PauseOf(Weekly)?.Time ?? 0) + 200, all);
        got = await Use(Weekly);
        Expect(got.Said.Any(m => m is [(long)Titles.Changed, (long)OfWeekly, LuaTable]) && c.Items.TitleEnds(OfWeekly) == ends + week, "Titles: a second one makes it last longer");
        await Do(a, Titles.Wear, OfWeekly);
        Expect(Told((await Until(b)).Shown, pid, OfWeekly), "Titles: another one takes the place");
        c.Items.AddTitle(OfWeekly, now - 1);
        c.LookedAround = 0;
        got = await Do(a, 97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z));
        Expect(got.Said.Any(m => m is [(long)Titles.Removed, (long)OfWeekly]) && Told((await Until(b)).Shown, pid) && c.Items.TitleEnds(OfWeekly) == 0, "Titles: over, and nobody sees it any more");

        await Do(a, Titles.Wear, OfReward);

        // After a new login, for oneself and for whoever is there
        tcp.Close();
        await Task.Delay(300, all);
        await Until(b);
        (a, tcp) = await Join("Titel");
        using var closing = tcp;
        await Say(a, 10, pid);
        var back = await Arrive(a);
        c = game.PlayerForTest(pid)!;
        var portraitProp = new Props();
        portraitProp.Add(Portraits.Active, packed);
        bool PortraitOnEntry(List<(int Type, byte[] Frame)> frames) => frames.Any(f => f.Type == World.SyncEnter && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == pid && f.Frame.AsSpan().IndexOf(portraitProp.ToArray()) >= 0);
        Expect(PortraitOnEntry(back.Shown) && c.Mall!.Wallet.HasPortrait(Avatar), "Portraits: selection and unlock survive reconnect");
        Expect(back.Said.Any(m => m is [(long)Titles.Whole, LuaTable list] && list[(long)OfReward] is LuaTable && list[(long)atSide] is LuaTable) && Tells(back.Shown, pid, OfReward), "Titles: still there and worn after a new login");
        var peerAfterRelog = (await Until(b)).Shown;
        Expect(Tells(peerAfterRelog, pid, OfReward), "Titles: whoever meets the player sees it");
        Expect(PortraitOnEntry(peerAfterRelog), "Portraits: the peer sees the saved portrait");

        // From a quest whose achievement has a title
        var (quest, deed) = Titles.ByQuest.First();
        const long NoQuest = 9_999_999; // the server looks at the quests after every answer
        await Do(a, 172, NoQuest);
        Expect(c.Items!.TitleEnds(deed) == 0, "Titles: not before the quest");
        c.Quests!.Done.Add(quest);
        got = await Do(a, 172, NoQuest);
        Expect(got.Said.Count(m => m is [(long)Titles.Added, long t, ..] && t == deed) == 1 && (await Do(a, 172, NoQuest)).Said.All(m => m is not [(long)Titles.Added, ..]), "Titles: a finished quest gives the one of its achievement once");

        // From the merchant of a faction, once and only with enough reputation
        var (map, seller, shop) = Travel.Stations.Values.Select(s => s.Place.Map).Distinct().SelectMany(m => Shops.On(m).Select(s => (Map: m, s.Npc, s.Shop)))
            .First(s => Shops.FactionOf(s.Shop) != 0 && Shops.CurrencyOf(s.Shop) == 0 && Shops.GoodsOf(s.Shop).Any(g => Titles.Of(g) != 0));
        int sold = Shops.GoodsOf(shop).First(g => Titles.Of(g) != 0), at = Array.IndexOf(Shops.GoodsOf(shop), sold) + 1;
        c.Place = c.Place with { Map = map, X = seller.X, Y = seller.Y, Z = seller.Z };
        c.Items.Pay(10_000_000);
        Expect(Shops.Buy(c, seller.Uid, shop, at, 1) is { } why && why.Contains("reputation") && c.Items.Count(sold) == 0, "Titles: a merchant asks for reputation");
        await Do(a, 115, 0, $"!reputation {Shops.FactionOf(shop)} 100000");
        long money = c.Items.Money;
        Expect(Shops.Buy(c, seller.Uid, shop, at, 1) is null && c.Items.Count(sold) == 1 && c.Items.Money < money, "Titles: a merchant sells one");
        Expect(Shops.Buy(c, seller.Uid, shop, at, 1) is not null && c.Items.Count(sold) == 1, "Titles: not a second one");
        c.Items.AddTitle(Titles.Of(sold), Bag.ForGood);
        c.Items.Remove(sold, 1);
        Expect(Shops.Buy(c, seller.Uid, shop, at, 1) is not null && c.Items.Count(sold) == 0, "Titles: nor one that is already there");
        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
        using var reopened = new Database(dir);
        var storedWallet = Wallet.From(reopened.LoadAccount("Titel"));
        Expect(Wallet.From(reopened.LoadAccount("Zuschauer")).PortraitIds.SequenceEqual([Frame, Avatar]) && reopened.People([viewer])[viewer].Portrait == Portraits.Pack(Avatar, Frame), "Portraits: moved ones are saved");
        Expect(storedWallet.HasPortrait(Avatar) && storedWallet.HasPortrait(Frame) && reopened.People([pid])[pid].Portrait == packed,
            "Portraits: account unlocks and the public choice persist after a database reopen");
    }
}
