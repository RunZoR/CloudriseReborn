namespace CloudriseReborn;

static partial class SelfTest
{
    static void DaylightRules()
    {
        static DateTime At(int hour, int minute) => new(2026, 12, 30, hour, minute, 0);
        Expect(Daylight.At(At(6, 0)) is (10, 100) && Daylight.At(At(7, 39)) is (10, 1) && Daylight.At(At(7, 40)) is (11, 20) && Daylight.At(At(9, 39)) is (4, 1) && Daylight.At(At(9, 40)) is (5, 100)
            && Daylight.At(At(17, 59)) is (9, 1) && Daylight.At(At(18, 0)) is (10, 100) && Daylight.At(At(5, 59)) is (9, 1) && Daylight.At(At(0, 0)).Part == 6, "Tageszeit: zwölf Teile, zweimal am Tag wird es dunkel");
        Expect(Daylight.Turns(At(6, 0)) == 100 && Daylight.Turns(At(7, 40)) == 120 && Daylight.Turns(At(9, 40)) == 600 && Daylight.IsNight(12) && !Daylight.IsNight(5), "Tageszeit: wann es hell oder dunkel wird");
        Expect(Daylight.Of([("night", 2), ("main", 1), ("snow", 6)]) is ("main", "night") && Daylight.Of([("main", 2), ("Flying", 2)]) is ("main", null) && Daylight.Of([("tag", 1)]) is ("tag", null) && Daylight.Of([("x", 0)]) is null, "Tageszeit: welches Licht einer Karte welches ist");
        if (!Daylight.Changes(14)) return;
        var place = new Place(14, 0, 0, 0, 0);
        Expect(Daylight.Tell(place, At(8, 0), 5).ToArray() is [[Daylight.Shines, "night", 5L], [Daylight.Values, long, LuaTable told]] && told["Scene.AreaGroup.nDayNightPhase"] is 12L && told["Scene.AreaGroup.szNextDayNight"] is "main"
            && Daylight.Tell(place, At(12, 0), 0).First() is [Daylight.Shines, "main", 0L] && Daylight.Tell(place with { Map = -1 }, At(8, 0), 0).Any() == false, "Tageszeit: die Nachrichten dafür (402, 490)");
    }

    /// <summary>Small things of every day that the windows of the client ask for: the own card, a line about oneself, what is to be seen of the outfit, a lock on an item, dice, giving a quest up.</summary>
    static async Task Everyday(Peer a, long pidA, Peer b, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send)
    {
        async Task<List<object?[]>> Do(Peer p, params object?[] m) => (await send(p, m)).Said;
        static object?[]? The(List<object?[]> said, int id) => said.LastOrDefault(m => Equals(m[0], (long)id));
        static bool Within(List<byte[]> frames, Action<Props> what) { var p = new Props(); what(p); var part = p.ToArray(); return frames.Any(f => f.AsSpan().IndexOf(part) >= 0); }
        Task<(List<object?[]> Said, List<byte[]> Frames)> News(Peer p) => send(p, [Game.AskConfiguration, 1L]);

        // The card
        var opened = await Do(a, Cards.Open);
        Expect(The(opened, Cards.Mine) is [_, LuaTable { Array: [LuaTable, LuaTable, LuaTable, LuaTable] }, LuaTable, false] && The(opened, Cards.Window) is [_, LuaTable { Array.Count: 4 }], "Karte: das eigene Fenster geht auf (651, 716)");
        async Task<(LuaTable About, LuaTable Figure, LuaTable Ground)> Seen() => The(await Do(b, Game.AskCard, pidA), Game.TheirCard) is [_, LuaTable { Array: [LuaTable about, LuaTable figure, LuaTable ground, LuaTable] }] ? (about, figure, ground) : (new(), new(), new());
        bool pictures = Cards.Owned(new LuaTable())[3L] is LuaTable { Hash.Count: > 0 };
        var (_, before, behind) = await Seen();
        // The body has a second one everybody can choose. Anything else that is sent along does not count.
        long other = before[3L] is 7L ? 8 : 0;
        await Do(a, Cards.Save, new LuaTable(new LuaTable().Set("frame_color", 4L).Set("tags_info", new LuaTable(2L, 5L, 999_999L)), new LuaTable().Set(3L, other).Set(9L, 999L).Set(99L, 1L), new LuaTable(4L, 2L, 3L), "x"));
        var (about, after, still) = await Seen();
        Expect(!pictures || before.Hash.Count > 8 && behind is { } first && first[1L] is 1L && first[2L] is 2L && first[3L] is 3L && after[3L] is 8L && Equals(after[9L], before[9L]) && after[99L] is null && still[1L] is 1L,
            $"Karte: jeder hat eine Figur und einen Hintergrund, und nur was man hat, lässt sich ändern ({Pickle.Dump(before)}, {Pickle.Dump(after)}, {Pickle.Dump(still)})");
        Expect(about["frame_color"] is 4L && (!pictures || about["tags_info"] is LuaTable { Array: [2L, 5L] }), "Karte: Farbe und Etiketten bleiben");
        foreach (var bad in new object?[][] { [Cards.Save], [Cards.Save, "x"], [Cards.Mood], [Cards.Mood, 5], [Cards.Mood, new string('x', 100)], [Cards.Mood, "a\nb"] }) await Do(a, bad);
        await Do(a, Cards.Mood, "Guten Morgen");
        Expect(Within((await News(b)).Frames, p => p.Add(Cards.MoodOf, "Guten Morgen")) && (await Seen()).About["player_info"] is LuaTable me && me["desc"] is "Guten Morgen", "Karte: der Satz über sich selbst, auch für andere (108)");

        // The small eyes in the character window
        await News(b);
        var (_, frames) = await send(a, [Visible.Part, 1L, true]);
        Expect(Within(frames, p => { p.Add(109, true); p.Add(128, true); }) && Within((await News(b)).Frames, p => { p.Add(109, true); p.Add(128, true); }), "Aussehen: der Kopfschmuck ist zu sehen, für alle");
        (_, frames) = await send(a, [Visible.Clothes, false]);
        Expect(Within(frames, p => p.Add(145, false)), "Aussehen: ohne die Kleidung aus dem Schrank");
        (_, frames) = await send(a, [Visible.Fox, 1L, false]);
        Expect(Within(frames, p => p.Add(127, false)), "Aussehen: ohne den Schweif des Fuchses");
        foreach (var bad in new object?[][] { [Visible.Part], [Visible.Part, 99L, true], [Visible.Part, 1L, 1L], [Visible.Clothes, 0L], [Visible.Fox, 7L, true], [Visible.WeaponAway, "x"] })
            Expect((await send(a, bad)).Frames.Count == 0, "Aussehen: ungültige Wünsche bewirken nichts");
        await Do(a, Visible.Clothes, true);

        // A lock on an item
        var bag = Bag.From(null, 1);
        var gear = (The(await Do(b, Game.AskGear, pidA), Game.TheirGear)?.LastOrDefault() as LuaTable)?.Hash.Select(g => (Slot: (long)g.Key, Uid: (long)((LuaTable)g.Value!)["uid"]!)).First() ?? default;
        static bool Locks(List<object?[]> said, long uid, bool on) => said.Any(m => m is [(long)Forge.Update, long which, LuaTable { Array: [LuaTable { Array: ["mplock", bool how] }] }] && which == uid && how == on);
        Expect(Locks(await Do(a, 456, gear.Uid, (long)Bag.FirstSet, gear.Slot), gear.Uid, true) && (await Do(a, 456, gear.Uid, (long)Bag.FirstSet, gear.Slot)).Count == 0
            && Locks(await Do(a, 344, gear.Uid, (long)Bag.FirstSet, gear.Slot), gear.Uid, false) && (await Do(a, 456, 5L, (long)Bag.FirstSet, gear.Slot)).Count == 0, "Schloss: ein Gegenstand lässt sich sperren und wieder öffnen");
        var worn = bag.Gear().Hash.Select(g => (Slot: Convert.ToInt32(g.Key), Uid: (long)((LuaTable)g.Value!)["uid"]!)).First();
        bag.Lock(Bag.FirstSet, worn.Slot, true);
        Expect(Bag.From((LuaTable)Pickle.Unpack(Pickle.Pack(bag.Save()))[0]!, 1).RecordOf(worn.Uid)?["mplock"] is true, "Schloss: es bleibt gespeichert");

        // Dice
        await News(b);
        static string Rolled(List<object?[]> said) => said.Where(m => m is [(long)World.ChatMessage, 64L, _, string, ..]).Select(m => (string)m[3]!).LastOrDefault(l => l.Contains(" rolls ", StringComparison.Ordinal)) ?? "";
        string mine = Rolled(await Do(a, 105, 3L, 3L)), theirs = Rolled((await News(b)).Said);
        Expect(mine.EndsWith("rolls 3 (3-3)", StringComparison.Ordinal) && mine == theirs && Rolled(await Do(a, 105, 5L, 2L)) == "" && Rolled(await Do(a, 105, 1L, 9_999_999L)) == "" && Rolled(await Do(a, 105)) == "", $"Würfel: alle lesen dieselbe Zahl ({mine})");
    }

    /// <summary>A quest that is not wanted any more, and what the client asks about one.</summary>
    static async Task GivenUp(Peer a, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send)
    {
        async Task<List<object?[]>> Do(params object?[] m) => (await send(a, m)).Said;
        static object?[]? The(List<object?[]> said, int id) => said.LastOrDefault(m => Equals(m[0], (long)id));
        int quest = Quests.All.First(q => q.Value is { AcceptNpc: not 0, Pre.Length: 0, Goals.Length: > 0 } && Biographies.Of(q.Key) == 0).Key;
        if (The(await Do(115, 0, $"!quest {quest}"), 772) is not null) { await a.Send(World.ClientEnter, new byte[21]); await Do(Game.AskConfiguration, 1L); } // it stands in front of whoever gives it
        await Do(307, (long)quest, 0L);
        var told = await Do(244, (long)quest);
        Expect(The(told, 547) is [_, LuaTable link] && Equals(Convert.ToInt64(link["ID"]), (long)quest) && link["CanGiveup"] is true, "Aufgabe: der Name im Chat zeigt, worum es geht (547)");
        var gone = await Do(397, (long)quest);
        Expect(The(gone, 372) is [_, long which2] && which2 == quest && The(gone, 546) is not null, $"Aufgabe: sie lässt sich aufgeben, und jemand bietet sie wieder an (372, {quest})");
        Expect(The(await Do(397, (long)quest), 372) is null && The(await Do(397, 999_999L), 372) is null && The(await Do(397), 372) is null, "Aufgabe: was man nicht hat, kann man nicht aufgeben");
        Expect(The(await Do(343, 5L), 307) is [_, 5L, null], "Aufgabe: wer nicht da ist, hat keinen Ort (307)");
    }
}
