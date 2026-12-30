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
            && Daylight.Tell(place, At(12, 0), 0).First() is [Daylight.Shines, "main", 0L] && Daylight.Tell(place with { Map = -1 }, At(8, 0), 0).ToArray() is [[Daylight.Values, long, LuaTable { Hash.Count: 1 } hour]] && hour["Scene.AreaGroup.nDayNightPhase"] is 12L, "Tageszeit: die Nachrichten dafür (402, 490)");
    }

    static void AlmanacRules()
    {
        static DateTimeOffset At(int day, int hour, int minute = 0) => new(new DateTime(2026, 12, day, hour, minute, 0, DateTimeKind.Local));
        LuaTable? mine = null;
        int fortune = 0;
        bool Sign(DateTimeOffset now) { if (Almanac.Sign(mine, now, new Random(5)) is not var (next, drawn)) return false; (mine, fortune) = (next, drawn); return true; }
        bool Take(long day, DateTimeOffset now) { if (Almanac.Claim(mine, day, now) is not var (next, item, count)) return false; mine = next; return item > 0 && count > 0; }
        LuaTable Told(DateTimeOffset now) => (LuaTable)Almanac.Values(5, mine, now)[2]!;
        Expect(!Almanac.SignedToday(null, At(1, 12)) && Told(At(1, 12)) is var none && none["\0\0SignDaily.bTodaySign"] is false && none["\0\0ActivityRun.DailySign_1.State"] is 0L && Almanac.FortuneOf(null, At(1, 12)) is null, "Anmelden: am Anfang ist nichts");
        Expect(Sign(At(1, 12)) && Almanac.SignedToday(mine, At(1, 23)) && !Sign(At(1, 20)) && !Sign(At(2, 5, 59)), "Anmelden: einmal am Tag, und der Tag beginnt um sechs");
        Expect(fortune is >= 6_000_001 and <= 6_000_012 && Almanac.FortuneOf(mine, At(2, 11)) is var (same, left) && same == fortune && left is > 3_500_000 and <= 3_600_000 && Almanac.FortuneOf(mine, At(2, 13)) is null, "Anmelden: das Glück des Tages hält einen Tag");
        Expect(Almanac.Turn(mine, At(1, 13), new Random(5)) is var (_, turned) && turned != fortune && Almanac.Turn(null, At(1, 13), new Random(5)) is null, "Anmelden: eine Glocke dreht es");
        Expect(Sign(At(2, 6)) && !Take(3, At(2, 7)) && Sign(At(4, 9)) && Take(3, At(4, 9)) && !Take(3, At(4, 9)) && !Take(5, At(4, 9)) && !Take(2, At(4, 9)), "Anmelden: das dritte Mal bringt ein Geschenk, auch mit einer Pause dazwischen");
        Expect(Told(At(4, 10)) is var all && all["\0\0SignDaily.bTodaySign"] is true && all["\0\0ActivityRun.DailySign_1.State"] is 3L && all["\0\0ActivityRun.DailySign_1.GetReward.3"] is true && all["\0\0ActivityRun.DailySign_1.GetReward.5"] is false
            && all["\0\0SignDaily.FirstSignTime"] is long first && first == At(1, 12).ToUnixTimeMilliseconds(), "Anmelden: der Client erfährt es über die Pfade seiner Werte (744)");
        Expect(Sign(At(15, 11)) && Told(At(15, 11))["\0\0ActivityRun.DailySign_1.State"] is 4L && Sign(At(16, 11)) && Told(At(16, 11)) is var fresh && fresh["\0\0ActivityRun.DailySign_1.State"] is 1L && fresh["\0\0ActivityRun.DailySign_1.GetReward.3"] is false,
            "Anmelden: vierzehn Tage nach dem ersten Mal beginnt eine neue Runde");
        Expect(((LuaTable)Almanac.List().Array[0]!)["tSignRewards"] is LuaTable { Array.Count: Almanac.Days } gifts && gifts.Array.OfType<LuaTable>().Count(g => g["tid"] is > 0L) == 5, "Anmelden: die Liste hat vierzehn Tage und fünf Geschenke");
    }

    static void AgendaRules()
    {
        Expect(Pickle.Dump(Agenda.Marks([(1001, 3, 1), (1001, 3, 5), (1002, 1, 2)])) == Pickle.Dump(new LuaTable().Set(3L << 32 | 1001, 17L).Set(1L << 32 | 1002, 2L)), "Ziele: wer in dieser Woche besiegt ist, ein Bit für jede Zeile (458)");
        if (Agenda.All.Goals.Count == 0) { Console.WriteLine("     ohne Ziele: der Inhalt kennt sie nicht"); return; }
        var (id, goal) = Agenda.All.Goals.First(g => g.Value.Gifts.Length > 0);
        var (one, news) = Agenda.Reached(null, goal.Map, goal.Mode, goal.Line) ?? (new(), []);
        Expect(news.Contains(id) && Agenda.StateOf(one, id) == 1 && Agenda.Reached(one, goal.Map, goal.Mode, goal.Line) is null && Agenda.Points(one, goal.Tier) == news.Sum(n => Agenda.All.Goals[n].Score),
            $"Ziele: der erste Sieg erreicht ein Ziel, der zweite nicht ({id})");
        var (two, gifts) = Agenda.Claim(one, id) ?? (new(), []);
        Expect(gifts.SequenceEqual(goal.Gifts) && Agenda.StateOf(two, id) == 2 && Agenda.Claim(two, id) is null && Agenda.Claim(null, id) is null && Agenda.Claim(one, 999_999) is null, "Ziele: die Belohnung gibt es einmal");
        Expect(Agenda.News(5, two, [id]) is [744, 5L, LuaTable said, null, LuaTable] && said[$"\0\0PracticeRouteNew.SeasonGoal.{id}.nGetReward"] is 1L && said[$"\0\0PracticeRouteNew.SeasonGoal.{id}.nFinish"] is 1L, "Ziele: der Client erfährt es (744)");
        var all = Agenda.All.Goals.Aggregate((LuaTable?)null, (p, g) => Agenda.Reached(p, g.Value.Map, g.Value.Mode, g.Value.Line)?.Next ?? p);
        var prize = Agenda.All.Prizes[0][0];
        Expect(Agenda.ClaimPrize(null, 0, 1) is null && Agenda.ClaimPrize(all, 0, 4) is null && Agenda.ClaimPrize(all, 0, 1) is null == Agenda.Points(all, 1) < prize.Score, $"Ziele: der Preis verlangt {prize.Score} Punkte, die Instanzen allein geben {Agenda.Points(all, 1)}");
        // Every fight of a dungeon that the window knows has a line of its own there, and at most one is left over: the ordinary enemies
        int fights = 0, rests = 0;
        List<string> wrong = [];
        foreach (var (map, modes) in Agenda.All.Lines.Where(l => Dungeons.All.ContainsKey(l.Key)))
            foreach (var (mode, lines) in modes.Where(m => Dungeons.All[map].Modes.ContainsKey(m.Key)))
            {
                var stops = Dungeons.StopsOf(map, mode);
                int[] at = [.. stops.Concat(Dungeons.All[map].Finale(mode) is { } secret ? [secret] : []).Select(s => Agenda.LineOf(map, mode, s))];
                fights += at.Length;
                if (Agenda.RestOf(map, mode) > 0) rests++;
                if (at.Contains(0) || at.Distinct().Count() < at.Length) wrong.Add($"{map}/{mode} [{string.Join(' ', at)}] of {lines.Length}");
            }
        Expect(fights > 200 && rests > 20 && wrong.Count == 0, $"Ziele: jeder der {fights} Kämpfe hat seine Zeile im Fenster, {rests} Mal bleibt eine für die übrigen Gegner{string.Concat(wrong.Take(30).Select(w => "\n       " + w))}");
    }

    /// <summary>Small things of every day that the windows of the client ask for: the own card, a line about oneself, what is to be seen of the outfit, a lock on an item, dice, giving a quest up.</summary>
    static async Task Everyday(Peer a, long pidA, Peer b, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send)
    {
        async Task<List<object?[]>> Do(Peer p, params object?[] m) => (await send(p, m)).Said;
        static object?[]? The(List<object?[]> said, int id) => said.LastOrDefault(m => Equals(m[0], (long)id));
        static bool Within(List<byte[]> frames, Action<Props> what) { var p = new Props(); what(p); var part = p.ToArray(); return frames.Any(f => f.AsSpan().IndexOf(part) >= 0); }
        Task<(List<object?[]> Said, List<byte[]> Frames)> News(Peer p) => send(p, [Game.AskConfiguration, 1L]);

        // The sign-in of the day
        var signed = await Do(a, Game.InvokeServer, Almanac.Script, "OnPlaySomethingsSigninRequesting", new LuaTable());
        static bool Knows(List<object?[]> said, string path, object value) => said.Any(m => m is [(long)Agenda.Values, long, LuaTable t, ..] && Equals(t["\0\0" + path], value));
        bool fortunes = BuffNames.KindOf(6_000_001) is not null;
        Expect(Knows(signed, "SignDaily.bTodaySign", true) && Knows(signed, "ActivityRun.DailySign_1.State", 1L) && (!fortunes || signed.Any(m => m is [(long)Buffs.Begin, long who, ..] && who == pidA && m[10] is >= 6_000_001L and <= 6_000_012L)),
            "Anmelden: der Knopf zählt den Tag und gibt das Glück dazu");
        Expect(!Knows(await Do(a, Game.InvokeServer, Almanac.Script, "OnPlaySomethingsSigninRequesting", new LuaTable()), "SignDaily.bTodaySign", true), "Anmelden: ein zweites Mal nicht");
        Expect((await Do(a, Game.InvokeServer, Almanac.GiftScript, "GetActivityRunReward", Almanac.GiftList, 3L)).All(m => !Equals(m[0], (long)Agenda.Values)), "Anmelden: ein Geschenk für drei Tage gibt es nach einem nicht");
        Expect((await Do(a, Agenda.Icon, Almanac.Icon)).Any(m => m is [(long)World.InvokeClient, Almanac.Window, "OpenUI", ..]), "Anmelden: das Symbol öffnet das Fenster");
        a.WithActivities = true;
        Expect((await Do(a, Game.InvokeServer, Agenda.Script, "SendTableToClient")).Any(m => m is [(long)World.InvokeClient, Agenda.Window, "SetActivitiesTables", LuaTable { Hash.Count: >= 6 }]), "Ziele: das Fenster bekommt die Listen für die Aktivitäten");
        a.WithActivities = false;

        // The card
        var opened = await Do(a, Cards.Open);
        Expect(The(opened, Cards.Mine) is [_, LuaTable { Array: [LuaTable, LuaTable, LuaTable, LuaTable] }, LuaTable, false] && The(opened, Cards.Window) is [_, LuaTable { Array.Count: 4 }], "Karte: das eigene Fenster geht auf (651, 716)");
        async Task<(LuaTable About, LuaTable Figure, LuaTable Ground)> Seen() => The(await Do(b, Game.AskCard, pidA), Game.TheirCard) is [_, LuaTable { Array: [LuaTable about, LuaTable figure, LuaTable ground, LuaTable] }] ? (about, figure, ground) : (new(), new(), new());
        bool pictures = Cards.Owned(new LuaTable())[3L] is LuaTable { Hash.Count: > 0 };
        var (fresh, before, behind) = await Seen();
        // The body has a second one everybody can choose. Anything else that is sent along does not count.
        long other = before[3L] is 7L ? 8 : 0;
        await Do(a, Cards.Save, new LuaTable(new LuaTable().Set("frame_color", 4L).Set("tags_info", new LuaTable(2L, 5L, 999_999L)), new LuaTable().Set(3L, other).Set(9L, 999L).Set(99L, 1L), new LuaTable(4L, 2L, 3L), "x"));
        var (about, after, still) = await Seen();
        Expect(!pictures || before.Hash.Count > 8 && behind is { } first && first[1L] is 1L && first[2L] is 2L && first[3L] is 3L && after[3L] is 8L && Equals(after[9L], before[9L]) && after[99L] is null && still[1L] is 1L,
            $"Karte: jeder hat eine Figur und einen Hintergrund, und nur was man hat, lässt sich ändern ({Pickle.Dump(before)}, {Pickle.Dump(after)}, {Pickle.Dump(still)})");
        Expect(fresh["frame_color"] is 1L && about["frame_color"] is 4L && (!pictures || about["tags_info"] is LuaTable { Array: [2L, 5L] }), "Karte: Farbe und Etiketten bleiben");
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
        // One stays locked and the first two sets change places, both are looked at again after the end of the server
        Expect(Locks(await Do(a, 456, gear.Uid, (long)Bag.FirstSet, gear.Slot), gear.Uid, true), "Schloss: und noch einmal");
        await Do(a, Bag.OrderSet, 1L, false);
        Expect(Bag.From((LuaTable)Pickle.Unpack(Pickle.Pack(bag.Save()))[0]!, 1, (LuaTable)Pickle.Unpack(Pickle.Pack(bag.Rest()))[0]!).RecordOf(worn.Uid)?["mplock"] is true, "Schloss: es bleibt gespeichert");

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

    /// <summary>"Follow" in the menu of a player: he is led after the other one until a key ends it or the other one is too far away.</summary>
    static async Task Followed(Peer a, long pidA, Peer b, long pidB, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send)
    {
        const string Script = "scripts/combat/buff/2015.lua", Button = "OnFollowPlayer";
        // Both to the same place: where the first one stands is only known to the server, so they go to one everybody can reach
        async Task Stand(Peer p, double x) => await send(p, [97, new LuaTable().Set("x", 1000.0 + x).Set("y", 1000.0).Set("z", 100.0)]);
        await Stand(a, 0); await Stand(b, 2000);
        static bool Hint(List<object?[]> said, string words) => said.Any(m => m is [(long)World.ChatMessage, 62L, "", LText line, ..] && line.Code.Contains(words, StringComparison.Ordinal));
        Expect(Hint((await send(a, [Game.InvokeServer, Script, Button, 5L])).Said, "只能跟随玩家") && Hint((await send(a, [Game.InvokeServer, Script, Button, pidB])).Said, "需要靠近目标"), "Folgen: nur einem Spieler in der Nähe");
        await Stand(b, 500);
        var (said, frames) = await send(a, [Game.InvokeServer, Script, Button, pidB]);
        for (int i = 0; i < 60 && !frames.Any(Led); i++) { await Task.Delay(50); var more = await send(a, [Game.AskConfiguration, 1L]); said.AddRange(more.Said); frames.AddRange(more.Frames); }
        bool Led(byte[] f) => f.Length > 69 && f[69] == 1 && System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(f) == pidA && System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(31)) == 1400;
        var buff = said.FirstOrDefault(m => m is [(long)Buffs.Begin, long who, ..] && who == pidA && m[10] is (long)Mounts.Following);
        Expect(buff is not null && frames.Any(Led), "Folgen: er wird bis kurz hinter den anderen geführt und hat den Buff dafür");
        frames.Clear();
        await Stand(b, 900);
        for (int i = 0; i < 60 && !frames.Any(Again); i++) { await Task.Delay(50); frames.AddRange((await send(a, [Game.AskConfiguration, 1L])).Frames); }
        bool Again(byte[] f) => f.Length > 69 && f[69] == 1 && System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(31)) == 1800;
        Expect(frames.Any(Again), "Folgen: geht der andere weiter, geht er nach");
        said = (await send(a, [96, buff![11]])).Said;
        for (int i = 0; i < 60 && !Hint(said, "你停止了对{1}的跟随"); i++) { await Task.Delay(50); said.AddRange((await send(a, [Game.AskConfiguration, 1L])).Said); }
        Expect(said.Any(m => m is [(long)World.ChatMessage, 62L, "", LText { Code: "B(L(\"你停止了对{1}的跟随\"),\"Zuschauer\")" }, ..]), "Folgen: eine Lauftaste beendet es, und eine Zeile sagt es");
        await send(a, [Game.InvokeServer, Script, Button, pidB]);
        await Stand(b, 9000);
        var lost = new List<object?[]>();
        for (int i = 0; i < 60 && !Hint(lost, "与跟随目标距离过远"); i++) { await Task.Delay(50); lost.AddRange((await send(a, [Game.AskConfiguration, 1L])).Said); }
        Expect(Hint(lost, "与跟随目标距离过远"), "Folgen: ist der andere zu weit weg, hört es auf");
        await Stand(b, 100);
    }
}
