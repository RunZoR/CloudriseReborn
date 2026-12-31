namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>Where NPCs and enemies stand, see Content.PlaceTheRest.</summary>
    static void Spots()
    {
        var npcs = Quests.All.Values.SelectMany(q => new[] { (q.Map, Tid: q.AcceptNpc), (Map: q.SubmitMap, Tid: q.SubmitNpc) }).Where(x => x.Tid != 0).Distinct()
            .Select(x => Quests.On(x.Map).First(n => n.Tid == x.Tid)).ToArray();
        var enemies = Quests.Enemies.Values.SelectMany(e => e).ToArray();
        string[] sources = ["scene", "dialog", "talk", "camera", "area", "guess", "hand", "guide", "bounty"];
        Expect(Quests.On(0).Length == 0 && npcs.Concat(enemies).All(n => sources.Contains(n.From) && float.IsFinite(n.X + n.Y + n.Z) && float.IsFinite(n.Face)), "jeder Ort hat eine Herkunft");
        Expect(npcs.All(n => n.From != "guess"), "wer Quests gibt oder annimmt, steht nach Daten des Clients");
        // Tried out in the game: these must not move by guessing
        Expect(new[] { 5595, 5597, 5612 }.All(tid => Quests.On(5).Any(n => n.Tid == tid && n.From == "scene")), "die ersten Quests stehen wie in den Sequenzen");
        Expect(npcs.Count(n => n.From == "talk") > 40 && enemies.Count(e => e.From is "scene" or "area") > 50, "Orte aus Gesprächsszenen und benannten Gebieten");
        Expect(Quests.All.Count > 3700, "die neuen Orte bringen ihre Quests mit");
        NoHeaps();
    }

    /// <summary>Whom a new character sees on each map: nobody inside of somebody else, no person twice, and nobody missing that a quest needs.</summary>
    static void NoHeaps()
    {
        static double Off(Quests.Npc a, Quests.Npc b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));
        const double Around = 400; // four metres
        const int Most = 9;
        int hidden = 0;
        var heaps = new List<string>();
        var densest = (Count: 0, Map: 0, Tid: 0);
        var inside = new List<string>();
        foreach (int map in Quests.All.Values.SelectMany(q => new[] { q.Map, q.SubmitMap }).Distinct().Where(m => m != HomeRules.Map && Quests.On(m).Length > 0).Order())
        {
            var first = Quests.DoublesFor(new Quests.State(0), map, _ => false).ToArray();
            var away = first.Where(d => !d.Shown).Select(d => d.Npc.Uid).ToHashSet();
            hidden += away.Count;
            var here = Quests.On(map).Where(n => !away.Contains(n.Uid) && !Dungeons.LeadsOut(map, n.Uid, 1) && Dungeons.Behind(n.Uid) == 0).ToArray();
            if (here.Select(n => (Npc: n, Count: here.Count(o => Off(n, o) < Around))).MaxBy(x => x.Count) is var heap && heap.Count > densest.Count) densest = (heap.Count, map, heap.Npc.Tid);
            if (heap.Count > Most) heaps.Add($"{heap.Count} on map {map} around {heap.Npc.Tid} ({heap.Npc.X:0}, {heap.Npc.Y:0})");
            foreach (var (i, a) in here.Index()) foreach (var b in here.Skip(i + 1)) if (Off(a, b) < 100) inside.Add($"{map}: {a.Tid} {a.From} and {b.Tid} {b.From}, {Off(a, b):0} cm");
            // Each number alone, as if only a quest of this one were open
            foreach (var (npc, _) in first)
                if (Quests.Cast(map, tid => tid == npc.Tid ? 1 : 0, _ => false).Any(d => d.Npc.Uid == npc.Uid && !d.Shown)) throw new Exception($"{npc.Tid} on map {map} is missing although a quest needs it");
        }
        Console.WriteLine($"     Most in one place: {densest.Count} on map {densest.Map} around {densest.Tid}");
        if (heaps.Count > 0) Console.WriteLine("Heaps: " + string.Join("; ", heaps));
        if (inside.Count > 0) Console.WriteLine($"{inside.Count} stand in somebody: " + string.Join("; ", inside));
        Expect(heaps.Count == 0, $"nirgends mehr als {Most} Figuren im Umkreis von {Around / 100} m");
        Expect(inside.Count == 0, "niemand steht in einem anderen");
        Expect(hidden > 500, $"{hidden} doppelte Figuren warten auf ihre Quest");
        // In Cloudrise: Lilane, Kunwuzi, Qing Yuan, Qilian Cong and Bu Weiyue
        var town = Quests.DoublesFor(new Quests.State(0), 14, _ => false).Where(d => d.Shown).Select(d => d.Npc.Text("prop_base_name")).ToArray();
        Expect(new[] { "鹿蜀紫都", "昆吾子", "清渊", "祁连琮", "步微月" }.All(name => town.Count(t => t == $"L(\"{name}\")") == 1), "in Cloudrise steht jede Person nur einmal");
        var lilane = Quests.On(14).Where(n => n.Tid is 2003 or 10241).OrderBy(n => n.Tid).ToArray();
        bool[] Seen(Func<int, int> need, Func<long, bool> sees) => [.. Quests.Cast(14, need, sees).Where(d => d.Npc.Tid is 2003 or 10241).OrderBy(d => d.Npc.Tid).Select(d => d.Shown)];
        Expect(Seen(_ => 0, _ => false) is [true, false] && Seen(t => t == 10241 ? 1 : 0, _ => false) is [false, true] && Seen(t => t == 10241 ? 4 : t == 2003 ? 1 : 0, _ => false) is [false, true]
            && Seen(_ => 1, _ => false) is [true, false] && Seen(_ => 0, uid => uid == lilane[1].Uid) is [false, true], "nebeneinander zeigt sich nur die Nummer, die gerade am wichtigsten ist, und sie bleibt, bis eine andere gebraucht wird");
    }
}
