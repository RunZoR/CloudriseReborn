using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>Quests, in memory and over the connection.</summary>
static partial class SelfTest
{
    /// <summary>Plays all loaded quests in memory, once for every class: each one must be reachable or say why not.</summary>
    static void Check()
    {
        Expect(Quests.All.Count > 1000 && Quests.All.Values.All(q => (q.AcceptNpc == 0 || Quests.On(q.Map).Any(n => n.Tid == q.AcceptNpc)) && (q.SubmitNpc == 0 || Quests.On(q.SubmitMap).Any(n => n.Tid == q.SubmitNpc))), "alle NPCs der Quests stehen auf ihrer Karte");
        Expect(new[] { "", "L(\"暂废·一\")", "L(\"金钗·二废\")", "L(\"废弃\")" }.All(Content.OutOfUse) && !Content.OutOfUse("L(\"废墟之下\")"), "Quests, die die Entwickler selbst aussortiert haben, bleiben weg");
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
            // The biographies come from their window, see SelfTest.Biographies.cs
            foreach (var (id, b) in Biographies.List) if ((b.Vocations & 1 << vocation) != 0) { Biographies.Begin(s, id); Tell(s); }
            foreach (var (id, q) in Quests.All) if (s.CanAccept(id) && q.Pre.Any(s.Done.Contains)) s.Done.Add(id); // two quests follow one of a biography without being part of it
            reached.UnionWith(s.Done);
        }
        Console.WriteLine($"     {Quests.All.Count} Quests geladen, {reached.Count} davon spielbar, {first} zu Beginn offen");
        Tales();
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
        // Whoever only has the name of a part of the map as his place stands where one can walk, not in the middle of it: that can be inside a rock (quest 844)
        var stuck = Quests.All.SelectMany(q => new[] { (q.Value.Map, Tid: q.Value.AcceptNpc), (Map: q.Value.SubmitMap, Tid: q.Value.SubmitNpc) }).Distinct()
            .SelectMany(w => Quests.On(w.Map).Where(n => n.Tid == w.Tid && n.From == "area").Select(n => (w.Map, Npc: n)))
            .Where(w => !Floor.Around(w.Map, w.Npc.X, w.Npc.Y, w.Npc.Z, 30).Any()).Select(w => $"{w.Npc.Tid} auf {w.Map}").ToArray();
        Expect(stuck.Length == 0, $"wer nach einem Gebiet steht, hat Boden unter sich{(stuck.Length > 0 ? ", nicht: " + string.Join(", ", stuck) : "")}");
        // The signs that only come while a quest is open: whom to talk to, who waits for the end of it
        var (talk, about) = Quests.All.First(q => q.Value.SubmitNpc != 0 && q.Value.Goals is [{ Kind: "TargetDialog", Step: 0 } g] && g.Tids is [var asked] && asked != q.Value.SubmitNpc);
        var open = new Quests.State(0);
        open.Active[talk] = 3;
        int Above(int map, int tid) => Quests.SignOf(open, map, tid) & 15;
        Expect(Above(about.Goals[0].Map, about.Goals[0].Tids[0]) == 5 && Above(about.SubmitMap, about.SubmitNpc) is 2 or 3, $"Zeichen über Gesprächsziel und Wartendem der Quest {talk}");
        open.Got[talk] = 1;
        Expect(Above(about.Goals[0].Map, about.Goals[0].Tids[0]) != 5, "nach dem Gespräch ist das Zeichen weg");
        open.Active[talk] = 4;
        Expect(Above(about.SubmitMap, about.SubmitNpc) == 4, "wer eine fertige Quest annimmt, hat das Zeichen dafür");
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

    // Both map views need the first array slot, including the submap of the giver.
    static bool AtGiver(LuaTable offers, int id)
    {
        var q = Quests.All[id];
        return offers[(long)id] is LuaTable { Array: [LuaTable point] } offer
            && offer["name"] is LText && offer["acceptable"] is true && offer["icon_type"] is 1L
            && Equals(offer["npc"], (long)q.AcceptNpc) && Equals(point["tid"], (long)q.AcceptNpc)
            && Quests.On(q.Map).Any(n => n.Tid == q.AcceptNpc && Equals(point["uid"], n.Uid)
                && Equals(point["fX"], (double)n.X) && Equals(point["fY"], (double)n.Y) && Equals(point["fZ"], (double)n.Z)
                && Equals(point["area"], (long)Areas.At(q.Map, n.X, n.Y)));
    }

    /// <summary>Plays the first five quests from talking to the first NPC to handing in the last one.</summary>
    static async Task Quest(Peer c)
    {
        Expect(Id(await c.Next()) == 399 && Id(await c.Next()) == 494, "Tasche und Bank");
        var later = Quests.DoublesFor(new Quests.State(1), 5, _ => false).Where(d => !d.Shown).Select(d => d.Npc.Uid).ToHashSet(); // the same people in a later chapter
        foreach (var n in Quests.Enemies.GetValueOrDefault(5, []).Concat(Quests.On(5).Where(n => !later.Contains(n.Uid) && !Quests.IsIdle(new(1), 5, n))).Where(n => !Content.InMausoleum.ContainsKey((5, n.Tid)))) // those of the vision only come with it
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
                else if (c.LastType is World.SyncEnter or World.SyncEnterFinish or World.SyncLeave) continue; // the things for a quest come and go with it
                else if (Pickle.Unpack(f) is var m && (long)m[0]! != 12) return m;
            }
        }
        // A new level brings more quests in between: the list again (546) and quests that begin on their own (636)
        async Task<object?[]> Get(int id)
        {
            var m = await Next();
            while ((long)m[0]! != id && m[0] is (546L or 636L)) m = await Next();
            Expect((long)m[0]! == id, $"Nachricht {id}{((long)m[0]! == id ? "" : $", statt dessen {m[0]}")}");
            return m;
        }
        async Task Talk(int tid, string action, int quest)
        {
            await c.Send(0xFF, Pickle.Pack(11, 100000 + tid));
            var d = await Get(356);
            Expect((string)d[1]! == action && (long)d[2]! == quest && d[7] is LText, $"Dialog {action} {quest}");
        }
        // The client asks for the signs above the NPCs: 3 has a new quest, 4 takes a finished one
        async Task Signs(string when, params (int Tid, long Sign)[] all)
        {
            await c.Send(0xFF, Pickle.Pack(305, new LuaTable([.. all.Select(a => (object?)(100000L + a.Tid)), 1001L])));
            var signs = (LuaTable)(await Get(Quests.Signs))[1]!;
            Expect(signs.Hash.Count == all.Length && all.All(a => Equals(signs[100000L + a.Tid], a.Sign)), $"Zeichen über den NPCs {when}: {string.Join(", ", signs.Hash.Select(s => $"{s.Key} = {s.Value}"))}");
        }
        Expect(((LuaTable)(await Get(154))[1]!).Array.Count == 0, "noch keine Quest");
        async Task<LuaTable> Offers(int? map = null)
        {
            await c.Send(0xFF, map is int scene ? Pickle.Pack(379, scene) : Pickle.Pack(379));
            if (await Get(546) is [_, long reply, LuaTable rows] && reply == (map ?? 5)) return rows;
            throw new Exception($"Offers: expected map {map ?? 5} in message 546");
        }
        Expect(await Get(546) is [_, 5L, LuaTable initial] && AtGiver(initial, 2932) && initial[2934L] is null
            && initial[2932L] is LuaTable { Array: [LuaTable first] } && first["uid"] is 105595L,
            "Offers: the first giver is marked on arrival and the later one is not");
        c.WithThings = true;
        Expect((await Get(Quests.QuestThings))[1] is LuaTable { Array: var things } && things.Contains(5624L) && !things.Contains(5595L), "was nur für Quests da ist, ist bekannt");
        c.WithThings = false;
        // A request for another map must not change the default map of the next request.
        var fresh = new Quests.State(1);
        var available = Quests.All.Where(q => q.Value.AcceptNpc != 0 && fresh.CanAccept(q.Key)).ToLookup(q => q.Value.Map, q => q.Key);
        foreach (int map in available.Select(g => g.Key).Append(3006).Distinct().Order())
        {
            var rows = await Offers(map);
            Expect(rows.Array.Count == 0 && rows.Hash.Count == available[map].Count() && available[map].All(id => AtGiver(rows, id)),
                $"Offers: map {map} lists exactly the eligible quests at their givers");
        }
        var here = await Offers();
        Expect(AtGiver(here, 2932) && here[2934L] is null, "Offers: the default request still shows the starting map");
        await c.Send(0xFF, Pickle.Pack(323, 105597)); // nothing above this one: no answer
        await c.Send(0xFF, Pickle.Pack(323, 105595));
        Expect(await Get(Quests.Sign) is [_, 105595L, 3L], "Zeichen über dem Geber der ersten Quest");
        await Signs("am Anfang", (5595, 3), (5597, 0));
        await c.Send(0xFF, Pickle.Pack(172, 2932, 0, 0)); // nothing accepted yet: no answer
        await Talk(5595, "quest_accept", 2932);
        await c.Send(0xFF, Pickle.Pack(307, 2932, 105595));
        await Get(636); await Get(480); await Get(231);
        Expect((long)((LuaTable)(await Get(636))[1]!)["ID"]! == 2933, "nächste Quest beginnt von selbst");
        await Get(546);
        Expect(await Get(546) is [_, 5L, LuaTable next] && next[2932L] is null && next[2934L] is null,
            "Offers: the completed quest is gone and the next giver still waits");
        await Signs("nach der ersten Quest", (5595, 0), (5597, 4));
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
        await c.Send(3, new byte[21]); // the client reports its entry and holds back everything else until the answer
        await Until(World.SyncEnterFinish, 0);
        await c.Send(2, new byte[13]);
        await Until(2, 0);
        await Talk(5597, "quest_submit", 2933);
        await c.Send(0xFF, Pickle.Pack(172, 2933, 0, 105597));
        await Get(480); await Get(231);
        Expect(await Get(546) is [_, 5L, LuaTable unlocked] && AtGiver(unlocked, 2934)
            && AtGiver(await Offers(5), 2934), "Offers: both the update and the requested map show the new offer at NPC 5597");
        await Signs("nach der zweiten Quest", (5597, 3));
        await Talk(5597, "quest_accept", 2934);
        await c.Send(0xFF, Pickle.Pack(307, 2934, 105597));
        var wanted = (LuaTable)((LuaTable)(await Get(636))[1]!)["templ"]!;
        Expect(wanted["NpcDifficulty"] is 0xFFFFL && wanted["TargetGear1"] is LuaTable gears && gears["IDs"] is LuaTable { Array: var shine } && shine.Contains(5624L), "das Ding für die Quest wird genannt, damit es leuchtet");
        Expect(await Get(546) is [_, 5L, LuaTable accepted] && accepted[2934L] is null
            && (await Offers(5))[2934L] is null, "Offers: an active quest disappears from the update and the requested map");
        await Signs("mit der dritten Quest", (5595, 0), (5597, 0));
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
        Expect(c.Parts is { } parts && parts["huangling"] is false && parts["danmutai"] is null, "das Mausoleum ist am Anfang nicht zu sehen");
        Expect(paid >= 3, "Geld und Erfahrung für die Quests");
    }

    /// <summary>When the cutscenes of the quests are due, in memory.</summary>
    static void Tales()
    {
        Expect(Story.All.Length > 100 && Story.All.Count(s => s.Quests.Any(Quests.All.ContainsKey)) > 100 && Story.All.All(s => s.Male != "" && s.Female != "" && s.Small != "" && s.Length > 0 && s.Maps.Length > 0), "Geschichte: die Szenen haben Namen, Länge und Karte");
        static Place At(int map, float[] p) => new(map, p[0], p[1], p[2], 0);
        var (scene, quest) = Story.All.Where(s => s.Place is not null && s.Lands is null).SelectMany(s => s.Quests.Select(q => (s, q))).First(x => Quests.All.TryGetValue(x.q, out var q) && q.Goals.Length > 0 && !Story.Journeys.ContainsKey(x.q)
            && x.s.Maps.Contains(q.Map) && Story.All.Count(s => s.Quests.Contains(x.q)) == 1 && q.Goals.All(g => g.Tids.Length > 0));
        int way = Enumerable.Range(0, 11).First(v => (Quests.All[quest].Vocations & scene.Vocations & 1 << v) != 0);
        var s = new Quests.State(way) { Level = Levels.Last };
        var there = At(Quests.All[quest].Map, scene.Place!);
        s.Active[quest] = Quests.Accepted;
        bool early = Story.Due(s, there) is null;
        s.Active[quest] = Quests.Ready;
        bool near = Story.Due(s, there) is var (played, forIt) && played == scene && forIt == quest, far = Story.Due(s, there with { X = there.X + 9000 }) is null, elsewhere = Story.Due(s, there with { Map = 3005 }) is null;
        s.Active.Remove(quest);
        s.Finished.Add(quest);
        bool last = Story.Due(s, there with { X = there.X + 9000 }) is not null;
        s.Seen.Add(scene.Id);
        Expect(early && near && far && elsewhere && last && Story.Due(s, there) is null && Quests.State.From(s.Save(), way).Seen.Contains(scene.Id),
            "Geschichte: eine Szene kommt am Ort, wenn alles getan ist, spätestens bei der Abgabe und nur einmal");
        Expect(Story.All.Single(x => x.Quests.Contains(791)).Lands is not null && Story.Journeys.All(j => Story.All.Any(x => x.Quests.Contains(j.Key)) && Story.JourneyOf(j.Key)?.Map == j.Value), "Geschichte: die Reise von der ersten Karte führt nach Baicao");
        // Left in the middle of the departure
        var left = new Quests.State(1) { Level = Levels.Last };
        left.Done.Add(2956);
        var home = new Place(5, 0, 0, 0, 0);
        bool again = Story.Due(Quests.State.From(left.Save(), 1), home) is var (_, journey) && journey == 2956, abroad = Story.Due(left, home with { Map = 1 }) is null;
        left.Done.Add(791);
        Expect(again && abroad && Story.Due(left, home) is null, "Geschichte: eine verpasste Reise kommt wieder, bis es drüben weitergeht");
        // A quest that a newer server puts in front of one that is done already
        var (after, before) = Quests.All.Where(q => q.Value.Pre.Length > 0 && !q.Value.AnyPre && (q.Value.Vocations & 2) != 0 && q.Value.Pre.All(p => (Quests.All[p].Vocations & 2) != 0)).Select(q => (q.Key, q.Value.Pre)).First();
        var old = new Quests.State(1);
        old.Done.Add(after);
        var now = Quests.State.From(old.Save(), 1);
        Expect(before.All(now.Done.Contains) && now.JustDone == 0, "eine neue Quest vor einer erledigten gilt als erledigt");
    }

    /// <summary>The quests of the vision from first to last: they show the mausoleum in place of the terrace, falling leads back to its door, and at the end the terrace is there again.</summary>
    static async Task Mausoleum(Peer c)
    {
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        async Task Begins(int quest) { while (!Equals(((LuaTable)(await Get(636))[1]!)["ID"], (long)quest)) { } }
        Task Stand(double x, double y, double z) => c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", x).Set("y", y).Set("z", z)));
        var door = Game.MausoleumDoor;
        async Task<LuaTable> Told()
        {
            Expect(Convert.ToDouble(((LuaTable)(await Get(772))[3]!).Array[0]) == door.X, "am Eingang des Mausoleums abgesetzt");
            c.Parts = null;
            await c.Send(3, new byte[21]);
            await c.Send(2, new byte[13]);
            do await c.Next(); while (c.LastType != World.TimeSync);
            return c.Parts!;
        }
        c.Parts = null;
        await c.Send(0xFF, Pickle.Pack(115, 0, "!npc 5612")); await Get(772); await c.Send(3, new byte[21]); await Get(546); await Task.Delay(600);
        await c.Send(0xFF, Pickle.Pack(307, 2938, 105612)); await Begins(2938);
        Expect(c.Parts!["huangling"] is false && c.Parts["danmutai"] is null, "vor den Quests ist das Mausoleum verborgen");
        var shade = Quests.Enemies[5].Single(n => n.Tid == 5637);
        Expect(!Quests.On(5).Any(n => n.Tid == 5637), "das Phantom ist ein Gegner, niemand zum Reden");
        Expect(new[] { 5630, 5637, 5651 }.All(tid => World.EnterNpc(Quests.Enemies[5].Single(n => n.Tid == tid), 1.0).AsSpan().IndexOf<byte>([23, 1 << 4, 67, 2 << 4]) >= 0), "Gegner lassen sich anvisieren"); // properties 23: no, 67: yes
        // Places where the owner swam on 2026-12-31. The heights have a floor there too, the surface of the pond.
        Expect(Content.InMausoleum.Values.All(p => new[] { (23468, -66887), (23363, -67281), (22653, -68181) }.All(w => Math.Pow(p[0] - w.Item1, 2) + Math.Pow(p[1] - w.Item2, 2) > 1200 * 1200)), "niemand aus der Vision steht im Teich");
        Expect(new[] { (2946, 5651), (2947, 5652) }.All(q => Quests.All[q.Item1].Goals.Single(g => g.Kind == "TargetRegion").Place is { } at && at.SequenceEqual(Content.InMausoleum[(5, q.Item2)])), "das Ziel liegt weiter vorn, nicht an der Tür");
        var hall = Quests.Enemies[5].Where(n => Content.InMausoleum.ContainsKey((5, n.Tid))).Select(n => n.Uid).ToArray();
        Expect(!c.Around.Contains(shade.Uid) && !hall.Any(c.Around.Contains), "vor den Quests ist niemand aus der Vision zu sehen");
        await c.Send(0xFF, Pickle.Pack(11, 105629)); await Begins(2939);
        for (int round = 0; round < 2; round++) // the first answer can come before the end of the scene
        {
            await c.Send(2, new byte[13]);
            do await c.Next(); while (c.LastType != World.TimeSync);
        }
        Expect(c.Films.Any(f => f.StartsWith("cg_g10_02")) && c.Parts["huangling"] is false && c.Parts["danmutai"] is true, "nach der Szene an der Tür steht die Terrasse wieder");
        await c.Send(0xFF, Pickle.Pack(11, 105625)); await Begins(2941);
        await Task.Delay(600);
        await Stand(door.X + 100, door.Y, door.Z);
        var parts = await Told();
        Expect(parts["huangling"] is true && parts["danmutai"] is false, "das Mausoleum steht anstelle der Terrasse");
        await Task.Delay(600);
        await Stand(door.X + 100, door.Y, door.Z - 3000);
        parts = await Told();
        Expect(parts["huangling"] is true && parts["danmutai"] is true, "nach einem Sturz bleibt die Terrasse stehen");
        var cast = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1032011);
        async Task Defeat(int tid, int quest)
        {
            var enemy = Quests.Enemies[5].Single(n => n.Tid == tid);
            Expect(Math.Abs(enemy.Z - door.Z) < 50, $"Gegner {tid} steht auf dem Boden des Mausoleums");
            await Task.Delay(600);
            while (true)
            {
                await Stand(enemy.X - 200, enemy.Y, enemy.Z);
                await c.Send(9, cast);
                await Task.Delay(300);
                await Stand(enemy.X - 200, enemy.Y, enemy.Z);
                await c.Send(2, new byte[13]);
                bool done = false;
                do if (await c.Next() is var f && c.LastType == 0 && Pickle.Unpack(f) is [480L, long id, ..] && id == quest) done = true; while (c.LastType != World.TimeSync);
                if (done) return;
            }
        }
        Expect(Game.AtMausoleum(new(5, shade.X, shade.Y, shade.Z, 0)) && !Game.AtMausoleum(new(5, 2366, -71735, 64854, 0)), "die Vision beginnt auch beim Phantom, aber nicht am Anfang der Karte");
        Expect(hall.Length == 7 && hall.All(c.Around.Contains), "die Gegner der Vision und das Phantom sind da");
        await Defeat(5630, 2941); await Defeat(5631, 2942); await Defeat(5632, 2943);
        await Defeat(5637, 2944); // the client calls the goal a scripted one, it counts by the defeat
        foreach (var (tid, quest) in new[] { (5651, 2946), (5652, 2947) })
        {
            await Task.Delay(600);
            await Defeat(tid, quest);
        }
        await Defeat(5633, 2948);
        // On foot through the hall to the swords. Nobody may be put back to the door, and the terrace returns behind the roof.
        async Task<double?> Walk(double x, double y, double z)
        {
            await Task.Delay(600);
            await Stand(x, y, z);
            await c.Send(2, new byte[13]);
            double? moved = null;
            do if (await c.Next() is var f && c.LastType == 0 && Pickle.Unpack(f) is [772L, _, _, LuaTable at, ..]) moved = Convert.ToDouble(at.Array[0]); while (c.LastType != World.TimeSync);
            return moved;
        }
        await c.Send(0xFF, Pickle.Pack(115, 0, "!npc 5615")); await Get(772); await c.Send(3, new byte[21]); await Get(546); await Task.Delay(600);
        await Stand(door.X + 100, door.Y, door.Z);
        parts = await Told();
        Expect(parts["huangling"] is true, "auch wer die Halle verlassen hat, kommt mit der Quest bei den Schwertern wieder hinein");
        foreach (var (x, y, z) in Game.Hall)
        {
            Expect(await Walk(x, y, z) is null, $"niemand wird auf dem Weg durch die Halle versetzt ({x}, {y})");
            bool roofed = x < 41000;
            Expect(c.Parts!["huangling"] is true && c.Parts["danmutai"] is bool shown && shown != roofed, $"die Terrasse kommt erst hinter dem Dach zurück ({x}, {y})");
        }
        // On from there: a sword wakes, monsters attack, and the journey to the next map
        async Task Visit(int tid) { await c.Send(0xFF, Pickle.Pack(115, 0, "!npc " + tid)); await Get(772); await c.Send(3, new byte[21]); await Get(546); await Task.Delay(600); }
        async Task Give(int quest) { await c.Send(0xFF, Pickle.Pack(172, quest, 0, 0)); while (!Equals((await Get(480))[1], (long)quest)) { } }
        var sword = Quests.All[2952].Goals[0].Tids[0];
        var blade = Quests.On(5).Single(n => n.Tid == sword);
        Expect(await Walk(blade.X + 100, blade.Y, blade.Z) is null, "die Schwerter sind zu Fuß erreicht");
        await c.Send(0xFF, Pickle.Pack(11, 100000 + sword)); await Begins(2955);
        var friend = Quests.On(5).Single(n => n.Tid == 5613);
        Expect(await Walk(friend.X + 100, friend.Y, friend.Z) is null, "niemand wird von den Schwertern zurück an den Eingang versetzt");
        await Give(2955);
        // The story goes on far below, where nothing but a fall leads
        var guardian = Quests.On(5).Single(n => n.Tid == 5615);
        double? landing;
        while ((landing = await Walk(friend.X + 100, friend.Y, friend.Z)) is null) { }
        await c.Send(3, new byte[21]);
        Expect(Math.Abs(landing.Value - guardian.X) < 500 && c.Films.Any(f => f.StartsWith("cg_g10_04")), "nach der Szene des Gesprächs geht es unten beim Wächter weiter");
        Expect(c.Parts!["huangling"] is false && c.Parts["danmutai"] is true, "nach den Quests ist das Mausoleum wieder verborgen");
        Expect(!hall.Any(c.Around.Contains), "auf der Terrasse steht niemand aus der Vision");
        await c.Send(0xFF, Pickle.Pack(307, 2956, 105615)); await Begins(2956);
        foreach (int tid in Quests.All[2956].Goals.Select(g => g.Tids[0]))
        {
            var enemy = Quests.Enemies[5].Single(n => n.Tid == tid);
            for (bool won = false; !won;)
            {
                await Stand(enemy.X - 200, enemy.Y, enemy.Z);
                await c.Send(9, cast);
                await Task.Delay(300);
                await Stand(enemy.X - 200, enemy.Y, enemy.Z);
                await c.Send(2, new byte[13]);
                do if (await c.Next() is var f && c.LastType == 0 && Pickle.Unpack(f) is [100L, LuaTable about] && Equals(about["ID"], 2956L)) won = true; while (c.LastType != World.TimeSync);
            }
            await Task.Delay(600);
        }
        await Visit(5615);
        await Give(2956);
        var host = Quests.On(5).Single(n => n.Tid == 5615);
        while (!c.Films.Any(f => f.StartsWith("cg_g10_05"))) // it waits until the fight is over
        {
            await Task.Delay(600);
            await Stand(host.X + 100, host.Y, host.Z);
            await c.Send(2, new byte[13]);
            do await c.Next(); while (c.LastType != World.TimeSync);
        }
        bool there = ((LuaTable)(await Get(772))[2]!)["scene_tid"] is 1L;
        await c.Send(3, new byte[21]);
        var landed = await Get(772);
        await c.Send(3, new byte[21]);
        var lands = Story.All.Single(s => s.Quests.Contains(791)).Lands!;
        string films = string.Join(", ", c.Films);
        Expect(there && Convert.ToSingle(((LuaTable)landed[3]!).Array[0]) == lands[0] && new[] { "cg_g10_03", "cg_g10_04", "cg_g10_05", "cg_m13_01" }.All(films.Contains) && c.Films.Distinct().Count() == c.Films.Count,
            $"die Szenen der ersten Karte laufen je einmal und führen auf die nächste: {films}");
        await c.Send(0xFF, Pickle.Pack(115, 0, "!karte 3")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
    }

    /// <summary>One quest that leads to a place, from the NPC that gives it to the one that takes it.</summary>
    static async Task Places(Peer c)
    {
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        await c.Send(0xFF, Pickle.Pack(115, 0, "!stufe 73"));
        while (true) if (await c.Next() is var f && c.LastType == 0 && Pickle.Unpack(f)[0] is 546L) break; // now all quests are open
        // A busy remote map has more offers than the limit for signs over nearby NPCs.
        await c.Send(World.ClientTimeSync, new byte[13]);
        do { await c.Next(); } while (c.LastType != World.TimeSync);
        await c.Send(0xFF, Pickle.Pack(379, 14));
        Expect(await Get(546) is [_, 14L, LuaTable remote] && remote.Hash.Count > Game.MostSigns
            && remote.Hash.All(row => row.Key is long key && Quests.All.TryGetValue((int)key, out var quest)
                && quest.Map == 14 && AtGiver(remote, (int)key)), "Offers: the remote map has positions beyond the nearby sign limit");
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
