using System.Buffers.Binary;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>One player looks at another: the card, the equipment, the glyphs, the configuration, and an item in the chat.</summary>
    static async Task Inspected(string dir, Peer a, long pidA, Peer b, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send)
    {
        async Task<List<object?[]>> Do(Peer p, params object?[] m) => (await send(p, m)).Said;
        static object?[]? The(List<object?[]> said, int id) => said.LastOrDefault(m => Equals(m[0], (long)id));
        Expect(The(await Do(b, Game.AskCard, pidA), Game.TheirCard) is [_, LuaTable { Array: [LuaTable about, LuaTable, LuaTable, LuaTable { Array: [LuaTable layer] }] }]
            && about["player_info"] is LuaTable person && person["name"] is "Sternig" && person["level"] is long and > 1 && layer["ID"] is 0L, "Ansehen: die Karte eines anderen Spielers (768)");
        var worn = The(await Do(b, Game.AskGear, pidA), Game.TheirGear);
        var gear = worn?.LastOrDefault() as LuaTable ?? new();
        Expect(worn is [_, long whose, 1L, long and > 1, LuaTable { Hash.Count: > 0 }] && whose == pidA
            && gear.Hash.All(g => g is { Key: long and >= 1 and <= 22, Value: LuaTable piece } && piece["tid"] is long tid && Items.IsEquip((int)tid) && piece["equip_prop"] is LuaTable), "Ansehen: seine Ausrüstung mit allen Werten (496)");
        Expect(The(await Do(b, Game.AskGlyphs, pidA), Game.TheirGlyphs) is [_, long, LuaTable { Array.Count: 2 }] && The(await Do(b, Game.AskConfiguration, pidA), Game.TheirConfiguration) is [_, long, LuaTable { Array: [1L, 1L] }],
            "Ansehen: seine Glyphen und seine Konfiguration (155, 534)");
        foreach (int ask in new[] { Game.AskCard, Game.AskGear, Game.AskGlyphs, Game.AskConfiguration })
            foreach (var bad in new object?[][] { [ask], [ask, "x"], [ask, 999_999], [ask, null] })
                Expect((await Do(b, bad)).All(m => m[0] is not ((long)Game.TheirCard or (long)Game.TheirGear or (long)Game.TheirGlyphs or (long)Game.TheirConfiguration)), "Ansehen: wen es nicht gibt, den sieht man nicht");

        // An item in the chat. The client sends what stands in the link, as text.
        var mine = (LuaTable)gear.Hash[0].Value!;
        string number = $"{mine["uid"]}";
        Expect(The(await Do(b, Game.AskLinked, $"{pidA}", number), Game.Linked) is null, "Ansehen: was niemand gezeigt hat, bleibt verborgen");
        await Do(b, 115, 0, $" [link type=\"item\" pid=\"{pidA}\" tid=\"{mine["tid"]}\" uid=\"{number}\"] "); // somebody else cannot show it
        Expect(The(await Do(b, Game.AskLinked, $"{pidA}", number), Game.Linked) is null, "Ansehen: fremde Gegenstände kann man nicht zeigen");
        await Do(a, 115, 0, $"Schau: [link type=\"item\" pid=\"{pidA}\" tid=\"{mine["tid"]}\" uid=\"{number}\" text=\"x\"] ");
        Expect(The(await Do(b, Game.AskLinked, $"{pidA}", number), Game.Linked) is [_, LuaTable shown, long id] && $"{id}" == number && Equals(shown["tid"], mine["tid"]) && shown["equip_prop"] is LuaTable, "Ansehen: ein Gegenstand aus dem Chat (404)");
        foreach (var bad in new object?[][] { [Game.AskLinked], [Game.AskLinked, pidA], [Game.AskLinked, pidA, "x"], [Game.AskLinked, pidA, 0], [Game.AskLinked, pidA, new LuaTable()] })
            Expect(The(await Do(b, bad), Game.Linked) is null, "Ansehen: ungültige Frage nach einem Gegenstand");

        // Looking for items by name
        int tid = (int)(long)mine["tid"]!;
        static string[] Lines(List<object?[]> said) => [.. said.Where(m => Equals(m[0], (long)World.ChatMessage)).Select(m => m[3] as string ?? "")];
        string name = Goods.NameOf(tid);
        Expect(Goods.Find(name, 500).Best.Contains(tid) && Goods.Find(name.ToUpperInvariant(), 500).All == Goods.Find(name, 1).All && Goods.Find(name, 1).Best.Length == 1 && Goods.Find("  ", 5) is ([], 0)
            && Goods.Find(string.Join(' ', name.Split(' ').Reverse()), 500).Best.Contains(tid), "Suche: ein Gegenstand nach seinem Namen, die Reihenfolge der Wörter ist gleich");
        var found = Lines(await Do(a, 115, 0, "!find " + name));
        Expect(found.Length is > 0 and <= 16 && found[0].StartsWith("Server: ", StringComparison.Ordinal) && found[0].Contains("[link type=\"item\"", StringComparison.Ordinal), "Suche: der Befehl nennt Nummern und zeigt die Gegenstände");
        Expect(Lines(await Do(a, 115, 0, "!find qzxqzx")) is [var none] && none.Contains("No item", StringComparison.Ordinal) && Lines(await Do(a, 115, 0, "!find")) is [var how] && how.Contains("!find TEXT", StringComparison.Ordinal), "Suche: nichts gefunden");

        // A post to practise on
        var put = await send(a, [115, 0, "!dummy 5"]);
        Expect(Lines(put.Said).Any(l => l.Contains("level 5", StringComparison.Ordinal)) && put.Frames.Count > 0, "Übungspfosten: er steht da");
        Expect(Lines(await Do(a, 115, 0, "!dummy off")).Any(l => l.Contains("1 taken away", StringComparison.Ordinal)) && Lines(await Do(a, 115, 0, "!dummy off")).Any(l => l.Contains("0 taken away", StringComparison.Ordinal)), "Übungspfosten: und ist wieder weg");

        // A friend to practise healing on: he has little health, can be healed, falls and is gone again
        var called = await send(a, [115, 0, "!partner"]);
        static long Whose(byte[] f) => f.Length >= 8 ? BinaryPrimitives.ReadInt64LittleEndian(f) : 0;
        long friend = called.Frames.Select(Whose).FirstOrDefault(id => id is > 940_000_000 and < 941_000_000);
        Expect(friend != 0 && called.Frames.Any(f => f.AsSpan().SequenceEqual(World.Health(friend, 0.35, true))) && Lines(called.Said).Any(l => l.Contains("little health", StringComparison.Ordinal)), "Übungsfreund: er steht mit wenig Leben da");
        Expect(called.Said.Any(m => Equals(m[0], (long)Buffs.Begin) && Equals(m[1], friend)), "Übungsfreund: er trägt etwas, das man vertreiben kann");
        var heal = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(heal.AsSpan(165), Combat.AnyHeal);
        BinaryPrimitives.WriteInt64LittleEndian(heal.AsSpan(169), friend);
        await a.Send(9, heal);
        await Task.Delay(3500); // the skill takes its time
        var fallen = await send(a, [115, 0, "!partner fall"]);
        Expect(fallen.Said.Any(m => Equals(m[0], 348L) && Equals(m[1], pidA) && Equals(m[2], friend) && Convert.ToDouble(m[7], System.Globalization.CultureInfo.InvariantCulture) >= 1), "Übungsfreund: er lässt sich heilen");
        Expect(fallen.Frames.Any(f => Whose(f) == friend) && Lines(fallen.Said).Any(l => l.Contains("has fallen", StringComparison.Ordinal)), "Übungsfreund: er fällt, wenn man ihn darum bittet");
        Expect(Lines(await Do(a, 115, 0, "!partner off")).Any(l => l.Contains("has gone", StringComparison.Ordinal)) && Lines(await Do(a, 115, 0, "!partner off")).Any(l => l.Contains("Nobody", StringComparison.Ordinal)), "Übungsfreund: und er geht wieder");

        // Whoever tries out his class has a file about it, one for each way of fighting, and need not ask for it: it is written when he takes the other way too
        await Do(a, 115, 0, "!tryout");
        BinaryPrimitives.WriteInt64LittleEndian(heal.AsSpan(169), pidA);
        await a.Send(9, heal);
        await Task.Delay(2500);
        int way = (int)Combat.MasteryOf(null) + 1;
        await Do(a, Combat.ChangeMastery, 3L - way);
        async Task<bool> Until(Func<bool> done) { for (int i = 0; i < 300 && !done(); i++) await Task.Delay(10); return done(); }
        string[] Tried() => Directory.Exists(Path.Combine(dir, "tryout")) ? [.. Directory.GetFiles(Path.Combine(dir, "tryout"), "class*.txt").Order()] : [];
        Expect(await Until(() => Tried().Length == 1) && File.ReadAllText(Tried()[0]).Contains($"  {Combat.AnyHeal} ", StringComparison.Ordinal), "Ausprobieren: beim Wechsel der Kampfart steht schon da, was die Fähigkeiten getan haben");
        await Do(a, 115, 0, "!partner off"); // as after a journey: he stays behind
        var again = await send(a, [115, 0, "!tryout"]);
        Expect(again.Frames.Any(f => Whose(f) > 940_000_000) && Lines(again.Said).Any(l => l.Contains("are here again", StringComparison.Ordinal)) && !Lines(await Do(a, 115, 0, "!tryout")).Any(l => l.Contains("are here again", StringComparison.Ordinal)),
            "Ausprobieren: an einem anderen Ort kommt der Freund wieder dazu");
        Expect(Lines(await Do(a, 115, 0, "!tryoff")).Any(l => l.Contains("data/tryout/class", StringComparison.Ordinal)) && Tried().Length == 2, "Ausprobieren: jede Kampfart hat ihre eigene Datei");
        await Do(a, Combat.ChangeMastery, (long)way);

        // Portraits: those of the class are there from the beginning, all others need their item. With the real tables every picture of a class comes from an item
        var pictures = Honors.Data.Portraits;
        int own = pictures.FirstOrDefault(p => !p.Value.Frame && p.Value is { Free: true, Classes: 1 << 1 }).Key, foreign = pictures.First(p => !p.Value.Frame && p.Value is { Classes: 1 << 3 }).Key;
        int plain = pictures.FirstOrDefault(p => p.Value is { Frame: true, Free: true } && p.Key != 0).Key, special = pictures.First(p => p.Value is { Frame: false, Free: false } && (p.Value.Classes >> 1 & 1) != 0 && p.Key != foreign).Key;
        static bool Shows(List<byte[]> frames, byte[] what) => frames.Any(f => f.AsSpan().SequenceEqual(what));
        Expect(Shows((await send(a, [Honors.UsePortrait, own, plain])).Frames, World.Portrait(pidA, (long)own << 16 | (long)plain)), "Porträt: eines der eigenen Klasse mit einem Rahmen");
        foreach (int bad in new[] { foreign, special, 60_000 }) Expect(!(await send(a, [Honors.UsePortrait, bad, plain])).Frames.Any(f => Shows([f], World.Portrait(pidA, (long)bad << 16 | (long)plain))), $"Porträt: {bad} gehört nicht dazu");
        var has = Honors.AddPortrait(null, 1, special)!;
        Expect(Honors.HasPortrait(has, 1, special) && Honors.AddPortrait(has, 1, special) is null && Honors.AddPortrait(has, 1, own) is null
            && Honors.Portraits(has, 1)[(long)special] is true && Honors.Portraits(has, 1)[(long)foreign] is null, "Porträt: jedes nur einmal");
        // Titles were kept with the settings for two days
        var before = PlayerPreferences.With(has, Honors.Key, PlayerPreferences.With(PlayerPreferences.With((LuaTable)has[Honors.Key]!, "titles", new LuaTable().Set(7L, true).Set(9L, true)), "worn", new LuaTable().Set(1L, 9L)));
        Expect(Honors.OldTitles(has) is null && Honors.OldTitles(before) is var (titles, wore, without) && titles.Order().SequenceEqual([7, 9]) && wore is [9] && Honors.OldTitles(without) is null && Honors.HasPortrait(without, 1, special), "Titel: was mit den Einstellungen gespeichert war, wandert zu den Gegenständen");
        Expect(Honors.Dressed(new LuaTable().Set(IStorage.PreferenceKey, Honors.Show(has, 1, special, 0)))[Honors.Actor] is long face && face == (long)special << 16, "Porträt: auch in der Liste der Figuren");
    }
}
