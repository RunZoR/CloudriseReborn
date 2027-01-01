using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace CloudriseReborn;

/// <summary>
/// What the files of the encounters can say besides the first rules, and what the bosses need in addition: they run after somebody, let others fight in their place, put ice around
/// a player that somebody else has to break, and the hidden ones come when the others have fallen. The programs are our own, compiled like those in SelfTest.Programs.cs.
/// </summary>
static partial class SelfTest
{
    //   function OnTrackingReach(process, skill, owner)
    //     owner:ServerPlayNewBeeFx("reached", 6, 1)
    //     skill:GetSkillTarget():AddBuff(990111, nil, owner:GetUID())
    //   end
    const string RunsAfter = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwNDYxAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQQT25UcmFja2luZ1JlYWNoAQAAAAEAAQAAAAABAAAABAAAAAMACQ4AAADMAEABQUEAAIGBAADBwQAA5ECAAswA" +
        "wQDkgAABzEDBAUGBAQCEAQAAzMFBAeQBAAHkQAAAJgCAAAgAAAAEE1NlcnZlclBsYXlOZXdCZWVGeAQIcmVhY2hlZBMGAAAAAAAAABMBAAAAAAAAAAQPR2V0U2tpbGxUYXJnZXQECEFkZEJ1ZmYTnxsPAAAAAAAEB0dldFVJRAAAAAAAAAAADgAAAAIAAAACAAAAAgAA" +
        "AAIAAAACAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAAEAAAAAwAAAAhwcm9jZXNzAAAAAA4AAAAGc2tpbGwAAAAADgAAAAZvd25lcgAAAAAOAAAAAAAAAAMAAAAEAAAAAQAAAAQAAAAAAAAAAQAAAAVfRU5W";

    //   function OnBuffStart(process, buff, owner, from)
    //     owner:GetScene():CreateNpc(9014, owner:GetUID(), owner:GetPosition(), 0)
    //   end
    //   function OnBuffEnd(process, buff, owner)
    //     owner:ServerPlayNewBeeFx("thawed", 6, 1)
    //   end
    const string IceAround = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85OTAxMTEAAAAAAAAAAAABAgUAAAAsAAAACAAAgCxAAAAIAICAJgCAAAIAAAAEDE9uQnVmZlN0YXJ0BApPbkJ1ZmZFbmQBAAAAAQACAAAAAAEAAAADAAAABAAKCwAAAAwBQAEkgQAB" +
        "DEFAAoGBAADMwUAB5IEAAQwCQQEkggABQUIBACRBAAMmAIAABgAAAAQJR2V0U2NlbmUECkNyZWF0ZU5wYxM2IwAAAAAAAAQHR2V0VUlEBAxHZXRQb3NpdGlvbhMAAAAAAAAAAAAAAAAAAAAACwAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIA" +
        "AAADAAAABAAAAAhwcm9jZXNzAAAAAAsAAAAFYnVmZgAAAAALAAAABm93bmVyAAAAAAsAAAAFZnJvbQAAAAALAAAAAAAAAAAEAAAABgAAAAMACAYAAADMAEABQUEAAIGBAADBwQAA5ECAAiYAgAAEAAAABBNTZXJ2ZXJQbGF5TmV3QmVlRngEB3RoYXdlZBMGAAAAAAAA" +
        "ABMBAAAAAAAAAAAAAAAAAAAABgAAAAUAAAAFAAAABQAAAAUAAAAFAAAABgAAAAMAAAAIcHJvY2VzcwAAAAAGAAAABWJ1ZmYAAAAABgAAAAZvd25lcgAAAAAGAAAAAAAAAAUAAAADAAAAAQAAAAYAAAAEAAAABgAAAAAAAAABAAAABV9FTlY=";

    //   function OnBuffStart(process, buff, owner, from)
    //     local npc = owner:GetScene():CreateNpc(9014, nil, owner:GetPosition(), 0)
    //     process:RegEvent(npc, 17, "AfterKill", "mine")
    //   end
    //   function AfterKill(process, mine, second, who, by, effect, whom) -- there is no second own value
    //     process:GetOwner():ServerPlayNewBeeFx(mine, second, by:GetUID(), whom:GetTID())
    //   end
    const string WaitsForIt = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85OTAxMTIAAAAAAAAAAAABAgUAAAAsAAAACAAAgCxAAAAIAICAJgCAAAIAAAAEDE9uQnVmZlN0YXJ0BApBZnRlcktpbGwBAAAAAQACAAAAAAEAAAAEAAAABAALEAAAAAwBQAEkgQAB" +
        "DEFAAoGBAADEAQAADMJAASSCAAFBAgEAJIEAA0xBQQDAAQACAYIBAEHCAQCBAgIAZEEAAyYAgAAJAAAABAlHZXRTY2VuZQQKQ3JlYXRlTnBjEzYjAAAAAAAABAxHZXRQb3NpdGlvbhMAAAAAAAAAAAQJUmVnRXZlbnQTEQAAAAAAAAAECkFmdGVyS2lsbAQFbWluZQAA" +
        "AAAAAAAAEAAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAQAAAAFAAAACHByb2Nlc3MAAAAAEAAAAAVidWZmAAAAABAAAAAGb3duZXIAAAAAEAAAAAVmcm9tAAAAABAAAAAEbnBjCQAAABAAAAAAAAAA" +
        "AAUAAAAHAAAABwAOCwAAAMwBQADkgQABzEHAA0ACgACAAgABzIJAAuSCAAEMw0ADJAMAAeRBAAAmAIAABAAAAAQJR2V0T3duZXIEE1NlcnZlclBsYXlOZXdCZWVGeAQHR2V0VUlEBAdHZXRUSUQAAAAAAAAAAAsAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAGAAAA" +
        "BgAAAAYAAAAGAAAABwAAAAcAAAAIcHJvY2VzcwAAAAALAAAABW1pbmUAAAAACwAAAAZldmVudAAAAAALAAAABHdobwAAAAALAAAAA2J5AAAAAAsAAAAHZWZmZWN0AAAAAAsAAAAFd2hvbQAAAAALAAAAAAAAAAUAAAAEAAAAAQAAAAcAAAAFAAAABwAAAAAAAAABAAAA" +
        "BV9FTlY=";

    //   function OnBuffStart(process, buff, owner, from)
    //     owner:StartQTEMouseLeftRight("out", 3, 4000, false, "OnQteSuccess", nil, {id = buff:GetTID()})
    //   end
    //   function OnQteSuccess(owner, with)
    //     owner:RemoveBuffByTID(with.id)
    //   end
    const string PullsLoose = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85OTAxMTQAAAAAAAAAAAABAgUAAAAsAAAACAAAgCxAAAAIAICAJgCAAAIAAAAEDE9uQnVmZlN0YXJ0BA1PblF0ZVN1Y2Nlc3MBAAAAAQACAAAAAAEAAAADAAAABAAPDQAAAAwBQAGB" +
        "QQAAwYEAAAHCAABDAgAAgQIBAMQCAAALQwAATIPBAGSDAAEKQ4OCJEGABCYAgAAHAAAABBdTdGFydFFURU1vdXNlTGVmdFJpZ2h0BARvdXQTAwAAAAAAAAAToA8AAAAAAAAEDU9uUXRlU3VjY2VzcwQDaWQEB0dldFRJRAAAAAAAAAAADQAAAAIAAAACAAAAAgAAAAIA" +
        "AAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAMAAAAEAAAACHByb2Nlc3MAAAAADQAAAAVidWZmAAAAAA0AAAAGb3duZXIAAAAADQAAAAVmcm9tAAAAAA0AAAAAAAAAAAQAAAAGAAAAAgAFBAAAAIwAQAAHQcAApECAASYAgAACAAAABBBSZW1vdmVCdWZm" +
        "QnlUSUQEA2lkAAAAAAAAAAAEAAAABQAAAAUAAAAFAAAABgAAAAIAAAAGb3duZXIAAAAABAAAAAV3aXRoAAAAAAQAAAAAAAAABQAAAAMAAAABAAAABgAAAAQAAAAGAAAAAAAAAAEAAAAFX0VOVg==";

    //   function OnBuffStart(process, buff, owner, from)
    //     owner:RemoteInvokeToClient("SHORTCUTS", "SetSpecialShortcuts", 1, 900467)
    //   end
    //   function OnBuffEnd(process, buff, owner)
    //     owner:RemoteInvokeToClient("SHORTCUTS", "RemoveSpecialShortcutsByID", 1, 900467)
    //   end
    const string ShowsButton = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85OTAxMTUAAAAAAAAAAAABAgUAAAAsAAAACAAAgCxAAAAIAICAJgCAAAIAAAAEDE9uQnVmZlN0YXJ0BApPbkJ1ZmZFbmQBAAAAAQACAAAAAAEAAAADAAAABAAKBwAAAAwBQAGBQQAA" +
        "wYEAAAHCAABBAgEAJEEAAyYAgAAFAAAABBVSZW1vdGVJbnZva2VUb0NsaWVudAQKU0hPUlRDVVRTBBRTZXRTcGVjaWFsU2hvcnRjdXRzEwEAAAAAAAAAE3O9DQAAAAAAAAAAAAAAAAAHAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAwAAAAQAAAAIcHJvY2VzcwAA" +
        "AAAHAAAABWJ1ZmYAAAAABwAAAAZvd25lcgAAAAAHAAAABWZyb20AAAAABwAAAAAAAAAABAAAAAYAAAADAAkHAAAAzABAAUFBAACBgQAAwcEAAAECAQDkQAADJgCAAAUAAAAEFVJlbW90ZUludm9rZVRvQ2xpZW50BApTSE9SVENVVFMEG1JlbW92ZVNwZWNpYWxTaG9y" +
        "dGN1dHNCeUlEEwEAAAAAAAAAE3O9DQAAAAAAAAAAAAAAAAAHAAAABQAAAAUAAAAFAAAABQAAAAUAAAAFAAAABgAAAAMAAAAIcHJvY2VzcwAAAAAHAAAABWJ1ZmYAAAAABwAAAAZvd25lcgAAAAAHAAAAAAAAAAUAAAADAAAAAQAAAAYAAAAEAAAABgAAAAAAAAABAAAA" +
        "BV9FTlY=";

    //   function OnSkillStart(process, skill, owner)
    //     owner:RemoveBuffByTID(990115)
    //   end
    const string IsTheButton = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwNDY3AAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQNT25Ta2lsbFN0YXJ0AQAAAAEAAQAAAAABAAAAAwAAAAMABgQAAADMAEABQUEAAORAgAEmAIAAAgAAAAQQUmVt" +
        "b3ZlQnVmZkJ5VElEE6MbDwAAAAAAAAAAAAAAAAAEAAAAAgAAAAIAAAACAAAAAwAAAAMAAAAIcHJvY2VzcwAAAAAEAAAABnNraWxsAAAAAAQAAAAGb3duZXIAAAAABAAAAAAAAAADAAAAAwAAAAEAAAADAAAAAAAAAAEAAAAFX0VOVg==";

    //   function OnBuffStart(process, buff, owner, from)
    //     process:AddPropScope(owner, nil, 2, 1389, 990116, "duration_effects_type1", 11)
    //     process:AddPropScope(owner, nil, 2, 1389, 990116, "duration_effects_params1", 1, "prop_num_eadd_cri")
    //     process:AddPropScope(owner, nil, 2, 1389, 990116, "duration_effects_params1", 2, 0.2)
    //   end
    const string WritesItself = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85OTAxMTYAAAAAAAAAAAABAgMAAAAsAAAACAAAgCYAgAABAAAABAxPbkJ1ZmZTdGFydAEAAAABAAEAAAAAAQAAAAUAAAAEAA4eAAAADAFAAIABAAHEAQAAAUIAAEGCAACBwgAAwQIB" +
        "AAFDAQAkQYAEDAFAAIABAAHEAQAAAUIAAEGCAACBwgAAwYIBAAHDAQBBAwIAJEEABQwBQACAAQABxAEAAAFCAABBggAAgcIAAMGCAQABQwAAQUMCACRBAAUmAIAACgAAAAQNQWRkUHJvcFNjb3BlEwIAAAAAAAAAE20FAAAAAAAAE6QbDwAAAAAABBdkdXJhdGlvbl9l" +
        "ZmZlY3RzX3R5cGUxEwsAAAAAAAAABBlkdXJhdGlvbl9lZmZlY3RzX3BhcmFtczETAQAAAAAAAAAEEnByb3BfbnVtX2VhZGRfY3JpA5qZmZmZmck/AAAAAAAAAAAeAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAADAAAAAwAAAAMA" +
        "AAADAAAAAwAAAAMAAAADAAAAAwAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAFAAAABAAAAAhwcm9jZXNzAAAAAB4AAAAFYnVmZgAAAAAeAAAABm93bmVyAAAAAB4AAAAFZnJvbQAAAAAeAAAAAAAAAAMAAAAFAAAAAQAAAAUAAAAAAAAA" +
        "AQAAAAVfRU5W";

    const string Council = """
        {
          "boss": 990061, "name": "Rat", "modes": [4], "basic": 4100001, "combo": [4100002, 4100003], "stays": true, "far": 4100004, "strengths": { "4100006": 0.5 }, "thorns": { "npcs": [615], "share": 0.25 },
          "phases": [
            { "name": "Wartet", "immune": true, "waits": true, "untilHelpersGone": true, "steps": [ { "at": 0.3, "spawn": 615, "distance": 100, "health": 20 } ] },
            { "name": "Kampf", "basic": 4100003, "steps": [ { "at": 4, "buff": 4109449 }, { "at": 6, "ends": [4109449] }, { "at": 6.5, "gives": 4109449, "lasts": 3 }, { "at": 60, "skill": 4100005, "aside": true, "lasts": 4 } ] },
          ]
        }
        """;
    const string Helper = """{ "boss": 615, "name": "Helfer", "modes": [4], "basic": 4100006, "phases": [ { "name": "A", "steps": [ { "at": 50, "skill": 4100001 } ] } ] }""";

    static async Task Encounters()
    {
        static string Wrong(string json) { try { Choreography.Read(json); return ""; } catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException) { return e.Message; } }
        var plan = Choreography.Read(Council);
        Expect(plan is { Stays: true, Far: 4100004, Combo: [4100002, 4100003] } && plan.Phases[0] is { Waits: true, Steps: [{ Health: 20 }] } && plan.Phases[1].Steps[1].Ends is [4109449] && plan.Phases[1].Steps[2] is { Gives: 4109449, Lasts: 3 } && plan.Phases[1].Steps[3] is { Aside: true, Lasts: 4 }
            && plan.Strengths[4100006] == 0.5,
            "Bossdatei: mehrere Grundangriffe, stehen bleiben, zusehen, Helfer mit eigenem Leben, nebenher, Wirkungen beenden und verteilen, einzelnes schwächer machen");
        Expect(Wrong(Council.Replace("\"skill\": 4100005, ", "")).Contains("aside") && Wrong(Council.Replace("\"basic\": 4100001, ", "")).Contains("combo") && Wrong(Council.Replace("\"health\": 20", "\"health\": 200")).Contains("health")
            && Wrong(Council.Replace("[4109449]", "[0]")).Contains("ends") && Wrong(Council.Replace("0.5 }", "-1 }")).Contains("strengths") && Wrong(Council.Replace("\"gives\": 4109449", "\"gives\": -1")).Contains("needs a skill"), "Bossdatei: Fehler darin werden benannt");
        var run = new Choreography.Run(plan, 0);
        var blows = new List<int>();
        for (int i = 0; i < 5; i++) { blows.Add(run.Basic); run.Struck(); }
        run.Take(300);
        Expect(blows.SequenceEqual([4100001, 4100002, 4100003, 4100001, 4100002]) && run.Advance(1, false, 1000) && run.Basic == 4100003, $"Bossdatei: die Grundangriffe kommen der Reihe nach, eine Phase kann eigene haben ({string.Join(' ', blows)})");

        // The secret encounters: not there at the beginning, on the harder difficulties only, and never one of the others
        foreach (var (map, d) in Dungeons.All.Where(d => d.Value.Hidden is not null))
            foreach (int difficulty in d.Modes.Keys)
            {
                int[] secret = [.. d.Hidden!.Bosses.Select(b => b.Tid)];
                Expect(!Dungeons.Enemies(map, difficulty, 0, 0).Any(n => secret.Contains(n.Tid)) && d.Finale(difficulty) is not null == difficulty is 3 or 7 && !d.Stops.SelectMany(s => s.Bosses).Any(b => secret.Contains(b.Tid)),
                    $"der geheime Boss {string.Join(' ', secret)} steht nicht von Anfang an da ({map}, {difficulty})");
            }
        Expect(Dungeons.All[1003] is { Stops: [_, { Bosses: [{ Tid: 199 }] } before], Hidden: { Bosses: [{ Tid: 205 }] } after } && !Dungeons.IsApart(after, before), "Chou Prison: Tongpi kommt erst nach Li Xiaotang, und am selben Ort");
        Expect(Dungeons.All.Where(d => d.Value.Hidden is { } hidden && Dungeons.IsApart(hidden, d.Value.Stops[^1])).All(d => d.Key is 1022 or 1041 or 1049), "geheime Bosse: nur drei haben einen eigenen Ort, dorthin führt ein Portal");

        // Three who take turns
        foreach (int difficulty in Dungeons.All[1028].Modes.Keys)
        {
            int Next(int tid) => Dungeons.Following(1028, difficulty, tid)?.Tid ?? 0;
            int[] there = [.. Dungeons.Enemies(1028, difficulty, 0, 0).Where(n => n.Boss).Select(n => n.Tid)];
            Expect(there.Contains(7790) && !there.Contains(7791) && !there.Contains(7792) && Next(7790) == 7791 && Next(7791) == 7792 && Next(7792) == 0 && Next(5663) == 0, $"Yemo: die drei letzten Bosse kommen nacheinander ({difficulty})");
        }

        await Waiting();
        await Closed();
        await Chased();
        await Guards();
        try { await Souls(); await Dreams(); await Slaves(); await Stolen(); await Pieces(); await Stones(); await Dance(); await Mirror(); }
        finally { Choreography.Open(Path.Combine(Path.GetTempPath(), "none-" + Guid.NewGuid().ToString("N"), "data")); } // what follows counts who stands in a dungeon, without riders and helpers
    }

    /// <summary>Whoever is near a boss that fights belongs to the fight, gets what everybody carries in it, and stays inside.</summary>
    static async Task Closed()
    {
        const string Hall = """{ "boss": 990064, "name": "Halle", "modes": [4], "phases": [{ "name": "Kampf", "waits": true, "steps": [{ "at": 0.2, "gives": 4109449 }] }] }""";
        var root = Path.Combine(Path.GetTempPath(), "encounters-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data", "bosses"));
        File.WriteAllText(Path.Combine(root, "data", "bosses", "halle.json"), Hall);
        Choreography.Open(Path.Combine(root, "data"));
        try
        {
            const int Copy = Instances.FirstUid + 7;
            var copy = new Instance(Copy, 5, 4, "group:1", new(5, 0, 0, 0, 0));
            Place At(double x) => new(5, x, 0, 0, 180) { Copy = copy };
            var places = new ConcurrentDictionary<long, Place>(new Dictionary<long, Place> { [1] = At(150), [2] = At(3000), [3] = At(9000) });
            var lifted = new ConcurrentQueue<long>();
            var walls = new ConcurrentQueue<(long Who, object?[] What)>();
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, places.GetValueOrDefault, (_, _, _) => { }, _ => Stats.Bare, _ => null,
                (who, type, frame) => { if (type == World.MoveToPosition) lifted.Enqueue(who); else if (type == World.ScriptFrame && Pickle.Unpack(frame) is [469L or 516L, ..] wall) walls.Enqueue((who, wall)); }, (_, _, _) => { }, _ => [1, 2, 3]);
            var boss = fight.Add(new(990064, 990064, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.01, Mode = 4 }, 5, Copy);
            using var end = new CancellationTokenSource();
            var running = fight.Run(end.Token);
            async Task<bool> Until(Func<bool> done, int ms) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20); return done(); }
            await Task.Delay(300);
            Expect(!fight.IsBattle(Copy) && boss.Attackers.Count == 0 && walls.IsEmpty, "Kampfplatz: ohne Angriff gibt es keinen Kampf");
            // How large the place is: a round hall with one door and a passage behind it, a field without an end, and no ground at all
            var hall = new List<(int, int, int)>();
            for (int x = -5600; x <= 5600; x += 200) for (int y = -5600; y <= 5600; y += 200) if (x * x + y * y <= 2600 * 2600 || x > 0 && Math.Abs(y) <= 400) hall.Add((x, y, 0));
            var field = new List<(int, int, int)>();
            for (int x = -6000; x <= 6000; x += 200) for (int y = -6000; y <= 6000; y += 200) field.Add((x, y, 0));
            double inHall = Arenas.Measure([.. hall], 0, 0, 0), inField = Arenas.Measure([.. field], 0, 0, 0), nowhere = Arenas.Measure([], 0, 0, 0);
            Expect(inHall is >= 2600 and <= 3500 && inField == Arenas.Usual && nowhere == Arenas.Usual, $"Kampfplatz: er endet an der Tür der Halle ({inHall:0}), im Freien nach {inField:0}");
            boss.Attackers.Add(1); boss.Threat[1] = 1e9;
            Expect(await Until(() => boss.Attackers.Contains(2), 3000) && fight.IsBattle(Copy) && !boss.Attackers.Contains(3), "Kampfplatz: wer in der Nähe steht, ist mit im Kampf, wer weit weg ist, nicht");
            Expect(await Until(() => fight.Carries(1, 4109449) && fight.Carries(2, 4109449), 4000), "Kampfplatz: was alle in diesem Kampf tragen, bekommt auch, wer später dazukommt");
            fight.Stepped(2, places[2]);
            lifted.Clear();
            fight.Stepped(2, places[2] = At(6000));
            Expect(await Until(() => lifted.Contains(2), 1000), "Kampfplatz: hinaus kommt niemand");
            // The wall: eight pieces for everybody there, each as far from the boss as the place reaches
            object?[][] Drawn(long who) => [.. walls.Where(w => w.Who == who && w.What[0] is 469L).Select(w => w.What)];
            static double Num(object? v) => v is long n ? n : v is double d ? d : double.NaN;
            Expect(Drawn(1).Length == 8 && Drawn(2).Length == 8 && Drawn(1).Select(w => w[14]).Distinct().Count() == 8 && Drawn(1).All(w => Math.Abs(Math.Sqrt(Math.Pow(Num(w[4]), 2) + Math.Pow(Num(w[6]), 2)) - Arenas.Usual) < 1),
                "Kampfplatz: ringsum steht eine Wand aus Licht, die jeder einmal bekommt");
            boss.Attackers.Clear();
            Expect(await Until(() => walls.Count(w => w.Who == 1 && w.What[0] is 516L) == 8, 3000), "Kampfplatz: nach dem Kampf ist sie weg");
            end.Cancel();
            await running;
        }
        finally { Directory.Delete(root, true); }
    }

    /// <summary>A boss that lets somebody else fight first, and that person has a file of his own.</summary>
    static async Task Waiting()
    {
        var root = Path.Combine(Path.GetTempPath(), "encounters-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data", "bosses"));
        File.WriteAllText(Path.Combine(root, "data", "bosses", "rat.json"), Council);
        File.WriteAllText(Path.Combine(root, "data", "bosses", "helfer.json"), Helper);
        Choreography.Open(Path.Combine(root, "data"));
        try
        {
            var at = new Place(5, 150, 0, 0, 180);
            var casts = new ConcurrentQueue<(long Who, int Skill)>();
            var came = new ConcurrentQueue<Enemy>();
            var fight = new Fight((_, _, type, frame) => { if (type == World.MoveCombat && frame.Length > 35) casts.Enqueue((BinaryPrimitives.ReadInt64LittleEndian(frame), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31)))); }, (_, _, _) => { }, (_, _) => { }, id => id == 1 ? at : null,
                (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [1]);
            fight.Returned += came.Enqueue;
            var boss = fight.Add(new(990061, 990061, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Power = 0.01, Mode = 4 }, 5);
            using var end = new CancellationTokenSource();
            var running = fight.Run(end.Token);
            boss.Attackers.Add(1); boss.Threat[1] = 1e9;
            async Task<bool> Until(Func<bool> done, int ms) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20); return done(); }
            await Until(() => !came.IsEmpty, 3000);
            var helper = came.Single();
            Expect(Math.Abs(helper.MaxHp - boss.MaxHp * 0.2) < 1 && Math.Abs(helper.Npc.Power - boss.Npc.Power * 0.6) < 1e-6, "ein Helfer hat so viel Leben, wie die Datei sagt");
            Expect(await Until(() => casts.Any(c => c.Who == helper.Npc.Uid && c.Skill == 4100006), 6000), "und folgt seiner eigenen Datei");
            Expect(!casts.Any(c => c.Who == boss.Npc.Uid) && boss.Npc.X == 0 && boss.Run?.Phase.Name == "Wartet", "solange er lebt, sieht der Boss nur zu");
            fight.LifeForTest(1, 1);
            fight.BlowForTest(1, boss, 0.0001);
            double after = fight.LifeOfTest(1);
            Expect(after is < 1 and > 0.96, $"solange er steht, trifft ein Teil des Schadens am Boss den, der ihn macht ({after:0.000})");
            helper.Hp = 0;
            Expect(await Until(() => casts.Any(c => c.Who == boss.Npc.Uid && c.Skill == 4100003), 6000) && boss.Run?.Phase.Name == "Kampf", "danach kämpft er selbst, mit dem Grundangriff der Phase");
            Expect(await Until(() => fight.Carries(boss.Npc.Uid, 4109449), 6000) && await Until(() => !fight.Carries(boss.Npc.Uid, 4109449), 5000), "die Datei gibt ihm eine Wirkung und beendet sie");
            Expect(await Until(() => fight.Carries(1, 4109449), 4000) && await Until(() => !fight.Carries(1, 4109449), 5000), "sie gibt auch den Spielern eine, für die gesagte Zeit");
            at = at with { X = 1900 };
            Expect(await Until(() => casts.Any(c => c.Who == boss.Npc.Uid && c.Skill == 4100004), 6000) && boss.Npc.X == 0, "läuft sein Ziel weg, bleibt er stehen und wirft nach ihm");
            end.Cancel();
            await running;
        }
        finally { Directory.Delete(root, true); }
    }

    /// <summary>With programs: it runs after somebody and meets others on its way, ice around a player, somebody who waits for a death, and a hold without an end.</summary>
    static async Task Chased()
    {
        var places = new ConcurrentDictionary<long, Place>(new Dictionary<long, Place> { [91] = new(5, 1500, 0, 0, 180), [92] = new(5, 700, 80, 0, 180) });
        var sent = new ConcurrentQueue<object?[]>();
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => sent.Enqueue(m), (_, _) => { }, places.GetValueOrDefault, (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, type, frame) => { if (type == World.ScriptFrame) sent.Enqueue(Pickle.Unpack(frame)); }, (_, _, _) => { }, _ => [.. places.Keys]);
        var boss = fight.Add(new(990062, 990062, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Level = Levels.Last }, 5);
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table Set(params (long Number, object? Value)[] all) { var t = new Lua.Table(); foreach (var (n, value) in all) t[n] = value; return t; }
        static Lua.Table Blow(params (string Name, object? Value)[] more) => Row([("effect_type", 1L), ("IFF", 1L), ("target_relation", 1L), ("ratio1", 0.01), ("resource", 1L), ("max_effected", 20L), ("property1", 17L), .. more]);
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", 900461) => Row(("launch_time", 4000L), ("tracking", true), ("tracking_speed", 2000L), ("tracking_distance", 100L), ("ie_id", Lua.Table.Of(900462L)), ("ie_time", Lua.Table.Of(-1L)), ("ie_exclude_actor", Lua.Table.Of(1L))),
            ("effect", 900462) => Blow(("target_require", 3L), ("range_type", 2L), ("range_param1", 200L)),
            ("skill", 900463) => Row(("launch_time", 200L), ("ie_id", Lua.Table.Of(900464L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900464) => Blow(("target_require", 2L), ("range_type", 1L), ("addition_result1", 2L), ("addition_params1", Set((1, 990113L), (2, 1L), (3, "")))),
            ("skill", 900465) => Row(("launch_time", 200L), ("ie_id", Lua.Table.Of(900466L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900466) => Blow(("target_require", 2L), ("range_type", 1L), ("addition_result1", 2L), ("addition_params1", Set((1, 990112L), (2, 1L), (3, "")))),
            ("buff", 990111) => Row(("max_stack", 1L), ("crowd_controls", 4L), ("sync_type", 3L)),
            ("buff", 990112) => Row(("max_stack", 1L), ("sync_type", 3L)),
            ("buff", 990113) => Row(("max_stack", 1L), ("crowd_controls", 2L), ("sync_type", 3L)),
            ("skill", 900469 or 900471 or 900473) => Row(("launch_time", 200L), ("ie_id", Lua.Table.Of(id + 1L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900470 or 900472 or 900474) => Blow(("target_require", 2L), ("range_type", 1L), ("addition_result1", 2L), ("addition_params1", Set((1, id == 900470 ? 990114L : id == 900472 ? 990115L : 990116L), (2, 1L), (3, "")))),
            ("buff", 990114) => Row(("max_stack", 1L), ("crowd_controls", 4L), ("sync_type", 3L)),
            ("buff", 990115 or 990116) => Row(("max_stack", 1L), ("sync_type", 3L)),
            ("skill", 900467) => Row(("launch_time", 200L), ("dispense_learn", true)),
            ("skill", 900475) => Row(("launch_time", 200L), ("ie_id", Lua.Table.Of(900476L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900476) => Blow(("target_require", 2L), ("range_type", 1L), ("addition_result1", 6L), ("addition_params1", Set((1, 990117L), (4, "相对目标")))),
            ("dummy", 990117) => Row(("life_time", 2000L), ("collision_interval", 200L), ("collision_type", 1L), ("collision_param1", 100L), ("height", 180L), ("collision_effect", 900477L)),
            ("effect", 900477) => Blow(("target_require", 2L), ("range_type", 1L)),
            _ => null,
        };
        var mine = new Dictionary<string, string> { ["combat/skill/900461"] = RunsAfter, ["combat/buff/990111"] = IceAround, ["combat/buff/990112"] = WaitsForIt, ["combat/buff/990114"] = PullsLoose, ["combat/buff/990115"] = ShowsButton,
            ["combat/skill/900467"] = IsTheButton, ["combat/buff/990116"] = WritesItself };
        fight.UsePrograms(false, new Library(name => mine.TryGetValue(name, out var code) ? Convert.FromBase64String(code) : null, RowOf), enemies: true);
        async Task<bool> Until(Func<bool> done, int ms = 3000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10); return done(); }
        bool Has(long pid, int buff) => fight.Carries(pid, buff);
        boss.Attackers.Add(92);
        long before = Environment.TickCount64;
        int looks = 0;
        bool Quick(long passed) => passed < 2500 || looks < 155; // about 16 ms each. On a busy computer the clock runs on between two looks
        fight.Let(91, 900461);
        Expect(await Until(() => { looks++; return sent.Any(m => m is [469L, long who, "reached", ..] && who == boss.Npc.Uid); }) && Environment.TickCount64 - before is > 500 and var passed && Quick(passed) && Math.Abs(boss.Npc.X - 1400) < 60, $"Verfolgung: er läuft seinem Ziel nach, bis er nah genug ist ({boss.Npc.X:0})");
        Expect(sent.Any(m => m is [World.CombatResult, long by, 92L, ..] && by == boss.Npc.Uid && Convert.ToInt32(m[9]) == 900461) && !sent.Any(m => m is [World.CombatResult, _, 91L, ..]), "Verfolgung: wer im Weg steht, wird getroffen, das Ziel nicht");
        Expect(await Until(() => fight.On(5).Length == 2 && Has(91, 990111)) && fight.On(5).Single(e => e != boss) is { Holds: (91, 990111) } ice, "Käfig: um den Gefangenen steht etwas, das andere zerschlagen können");
        fight.Slay(fight.On(5).Single(e => e != boss).Npc.Uid, 92);
        Expect(await Until(() => !Has(91, 990111)) && sent.Any(m => m is [469L, 91L, "thawed", ..]), "Käfig: ist es zerschlagen, ist er frei");
        await Until(() => fight.On(5).Length == 1);
        fight.Let(91, 900465);
        await Until(() => fight.On(5).Length == 2);
        fight.Slay(fight.On(5).Single(e => e != boss).Npc.Uid, 92);
        Expect(await Until(() => sent.Any(m => m is [469L, 91L, "mine", null, 92L, 9014L])), "Tod: ein Programm, das darauf wartet, erfährt, wer es war und wen es traf");
        int usual = Fight.LongestHold;
        try
        {
            Fight.LongestHold = 400;
            fight.Let(91, 900463);
            Expect(await Until(() => Has(91, 990113)) && await Until(() => !Has(91, 990113)), "Fessel ohne Ende: niemand bleibt für immer gefangen");
        }
        finally { Fight.LongestHold = usual; }
        // Some ice breaks from inside: the mouse buttons in turn. Three presses take the client more than 0.4 seconds.
        fight.Let(91, 900469);
        Expect(await Until(() => Has(91, 990114)) && await Until(() => sent.Any(m => m is [622L, 1L, _, 3L, 4000L, ..])), "Freischlagen: der Client bekommt gesagt, wie oft und in welcher Zeit");
        await Task.Delay(200);
        fight.Freed(91);
        Expect(!Has(91, 990114), "Freischlagen: wer es schafft, ist frei");
        fight.Let(91, 900473);
        Expect(await Until(() => Has(91, 990116)) && await Until(() => Math.Abs(fight.Adds(91, Buffs.CriticalChance) - 0.2) < 1e-6), "Wirkung: was ein Programm in ihre eigene Zeile schreibt, zählt");
        // What an enemy leaves on the ground hurts by itself, and again and again
        fight.Let(91, 900475);
        Expect(await Until(() => sent.Count(m => m is [World.CombatResult, long by, 91L, ..] && by == boss.Npc.Uid && Convert.ToInt32(m[9]) == 990117) > 2), "Lache: was ein Gegner auf den Boden legt, trifft, wer darin steht");
        // A button beside the bars for a skill nobody has learned
        fight.Let(91, 900471);
        Expect(await Until(() => Has(91, 990115)) && await Until(() => sent.Any(m => m is [714L, "SHORTCUTS", "SetSpecialShortcuts", 1L, 900467L])) && fight.Lends(91, 900467) && !fight.Lends(92, 900467), "Knopf: ein Programm leiht einem Spieler eine Fähigkeit");
        fight.Cast(92, places[92], new World.Cast(900467, 0, new byte[45]));
        await Task.Delay(100);
        Expect(Has(91, 990115), "Knopf: die anderen haben nichts davon");
        fight.Cast(91, places[91], new World.Cast(900467, 0, new byte[45]));
        Expect(await Until(() => !Has(91, 990115)) && sent.Any(m => m is [714L, "SHORTCUTS", "RemoveSpecialShortcutsByID", 1L, 900467L]) && !fight.Lends(91, 900467), "Knopf: er wirkt ohne die Programme der Spieler und verschwindet wieder");
        (IReadOnlyCollection<long>, Func<long, Dictionary<object, object?>?>) There(params long[] ids) => (ids, id => ids.Contains(id) ? new() { ["ID"] = id } : null);
        var rows = Content.ScriptRows(new SortedDictionary<string, byte[]>(StringComparer.Ordinal) { ["combat/buff/990115.luac"] = Convert.FromBase64String(ShowsButton) },
            new() { ["skill"] = There(900467, 900468), ["effect"] = There(), ["buff"] = There(990115), ["passive"] = There(), ["dummy"] = There(), ["projectile"] = There(), ["charge"] = There() }, [], [], new HashSet<int>(), [], [("buff", 990115)]);
        Expect(rows["buff"].Keys.SequenceEqual([990115]) && rows["skill"].Keys.SequenceEqual([900467]), "Knopf: der Export nimmt mit, was die Bossdateien nennen, und die Fähigkeit hinter dem Knopf");
        boss.Attackers.Clear();
        fight.UsePrograms(false);
    }
}
