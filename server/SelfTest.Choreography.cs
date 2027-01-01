using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>Boss fights from files.</summary>
static partial class SelfTest
{
    static async Task ChoreographyRules()
    {
        Heights();
        EnemyContent();
        const string Json = """
            {
              // three phases in a circle until 20 %
              "boss": 990001, "name": "Test",
              "phases": [
                { "name": "A", "untilHealth": 77, "steps": [ { "at": 1, "every": 3, "skill": 4100001, "target": "tank" }, { "at": 2, "skill": 4100002, "target": "far" } ] },
                { "name": "B", "immune": true, "untilHelpersGone": true, "steps": [ { "at": 0, "spawn": 615, "count": 3 } ] },
                { "name": "C", "untilSeconds": 5, "next": "A", "steps": [ { "at": 0.5, "skill": 4100003 } ] },
              ]
            }
            """;
        var plan = Choreography.Read(Json);
        var run = new Choreography.Run(plan, 0);
        var taken = new List<(long, int)>();
        for (long now = 0; now <= 8000; now += 250) while (run.Take(now) is { } s) taken.Add((now, s.Skill));
        Expect(taken.SequenceEqual([(1000, 4100001), (2000, 4100002), (4000, 4100001), (7000, 4100001)]), "Bossablauf: jeder Schritt kommt zu seiner Zeit, wiederholt oder einmal");
        Expect(!run.Advance(0.78, false, 8000) && run.Advance(0.77, false, 8000) && run.Phase.Name == "B", "die Phase endet beim Anteil der Lebenspunkte");
        Expect(!run.Advance(0.77, false, 8000) && run.Take(8000) is { Spawn: 615 } && !run.Advance(0.77, true, 9000) && run.Advance(0.77, false, 9000) && run.Phase.Name == "C", "die nächste, wenn die Helfer besiegt sind");
        Expect(!run.Advance(0.5, false, 13999) && run.Advance(0.5, false, 14000) && run.Phase.Name == "B", "nach ihrer Zeit geht es im Kreis, eine schon vorbeie Phase entfällt");

        string Wrong(string json) { try { Choreography.Read(json); return ""; } catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException) { return e.Message; } }
        Expect(Wrong(Json.Replace("\"next\": \"A\"", "\"next\": \"X\"")).Contains("\"X\"") && Wrong(Json.Replace("\"far\"", "\"weit\"")).Contains("weit") && Wrong(Json.Replace("\"every\"", "\"evry\"")).Contains("evry")
            && Wrong(Json.Replace("\"untilHelpersGone\": true, ", "")).Contains("immune") && Wrong("{").Length > 0, "Fehler in der Datei werden benannt");

        const string Ride = """
            { "boss": 990003, "name": "Reiter", "start": "tier", "forms": { "tier": { "model": "tiger", "moves": 884, "rider": { "npc": 615, "bind": 38, "moves": 888 } }, "fuss": { "model": "mensch", "weapon": "schwert", "moves": 102 } },
              "phases": [ { "name": "A", "steps": [ { "at": 0.5, "skill": 4100001, "rush": [0, 1], "say": "event:/voice/a_02" }, { "at": 3, "form": "fuss", "warn": "On foot now!", "color": "yellow" }, { "at": 3, "skill": 4100002, "breakable": true, "damage": 0 },
                { "at": 5.5, "spawn": 615, "count": 2 }, { "at": 6, "spawn": 615, "ifAtMost": 1 } ] } ] }
            """;
        Expect(Choreography.Read(Ride).Forms["tier"].Rider is { Bind: 38 } && Wrong(Ride.Replace("\"form\": \"fuss\"", "\"form\": \"nix\"")).Contains("nix") && Wrong(Ride.Replace("[0, 1]", "[2, 1]")).Contains("rush") && Wrong(Ride.Replace("yellow", "blue")).Contains("green") && Wrong(Ride.Replace("\"start\": \"tier\"", "\"start\": \"x\"")).Contains("x"), "Körper, Reiter und Ansturm werden gelesen und geprüft");

        // Spoken lines: by their sound, by the beginning of their words, and unknown ones
        var spoken = Voices.Read("1\t甲[q_sound event='event:/voice/a_01']\tGet out of here, all of you![q_sound event='event:/voice/a_01']\r\n2\t乙\tNothing to hear\r\n3\t丙[q_sound event=\"event:/voice/a_02\"]\tCome to me\r\n");
        Voices.Test(new(spoken));
        Expect(spoken.Count == 2 && Voices.Of("event:/voice/a_02") == ("Come to me", "event:/voice/a_02") && Voices.Of("Get out of here!") == ("Get out of here, all of you!", "event:/voice/a_01")
            && Voices.Of("Something else") == ("Something else", "") && Voices.Of("event:/voice/b") == ("", "event:/voice/b") && Voices.Find("A_0").Length == 2, "gesprochene Sätze finden ihren Ton und umgekehrt");

        // The names for the page, from small tables
        static Dictionary<object, object?> T(params (object, object?)[] all) => all.ToDictionary(x => x.Item1, x => x.Item2);
        var small = new Dictionary<string, Dictionary<object, object?>>
        {
            ["skill"] = T((4100001L, T(("ID", 4100001L), ("name", "L(\"甲\")"), ("sing_time", 500L), ("launch_time", 1500L), ("ie_id", T((1L, 9L))))), (7L, T(("ID", 7L), ("name", "L(\"甲\")"), ("mastery", 1L))), (8L, T(("ID", 8L), ("name", "L(\"戊己\")"))), (9L, T(("ID", 9L), ("name", "L(\"己\")")))),
            ["instant_effect"] = T((9L, T(("effect_type", 1L), ("IFF", 1L), ("range_type", 3L), ("range_param1", 800L), ("range_param2", 90L)))),
            ["new_npcs"] = T((5L, T(("ID", 5L), ("prop_npc_org", 15L), ("prop_base_name", "L(\"乙\")"), ("prop_base_model_id", "x")))),
            ["dungeons"] = T((1L, T(("ID", 1003L), ("name", "L(\"丙\")")))),
            ["catalog_boss_list"] = T((1L, T(("ID", 1L), ("npcID", T((1L, 5L))), ("sceneID", 1003L), ("skills", T((1L, 3L), (2L, 4L)))))),
            ["catalog_skill_list"] = T((3L, T(("name", "L(\"甲\")"), ("desc", "L(\"丁\")"), ("difficulty", T((1L, 7L))))), (4L, T(("name", "L(\"乙：戊己\")"), ("desc", "L(\"丁\")"), ("difficulty", T((1L, 7L)))))),
        };
        var names = System.Text.Json.JsonDocument.Parse(Content.ChoreographyNames(small, language => language == "de" ? "1\t甲\tSchlag\r\n2\t乙\tWolf\r\n" : "1\t甲\tBlow\r\n")).RootElement;
        Expect(names.GetProperty("skills").EnumerateObject().Select(p => p.Name).SequenceEqual(["8", "4100001"]) && names.GetProperty("bosses").GetProperty("5").GetProperty("book")[1].GetProperty("skills")[0].GetInt32() == 8,
            "eine Fähigkeit außerhalb der üblichen Nummern gehört dazu, wenn das Dungeonbuch sie nennt und keine Klasse sie lernt");
        Expect( names.GetProperty("skills").GetProperty("4100001") is var one && one.GetProperty("name")[2].GetString() == "Schlag" && one.GetProperty("area")[1].GetDouble() == 800
            && names.GetProperty("bosses").GetProperty("5").GetProperty("book")[0].GetProperty("skills")[0].GetInt32() == 4100001 && names.GetProperty("npcs").GetProperty("5")[2].GetString() == "Wolf" && names.GetProperty("places").GetProperty("1003")[0].GetString() == "丙", "die Seite für Bosskämpfe bekommt Namen auf Englisch und Deutsch");

        static object? Prepared(long id, long sing, double scale, long change) => T(("ID", id), ("sing_time", sing), ("effect_scope_scale", scale), ("change_sing", change));
        var slow = T((1L, Prepared(4100001, 2000, 1, 1)), (2L, Prepared(4100002, 2000, 0, 1)), (3L, Prepared(4100003, 2000, 1, 0)), (4L, Prepared(4100004, 0, 1, 1)), (5L, Prepared(5, 2000, 1, 1)));
        Expect(Content.PacedContent(slow, id => id > 4_000_000) is [4100001] && Combat.PaceOf(1, false) == 1.5 && Combat.PaceOf(2, false) == 1 && Combat.PaceOf(3, false) == 0.7 && Combat.PaceOf(7, false) == 0.7
            && Combat.PaceOf(1, true) == 1 && Combat.PaceOf(0, false) == 1, "Bosse kündigen Fähigkeiten je nach Schwierigkeit länger oder kürzer an, außer in Raids");

        // The files that come with the server
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null; up = up.Parent)
            if (Path.Combine(up.FullName, "bosses") is var there && Directory.Exists(there) && Directory.GetFiles(there, "*.json").Select(f => (File: Path.GetFileName(f), Plan: Choreography.Read(File.ReadAllText(f)))).ToArray() is { Length: > 0 } shipped)
            {
                Expect(shipped.SelectMany(s => s.Plan.Modes.Select(m => (s.Plan.Boss, m))).GroupBy(b => b).All(g => g.Count() == 1), $"{shipped.Length} mitgelieferte Bossabläufe, je Boss und Stufe höchstens einer");
                // A boss of a dungeon, or somebody one of them calls. The file says so, or a program of the client does: then it is for a dungeon that has a boss with a file on this difficulty
                bool Fights(int boss, int mode, string dungeon) => Dungeons.All.Any(d => (dungeon == "" || d.Key.ToString() == dungeon) && d.Value.Modes.ContainsKey(mode) && d.Value.Stops.Any(o => o.Bosses.Any(b => b.Tid == boss)));
                bool Called(string file, Choreography.Plan plan) => plan.Modes.All(m => shipped.Any(o => o.Plan.Modes.Contains(m) && o.Plan.Boss != plan.Boss && (o.Plan.Phases.Any(p => p.Steps.Any(t => t.Spawn == plan.Boss))
                    || Fights(o.Plan.Boss, m, file.Split('-')[0]) && Combat.Create(plan.Boss, Place.Birth) is not null)));
                string[] lost = [.. shipped.Where(s => !s.Plan.Modes.All(m => Fights(s.Plan.Boss, m, "")) && !Called(s.File, s.Plan)).Select(s => s.File)];
                Expect(lost.Length == 0, $"jeder ist für einen Boss, den es auf dieser Stufe gibt, oder für jemanden, den er ruft {string.Join(' ', lost)}");
                // Those for a server without the programs of the client are only for bosses as well, and two never fight over the same one.
                if (Path.Combine(there, "plain") is var byHand && Directory.Exists(byHand))
                {
                    var plain = Directory.GetFiles(byHand, "*.json").Select(f => (File: Path.GetFileName(f), Plan: Choreography.Read(File.ReadAllText(f)))).ToArray();
                    bool Known(int boss, int mode) => Fights(boss, mode, "") || Dungeons.All.Values.Any(d => d.Modes.ContainsKey(mode) && d.Finale(mode)?.Bosses.Any(b => b.Tid == boss) == true);
                    string[] stray = [.. plain.Where(s => !s.Plan.Modes.All(m => Known(s.Plan.Boss, m))).Select(s => s.File)];
                    Expect(plain.SelectMany(s => s.Plan.Modes.Select(m => (s.Plan.Boss, m))).GroupBy(b => b).All(g => g.Count() == 1) && stray.Length == 0, $"{plain.Length} Bossabläufe ohne die Programme des Clients, je Boss und Stufe höchstens einer {string.Join(' ', stray)}");
                }
                // The other way round. A boss whose number or difficulty no file names falls back to a pattern of his own, without a word.
                string[] bare = [.. Dungeons.All.SelectMany(d => d.Value.Modes.Keys.SelectMany(m => Dungeons.StopsOf(d.Key, m).Concat(d.Value.Finale(m) is { } secret ? [secret] : []).SelectMany(s => s.Bosses).Select(b => (d.Key, b.Tid, m)))).Distinct()
                    .Where(b => !shipped.Any(s => (s.Plan.Boss == b.Tid || s.Plan.Also.Contains(b.Tid)) && (s.Plan.Modes.Length == 0 || s.Plan.Modes.Contains(b.m)))).Select(b => $"{b.Key}/{b.Tid} auf {b.m}")];
                Expect(bare.Length == 0, $"und jeder Boss hat auf jeder Stufe einen {string.Join(", ", bare)}");
                // One that only a program of the client names may have no row. Then the file calls those the program would have (by).
                var programs = Library.Open();
                string[] unknown = [.. shipped.SelectMany(s => s.Plan.Phases.SelectMany(p => p.Steps).Where(o => o.Skill != 0 && Combat.TimeOf(o.Skill) is null && programs?.Program($"combat/skill/{o.Skill}") is null && !Combat.AttacksOf(s.Plan.Boss).Any(a => a.Skill == o.Skill) || o.Spawn != 0 && Combat.Create(o.Spawn, Place.Birth) is null).Select(o => $"{s.File}: {o.Skill + o.Spawn}"))];
                Expect(unknown.Length == 0, $"und nennt nur Angriffe und Helfer, die der Client kennt {string.Join(", ", unknown)}");
                break;
            }

        // A whole fight: two players in one dungeon, a third one in another copy. The own file comes before the shipped one.
        var root = Path.Combine(Path.GetTempPath(), "bosses-" + Guid.NewGuid().ToString("N"));
        var dir = Path.Combine(root, "data");
        Directory.CreateDirectory(Path.Combine(root, "bosses"));
        File.WriteAllText(Path.Combine(root, "bosses", "a.json"), Json.Replace("\"Test\"", "\"Shipped\""));
        File.WriteAllText(Path.Combine(root, "bosses", "b.json"), Json.Replace("\"Test\"", "\"Only shipped\"").Replace("990001", "990005"));
        // Two for a server without the programs of the client. One of them is the only one for its boss.
        Directory.CreateDirectory(Path.Combine(root, "bosses", "plain"));
        File.WriteAllText(Path.Combine(root, "bosses", "plain", "b.json"), Json.Replace("\"Test\"", "\"By hand\"").Replace("990001", "990005"));
        File.WriteAllText(Path.Combine(root, "bosses", "plain", "c.json"), Json.Replace("\"Test\"", "\"Only by hand\"").Replace("990001", "990006"));
        Directory.CreateDirectory(Path.Combine(dir, "bosses"));
        var file = Path.Combine(dir, "bosses", "test.json");
        File.WriteAllText(file, Json);
        Choreography.Open(dir);
        try
        {
            Place At(int copy, double x) => new(5, x, 0, 0, 0) { Copy = new Instance(copy, 5, 0, "test", new(5, 0, 0, 0, 0)) };
            Expect(Choreography.Of(990001, 0)?.Name == "Test" && Choreography.Of(990005, 0)?.Name == "Only shipped" && Choreography.Of(1, 0) is null, "eine eigene Datei geht vor der mitgelieferten");
            Expect(Choreography.Of(990005, 0, plain: true)?.Name == "By hand" && Choreography.Of(990006, 0)?.Name == "Only by hand" && Choreography.Of(990001, 0, plain: true)?.Name == "Test",
                "ohne die Programme des Clients gilt die Datei aus bosses/plain, und jede gilt, wenn es keine andere gibt");
            Directory.Delete(Path.Combine(root, "bosses"), true);
            var places = new Dictionary<long, Place> { [1] = At(77, 100), [2] = At(77, 900), [3] = At(78, 100) };
            int scene = places[1].Scene;
            long began = Environment.TickCount64;
            var casts = new ConcurrentQueue<(long Pid, long At, int Skill)>();
            var came = new ConcurrentQueue<Enemy>();
            var steps = new ConcurrentQueue<(long Uid, int X, long Destination, ushort Flags)>();
            var said = new ConcurrentQueue<object?[]>();
            var updates = new ConcurrentQueue<byte[]>();
            var forward = new ConcurrentQueue<long>(); // who has been told to walk forward
            int rewards = 0;
            var strong = new Stats(1, Levels.First, []);
            Fight fight = null!;
            fight = new Fight((where, _, type, frame) =>
            {
                foreach (var (pid, p) in places) if (p.Scene == where && type == World.MoveCombat) casts.Enqueue((pid, Environment.TickCount64 - began, BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31))));
                if (type == World.SyncUpdate) updates.Enqueue(frame);
                if (type == World.MoveToPosition && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(67)) is 6) forward.Enqueue(BinaryPrimitives.ReadInt64LittleEndian(frame));
                if (type == World.MoveToPosition) steps.Enqueue((BinaryPrimitives.ReadInt64LittleEndian(frame), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(17)),
                    BinaryPrimitives.ReadInt64LittleEndian(frame.AsSpan(31)), BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(67))));
            }, (_, _, message) => said.Enqueue(message), (_, _) => Interlocked.Increment(ref rewards), pid => places.GetValueOrDefault(pid), (_, _, _) => { }, _ => strong, _ => null, (_, _, _) => { }, (_, _, _) => { },
                at => [.. places.Where(p => at is null || p.Value.Scene == at).Select(p => p.Key)]);
            fight.Returned += came.Enqueue;
            var boss = fight.Add(new(990001, 990001, 0, 0, 0, 0, []) { Boss = true, Size = 1000 }, 5, scene);
            using var end = new CancellationTokenSource();
            var running = fight.Run(end.Token);
            boss.Attackers.Add(1); boss.Attackers.Add(2); boss.Threat[1] = 100;
            await Comes(() => new long[] { 1, 2 }.All(pid => casts.Count(c => c.Pid == pid && c.Skill > 4_000_000) >= 3));
            var seen = casts.ToArray();
            int[] For(long pid) => [.. seen.Where(c => c.Pid == pid).Select(c => c.Skill)];
            Expect(For(1).Where(s => s > 4_000_000).Take(3).SequenceEqual([4100001, 4100002, 4100001]) && For(1).SequenceEqual(For(2)) && For(3).Length == 0, "beide Spieler sehen denselben Kampf, der dritte in einer anderen Kopie nichts");
            boss.Hp = boss.MaxHp * 0.7;
            await Comes(() => came.Count >= 3);
            await Task.Delay(500); // no more than these
            Expect(boss.Run?.Phase.Name == "B" && came.Count == 3 && fight.On(scene).Length == 4, "bei 70 % ruft er drei Helfer");
            Expect(fight.Skip(scene, "9")!.Contains("2 B") && fight.Skip(scene, "C")!.Contains("C") && fight.On(scene).Length == 1, "der Befehl wechselt die Phase, die Helfer gehen");
            places[1] = places[1] with { X = 90000 }; places[2] = places[2] with { X = 90000 };
            await Comes(() => boss.Run is null);
            Expect(boss.Run is null && boss.Hp == boss.MaxHp && rewards == 0, "laufen alle weg, beginnt der Kampf beim nächsten Mal von vorn");
            File.WriteAllText(file, Json.Replace("990001", "990002")); File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
            await Task.Delay(2100);
            Expect(Choreography.Of(990001, 0) is null && Choreography.Of(990002, 3) is not null, "eine geänderte Datei gilt ohne Neustart");

            // A boss that rides, rushes, gets off and calls
            File.WriteAllText(Path.Combine(dir, "bosses", "reiter.json"), Ride);
            await Task.Delay(2100);
            places[1] = At(77, 1000); places[2] = At(77, 1100);
            var bodies = new ConcurrentQueue<(string Model, bool Rider)>();
            fight.Dressed += x => bodies.Enqueue((x.Form!.Model, x.Rider is not null));
            came.Clear(); casts.Clear(); steps.Clear(); said.Clear();
            var rides = fight.Add(new(990003, 990003, 0, 0, 0, 0, []) { Boss = true, Size = 1000 }, 5, scene);
            Expect(rides is { Form.Model: "tiger", Rider.Tid: 615 } && bodies.IsEmpty, "ein Boss steht von Anfang an in seinem ersten Körper da");
            rides.Attackers.Add(1); rides.Threat[1] = 100;
            var way = new List<(int X, long At)>();
            // The boss may walk back into melee range after the rush ends.
            for (int i = 0; i < 400; i++)
            {
                await Task.Delay(50);
                int x = (int)rides.Npc.X;
                var motion = steps.Where(p => p.Uid == rides.Npc.Uid).SkipWhile(p => p.Flags != 0x20).ToArray();
                if (motion.Length == 0) continue;
                if (motion.Any(p => p.Flags == 4)) break;
                way.Add((x, Environment.TickCount64));
            }
            var path = steps.Where(p => p.Uid == rides.Npc.Uid).SkipWhile(p => p.Flags != 0x20).Take(2).ToArray();
            Expect(path is [{ X: < 1000, Destination: > 1000 }, { Flags: 4 }] && path[0].Destination == path[1].X
                && path[1].Destination == path[1].X, $"One rush followed by a stop at its destination ({string.Join(", ", path)})");
            way.Insert(0, (path[0].X, way.Count > 0 ? way[0].At : 0));
            way.Add((path[1].X, Environment.TickCount64));
            Expect(casts.Any(x => x is { Pid: 1, Skill: 4100001 }), "The rider casts the rush skill");
            Expect(way.Select(p => p.X).Distinct().Count() > 5 && way.Zip(way.Skip(1)).All(p => p.First.X <= p.Second.X && p.Second.X - p.First.X < 400 + 1.5 * Math.Max(0, p.Second.At - p.First.At - 200)), $"Server rush steps ({string.Join(' ', way.Select(p => p.X).Distinct())})");
            Expect(said.Any(m => m[0] is World.ChatMessage && m[3] is "Come to me") && said.Any(m => m[0] is 630 && m[2] is "event:/voice/a_02"), "und spricht dabei");
            await Comes(() => rides.Rider is null && said.Any(m => m is [World.ChatMessage, 59L, ..]));
            Expect(bodies.LastOrDefault() is ("mensch", false) && rides.Rider is null && said.Any(m => m is [World.ChatMessage, 59L, "", string words, null] && words.StartsWith("[duration 5000]", StringComparison.Ordinal) && words.Contains(">On foot now!<", StringComparison.Ordinal)), "steigt ab, und alle bekommen die Warnung dazu");
            await Comes(() => came.Count >= 2);
            await Task.Delay(1500); // half a second later it would call one more
            Expect(came.Count == 2, "und ruft nur Helfer, wenn wenige übrig sind");

            // One that shoots keeps away, hits with its own usual attack in between, and can leap back. Falling down puts off what comes next.
            const string Shoots = """{ "boss": 990004, "name": "Schütze", "basic": 4100002, "distance": 1000, "phases": [ { "name": "A", "steps": [ { "at": 6, "skill": 4100001, "rush": [0, 0.6], "away": true } ] } ] }""";
            Expect(Choreography.Read(Shoots) is { Basic: 4100002, Distance: 1000 } && Wrong(Shoots.Replace("1000", "9000")).Contains("distance"), "ein Boss mit Abstand und eigenem Grundangriff");
            var held = new Choreography.Run(Choreography.Read(Shoots), 0);
            held.Hold(9000);
            Expect(held.Take(14_900) is null && held.Take(15_100) is { Away: true }, "liegt er am Boden, kommt alles danach entsprechend später");
            File.WriteAllText(Path.Combine(dir, "bosses", "schuetze.json"), Shoots);
            await Task.Delay(2100);
            places[1] = At(77, 2500); places[2] = At(77, 90000);
            casts.Clear();
            var shooter = fight.Add(new(990004, 990004, 0, 0, 0, 0, []) { Boss = true, Size = 1000 }, 5, scene);
            shooter.Attackers.Add(1); shooter.Threat[1] = 100;
            await Comes(() => casts.Any(x => x is { Pid: 1, Skill: 4100002 }));
            Expect(shooter.Npc.X is > 900 and < 1700 && casts.Any(x => x is { Pid: 1, Skill: 4100002 }), $"er kommt nur so nah, wie er schießen kann ({shooter.Npc.X:0})");
            double stood = shooter.Npc.X;
            await Comes(() => casts.Any(x => x is { Pid: 1, Skill: 4100001 }) && shooter.Npc.X < stood - 300);
            Expect(casts.Any(x => x is { Pid: 1, Skill: 4100001 }) && shooter.Npc.X < stood - 300, $"und springt von seinem Ziel weg ({stood:0} → {shooter.Npc.X:0})");
            shooter.Hp = 0; shooter.Attackers.Clear();

            // Somebody runs in circles, as in most fights. The boss may only stand to attack.
            var hunter = fight.Add(new(615, 990_020, 0, 0, 0, 0, []) { Boss = true }, 5, scene);
            var flight = System.Diagnostics.Stopwatch.StartNew();
            Place Round(double ms) { double turn = ms * 0.5 / 900; return At(77, 900 * Math.Cos(turn)) with { Y = 900 * Math.Sin(turn) }; }
            places[1] = Round(0);
            lock (hunter) hunter.Attackers.Add(1);
            hunter.NextAct = 1;
            steps.Clear(); casts.Clear();
            int halts = 0, looks = 0, struck = 0;
            long busy = 0;
            while (flight.ElapsedMilliseconds < 7000)
            {
                places[1] = Round(flight.ElapsedMilliseconds);
                double apart = Math.Sqrt(Math.Pow(places[1].X - hunter.Npc.X, 2) + Math.Pow(places[1].Y - hunter.Npc.Y, 2));
                if (casts.Count != struck) (struck, busy) = (casts.Count, flight.ElapsedMilliseconds + 1500 + 300); // it stands while it attacks
                if (flight.ElapsedMilliseconds > Math.Max(500, busy) && apart > 320) { looks++; if (hunter.Goal is null) halts++; }
                await Task.Delay(15);
            }
            Console.WriteLine($"     chase: stood in {halts} of {looks} looks, {steps.Count(p => p.Uid == 990_020)} messages, {casts.Count} casts");
            Expect(struck >= 3 && halts * 5 <= looks, $"a boss catches somebody who runs in circles and does not stop on its way: {struck} attacks, stood in {halts} of {looks} looks");
            hunter.Hp = 0; hunter.Attackers.Clear();

            // An ordinary enemy notices who comes near, walks there and hits. Far away it only strolls.
            fight.OtherRules = new();
            try
            {
                var npc = Quests.Enemies.Values.SelectMany(x => x).First(n => Combat.AttacksOf(n.Tid).Length > 0 && Combat.SightOf(n) >= 700);
                var strolls = fight.Add(npc with { Uid = 990010, X = 0, Y = 0, Z = 0 }, 5, scene);
                places[1] = At(77, 5000); places[2] = At(77, 90000);
                strolls.NextStroll = 1;
                steps.Clear(); casts.Clear();
                await Comes(() => updates.Any(u => u.SequenceEqual(World.Pace(990010, 0.25))) && forward.Contains(990010));
                Expect(strolls.Attackers.Count == 0 && steps.Any(p => p.Uid == 990010), "ein Gegner geht umher, solange niemand nah ist");
                Expect(forward.Contains(990010), "und zwar vorwärts auf dem Boden, sonst fehlt die Laufbewegung");
                Expect(updates.Any(u => u.SequenceEqual(World.Pace(990010, 0.24))) && updates.Any(u => u.SequenceEqual(World.Pace(990010, 0.25))), "das Tempo ändert sich kurz nach dem Losgehen, erst dann beginnt die Bewegung");
                strolls.Goal = null; strolls.Npc = strolls.Home; strolls.NextStroll = long.MaxValue;
                places[1] = At(77, 690);
                steps.Clear();
                await Comes(() => strolls.Npc.X > 50);
                await Task.Delay(500); // and goes on evenly
                Expect(strolls.Attackers.Contains(1) && steps.Count(p => p.Uid == 990010) is >= 1 and <= 4 && strolls.Npc.X is > 50 and < 500, $"kommt jemand nah, läuft er los, ohne zu springen ({strolls.Npc.X:0})");
                bool Strikes() => casts.Any(x => x.Pid == 1 && Combat.AttacksOf(npc.Tid).Any(a => a.Skill == x.Skill));
                await Task.Delay(2500);
                for (int i = 0; i < 60 && !Strikes(); i++) await Task.Delay(100); // a busy computer needs longer
                Expect(updates.Any(u => u.SequenceEqual(World.Health(990010, 1, true))), "wer jemanden bemerkt, gilt als kämpfend");
                Expect(Strikes() && strolls.Npc.X < 690, "und greift mit eigenen Fähigkeiten an");
                places[1] = At(77, 90000);
                for (int i = 0; i < 60 && (strolls.Attackers.Count > 0 || strolls.Goal is null); i++) await Task.Delay(100); // after its move. It lets go first and sets off a moment later
                Expect(strolls.Attackers.Count == 0 && strolls.Goal is not null, "läuft der Spieler weg, geht er zu Fuß zurück");
                // Its own table says from how far it attacks, some only fight back. And who has no steps for the fight gets other moves for it.
                Combat.OtherMinds = new() { [npc.Tid] = new(0, 360, 2000, 0, 0) };
                Combat.OtherStances = new() { [npc.Tid] = 321 };
                strolls.Goal = null; strolls.Npc = strolls.Home; strolls.NextStroll = long.MaxValue;
                updates.Clear();
                places[1] = At(77, 300);
                await Task.Delay(1200);
                Expect(strolls.Attackers.Count == 0 && !updates.Any(u => u.SequenceEqual(World.Stance(990010, 321))), "ein Gegner ohne eigene Sichtweite greift nicht von selbst an");
                lock (strolls) strolls.Attackers.Add(1); // hit
                strolls.NextAct = 1;
                await Comes(() => strolls.Aim == 1 && updates.Any(u => u.SequenceEqual(World.Stance(990010, 321))));
                Expect(strolls.Aim == 1 && updates.Any(u => u.SequenceEqual(World.Stance(990010, 321))), "wird er angegriffen, wehrt er sich, mit Bewegungen, die sein Körper kennt");
                places[1] = At(77, 2300);
                for (int i = 0; i < 80 && strolls.Attackers.Count > 0; i++) await Task.Delay(100);
                for (int i = 0; i < 50 && !updates.Any(u => u.SequenceEqual(World.Stance(990010, 0))); i++) await Task.Delay(100);
                Expect(strolls.Attackers.Count == 0 && updates.Any(u => u.SequenceEqual(World.Stance(990010, 0))), "er folgt nur so weit, wie seine Tabelle sagt, und steht danach wieder wie vorher");
                Combat.OtherMinds = new() { [npc.Tid] = new(700, 360, 0, 0, 0), [(3L << 32) + npc.Tid] = new(1500, 360, 0, 0, 0) };
                strolls.Goal = null; strolls.Npc = strolls.Home;
                places[1] = At(77, 1200);
                await Task.Delay(800);
                Expect(strolls.Attackers.Count == 0 && Combat.MindOf(npc.Tid, 3)!.Sight == 1500 && Combat.MindOf(npc.Tid, 2)!.Sight == 700 && Combat.MindOf(1, 0) is null, "mit eigener Sichtweite bemerkt er nur, wer so nah ist");
                // Who attacks on his own has a red name, the others a yellow one. The client goes by the same number (323)
                Combat.OtherMinds = null;
                static Quests.Npc Of(int faction, bool meek = false) => new(1, 1, 0, 0, 0, 0, new() { ["prop_npc_org"] = System.Text.Json.JsonSerializer.SerializeToElement(faction) }) { Meek = meek };
                Expect(Combat.SightOf(Of(15)) > 0 && Combat.SightOf(Of(16)) == 0 && Combat.SightOf(Of(12)) == 0 && Combat.SightOf(Of(15, true)) == 0 && Combat.SightOf(Of(16) with { Boss = true }) > 0,
                    "ohne eigene Zeile entscheidet die Fraktion: aktiv feindlich greift an, passiv feindlich nicht, und mitten unter Leuten niemand");
            }
            finally { Combat.OtherMinds = null; Combat.OtherStances = null; }
            end.Cancel();
            await running;
        }
        finally { Directory.Delete(root, true); Voices.Test(null); }
    }
}
