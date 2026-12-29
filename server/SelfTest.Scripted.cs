namespace CloudriseReborn;

/// <summary>Quests that had a script of their own on the original server.</summary>
static partial class SelfTest
{
    /// <summary>One of each kind, in memory and over the connection: talking to the NPC of a step, reaching the place of a step.</summary>
    static async Task Scripted(Peer c)
    {
        var steps = Quests.All.Values.Where(q => q.Goals.Any(g => g.Step > 0)).ToArray();
        int people = steps.Count(q => q.Goals.All(g => g.Step == 0 || g.Tids.Length > 0));
        Console.WriteLine($"     {people} Quests mit eigenem Ablauf führen zu NPCs, {steps.Length - people} zu einem Ort");
        Expect(people > 300 && steps.Length - people > 50 && steps.All(q => q.Goals.All(g => g.Place is not null && g.Tids.All(tid => g.Kind == "TargetMonster" || Quests.On(g.Map).Any(n => n.Tid == tid)))), "jeder Schritt hat einen Ort oder NPC");
        Expect(Quests.All.All(q => q.Value.Goals.All(g => g.Step == 0) || q.Value.AcceptNpc != 0 || q.Value.Pre.Length > 0 || Biographies.Of(q.Key) != 0), "jede davon kann beginnen");

        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        static long Progress(object? m) => (long)((LuaTable)((LuaTable)((LuaTable)m!)["progress"]!)["TargetCustom"]!).Array[0]!;

        // Only quests that are open from the start; for the talking one, by an NPC that has no other quest to offer
        var s = new Quests.State(1) { Level = Levels.Last };
        (int, Quests.Quest) Find(Func<Quests.Quest, bool> kind, bool alone = true) => Quests.All.Where(x => x.Value.AcceptNpc != 0 && x.Value.SubmitNpc != 0 && x.Value.SubmitMap == x.Value.Map
            && x.Value.Goals.Length > 0 && x.Value.Goals.All(g => g.Step > 0 && g.Map == x.Value.Map) && kind(x.Value) && s.CanAccept(x.Key)
            && (!alone || Quests.All.All(o => o.Key == x.Key || o.Value.AcceptNpc != x.Value.AcceptNpc || !s.CanAccept(o.Key)))).Select(x => (x.Key, x.Value)).First();
        async Task<LuaTable> Begin(int id, Quests.Quest q)
        {
            await Task.Delay(600);
            await c.Send(0xFF, Pickle.Pack(115, 0, "!karte " + q.Map)); // "!npc" prefers the current map, the same NPC may stand on several
            await Get(772); await c.Send(3, new byte[21]); await Get(546);
            await Task.Delay(600);
            await c.Send(0xFF, Pickle.Pack(115, 0, "!npc " + q.AcceptNpc));
            Expect(Equals(((LuaTable)(await Get(772))[2]!)["scene_tid"], (long)q.Map), $"zu NPC {q.AcceptNpc} auf Karte {q.Map}");
            await c.Send(3, new byte[21]); await Get(546);
            await c.Send(0xFF, Pickle.Pack(307, id, 0));
            return (LuaTable)(await Get(636))[1]!;
        }

        var (id, q) = Find(q => q.Goals is [{ Tids: [var tid, ..] }] && tid == q.SubmitNpc);
        var record = await Begin(id, q);
        Expect(Progress(record) == 0 && Equals(((LuaTable)((LuaTable)record["templ"]!)["TargetCustom1"]!)["Max"], 1L), $"Quest {id} mit eigenem Ablauf angenommen");
        await c.Send(0xFF, Pickle.Pack(11, 100000 + q.SubmitNpc));
        Expect(Progress((await Get(100))[1]) == 1, "NPC angesprochen, Schritt erfüllt");
        Expect(await Get(356) is var d && Equals(d[1], "quest_submit") && Equals(d[2], (long)id), "derselbe NPC nimmt die Quest gleich ab");
        await c.Send(0xFF, Pickle.Pack(172, id, 0, 0));
        Expect(Equals((await Get(480))[1], (long)id), "Quest mit NPC-Schritt abgegeben");

        (id, q) = Find(q => q.Goals.All(g => g.Tids.Length == 0), alone: false); // accepted and handed in by number
        Expect(Progress(await Begin(id, q)) == 0, $"Quest {id} mit einem Ort als Schritt angenommen");
        foreach (var g in q.Goals)
        {
            await Task.Delay(600);
            await c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", (double)g.Place![0]).Set("y", (double)g.Place[1]).Set("z", (double)g.Place[2])));
            Expect(Progress((await Get(100))[1]) == 1, "Ort des Schritts erreicht");
        }
        await c.Send(0xFF, Pickle.Pack(172, id, 0, 0));
        Expect(Equals((await Get(480))[1], (long)id), "Quest mit Orts-Schritt abgegeben");
        await Task.Delay(600);
        await c.Send(0xFF, Pickle.Pack(115, 0, "!karte 3")); await Get(772); await c.Send(3, new byte[21]); await Get(546);
    }
}
