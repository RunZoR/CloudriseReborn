using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>Hints for beginners the server begins itself: when they come, end, come again after an interruption, and that every character has its own.</summary>
    static async Task Hinting(string dir, Accounts accounts, CancellationToken all)
    {
        static LuaTable Seen(long hint, long count) => new LuaTable().Set((long)Hints.Seen, new LuaTable().Set(hint, count));
        Expect(Hints.All.Count > 300 && Hints.All[Hints.Walk] is { Count: 1, Close: 38 } && Hints.IsDue(null, Hints.Walk, 37) && !Hints.IsDue(null, Hints.Walk, 38) && !Hints.IsDue(Seen(Hints.Walk, 1), Hints.Walk, 37)
            && Hints.IsDue(Seen(Hints.QuestList, 3), Hints.QuestList, 40) && !Hints.IsDue(Seen(Hints.QuestList, 4), Hints.QuestList, 40) && !Hints.IsDue(new LuaTable().Set(Hints.Off, true), Hints.Threat, 40),
            "Hints: number and level come from the client, switched off none is due");

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;

        static Task Say(Peer p, params object?[] m) => p.Send(World.ClientScript, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == World.ScriptFrame && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<List<object?[]>> Until(Peer p)
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType == World.ScriptFrame) said.Add(Pickle.Unpack(f));
            }
        }
        static async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static async Task<(List<object?[]> Said, LuaTable Place)> Arrive(Peer p)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            return (await Until(p), (LuaTable)m[3]!);
        }
        static long[] Begun(List<object?[]> said) => [.. said.Where(m => m[0] is (long)Hints.Started).Select(m => (long)m[1]!).Order()];
        static bool Ended(List<object?[]> said, long hint, long count) => said.Any(m => m is [(long)Hints.Ended, long h, long n] && h == hint && n == count);
        static async Task<long> Create(Peer p, string name)
        {
            await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
            return (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
        }

        accounts.SetPassword("Neuling", "ein gutes Wort", true);
        var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find("Neuling")!, IPAddress.Loopback), "Neuling", all);
        using var closing = tcp;
        p.WithHints = true;
        long pid = await Create(p, "Neuling");
        await Say(p, 10, pid);
        var (said, place) = await Arrive(p);
        long[] first = [Hints.Walk, Hints.Accept, Hints.Submit];
        Expect(first.All(Begun(said).Contains), $"Hints: a new character is told how to walk and how quests work ({string.Join(", ", Begun(said))})");
        LuaTable Moved(double by) => new LuaTable().Set("x", Convert.ToDouble(place["x"] ?? place.Array[0]) + by).Set("y", Convert.ToDouble(place["y"] ?? place.Array[1])).Set("z", Convert.ToDouble(place["z"] ?? place.Array[2]));
        Expect(!Ended(await Do(p, 97, Moved(100)), Hints.Walk, 1) && Ended(await Do(p, 97, Moved(700)), Hints.Walk, 1), "Hints: after a few steps the one about walking ends");
        async Task<List<object?[]>> Relog()
        {
            await p.Send(World.ClientLeave, []);
            await Say(p, 292);
            await Get(p, 228);
            await Say(p, 10, pid);
            return (await Arrive(p)).Said;
        }
        said = await Relog();
        Expect(!Begun(said).Contains(Hints.Walk) && Begun(said).Contains(Hints.Accept) && Begun(said).Contains(Hints.Submit), "Hints: after a relog a finished one stays away and an interrupted one comes again");
        Expect(Ended(await Do(p, Hints.End, Hints.Accept, false), Hints.Accept, 1), "Hints: the client ends the one about accepting quests");
        const int quest = 2932; // the first of the prologue, it ends at once and the next begins on its own
        var giver = Quests.On(Quests.All[quest].Map).First(n => n.Tid == Quests.All[quest].AcceptNpc);
        await Say(p, 115, 0, $"!map {Quests.All[quest].Map}");
        await Arrive(p);
        await Do(p, 97, new LuaTable().Set("x", (double)giver.X + 100).Set("y", (double)giver.Y).Set("z", (double)giver.Z));
        said = await Do(p, 307, quest);
        Expect(Begun(said).Contains(Hints.QuestList), $"Hints: the first accepted quest ({quest}) points at the list of quests");
        said = await Relog();
        Expect(!Begun(said).Contains(Hints.Accept) && Begun(said).Contains(Hints.Submit), "Hints: only what is unfinished comes again");
        await Do(p, 115, 0, "!level 2");
        said = await Relog();
        Expect(!first.Any(Begun(said).Contains), "Hints: from the second level on the first ones no longer come");

        accounts.SetPassword("Nachbar", "ein gutes Wort", false);
        var (other, tcpOther, _) = await Enter(at, accounts.Issue(accounts.Find("Nachbar")!, IPAddress.Loopback), "Nachbar", all);
        using var closingOther = tcpOther;
        other.WithHints = true;
        await Say(other, 10, await Create(other, "Nachbar"));
        Expect(first.All(Begun((await Arrive(other)).Said).Contains), "Hints: another new character gets all of them");
        stop.Cancel();
        await serve;
    }
}
