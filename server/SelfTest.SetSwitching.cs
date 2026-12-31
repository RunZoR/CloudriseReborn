using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Switching the sets of equipment over the connection. With a server of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> SetPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            Directory.CreateDirectory(dir);
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            SuiteRules();
            await SuiteEffects();
            await SuitesWorn(game, (IPEndPoint)listener.LocalEndpoint, accounts, dir, stop.Token);
            var bag = await Changing(game, (IPEndPoint)listener.LocalEndpoint, accounts, stop.Token);
            Expect(!serve.IsCompleted, "Sets: der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            using (var saved = new Database(dir))
            {
                var actor = saved.Load("Sets").Single();
                var kept = Bag.From((LuaTable)actor[IStorage.ItemKey]!, 1, (actor[IStorage.PreferenceKey] as LuaTable)?[Bag.RestKey] as LuaTable);
                Expect(Pickle.Dump(kept.SetNames()) == Pickle.Dump(bag.SetNames()), "Sets: Namen und Reihenfolge stehen in der Datenbank");
            }
            Console.WriteLine("Teil Sets bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Sets FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static async Task<Bag> Changing(Game game, IPEndPoint address, Accounts accounts, CancellationToken stop)
    {
        const int Hand = 11, First = Bag.FirstSet, Second = First + 1, Third = First + 2, Pack = Bag.Pack;
        accounts.SetPassword("Sets", "ein gutes Wort", true);
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        async Task<(List<object?[]> Said, List<byte[]> Updates)> Until(Peer p)
        {
            var (said, updates) = (new List<object?[]>(), new List<byte[]>());
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, updates);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
                if (p.LastType == World.SyncUpdate) updates.Add(f);
            }
        }
        async Task<(List<object?[]> Said, List<byte[]> Updates)> Do(Peer p, params object?[] m) { await p.Send(0xFF, Pickle.Pack(m)); return await Until(p); }
        async Task<(Peer P, TcpClient Tcp, long Pid, LuaTable All)> Join(long pid = 0)
        {
            var (p, tcp, _) = await Enter(address, accounts.Issue(accounts.Find("Sets")!, IPAddress.Loopback), "Sets", stop);
            if (pid == 0)
            {
                await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", "Wechsel").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1)));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await p.Send(0xFF, Pickle.Pack(10, pid));
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            return (p, tcp, pid, (LuaTable)(await Get(p, 399))[1]!);
        }
        static object?[]? Of(List<object?[]> all, long id) => all.LastOrDefault(m => Equals(m[0], id));
        static Dictionary<int, LuaTable> In(LuaTable all, int place) => all[(long)place] is LuaTable t
            ? t.Array.Select((x, i) => (Slot: i + 1L, x)).Concat(t.Hash.Select(h => (Slot: (long)h.Key, x: h.Value))).Where(e => e.x is LuaTable).ToDictionary(e => (int)e.Slot, e => (LuaTable)e.x!) : [];
        static Dictionary<int, LuaTable> Bagged(LuaTable all) => all["pack"] is LuaTable t ? In(new LuaTable().Set((long)Bag.Pack, t), Bag.Pack) : [];

        var (player, tcp, pid, before) = await Join();
        await Until(player);
        int weapon = (int)(long)In(before, First)[Hand]["tid"]!;
        long mine = (long)In(before, First)[Hand]["uid"]!;

        // A second set with a weapon of its own and nothing else: every other piece is missing there
        var (said, _) = await Do(player, 115, 0, $"!item {weapon} 1");
        var made = (LuaTable)((LuaTable)Of(said, 12)![1]!).Array[0]!;
        long spare = (long)((LuaTable)made["crt"]!)["uid"]!, at = (long)made["slot"]!;
        (said, _) = await Do(player, 258, spare, Pack, at, Second, Hand);
        Expect(Of(said, 611) is not null, "Sets: ein Teil in das zweite Set gelegt");

        // A piece above the character's level is refused
        int high = Equips.All.First(k => k >> 24 == 5 && Items.For(k, 1) && Items.Of(k) is { } t && t.Level > Levels.First && (t.Slots & 1 << Hand) != 0);
        (said, _) = await Do(player, 115, 0, $"!item {high} 1");
        made = (LuaTable)((LuaTable)Of(said, 12)![1]!).Array[0]!;
        long strong = (long)((LuaTable)made["crt"]!)["uid"]!, where = (long)made["slot"]!;
        (said, _) = await Do(player, 258, strong, Pack, where, Third, Hand);
        Expect(Of(said, 611) is null && Of(said, 12) is not null, "Sets: was die Stufe noch nicht erlaubt, kommt in kein Set");

        // Names and order. The list is what the window shows, its positions are the numbers in the messages
        var bag = Bag.From(null, 1);
        bag.NameSet(1, "Alltag", "A");
        bag.NameSet(2, "Kampf", "K");
        await Do(player, 298, 1, "Alltag", "A");
        var (_, updates) = await Do(player, 298, 2, "Kampf", "K");
        Expect(updates.Any(u => u.AsSpan().SequenceEqual(World.SetNames(pid, bag))), "Sets: zwei Sets benannt");
        bag.OrderSets(2, true);
        (_, updates) = await Do(player, 337, 2, true);
        Expect(updates.Any(u => u.AsSpan().SequenceEqual(World.SetNames(pid, bag))) && Convert.ToInt64(((LuaTable)bag.SetNames().Array[0]!)["loc"]) == Second, "Sets: das zweite steht jetzt oben");
        bag.NameSet(1, "Boss", "B");
        (_, updates) = await Do(player, 298, 1, "Boss", "B");
        Expect(updates.Any(u => u.AsSpan().SequenceEqual(World.SetNames(pid, bag))) && Convert.ToInt64(((LuaTable)bag.SetNames().Array[0]!)["loc"]) == Second, "Sets: Umbenennen trifft das Set an dieser Stelle der Liste");
        Expect((await Do(player, 337, 1, true)).Updates.Count == 0 && (await Do(player, 337, 6, false)).Updates.Count == 0 && (await Do(player, 337, 99, false)).Updates.Count == 0, "Sets: über das Ende der Liste hinaus passiert nichts");

        // Switching a piece that is in no second set moves nothing, so a full bag does not matter
        (said, _) = await Do(player, 115, 0, $"!item {weapon} 30");
        (said, _) = await Do(player, 127, Second);
        Expect(Of(said, 35)?[1] is (long)Second && Of(said, 12) is null && Of(said, 611) is null, "Sets: Wechsel bei voller Tasche, kein Gegenstand bewegt sich");
        (said, _) = await Do(player, 127, Third);
        Expect(Of(said, 35)?[1] is (long)Third, "Sets: ein leeres Set lässt sich anlegen");
        await Do(player, 127, Second);

        // A piece that belongs to two sets comes along, from one set straight into the other, even with a full bag
        (said, _) = await Do(player, Bag.ShareSet, Hand, Third, false);
        (said, _) = await Do(player, 127, Third);
        Expect(Of(said, 35)?[1] is (long)Third && Of(said, 611) is [_, (long)Second, (long)Hand, (long)Third, (long)Hand, ..], "Sets: ein geteiltes Teil kommt trotz voller Tasche mit");
        await Do(player, 127, Second);

        // In a fight and after a defeat the set stays
        var foe = game.FightForTest.Add(new Quests.Npc(615, 900_005_001, 0, 0, 0, 0, [], Levels.First), 3);
        game.FightForTest.Provoke(foe, pid);
        (said, _) = await Do(player, 127, First);
        Expect(Of(said, 35) is null, "Sets: kein Wechsel im Kampf");
        game.FightForTest.Appease(pid);
        game.FightForTest.Fall(pid);
        (said, _) = await Do(player, 127, First);
        Expect(Of(said, 35) is null, "Sets: kein Wechsel am Boden");
        game.FightForTest.Rise(pid);

        // Everything is there again after signing in once more, each thing exactly once
        tcp.Dispose();
        var (again, tcpAgain, _, after) = await Join(pid);
        using var closing = tcpAgain;
        Expect(after["cur_loc"] is (long)Second && In(after, Second) is { Count: 1 } two && (long)two[Hand]["uid"]! == spare && (long)In(after, First)[Hand]["uid"]! == mine,
            "Sets: getragenes Set und beide Waffen nach dem Neuanmelden");
        var uids = Enumerable.Range(First, Bag.Sets).SelectMany(n => In(after, n).Values).Concat(Bagged(after).Values).Select(i => (long)i["uid"]!).ToArray();
        Expect(uids.Distinct().Count() == uids.Length && uids.Count(u => u == mine || u == spare || u == strong) == 3, "Sets: nichts verdoppelt, nichts verloren");
        await Until(again);
        return bag;
    }
}
