using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>
    /// Skills that take somebody to another place: a Reaper brings the fallen of the group to his side (1063012) and dives to a travel point (1063005), a Spellsword sets a marker and brings
    /// whoever stands around him there (1033069, 1053062).
    /// </summary>
    static async Task<bool> Journeys(Library library)
    {
        const long Me = 1, Near = 2, Far = 3, Stranger = 4;
        const int Nowhere = 9999;
        bool all = true;
        void Check(bool ok, string what) { lock (library) all &= ok; Console.WriteLine($"{(ok ? "ok  " : "FEHL")} Journeys: {what}"); }
        long[] everybody = [Me, Near, Far, Stranger], team = [Me, Near, Far];

        async Task Play(int vocation, int mastery, Func<Fight, ConcurrentDictionary<long, Place>, ConcurrentQueue<(string How, long Who, Place To)>, Action<int, long>, Task> then)
        {
            var places = new ConcurrentDictionary<long, Place>(everybody.Select(p => KeyValuePair.Create(p, new Place(Nowhere, p == Me ? 0 : 2000, p * 100, 0, 0))));
            var stats = new Stats(vocation, Levels.Last, []);
            var fight = new Fight((_, who, type, frame) => { if (type == World.MoveCombat && who == Me) Said.Enqueue(BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31))); }, (_, _, _) => { }, (_, _) => { }, id => places.GetValueOrDefault(id), (_, _, _) => { },
                _ => stats, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => everybody) { TeamOf = p => team.Contains(p) ? team : [p], SquadOf = _ => 1 };
            fight.UsePrograms(true, library);
            foreach (long p in everybody) fight.Know(p, new("J", vocation, mastery, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            var went = new ConcurrentQueue<(string, long, Place)>();
            fight.Dragged += (who, to) => { places[who] = to; went.Enqueue(("dragged", who, to)); };
            fight.Lifted += (who, to) => { places[who] = to; went.Enqueue(("lifted", who, to)); };
            using var stop = new CancellationTokenSource();
            var running = fight.Run(stop.Token);
            await then(fight, places, went, (skill, target) =>
            {
                var body = new byte[49];
                BinaryPrimitives.WriteInt32LittleEndian(body, skill);
                BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), target);
                fight.Cast(Me, places[Me], new(skill, target, body));
            });
            stop.Cancel();
            await running;
            fight.UsePrograms(false);
        }
        static async Task Until(Func<bool> so, int ms) { for (int i = 0; i < ms / 20 && !so(); i++) await Task.Delay(20); }
        static string Told(IEnumerable<(string How, long Who, Place To)> went) => string.Join(' ', went.Select(w => $"{w.How} {w.Who} to {w.To.X:0},{w.To.Y:0}"));

        await Task.WhenAll(Play(5, 1, async (fight, _, went, cast) =>
        {
            fight.Fall(Near);
            fight.Fall(Stranger);
            cast(1063012, Near);
            await Until(() => !went.IsEmpty, 6000);
            await Task.Delay(300);
            Check(went.ToArray() is [("dragged", Near, var to)] && Math.Abs(to.X) <= 110 && Math.Abs(to.Y - 100) <= 110, $"class 5 brings a fallen friend to its side, nobody else ({Told(went)})");
            Check(fight.DeathOf(Near) is not null, "who still has to be raised there");
        }), Play(2, 0, async (fight, places, went, cast) =>
        {
            cast(1033069, 0);
            await Until(() => fight.HasBuffForTest(Me, 1034117), 9000);
            foreach (long p in team) places[p] = places[p] with { X = 30_000, Y = p == Far ? 900 : p * 60 };
            cast(1053062, 0);
            await Until(() => went.Count >= 2, 12_000);
            await Task.Delay(300);
            Check(went.OrderBy(w => w.Item2).ToArray() is [("lifted", Me, var a), ("lifted", Near, var b)] && Math.Abs(a.X) < 1 && Math.Abs(b.X) < 1 && Math.Abs(b.Y - 100) < 1, $"class 2 brings itself and whoever stands beside it to its marker ({Told(went)})");
        }), library.Row("skill", 1063005) is null ? Task.CompletedTask : Play(5, 0, async (fight, places, went, cast) =>
        {
            bool goes = fight.Dive(Me, places[Me] with { X = 40_000, Y = -7000 });
            await Until(() => !went.IsEmpty, 9000);
            Check(goes && Said.Contains(1063005) && went.ToArray() is [("lifted", Me, { X: 40_000, Y: -7000 })] && fight.HasBuffForTest(Me, 1060006), $"class 5 dives to a travel point, and its client knows ({Told(went)})");
            went.Clear();
            fight.Dive(Me, places[Me] with { X = 0 });
            await Task.Delay(4000);
            Check(went.IsEmpty, "but not twice within three minutes");
        }));
        return all;
    }
    static readonly ConcurrentQueue<int> Said = [];
}
