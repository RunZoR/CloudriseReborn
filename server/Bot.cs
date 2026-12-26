using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>
/// A second player without a game window, for testing: logs in like the client and walks in circles
/// around the birth place, pausing every few seconds. Start: CloudriseReborn --bot [--account name] [--ticket ticket]
/// </summary>
static class Bot
{
    public static async Task Run(int port, string account, string ticket, CancellationToken stop)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, port, stop);
        var c = new SelfTest.Peer(tcp.GetStream(), stop);
        await c.Start();
        await c.Send(0, [.. new byte[22], .. Pickle.Pack(ticket, 0, account, 1, 1, "bot", "", 0, "x", "de")]);
        await c.Next(); await c.Next();
        await c.Send(0xFF, Pickle.Pack(292));
        var actors = ((LuaTable)Pickle.Unpack(await c.Next())[2]!).Array;
        if (actors.Count == 0)
        {
            string name = "Wanderer";
            while (true)
            {
                await c.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1)));
                var answer = Pickle.Unpack(await c.Next());
                if (answer is [628L, LuaTable actor]) { actors = [actor]; break; }
                if (answer is not [270L, 5391046069930669593L]) throw new InvalidDataException("The test character could not be created");
                name = $"Wanderer{Random.Shared.Next(1_000_000)}";
            }
        }
        await c.Send(0xFF, Pickle.Pack(10, ((LuaTable)actors[0]!)["pid"]));
        await c.Next();
        await c.Send(World.ClientEnter, new byte[21]);
        await c.Send(0xFF, Pickle.Pack(115, 0, "!start"));
        var read = Task.Run(async () =>
        {
            while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m)
            {
                if (m is [772L, ..]) await c.Send(World.ClientEnter, new byte[21]);
                if (m is [656L, LuaTable boxes]) foreach (var box in boxes.Array.OfType<LuaTable>()) await c.Send(0xFF, Pickle.Pack(24, box["msg_id"], 0)); // accepts every invitation
            }
        }, stop);
        await Task.Delay(1000, stop);

        const double Radius = 250, Speed = 500;
        var b = Place.Birth;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double angle = 0, last = 0;
        while (!read.IsCompleted)
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now % 8 < 6) angle += (now - last) * Speed / Radius; // walks 6 seconds, stands 2
            last = now;
            await c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", b.X + Radius * Math.Cos(angle)).Set("y", b.Y + Radius * Math.Sin(angle)).Set("z", b.Z)));
            await Task.Delay(33, stop);
        }
        await read;
    }
}
