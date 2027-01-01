using System.Buffers.Binary;
using System.Diagnostics;

namespace CloudriseReborn;

static partial class SelfTest
{
    static async Task FlightRules()
    {
        const long pid = 1;
        var at = new Place(5, 0, 0, 0, 0);
        var stats = Stats.Bare;
        long release = 0, impact = 0;
        var hits = new System.Collections.Concurrent.ConcurrentQueue<long>();
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) =>
        {
            if (m[0] is World.CombatResult && m[2] is long target)
            {
                Interlocked.Exchange(ref impact, Stopwatch.GetTimestamp());
                hits.Enqueue(target);
            }
        }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => stats, _ => null,
            (_, _, _) => { }, (_, _, _) => { }, _ => [pid]);
        Lua.Table? Row(string kind, int id) => kind switch
        {
            "skill" => new() { ["cast_time"] = id == 900403 ? 900L : 0L, ["ie_id"] = Lua.Table.Of((long)id), ["ie_time"] = Lua.Table.Of(0L) },
            "effect" => new()
            {
                ["effect_type"] = 4L, ["IFF"] = 1L, ["resource"] = 1L, ["basic_value"] = 5000L,
                ["range_type"] = id == 900402 ? 2L : 1L, ["target_require"] = id == 900402 ? 1L : 2L, ["range_param1"] = 250L, ["max_effected"] = 5L,
                ["fly_speed"] = id switch { 900402 => -200L, 900404 => 0L, _ => 2500L }
            },
            _ => null
        };
        fight.UsePrograms(true, new Library(_ => null, Row));
        fight.FlightStartedForTest = effect =>
        {
            if (effect == 900403) Interlocked.Exchange(ref release, Stopwatch.GetTimestamp());
        };
        Expect(fight.ProbeFlight(pid, 2500, 500, 0, 0) == 200 && fight.ProbeFlight(pid, 2500, 1500, 0, 0) == 600,
            "The same projectile takes three times as long over fifteen metres as over five");
        Expect(fight.ProbeFlight(pid, 0, 500, 0, 0) == 0 && fight.ProbeFlight(pid, -170, 1500, 0, 0) == 170
            && fight.ProbeFlight(pid, 3000, 500, 0, 0) == 167, "Instant, fixed and rounded flight times");
        at = at with { Face = 90 };
        Expect(fight.ProbeFlight(pid, 1000, -50, 400, 500, Lua.Table.Of(10L, 100L, 11L, 50L, 12L, 100L)) == 500,
            "The rotated launch offset and elevation set the travel distance");
        at = at with { Face = 0 };
        Enemy Put(long uid, float x) => fight.Add(new(615, uid, x, 0, 0, 0, []) { Size = 100_000 }, 5);
        var near = Put(5_000_911, 500);
        var far = Put(5_000_912, 1500);
        void Shoot(long target, int skill = 900401) => fight.Cast(pid, at, new(skill, target, new byte[49]));
        Shoot(far.Npc.Uid);
        Shoot(near.Npc.Uid);
        Expect(hits.IsEmpty, "A travelling effect does not hit on release");
        for (int i = 0; i < 600 && hits.Count < 2; i++) await Task.Delay(10);
        Expect(hits.ToArray().SequenceEqual([near.Npc.Uid, far.Npc.Uid]), "Near and far shots each land once in arrival order");
        var moved = Put(5_000_913, 100);
        Shoot(0, 900402);
        fight.Move(moved.Npc.Uid, [900, 0, 0, 0]);
        var entered = Put(5_000_914, 100);
        for (int i = 0; i < 600 && hits.Count < 3; i++) await Task.Delay(10); // due after 200 ms, later on a busy computer
        await Task.Delay(150); // nobody else may be hit
        Expect(hits.Count == 3 && hits.Last() == entered.Npc.Uid, "A ground area samples its occupants at impact");
        Shoot(near.Npc.Uid);
        fight.Arrived(pid);
        Shoot(far.Npc.Uid);
        Put(far.Npc.Uid, 1500);
        await Task.Delay(800);
        Expect(hits.Count == 3, "A new scene visit or replacement target invalidates pending flights");

        // What else can happen to the target on the way
        var boss = fight.Add(new(615, 5_000_915, 1500, 0, 0, 0, []) { Size = 100_000, Boss = true }, 5);
        Shoot(boss.Npc.Uid);
        boss.SingsUntil = Environment.TickCount64 + 5000;
        fight.Break(boss);
        for (int i = 0; i < 600 && hits.Count < 4; i++) await Task.Delay(10);
        Expect(hits.Count == 4 && boss.Hp < boss.MaxHp, "A shot still lands on a boss whose skill was interrupted on the way");
        const int Ice = 1041055;
        double whole = boss.Hp;
        Shoot(boss.Npc.Uid);
        Expect(fight.Bestow(boss.Npc.Uid, boss.Npc.Uid, Ice), "The target protects itself while the shot is on its way");
        await Task.Delay(750);
        Expect(boss.Hp == whole, "Protection counts at the impact, not at the release");
        fight.Strip(boss.Npc.Uid, Ice);
        foreach (bool fast in new[] { false, true })
        {
            if (fast) stats = new Stats(7, Levels.Last, [], new Dictionary<string, double> { ["prop_num_add_cd_accelerate_lv"] = 1200 });
            int cast = fast ? 600 : 900;
            foreach (var (target, flight) in new[] { (near.Npc.Uid, 200), (far.Npc.Uid, 600) })
            {
                int count = hits.Count;
                Shoot(entered.Npc.Uid, 900403);
                Expect(fight.ActiveCastTime(pid) == cast, $"The active cast takes {cast} ms before flight");
                fight.InterruptForTest(pid);
                Shoot(target, 900404);
                Expect(hits.Count == count + 1 && hits.Last() == target, "An instant strike lands immediately");
                Interlocked.Exchange(ref release, 0);
                long start = Stopwatch.GetTimestamp();
                Shoot(target, 900403);
                for (int i = 0; i < 600 && hits.Count < count + 2; i++) await Task.Delay(10);
                long released = Interlocked.Read(ref release);
                double castElapsed = Stopwatch.GetElapsedTime(start, released).TotalMilliseconds;
                double flightElapsed = Stopwatch.GetElapsedTime(released, Interlocked.Read(ref impact)).TotalMilliseconds;
                // The scheduler rounds each deadline to whole milliseconds.
                Expect(hits.Count == count + 2 && hits.Last() == target && released >= start
                    && castElapsed >= cast - 1 && flightElapsed >= flight - 1,
                    $"A {cast} ms cast followed by {flight} ms of flight lands once, never early (cast {castElapsed:F1} ms, flight {flightElapsed:F1} ms)");
            }
        }
        Expect(hits.Count(h => h == entered.Npc.Uid) == 1, "No interrupted cast hits the earlier ground area occupant");
        fight.UsePrograms(false);
    }

    /// <summary>Skills from afar: the area lies around the target, not around the player.</summary>
    static async Task ReachRules()
    {
        await FlightRules();
        const long pid = 1;
        var at = new Place(5, 0, 0, 0, 0);
        var stats = new Stats(4, Levels.First, []);
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => stats, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { OtherRules = new() { Attack = false, Stroll = false } };
        Enemy Put(long uid, float x, float y) => fight.Add(new(615, uid, x, y, 0, 0, []) { Size = 100_000 }, 5);
        Enemy near = Put(5_000_901, 250, 0), far = Put(5_000_902, 0, 1500), beside = Put(5_000_903, 150, 1500), away = Put(5_000_904, 0, -2600);
        async Task<bool[]> Use(int skill, long target)
        {
            var body = new byte[60];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), target);
            double[] had = [near.Hp, far.Hp, beside.Hp, away.Hp];
            fight.Cast(pid, at, new(skill, target, body));
            await Task.Delay(1100); // longer than the hit takes
            for (int i = 0; i < 30 && near.Hp == had[0] && far.Hp == had[1] && beside.Hp == had[2] && away.Hp == had[3]; i++) await Task.Delay(100); // on a computer that is busy
            return [near.Hp < had[0], far.Hp < had[1], beside.Hp < had[2], away.Hp < had[3]];
        }
        const int Orb = 1051005, Blades = 1032011; // a circle around the target, and boxes in a row towards it
        Expect(Combat.HitsOf(Orb) is { Range: 2000, Hits: [{ Shape: 2, Where: 2 }] } && Combat.HitsOf(Blades) is { Range: 2000, Hits: [{ Shape: 4, Where: 1 }] }, "Reichweite: die Tabelle sagt, wo der Bereich liegt");
        Expect(await Use(Orb, far.Npc.Uid) is [false, true, true, false], "Reichweite: ein Geschoss trifft das Ziel auf 15 Metern und wer daneben steht, aber niemanden beim Spieler");
        Expect(await Use(Orb, near.Npc.Uid) is [true, false, false, false], "Reichweite: aus der Nähe trifft es wie zuvor");
        Expect(await Use(Orb, away.Npc.Uid) is [false, false, false, false], "Reichweite: weiter als die Fähigkeit reicht, trifft nichts");
        Expect(await Use(Orb, 0) is [true, false, false, false], "Reichweite: ohne Ziel zählt, wer beim Spieler steht");
        Expect(await Use(Blades, far.Npc.Uid) is [false, true, _, false], "Reichweite: die Klingen fliegen bis zum Ziel, auch wenn der Spieler nicht genau hinsieht");
    }
}
