using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

static partial class SelfTest
{
    static void ElixirRules()
    {
        static Table Row(params (object Key, object? Value)[] fields) => fields.ToDictionary(f => f.Key, f => f.Value);
        var made = Content.ElixirContent(new Dictionary<string, Table>
        {
            ["medicine"] = Row((7L, Row(("collection_id", 1707L), ("buff_effect", 990701L), ("effect_value", 40L), ("init_max", 5000L), ("player_level", 73L), ("description", "L(\"+{1}\")"), ("level_cost", Row((3L, 80L), (1L, 100L), (2L, 100L))))),
                (21L, Row(("collection_id", 1721L), ("buff_effect", 990721L), ("init_max", 500L), ("description", "L(\"{1}%，每次从龙星阵复活时自动补充药力值\")"), ("level_cost", Row((1L, 100L))))), (22L, Row(("collection_id", 1722L), ("init_max", 500L)))),
            ["collection"] = Row((1707L, Row(("name", "L(\"七\")"), ("hierarchy", Row((1L, Row(("cd", 30000L))))), ("pub_cd", Row((1L, 5L), (2L, 6L)))))),
            ["public_cd"] = Row((5L, 1000L)),
        });
        Expect(made is [{ Id: 7, Collection: 1707, Buff: 990701, Worth: 40, Most: 5000, Level: 73, Cooldown: 30000, Together: [5], Refills: false, Name: "七", Text: "+{1}", Costs: [[1, 100], [3, 80]] }, { Id: 21, Refills: true, Cooldown: 0 }],
            "Elixirs: read from the tables of the client, one without a buff is left out");
        Expect(made[0].CostAt(2) == 100 && made[0].CostAt(109) == 80 && made[0].CostAt(0) == 0, "Elixirs: what a use takes goes by the level");
        Expect(Elixirs.Strength(21, 1) == 150 && Elixirs.Strength(21, 109) == 1050 && Elixirs.Strength(14, 80, 0.5) == 0.75 && Elixirs.Strength(20, 80, 0, "fMf2") == 0.2 && Elixirs.Strength(20, 80, 0, "fMf1") == 0.5 && Elixirs.Strength(15, 1) == 10000,
            "Elixirs: how strong those are that go by the level or are always the same");
        if (Elixirs.All.GetValueOrDefault(22) is not { } great || Elixirs.All.GetValueOrDefault(1) is not { } small) { Console.WriteLine("     the export has no elixirs"); return; }
        Expect(Elixirs.Strength(22, 100) == great.Worth && Math.Abs(Elixirs.Strength(22, 145) - great.Worth * 0.03) < 1e-9 && Elixirs.Strength(1, 73) == small.Worth && Math.Abs(Elixirs.Strength(1, 74) - small.Worth * 0.03) < 1e-9,
            $"Elixirs: {Elixirs.All.Count}, and those of an earlier time do little for whoever has outgrown them");
        Expect(Elixirs.All.Values.Select(e => e.Collection).Distinct().Count() == Elixirs.All.Count && Elixirs.All.Values.All(e => Elixirs.ByCollection(e.Collection) == e && e.CostAt(Levels.Last) > 0 && e.Most >= e.CostAt(Levels.Last)), "Elixirs: each has a number for its use and holds enough for one");
        Expect(Elixirs.All.Values.Where(e => e.Refills).Select(e => e.Id).SequenceEqual([21]) && Elixirs.ForClient(null) is { Hash: [{ Key: 21L, Value: LuaTable own }] } && own["dwValue"] is 500L && own["dwValueMax"] is 500L, "Elixirs: everybody has the one that a Dragonstar fills");
        var filled = Elixirs.With(new LuaTable().Set("x", 1L), great, 1_000_000);
        Expect(filled["x"] is 1L && Elixirs.Of(filled, great) == (great.Most, great.Most) && Elixirs.Of(Elixirs.With(filled, great, -5), great) == (0, great.Most) && Elixirs.Has(filled, great) && !Elixirs.Has(filled, small) && Elixirs.ForClient(filled).Hash.Count == 2,
            "Elixirs: never more than it holds, never less than nothing, and the rest of the character stays");
    }

    /// <summary>One character with its elixirs: used up, filled at a Dragonstar and by an item, still there after a new login.</summary>
    static async Task ElixirLife(string dir, CancellationToken all)
    {
        if (!Elixirs.All.TryGetValue(21, out var basic)) return;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var accounts = new Accounts(dir);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<(List<object?[]> Said, List<byte[]> Shown)> Until(Peer p)
        {
            var (said, shown) = (new List<object?[]>(), new List<byte[]>());
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, shown);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else shown.Add(f);
            }
        }
        static async Task<(List<object?[]> Said, List<byte[]> Shown)> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static async Task<(List<object?[]> Said, List<byte[]> Shown)> Arrive(Peer p) { await Get(p, 772); await p.Send(World.ClientEnter, new byte[21]); return await Until(p); }
        async Task<(Peer P, TcpClient Tcp)> Join() { var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Elixier")!, IPAddress.Loopback), "Elixier", all); p.WithElixirs = true; return (p, tcp); }

        accounts.SetPassword("Elixier", "ein gutes Wort", true);
        var (a, tcp) = await Join();
        await Say(a, 304, new LuaTable().Set("prop_base_name", "Elixier").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
        long pid = (long)((LuaTable)(await Get(a, 628))[1]!)["pid"]!;
        await Say(a, 10, pid);
        LuaTable? Kept(Connection of) => of.Selected![IStorage.PreferenceKey] as LuaTable;
        bool Tells(List<byte[]> shown, LuaTable? kept) { var frame = World.Elixirs(pid, Elixirs.ForClient(kept)); return shown.Any(s => s.AsSpan().SequenceEqual(frame)); }
        var first = await Arrive(a);
        var c = game.PlayerForTest(pid)!;
        Expect(Tells(first.Shown, null), "Elixirs: the window knows them on arrival (property 407)");

        var used = await Do(a, 85, basic.Collection);
        int cost = basic.CostAt(c.Items!.Level);
        Expect(Elixirs.Of(Kept(c), basic) == (basic.Most - cost, basic.Most) && Tells(used.Shown, Kept(c)), "Elixirs: a use takes some of the supply");
        Expect((basic.Cooldown == 0 || used.Said.Any(m => m is [(long)Cooldowns.Collection, var which, var time, long] && Equals(which, (long)basic.Collection) && Equals(time, (long)basic.Cooldown)))
            && (Buffs.KindOf(basic.Buff) is null || used.Said.Any(m => m[0] is (long)Buffs.Begin && m.Contains((long)basic.Buff))), "Elixirs: its buff begins and it rests (454)");
        if (basic.Cooldown > 1000)
        {
            await Do(a, 85, basic.Collection);
            Expect(Elixirs.Of(Kept(c), basic).Left == basic.Most - cost, "Elixirs: one that rests is not used");
        }
        foreach (var bad in new object?[] { 1700L, 1799L, -1L, 1L << 40, "x", null, basic.Collection + 1 }) await Do(a, 85, bad);
        Expect(Elixirs.Of(Kept(c), basic).Left == basic.Most - cost && Kept(c)![Elixirs.Key] is LuaTable { Hash.Count: 1 }, "Elixirs: senseless numbers and strange ones do nothing");

        c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, Elixirs.With(Kept(c), basic, cost - 1));
        used = await Do(a, 85, basic.Collection);
        Expect(Elixirs.Of(Kept(c), basic).Left == cost - 1 && used.Said.Any(m => m.OfType<string>().Any(t => t.Contains("empty"))), "Elixirs: an empty one says so");
        game.FightForTest.HurtForTest(pid, pid, 1e9);
        await Do(a, 467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", 3));
        await a.Send(World.ClientEnter, new byte[21]); // the way to the Dragonstar loads the map anew
        used = await Until(a);
        Expect(game.FightForTest.DeathOf(pid) is null && Elixirs.Of(Kept(c), basic).Left == basic.Most && Tells(used.Shown, Kept(c)), "Elixirs: full again after getting up at a Dragonstar");

        tcp.Close();
        await Task.Delay(300, all);
        (a, tcp) = await Join();
        await Say(a, 10, pid);
        await Arrive(a);
        c = game.PlayerForTest(pid)!;
        var stored = Kept(c);
        if (Items.Flasks.FirstOrDefault(f => Items.UseOf(f)!.Consume == 1 && Items.Of(f)?.Level <= c.Items!.Level) is > 0 and var flask)
        {
            var charge = Items.UseOf(flask)!.Elixirs![0];
            var filled = Elixirs.All[charge[0]];
            (long Uid, long Place, long Slot) Flask() => ((LuaTable)c.Items!.Save()["items"]!).Array.Select(i => ((LuaTable)i!).Array).Where(i => Equals(i[3], (long)flask)).Select(i => ((long)i[2]!, (long)i[0]!, (long)i[1]!)).First();
            await Do(a, 115, 0, $"!item {flask} 2");
            var (uid, place, slot) = Flask();
            used = await Do(a, 502, uid, place, slot);
            Expect(c.Items!.Count(flask) == 1 && Elixirs.Of(Kept(c), filled).Left == Math.Min(charge[1], filled.Most) && Tells(used.Shown, Kept(c)), $"Elixirs: item {flask} fills elixir {filled.Id}");
            stored = Kept(c);
            c.Selected = PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, Items.UseOf(flask)!.Elixirs!.Aggregate(Kept(c), (p, g) => Elixirs.With(p, Elixirs.All[g[0]], int.MaxValue)));
            await Task.Delay((Items.PauseOf(flask)?.Time ?? 0) is < 5000 and var rest ? rest + 200 : 200, all);
            await Do(a, 502, uid, place, slot);
            Expect(c.Items!.Count(flask) == 1, "Elixirs: nothing is used up for a full one");
        }
        else Console.WriteLine("     no item of the export fills an elixir");
        await Until(a);

        tcp.Close();
        await Task.Delay(300, all);
        (a, tcp) = await Join();
        using var closing = tcp;
        await Say(a, 10, pid);
        var back = await Arrive(a);
        Expect(Tells(back.Shown, Kept(game.PlayerForTest(pid)!)) && Pickle.Dump(Elixirs.ForClient(stored)) == Pickle.Dump(Elixirs.ForClient(Kept(game.PlayerForTest(pid)!))), "Elixirs: still the same after a new login");
        stop.Cancel();
        await serve;
    }
}
