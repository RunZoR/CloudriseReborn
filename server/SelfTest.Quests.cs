using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>Quests, in memory and over the connection.</summary>
static partial class SelfTest
{
    /// <summary>Plays all loaded quests in memory, once for every class: each one must be reachable or say why not.</summary>
    static void Check()
    {
        Expect(Quests.All.Count > 1000 && Quests.All.Values.All(q => (q.AcceptNpc == 0 || Quests.On(q.Map).Any(n => n.Tid == q.AcceptNpc)) && (q.SubmitNpc == 0 || Quests.On(q.SubmitMap).Any(n => n.Tid == q.SubmitNpc))), "alle NPCs der Quests stehen auf ihrer Karte");
        var reached = new HashSet<int>();
        int first = 0;
        var alone = new int[11];
        for (int vocation = 0; vocation < 11; vocation++)
        {
            var s = new Quests.State(vocation);
            var bag = Bag.From(null, vocation);
            if (vocation == 2) first = Quests.All.Count(q => q.Value.AcceptNpc != 0 && s.CanAccept(q.Key));
            for (bool more = true; more;)
            {
                more = false;
                foreach (var (id, q) in Quests.All) if (s.CanAccept(id) && (q.AcceptNpc != 0 || q.Pre.Any(s.Done.Contains))) { more |= s.Done.Add(id); bag.Gain(Levels.OfQuest(q.Level, bag.Level)); s.Level = bag.Level; }
                // No quest left at this level: the player fights until the next one
                if (!more && s.Level < Levels.Last) { bag.SetLevel(s.Level + 1); s.Level = bag.Level; alone[vocation]++; more = true; }
            }
            reached.UnionWith(s.Done);
        }
        Console.WriteLine($"     {Quests.All.Count} Quests geladen, {reached.Count} davon spielbar, {first} zu Beginn offen");
        var never = Quests.All.Keys.Except(reached).Order().ToArray();
        if (never.Length > 0) Console.WriteLine($"     nie erreichbar: {string.Join(", ", never)}");
        Console.WriteLine($"     Von {Levels.Last - Levels.First} Aufstiegen brauchen die Klassen für {string.Join(", ", alone)} auch Kämpfe");
        // The way to the quest for flying: how many quests it takes when a class plays nothing else, and at which level the last of them opens
        var ways = Enumerable.Range(0, 10).Where(v => Combat.IsClass(v)).Select(v => (Class: v, Way: WayToFly(v))).ToArray();
        Console.WriteLine($"     Fliegen, Klasse: Quests und Stufe: {string.Join(", ", ways.Select(w => $"{w.Class}: {w.Way.Quests} ({w.Way.Level})"))}");
        Expect(ways.All(w => w.Way.Quests > 0), "jede Klasse erreicht die Quest fürs Fliegen");
        // Every class a player can pick has a quest giver on the map it appears on. The client offers 0 to 9 (vocation_templ).
        var idle = Enumerable.Range(0, 10).Where(v => Combat.IsClass(v) && !Quests.All.Any(q => q.Value.AcceptNpc != 0 && q.Value.Map == Travel.BirthOf(v).Map
            && new Quests.State(v).CanAccept(q.Key) && Quests.On(q.Value.Map).Any(n => n.Tid == q.Value.AcceptNpc))).ToArray();
        Expect(idle.Length == 0, $"jede Klasse bekommt am Anfang eine Quest{(idle.Length > 0 ? ", ohne: " + string.Join(", ", idle) : "")}");
        Expect(reached.Count > 500, "Questketten sind spielbar");
        Expect(Quests.Enemies.Values.SelectMany(e => e).Any(e => e.Level > Levels.First), "Gegner haben Stufen");
    }

    static (int Quests, int Level) WayToFly(int vocation)
    {
        var s = new Quests.State(vocation);
        // Only what leads there, so nothing else can help
        var way = new HashSet<int>();
        void Add(int id) { if (Quests.All.TryGetValue(id, out var q) && (q.Vocations & 1 << vocation) != 0 && way.Add(id)) foreach (int pre in q.Pre) Add(pre); }
        foreach (int id in Mounts.Lessons) Add(id);
        for (s.Level = Levels.First; s.Level <= Levels.Last; s.Level++)
            for (bool more = true; more;)
            {
                more = false;
                foreach (int id in way)
                    if (s.CanAccept(id) && Quests.All[id] is var q && (q.AcceptNpc != 0 || q.Pre.Length > 0))
                    {
                        more = s.Done.Add(id);
                        if (Mounts.Lessons.Contains(id)) return (s.Done.Count, s.Level - Levels.First + 1);
                    }
            }
        return default;
    }

    /// <summary>Plays the first five quests from talking to the first NPC to handing in the last one.</summary>
    static async Task Quest(Peer c)
    {
        Expect(Id(await c.Next()) == 399 && Id(await c.Next()) == 494, "Tasche und Bank");
        foreach (var n in Quests.Enemies.GetValueOrDefault(5, []).Concat(Quests.On(5)))
        {
            var f = await c.Next();
            Expect(c.LastType == 7 && BinaryPrimitives.ReadInt64LittleEndian(f) == n.Uid && f[8] == 2, $"NPC {n.Tid} erscheint");
            Expect((await c.Next()).Length == 8 && c.LastType == 8, "NPC fertig");
        }
        int paid = 0;
        async Task<object?[]> Next()
        {
            while (true)
            {
                var f = await c.Next();
                if (c.LastType == 10) paid++; // the money of a finished quest
                else if (Pickle.Unpack(f) is var m && (long)m[0]! != 12) return m;
            }
        }
        // A new level brings more quests in between: the list again (546) and quests that begin on their own (636)
        async Task<object?[]> Get(int id)
        {
            var m = await Next();
            while ((long)m[0]! != id && m[0] is (546L or 636L)) m = await Next();
            Expect((long)m[0]! == id, $"Nachricht {id}");
            return m;
        }
        async Task Talk(int tid, string action, int quest)
        {
            await c.Send(0xFF, Pickle.Pack(11, 100000 + tid));
            var d = await Get(356);
            Expect((string)d[1]! == action && (long)d[2]! == quest && d[7] is LText, $"Dialog {action} {quest}");
        }
        Expect(((LuaTable)(await Get(154))[1]!).Array.Count == 0, "noch keine Quest");
        Expect(((LuaTable)(await Get(546))[2]!).Hash.Any(q => q.Key is 2932L), "erste Quest wird angeboten");
        await c.Send(0xFF, Pickle.Pack(172, 2932, 0, 0)); // nothing accepted yet: no answer
        await Talk(5595, "quest_accept", 2932);
        await c.Send(0xFF, Pickle.Pack(307, 2932, 105595));
        await Get(636); await Get(480); await Get(231);
        Expect((long)((LuaTable)(await Get(636))[1]!)["ID"]! == 2933, "nächste Quest beginnt von selbst");
        await Get(546); await Get(546);
        // An der Klippe geht es nach oben, dorthin führt kein Weg.
        async Task Until(int type, long id) { while (true) { var f = await c.Next(); if (c.LastType == type && (type != 0 || Pickle.Unpack(f)[0] is long m && m == id)) return; } }
        var lift = Travel.Lifts[0];
        await Task.Delay(600);
        await c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", lift.From.X).Set("y", lift.From.Y).Set("z", lift.From.Z)));
        while (true)
        {
            var f = await c.Next();
            if (c.LastType == 0 && Pickle.Unpack(f) is var m && m[0] is (long)World.CutsceneStart) { Expect(((string)m[1]!).StartsWith(lift.Cutscene), "Sequenz an der Klippe"); break; }
        }
        await c.Send(0xFF, Pickle.Pack(World.CutsceneEnded, true));
        await Until(0, World.LoadSceneMessage);
        await c.Send(3, new byte[21]); // the client reports its entry, the server has nothing to send again
        await c.Send(2, new byte[13]);
        await Until(2, 0);
        await Talk(5597, "quest_submit", 2933);
        await c.Send(0xFF, Pickle.Pack(172, 2933, 0, 105597));
        await Get(480); await Get(231); await Get(546);
        await Talk(5597, "quest_accept", 2934);
        await c.Send(0xFF, Pickle.Pack(307, 2934, 105597));
        await Get(636); await Get(546);
        await c.Send(0xFF, Pickle.Pack(382, 2934, 5));
        Expect(((LuaTable)((LuaTable)(await Get(528))[3]!)["points"]!).Array.Count == 1, "Wegpunkt zum Questziel");
        foreach (int gear in new[] { 5624, 5628 })
        {
            await c.Send(0xFF, Pickle.Pack(11, 100000 + gear));
            await Get(100); await Get(480); await Get(231); await Get(636); await Get(546); await Get(546);
        }
        await Talk(5612, "quest_submit", 2936);
        await c.Send(0xFF, Pickle.Pack(172, 2936, 0, 105612));
        await Get(480); await Get(231);
        var last = await Next();
        for (; (long)last[0]! == 636; last = await Next()) await Get(546); // quests that begin on their own
        Expect((long)last[0]! == 546 && !((LuaTable)last[2]!).Hash.Any(q => q.Key is >= 2932L and <= 2936L), "alle fünf Quests abgegeben");
        // Everything still under way, up to the answer to a time request
        await c.Send(2, new byte[13]);
        do { await c.Next(); if (c.LastType == 10) paid++; } while (c.LastType != 2);
        Expect(paid >= 3, "Geld und Erfahrung für die Quests");
    }

    /// <summary>One quest that leads to a place, from the NPC that gives it to the one that takes it.</summary>
    static async Task Places(Peer c)
    {
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        await c.Send(0xFF, Pickle.Pack(115, 0, "!stufe 73"));
        while (true) if (await c.Next() is var f && c.LastType == 0 && Pickle.Unpack(f)[0] is 546L) break; // now all quests are open
        var s = new Quests.State(1) { Level = Levels.Last };
        var (id, q) = Quests.All.First(x => x.Value.AcceptNpc != 0 && x.Value.SubmitNpc != 0 && x.Value.Goals is [{ Kind: "TargetRegion" }] && s.CanAccept(x.Key)
            && Quests.All.All(o => o.Key == x.Key || o.Value.AcceptNpc != x.Value.AcceptNpc && o.Value.AcceptNpc != x.Value.SubmitNpc));
        async Task Go(int tid) { await c.Send(0xFF, Pickle.Pack(115, 0, "!npc " + tid)); await Get(772); await c.Send(3, new byte[21]); await Get(546); }
        await Go(q.AcceptNpc);
        await c.Send(0xFF, Pickle.Pack(11, 100000 + q.AcceptNpc));
        Expect(Equals((await Get(356))[2], (long)id), $"Quest {id} mit Ortsziel wird angeboten");
        await c.Send(0xFF, Pickle.Pack(307, id, 0));
        var progress = (LuaTable)((LuaTable)((LuaTable)(await Get(636))[1]!)["progress"]!)["TargetRegion"]!;
        Expect(Equals(progress.Array[0], 0L), "Ort noch nicht erreicht");
        await Task.Delay(600);
        await Go(q.SubmitNpc);
        var at = q.Goals[0].Place!;
        await Task.Delay(600);
        await c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", (double)at[0]).Set("y", (double)at[1]).Set("z", (double)at[2])));
        Expect(Equals(((LuaTable)(await Get(100))[1]!)["status"], 4L), "Ort erreicht");
        await c.Send(0xFF, Pickle.Pack(172, id, 0, 0));
        Expect(Equals((await Get(480))[1], (long)id), "Quest mit Ortsziel abgegeben");
        await c.Send(0xFF, Pickle.Pack(115, 0, "!karte 3")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
    }
}
