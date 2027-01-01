using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The gate of Chou Prison and its two switches, played by one player.</summary>
static partial class SelfTest
{
    static async Task Gates(string dir, Accounts accounts, CancellationToken all)
    {
        const int Prison = 1003, Li = 199, Mode = 2;
        if (Barriers.Of(Prison, Mode) is not { } b) { Console.WriteLine("     no gate in this export"); return; }
        Quests.Npc[] pieces = [.. Enumerable.Range(0, 3).Select(n => Barriers.Piece(Prison, b, n))];
        var guards = Barriers.Guards(Prison, Mode);
        var groups = Dungeons.Enemies(Prison, Mode, 3, 3).Where(n => n.Walks is { } w && guards.Contains(w.Round)).ToArray();
        Expect(guards.Length is >= 1 and <= 3 && groups.Length == guards.Length * 3 && groups.All(n => n.Size > Dungeons.Enemies(Prison, Mode, 3, 3).First(o => !o.Boss && o.Walks is null).Size), $"Tor: neben den Schaltern gehen {guards.Length} stärkere Streifen");
        Expect(Dungeons.Crowd(Prison, Mode, 3, 3) == Dungeons.Enemies(Prison, Mode, 3, 3).Count(n => !n.Boss && n.Uid > 6_000_000 && n.From == "guess"), "Tor: sie zählen für den Fortschritt mit");

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        double scale = Game.CastScale;
        try
        {
            Directory.CreateDirectory(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            accounts.SetPassword("Pforte", "ein gutes Wort", true);
            var (p, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Pforte")!, IPAddress.Loopback), "Pforte", all);
            using var closing = tcp;
            Task Say(params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
            async Task<object?[]> Get(long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
            var there = new HashSet<long>();
            // Everything the server has said so far. Whoever sees a cutscene skips it, whoever is set down elsewhere arrives there.
            async Task<List<object?[]>> Hear()
            {
                var said = new List<object?[]>();
                await p.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var f = await p.Next();
                    if (p.LastType == World.TimeSync) return said;
                    if (p.LastType == World.SyncEnter) there.Add(BinaryPrimitives.ReadInt64LittleEndian(f));
                    if (p.LastType == World.SyncLeave) for (int i = f.Length % 8 == 0 ? 0 : 4; i + 8 <= f.Length; i += 8) there.Remove(BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(i)));
                    if (p.LastType != 0) continue;
                    var m = Pickle.Unpack(f);
                    said.Add(m);
                    if (m is [289L, ..]) await Say(303, true);
                }
            }
            static bool Tells(List<object?[]> said, string text) => said.Any(m => m.OfType<string>().Any(s => s.Contains(text)) || m.OfType<LuaTable>().Any(t => Pickle.Dump(t).Contains(text)));
            static (double X, double Y)? Lifted(List<object?[]> said) => said.LastOrDefault(m => m is [772L, ..])?.OfType<LuaTable>().LastOrDefault(t => t.Array.Count == 4) is { } at ? (Convert.ToDouble(at.Array[0]), Convert.ToDouble(at.Array[1])) : null;
            async Task<List<object?[]>> Step(double x, double y, double z) { await Say(97, new LuaTable().Set("x", x).Set("y", y).Set("z", z)); await Task.Delay(60, all); return await Hear(); }
            async Task<bool> Click(int piece, string answer)
            {
                await Say(11, pieces[piece].Uid);
                var heard = await Hear();
                for (int i = 0; i < 100 && !Tells(heard, answer); i++) { await Task.Delay(50, all); heard.AddRange(await Hear()); }
                return Tells(heard, answer);
            }
            async Task<int> Arrive() { int uid = (int)(long)((LuaTable)(await Get(772))[2]!)["scene_uid"]!; await p.Send(World.ClientEnter, new byte[21]); await Hear(); return uid; }

            await Say(304, new LuaTable().Set("prop_base_name", "Pforte").Set("prop_base_vocation", 3).Set("prop_base_skeleton", 1));
            long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await Say(10, pid);
            await Arrive();
            await Say(115, 0, "!level 73");
            await Say(115, 0, $"!dungeon {Prison} {Mode}");
            int scene = await Arrive();
            Enemy Boss(int on) => game.FightForTest.On(on).Single(e => e.Npc.Tid == Li);
            Expect(pieces.All(n => there.Contains(n.Uid)) && Boss(scene).Airy, "Tor: es ist zu, mit zwei Schaltern, und der Boss dahinter wartet");
            var held = await Step(-12000, 10900, 1030);
            Expect(Lifted(held) is { } back && back.X > b.At[0] && Tells(held, "The gate is locked"), "Tor: niemand kommt daran vorbei");
            Expect(Lifted(await Step(-12000, 10900, 170)) is null && await Click(0, "2 switches open it"), "Tor: ein Stockwerk tiefer schon, und ein Klick sagt, was fehlt");
            Game.CastScale = 0.05;
            await Step(b.Switches[0][0] + 100, b.Switches[0][1], b.Switches[0][2]);
            Expect(await Click(1, "One more") && Boss(scene).Airy && await Click(1, "already") && await Click(0, "One more switch"), "Tor: ein Schalter reicht nicht");
            await Step(b.Switches[1][0] + 100, b.Switches[1][1], b.Switches[1][2]);
            Expect(await Click(2, "is open") && !there.Contains(pieces[0].Uid) && there.Contains(pieces[1].Uid) && !Boss(scene).Airy, "Tor: mit dem zweiten geht es auf");
            Expect(Lifted(await Step(-12000, 10900, 1030)) is null, "Tor: und der Weg ist frei");
            await Say(115, 0, "!again"); // close to the boss: whoever only looks at a fight has no gate in the way
            int next = await Arrive();
            Expect(next != scene && !Boss(next).Airy && !there.Contains(pieces[0].Uid), "Tor: wer gleich zum Boss geht, findet es offen");
        }
        finally { Game.CastScale = scale; await stop.CancelAsync(); }
    }
}
