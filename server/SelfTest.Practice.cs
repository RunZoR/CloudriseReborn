using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>A post to practise on: whatever hits it, it stands, does nothing and tells afterwards how much it was.</summary>
    static async Task PracticeRules()
    {
        const long pid = 1;
        var at = new Place(5, 100, 0, 0, 180);
        var stats = new Stats(1, Levels.First, []);
        var (hits, done, enemyActs) = (new ConcurrentQueue<double>(), new ConcurrentQueue<Fight.Practice>(), 0);
        long uid = 0;
        var fight = new Fight((_, who, type, _) => { if (who == uid && type == World.MoveCombat) enemyActs++; }, (_, _, m) => { if (m is [348, ..]) hits.Enqueue(1); }, (_, _) => throw new Exception("Der Übungspfosten ist gefallen"),
            p => p == pid ? at : null, (_, _, _) => { }, _ => stats, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { OtherRules = new() { Attack = true, Stroll = true } };
        fight.Practised += (who, p) => { if (who == pid) done.Enqueue(p); };
        var post = fight.Add(new(615, 5_000_999, 0, 0, 0, 0, []) { Dummy = true, Size = 1 }, 5); // with little health and the skills of an enemy
        uid = post.Npc.Uid;
        using var end = new CancellationTokenSource();
        var running = fight.Run(end.Token);
        double least = double.MaxValue;
        post.Hp = 1;
        for (int i = 0; i < 4; i++)
        {
            var body = new byte[60];
            BinaryPrimitives.WriteInt32LittleEndian(body, Combat.AnyBlow);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), uid);
            fight.Cast(pid, at, new(Combat.AnyBlow, uid, body));
            await Task.Delay(1100);
            await Comes(() => hits.Count > i, 5000); // later on a busy computer
            least = Math.Min(least, post.Hp);
        }
        Expect(hits.Count == 4 && least > 0 && done.IsEmpty, "Übungspfosten: er fällt nicht, auch ohne Leben");
        for (int i = 0; i < 600 && done.IsEmpty; i++) await Task.Delay(20);
        Expect(done.TryDequeue(out var p) && p is { Hits: 4, Damage: > 0, Seconds: > 2 and < 10 } && p.ToString().Contains("4 hits") && post.Hp == post.MaxHp && post.Attackers.Count == 0, "Übungspfosten: danach nennt er den Schaden und ist wieder ganz");
        Expect(enemyActs == 0 && post.Npc.X == 0 && post.Npc.Y == 0 && done.IsEmpty, "Übungspfosten: er wehrt sich nicht und bleibt stehen");
        end.Cancel();
        await running;
        Expect(Combat.Post(Levels.Last, at) is { Dummy: true, Size: > 100 } real && Combat.IsCreated(real.Uid) && real.Level == Levels.Last, "Übungspfosten: das Spiel hat einen");
    }
}
