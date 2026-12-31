namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>The sets of equipment: a piece in several of them, and their order.</summary>
    static void Wardrobe()
    {
        var bag = Bag.From(null, 0);
        int[] places = [.. Enumerable.Range(1, 22).Where(s => bag.At(Bag.FirstSet, s) is not null)];
        if (places.Length < 2) { Console.WriteLine("     ohne Ausrüstung am Anfang: die Sätze werden übersprungen"); return; }
        LuaTable Of(int set) => (LuaTable)bag.Pieces()[(long)(Bag.FirstSet + set - 1)]!;
        long Uid(int set, int slot) => Of(set)[(long)slot] as long? ?? 0;
        var (one, two) = (places[0], places[1]);
        long first = Uid(1, one), second = Uid(1, two);
        Expect(first > 0 && second > 0 && Uid(2, one) == 0 && bag.PiecesChanged() && !bag.PiecesChanged(), "der Client erfährt, was zu jedem Satz gehört (417), und nur wenn sich etwas ändert");
        Expect(bag.Share(one, Bag.FirstSet + 1, true) && !bag.Share(one, Bag.FirstSet, true) && !bag.Share(one, 3, true) && Uid(1, one) == first && Uid(2, one) == first && bag.PiecesChanged(),
            "ein Stück gehört auf Wunsch zu zwei Sätzen");
        bag.News();
        bag.WearSet(Bag.FirstSet + 1);
        var news = bag.News();
        Expect(bag.At(Bag.FirstSet + 1, one) is not null && bag.At(Bag.FirstSet, one) is null && bag.At(Bag.FirstSet, two) is not null && Uid(1, one) == first && Uid(2, one) == first && news.Length == 2 && Equals(news[^1][0], 35),
            $"beim Wechsel kommt es mit, der Rest bleibt liegen ({news.Length})");
        Expect(bag.TakeOff(one, Bag.Pack, null) && Uid(2, one) == 0 && Uid(1, one) == first, "abgelegt gehört es weiter zum anderen Satz");
        bag.WearSet(Bag.FirstSet);
        Expect(bag.At(Bag.FirstSet, one) is not null && Uid(1, one) == first && Uid(2, one) == 0, "und kommt von dort wieder aus der Tasche");
        bag.Share(one, Bag.FirstSet + 1, true); bag.Share(two, Bag.FirstSet + 2, true);
        Expect(bag.Share(one, Bag.FirstSet + 1, false) && Uid(2, one) == 0 && Uid(1, one) == first && Uid(3, two) == second, "das Häkchen nimmt es auch wieder heraus");
        bag.NameSet(1, "Heilen", "H");
        bag.OrderSets(1, false);
        string Names(Bag b) => string.Join(' ', b.SetNames().Array.Cast<LuaTable>().Select(s => $"{s["loc"]}{s["simpleName"]}"));
        Expect(Names(bag) == "102 9H 113 124 135 146", $"ein Satz rückt in der Liste nach unten ({Names(bag)})");
        bag.NameSet(1, "Raid", "R");
        bag.OrderSets(6, false); bag.OrderSets(1, true);
        var again = Bag.From(bag.Save(), 0, bag.Rest());
        Expect(Names(bag) == "10R 9H 113 124 135 146" && Names(again) == Names(bag) && ((LuaTable)again.Pieces()[(long)(Bag.FirstSet + 2)]!)[(long)two] is long kept && kept == second, "Namen, Reihenfolge und Zugehörigkeit bleiben gespeichert");
    }

    /// <summary>Potions and other things rest after their use, some of them together.</summary>
    static void Pauses()
    {
        const int Potion = 1 << 24 | 5, Other = 1 << 24 | 6, Kind = 7, Elixir = 1721;
        var cool = new Cooldowns();
        Items.Pause potion = new(1500, [Kind]), other = new(0, [Kind]);
        Expect(!cool.Rests(1, Potion, potion) && cool.ItemsOf(1) is null, "ein Trank ist am Anfang bereit");
        var told = cool.Used(1, Potion, potion);
        Expect(told is [[Cooldowns.Together, Kind, ..], [Cooldowns.Item, Potion, 1500, long]] && cool.Rests(1, Potion, potion) && !cool.Rests(2, Potion, potion), "danach ruht er (450), aber nur bei dem, der ihn getrunken hat");
        Expect(!cool.Rests(1, Other, other), "ein anderer Trank ruht erst mit, wenn beide eine gemeinsame Pause haben");
        cool.Share(1, Kind, 3000);
        Expect(cool.Rests(1, Other, other) && cool.ItemsOf(1) is [Cooldowns.AllItems, LuaTable { Hash.Count: 1 }, LuaTable { Hash.Count: 1 } items, LuaTable { Hash.Count: 0 }] && items[(long)Potion] is LuaTable { Array: [long, 1500L] } && cool.ItemsOf(2) is null,
            "und auf der nächsten Karte erfährt der Client beides (281)");
        Expect(cool.Used(1, Elixir, new(2000, [])) is [[Cooldowns.Collection, Elixir, 2000, long]] && cool.ItemsOf(1) is [_, _, LuaTable { Hash.Count: 1 }, LuaTable { Hash.Count: 1 } drunk] && drunk[(long)Elixir] is LuaTable { Array: [long, 2000L] },
            "ein Elixier ist eine Sammlung und ruht in einer eigenen Liste (454)");
    }

    /// <summary>The rewards of the chapters of the story.</summary>
    static void StoryChapters()
    {
        var now = DateTimeOffset.UtcNow;
        int[] some = [.. Quests.All.Where(q => q.Value.Vocations == Quests.All.Values.Max(o => o.Vocations)).Select(q => q.Key).Take(4)];
        if (some.Length < 4) { Console.WriteLine("     ohne Quests: die Kapitel werden übersprungen"); return; }
        var s = new Quests.State(0) { Level = 40 };
        var chapter = new Chapters.Chapter(30, [], false, 0, [some[0], some[1]], [some[2], some[3]], [], false, [[1, 2, 1]], [[2, 1, 0]]);
        LuaTable? kept = null;
        bool Take(bool forQuests, Chapters.Chapter? other = null) { if (Chapters.Claim(kept, s, 5, other ?? chapter, forQuests, now) is not var (next, _)) return false; kept = next; return true; }
        Expect(!Take(true) && !Take(false), "ein Kapitel gibt nichts, solange seine Quests offen sind");
        foreach (int q in new[] { some[0], some[1], some[3] }) s.Done.Add(q);
        Expect(!Take(true, chapter with { Level = 50 }) && !Take(true, chapter with { Camp = true }) && !Take(true, chapter with { Before = [some[2]] }) && !Take(false, chapter with { Others = true }) && !Take(false, chapter with { Biographies = [1] }),
            "Stufe, Lager, Ansehen und Biografien zählen");
        Expect(Take(true) && !Take(true) && Take(false) && !Take(false), "danach gibt es beide Belohnungen, jede einmal");
        var told = Chapters.TakenBy(kept);
        Expect(told.Hash.Count == 2 && told[5L] is true && told[1029L] is true && Chapters.TakenBy(null).Hash.Count == 0, "und der Client erfährt, welche schon weg sind (265)");
    }
}
