using System.Buffers.Binary;
using System.Diagnostics;

namespace CloudriseReborn;

static partial class SelfTest
{
    static async Task<bool> LoadRun(string part)
    {
        if (part.Split('-') is not ["load", var size, var layout] || layout is not ("spread" or "dense")
            || !int.TryParse(size, out int count) || count is not (50 or 100 or 200 or 300)) return false;
        Config.Now = Config.Now with { SkillsByLevel = false };
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(35));
        var dir = Directory.CreateTempSubdirectory("cloudrise-load-");
        Console.WriteLine($"Isolated load database: {dir.FullName}");
        await Crowd(dir.FullName, limit.Token, count, layout == "spread");
        return Program.Faults == 0;
    }

    static async Task MeasureLoad(Game game, (Peer Peer, long Id)[] bots, bool spread, CancellationToken stop)
    {
        int skill = Combat.Learned(1, false).Hash.Select(s => Convert.ToInt32(s.Key)).Where(s =>
            Combat.CooldownOf(s) == 0 && Combat.ChargeOf(s) is null && Combat.CostsOf(s).Length == 0 &&
            Combat.HitsOf(s) is { Range: > 200, Hits: { Length: > 0 } hits } && hits.All(h => h.Time < 600 && h.Unless == 0)).Min();
        using var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        var times = new List<double>();
        int lost = 0, swaps = 0, duels = 0, hitsSeen = 0, peakQueue = 0;
        long peakBytes = 0;
        var active = Enumerable.Repeat(true, bots.Length).ToArray();
        var latency = new double[bots.Length];
        async Task Step(int i, int tick)
        {
            if (!active[i]) return;
            var (peer, id) = bots[i];
            long other = bots[i ^ 1].Id;
            Task Say(params object?[] args) => peer.Send(0xff, Pickle.Pack(args));
            int pair = i / 2, phase = (tick + pair % 5 * 12) % 60;
            bool first = (i % 2 == 0) == ((tick + pair % 5 * 12) / 60 % 2 == 0);
            var b = Place.Birth;
            int group = spread ? pair % 5 : 0;
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (tick == 0) await Say(115, 0, "!money 100");
                if (tick == 0 || phase >= 48 || phase == 0)
                    await Say(97, new LuaTable().Set("x", b.X + group * 30000 + (tick % 8) * 80)
                        .Set("y", b.Y + pair * 20 + i % 2 * 50).Set("z", b.Z));
                if (tick >= 60 - pair % 5 * 12 || pair % 5 == 0)
                {
                    if (phase == 1 && first) await Say(415, other);
                    if (phase == 2 && !first) await Say(81, other);
                    if (phase == 3 && first) await Say(460, 1);
                    if (phase == 4) await Say(43);
                    if (phase == 5) await Say(243, new LuaTable(), first ? 0 : 1);
                    if (phase == 7 && first) await Say(185, other);
                    if (phase == 8 && !first) await Say(478, other);
                    if (phase is >= 20 and < 48 && first)
                    {
                        var body = new byte[233];
                        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(165), skill);
                        BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(169), other);
                        await peer.Send(World.ClientCast, body);
                    }
                }
                await peer.Send(World.ClientTimeSync, new byte[13]);
                while (true)
                {
                    var frame = await peer.Next();
                    if (peer.LastType == World.TimeSync) break;
                    if (peer.LastType != 0) continue;
                    var m = Pickle.Unpack(frame);
                    if (m is [29L, ..] && i % 2 == 0) Interlocked.Increment(ref swaps);
                    if (m is [483L, ..] && i % 2 == 0) Interlocked.Increment(ref duels);
                    if (m is [long code, long by, long to, ..] && code == World.CombatResult && by == id && to == other)
                        Interlocked.Increment(ref hitsSeen);
                }
                latency[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            catch (Exception ex) when (ex is IOException or System.Net.Sockets.SocketException)
            {
                active[i] = false;
                Interlocked.Increment(ref lost);
                Console.WriteLine($"Bot {i}: {ex.Message}");
            }
        }
        var last = TimeSpan.Zero;
        int next = 60;
        for (int tick = 0; clock.Elapsed.TotalMinutes < 30; tick++)
        {
            await Task.WhenAll(Enumerable.Range(0, bots.Length).Select(i => Step(i, tick))).WaitAsync(TimeSpan.FromSeconds(30), stop);
            times.AddRange(latency.Where((_, i) => active[i]));
            peakQueue = Math.Max(peakQueue, game.PendingChanges);
            process.Refresh();
            peakBytes = Math.Max(peakBytes, process.WorkingSet64);
            var delay = TimeSpan.FromSeconds(1) - (clock.Elapsed - last);
            if (delay > TimeSpan.Zero) await Task.Delay(delay, stop);
            last = clock.Elapsed;
            if (last.TotalSeconds < next && last.TotalMinutes < 30) continue;
            next += 60;
            var sorted = times.Order().ToArray();
            double P(double p) => sorted[(int)Math.Ceiling(sorted.Length * p) - 1];
            double cores = (process.TotalProcessorTime - cpu).TotalSeconds / last.TotalSeconds;
            Console.WriteLine(FormattableString.Invariant($"LOAD seconds={last.TotalSeconds:F1} samples={times.Count} cores={cores:F3} peakMiB={peakBytes / 1048576} queuePeak={peakQueue} lost={lost} trades={swaps} duels={duels} hits={hitsSeen} p50ms={P(.5):F2} p95ms={P(.95):F2} p99ms={P(.99):F2} maxMs={P(1):F2} faults={Program.Faults}"));
        }
        Expect(lost == 0 && swaps > 0 && duels > 0 && hitsSeen > 0, "Load: movement, trade and duels without disconnects");
    }
}
