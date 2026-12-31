using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>Those a boss calls, with files of their own: they protect him, leave something behind when they fall, turn back, wait for a signal and end with a last skill.</summary>
static partial class SelfTest
{
    const string Lord = """
        { "boss": 990071, "name": "Herr", "modes": [4, 5], "basic": 4100001, "stays": true,
          "phases": [ { "name": "A", "steps": [ { "at": 0.3, "spawn": 615, "count": 2, "distance": 100, "noted": "Test.wache#" }, { "at": 0.4, "modes": [5], "spawn": 615, "count": 5 }, { "at": 0.5, "modes": [4], "spawn": 9007, "named": "schatten" } ] } ] }
        """;
    const string Watch = """{ "boss": 615, "name": "Wache", "modes": [4, 5], "protects": 4109449, "becomes": 9014, "phases": [ { "name": "A", "steps": [ { "at": 0, "every": 1, "skill": 4100002, "when": 4109450 } ] } ] }""";
    const string Heart = """{ "boss": 9014, "name": "Kern", "modes": [4, 5], "stays": true, "guardedBy": [615], "phases": [ { "name": "A", "waits": true, "steps": [ { "at": 1.5, "turns": 615 } ] } ] }""";
    const string Friend = """{ "boss": 990076, "name": "Freund", "strongerBeside": { "npc": 990077, "within": 500, "damage": 0.5, "heals": 0.05, "buff": 4109449 }, "phases": [ { "name": "A", "waits": true, "steps": [] } ] }""";
    const string Other = """{ "boss": 990077, "name": "Freundin", "phases": [ { "name": "A", "waits": true, "steps": [] } ] }""";
    const string Shade = """{ "boss": 9007, "name": "Schatten", "modes": [4], "airy": true, "height": 1000, "phases": [ { "name": "A", "waits": true, "steps": [] } ] }""";

    static async Task Guards()
    {
        static string Wrong(string json) { try { Choreography.Read(json); return ""; } catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException) { return e.Message; } }
        Expect(Wrong(Lord.Replace("[4], \"spawn\"", "[7], \"spawn\"")).Contains("difficulties") && Wrong(Watch.Replace("\"protects\": 4109449", "\"protects\": -1")).Contains("protects") && Wrong(Heart.Replace("\"turns\": 615", "\"turns\": -1")).Contains("turns"), "Helferdatei: Fehler werden benannt");
        const string Called = """
            { "boss": 990072, "name": "Rufer", "also": [990073], "phases": [ { "name": "A", "untilHealth": 70, "steps": [] }, { "name": "B", "by": 4100001, "immune": true, "untilHelpersGone": true, "steps": [ { "at": 1, "skill": 4100001 } ] }, { "name": "C", "steps": [] } ] }
            """;
        Choreography.Run Calls() => new(Choreography.Read(Called), 0);
        var with = Calls();
        Expect(with.Advance(0.6, false, 1000, _ => true) && with.Phase.Name == "B" && !with.Advance(0.6, false, 2000, _ => true) && !with.Advance(0.6, true, 3000, _ => true) && with.Advance(0.6, false, 4000, _ => true) && with.Phase.Name == "C", "Bossdatei: ruft ein Programm die Helfer, wartet die Phase trotzdem auf sie");
        var without = Calls();
        Expect(without.Advance(0.6, false, 1000, _ => false) && without.Phase.Name == "C" && Wrong(Called.Replace("\"by\": 4100001, ", "")).Contains("by says which"), "Bossdatei: ohne die Programme fällt so eine Phase weg");
        var signal = new Choreography.Run(Choreography.Read(Watch), 0);
        Expect(signal.Take(5000) is null && signal.NextAt == long.MaxValue && signal.Take(5000, b => b == 4109450) is { Skill: 4100002 } && signal.Take(5500, _ => true) is null && signal.Take(6000, _ => true) is not null, "Helferdatei: ein Schritt kann auf eine Wirkung warten und hält sonst nichts auf");

        var root = Path.Combine(Path.GetTempPath(), "guards-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data", "bosses"));
        foreach (var (name, text) in new[] { ("herr", Lord), ("wache", Watch), ("kern", Heart), ("schatten", Shade), ("freund", Friend), ("freundin", Other) }) File.WriteAllText(Path.Combine(root, "data", "bosses", name + ".json"), text);
        Choreography.Open(Path.Combine(root, "data"));
        try
        {
            File.WriteAllText(Path.Combine(root, "data", "bosses", "rufer.json"), Called);
            Choreography.Open(Path.Combine(root, "data"));
            Expect(Choreography.Of(990072, 4)?.Name == "Rufer" && Choreography.Of(990073, 4)?.Name == "Rufer", "Bossdatei: eine Datei kann für mehrere gelten");
            Expect(Choreography.Of(990071, 4)!.Phases[0].Steps.Length == 2 && Choreography.Of(990071, 5)!.Phases[0].Steps is [_, { Count: 5 }], "Bossdatei: ein Schritt kann nur für eine Schwierigkeit gelten");
            var casts = new ConcurrentQueue<(long Who, int Skill)>();
            var came = new ConcurrentQueue<Enemy>();
            var at = new Place(5, 150, 0, 0, 180);
            var fight = new Fight((_, _, type, frame) => { if (type == World.MoveCombat && frame.Length > 35) casts.Enqueue((BinaryPrimitives.ReadInt64LittleEndian(frame), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31)))); }, (_, _, _) => { }, (_, _) => { }, id => id == 1 ? at : null,
                (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [1]);
            fight.Returned += came.Enqueue;
            var boss = fight.Add(new(990071, 990071, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.01, Mode = 4 }, 5);
            using var end = new CancellationTokenSource();
            var running = fight.Run(end.Token);
            boss.Attackers.Add(1); boss.Threat[1] = 1e9;
            async Task<bool> Until(Func<bool> done, int ms = 6000) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20); return done(); }
            Enemy[] Of(int tid) => [.. fight.On(5).Where(e => e.Npc.Tid == tid)];
            Expect(await Until(() => came.Count == 3) && Of(615).Length == 2 && Of(9007) is [{ Airy: true, Puppet: true, Floats: true } above] && Math.Abs(above.Npc.Z - Floor.At(5, above.Npc.X, above.Npc.Y, 0) - 1000) < 1, "wer nur da ist, damit die Programme ihn finden, ist kein Gegner, und er schwebt in seiner Höhe");
            Expect(await Until(() => fight.Carries(boss.Npc.Uid, 4109449)), "seine Wachen schützen ihn, solange sie stehen");
            var guards = Of(615);
            fight.Slay(guards[0].Npc.Uid, 1);
            await Until(() => Of(9014).Length == 1);
            var heart = Of(9014).Single();
            Expect(Math.Abs(heart.Npc.X - guards[0].Npc.X) < 1, "fällt eine, bleibt etwas von ihr zurück");
            Expect(await Until(() => heart.Run is not null) && fight.IsGuarded(heart), "dem niemand etwas tut, solange die andere steht");
            Expect(await Until(() => Of(615).Length == 2 && Of(9014).Length == 0), "und nach einer Weile steht sie wieder auf");
            foreach (var g in Of(615)) fight.Slay(g.Npc.Uid, 1);
            Expect(await Until(() => Of(9014) is [{ Run: not null }, { Run: not null }]) && !fight.IsGuarded(Of(9014)[0]) && await Until(() => !fight.Carries(boss.Npc.Uid, 4109449)), "sind beide gefallen, schützt nichts mehr, weder den Boss noch was übrig ist");
            foreach (var h in Of(9014)) fight.Slay(h.Npc.Uid, 1);
            Expect(!await Until(() => Of(615).Length > 0, 2500), "wer rechtzeitig alles zerstört, hat Ruhe");
            var shade = Of(9007)[0];
            fight.Finish(shade, 4100003);
            fight.Finish(shade, 4100003);
            Expect(casts.Count(c => c.Who == shade.Npc.Uid && c.Skill == 4100003) == 1 && await Until(() => Of(9007).Length == 0), "wen ein Programm beendet, der setzt noch einmal seine letzte Fähigkeit ein und geht dann");

            // Two who are stronger side by side: he does more damage and gets health back, until they are pulled apart
            Expect(Wrong(Friend.Replace("\"heals\": 0.05", "\"heals\": 2")).Contains("strongerBeside"), "Bossdatei: wie stark er neben ihr wird, hat Grenzen");
            var friend = fight.Add(new(990076, 990076, 4000, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.01, Mode = 4 }, 5);
            var other = fight.Add(new(990077, 990077, 4300, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.01, Mode = 4 }, 5);
            at = at with { X = 4100 };
            foreach (var one in new[] { friend, other }) { one.Hp = one.MaxHp / 2; one.Attackers.Add(1); one.Threat[1] = 1e9; }
            Expect(await Until(() => friend.Beside) && fight.Carries(990076, 4109449) && !other.Beside && fight.ShareOf(990076) == 1.5 && fight.ShareOf(990077) == 1, "nebeneinander ist er stärker, sie nicht");
            double had = friend.Hp;
            Expect(await Until(() => friend.Hp > had), "und er bekommt Leben zurück");
            friend.Npc = friend.Npc with { X = 3000 };
            Expect(await Until(() => !friend.Beside) && !fight.Carries(990076, 4109449) && fight.ShareOf(990076) == 1, "auseinandergezogen ist es damit vorbei");
            end.Cancel();
            await running;
        }
        finally { Directory.Delete(root, true); }
    }
}
