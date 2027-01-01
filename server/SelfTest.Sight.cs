using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>Restart on the saved test data. Fifty players meet, split up and meet again on map 5.</summary>
    static async Task Crowd(string dir, CancellationToken stop, int count = 0, bool spread = false)
    {
        using var running = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var game = new Game(dir);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, running.Token);
        var clients = Enumerable.Range(0, count == 0 ? 50 : count).Select(_ => new TcpClient { NoDelay = true }).ToArray();
        try
        {
            var players = await Task.WhenAll(clients.Select(async (tcp, i) =>
            {
                await tcp.ConnectAsync((IPEndPoint)listener.LocalEndpoint, stop);
                var p = new Peer(tcp.GetStream(), stop);
                await p.Start();
                await p.Send(0, [.. new byte[22], .. Pickle.Pack("ticket", 0, $"bot{i}", 1, 1, "bot", "", 0, "x", "de")]);
                await p.Next(); await p.Next();
                Task Create(string name) => p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1)));
                if (count == 0 && i == 0)
                {
                    await Create("Tester");
                    Expect(Pickle.Unpack(await p.Next()) is [270L, 5391046069930669593L], "Name nach dem Neustart noch vergeben");
                }
                await Create($"Wanderer{i}");
                long pid = (long)((LuaTable)Pickle.Unpack(await p.Next())[1]!)["pid"]!;
                await p.Send(0xFF, Pickle.Pack(10, pid));
                if (Id(await p.Next()) != 772) throw new Exception("Testspieler kann die Karte nicht laden");
                await p.Send(World.ClientEnter, new byte[21]);
                return (Peer: p, Id: pid, Side: i % 2, Seen: new HashSet<long>());
            }));

            if (count != 0)
            {
                await MeasureLoad(game, players.Select(p => (p.Peer, p.Id)).ToArray(), spread, stop);
                return;
            }

            // First wait for every player's own move to be processed, then read the other players' changes too.
            Task Drain() => Task.WhenAll(players.Select(async player =>
            {
                var p = player.Peer;
                await p.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var frame = await p.Next();
                    if (p.LastType == World.TimeSync) break;
                    if (p.LastType == World.SyncEnter && frame[8] == 1 && !player.Seen.Add(BinaryPrimitives.ReadInt64LittleEndian(frame)))
                        throw new Exception("Testspieler erscheint doppelt");
                    if (p.LastType == World.SyncLeave && !player.Seen.Remove(BinaryPrimitives.ReadInt64LittleEndian(frame)))
                        throw new Exception("Unbekannter Testspieler verschwindet");
                }
            }));
            async Task Check(bool split, string what)
            {
                await Drain();
                await Drain();
                Expect(players.All(p => p.Seen.SetEquals(players.Where(o => !split || p.Side == o.Side).Select(o => o.Id))), what);
            }
            await Check(false, "50 Testspieler auf einer Karte sehen einander");
            foreach (bool split in new[] { true, false })
            {
                await Task.Delay(150, stop);
                var b = Place.Birth;
                await Task.WhenAll(players.Select(p => p.Peer.Send(0xFF, Pickle.Pack(97, new LuaTable()
                    .Set("x", b.X + (split ? p.Side * 30000 : 0)).Set("y", b.Y + p.Id % 50 * 10).Set("z", b.Z)))));
                await Check(split, split ? "zwei getrennte Gruppen zu je 25 Testspielern" : "alle 50 Testspieler wieder in Sichtweite");
            }
        }
        finally
        {
            running.Cancel();
            foreach (var tcp in clients) tcp.Dispose();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
        }
    }
}
