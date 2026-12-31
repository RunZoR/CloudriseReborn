using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The biographies: every one of them in memory, and one from the window to its reward over the connection.</summary>
static partial class SelfTest
{
    static async Task<bool> BiographyPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            BiographyRules();
            BiographyConditionRules();
            FriendshipRules();
            ReputationRules();
            await OneBiography(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Biografien bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Biografien FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>Plays the running biography in memory. What is left over was never offered.</summary>
    static int[] Tell(Quests.State s)
    {
        var b = Biographies.List[s.Biography];
        while (b.Playable.FirstOrDefault(s.CanAccept) is not 0 and var id) { s.Done.Add(id); s.Round.Add(id); }
        return [.. b.Playable.Where(q => !s.Round.Contains(q) && s.ForMe(Quests.All[q]) && !Quests.All[q].Mutex.Any(s.Round.Contains))];
    }

    static void BiographyRules()
    {
        Expect(Biographies.List.Count > 80 && Biographies.List.Values.All(b => b.Playable.Length > 0 && b.Items.All(i => Items.Of(i.Id) is not null)), $"Biografien: {Biographies.List.Count} mit Aufgaben und bekannten Belohnungen");
        // As somebody who has done everything else: each one opens, all of its quests come in turn, and another run begins anew
        var ordinary = Quests.All.Keys.Where(q => Biographies.Of(q) == 0).ToArray();
        for (int vocation = 0; vocation < 10; vocation++)
        {
            if (!Combat.IsClass(vocation)) continue;
            var s = new Quests.State(vocation) { Level = Levels.Last };
            s.Done.UnionWith(ordinary);
            var mine = Biographies.List.Where(b => (b.Value.Vocations & 1 << vocation) != 0).Select(b => b.Key).ToHashSet();
            var holes = new List<string>();
            for (bool more = true; more;)
            {
                more = false;
                foreach (int id in mine)
                {
                    if (s.Told.ContainsKey(id) || !Biographies.IsOpen(s, id, [])) continue;
                    Biographies.Begin(s, id);
                    var left = Tell(s);
                    if (left.Length > 0 || !Biographies.IsOver(s)) holes.Add($"{id}: {string.Join("+", left)}");
                    s.Told[id] = 1;
                    Biographies.Begin(s, id);
                    if (s.Round.Count > 0 || Biographies.IsOver(s) || Tell(s).Length > 0) holes.Add($"{id} again");
                    s.Biography = 0;
                    s.Round.Clear();
                    more = true;
                }
            }
            Expect(holes.Count == 0 && mine.SetEquals(s.Told.Keys), $"Biografien: Klasse {vocation} kann alle {mine.Count} zu Ende bringen{string.Concat(holes.Concat(mine.Except(s.Told.Keys).Select(i => i + " closed")).Select(h => ", " + h))}");
        }
        // Whom or what each step leads to is there
        foreach (var b in Biographies.List)
            foreach (int id in b.Value.Playable)
            {
                var s = new Quests.State(Enumerable.Range(0, 11).First(v => (Quests.All[id].Vocations & 1 << v) != 0)) { Biography = b.Key };
                var asked = new Quests.State(Enumerable.Range(0, 11).First(v => (Quests.All[id].Vocations & 1 << v) != 0));
                if (!asked.Renew(id) || !asked.CanAccept(id) || asked.Biography != b.Key) throw new Exception($"Biography {b.Key}: !quest {id} does not open it");
                s.Active[id] = Quests.All[id].Goals.Length > 0 ? Quests.Accepted : Quests.Ready;
                if (Quests.All[id].SubmitNpc != 0 || Quests.All[id].Goals.Length > 0)
                    if (Biographies.Next(s) is not var (quest, at, off) || quest != id || Biographies.Beside(at, off) is not { } arrival || Math.Abs(arrival.X - at.X) > 3000) throw new Exception($"Biography {b.Key}: quest {id} leads nowhere");
            }
        Expect(true, "Biografien: jede Aufgabe hat ihren Ort");
        Expect(Story.All.Count(x => x.Quests.Any(q => Biographies.Of(q) != 0)) > 40, "Biografien: ihre Szenen gehören zu Aufgaben");

        // A character from before: what it has done counts, what it has begun goes on
        var (key, some) = Biographies.List.First(b => b.Value.Playable.Length > 5 && b.Value.Vocations == 2047);
        var old = new Quests.State(1) { Level = Levels.Last };
        old.Done.UnionWith(some.Playable[..2]);
        old.Active[some.Playable[2]] = Quests.Accepted;
        old = Quests.State.From(old.Save(), 1);
        Expect(old.Active.ContainsKey(some.Playable[2]) && !old.CanAccept(some.Playable[3]), "Biografien: eine früher angenommene Aufgabe bleibt, neue kommen nur aus dem Fenster");
        Biographies.Begin(old, key);
        Expect(old.Round.SetEquals(some.Playable[..2]), "Biografien: was früher getan wurde, zählt im ersten Durchgang");
        old.Told[key] = 2;
        old.Weekly = (5, 1, 6);
        var back = Quests.State.From(old.Save(), 1);
        Expect(back.Biography == key && back.Round.SetEquals(old.Round) && back.Told[key] == 2 && back.Weekly == (5, 1, 6), "Biografien: der Stand kommt zurück");

        var signed = new Quests.State(1) { Biography = 84 };
        signed.Round.Add(3570);
        int offer = Quests.SignOf(signed, 2, 1436);
        signed.Active[3571] = Quests.Ready;
        Expect(offer == 51 && Quests.SignOf(signed, 2, 1436) == 52, "Biografien: ihre Zeichen über den Köpfen");

        // Those of the day: others every day, none when one was done today or three in the week
        var able = new Quests.State(1) { Level = Levels.Last };
        var monday = new DateTime(2026, 12, 28, 12, 0, 0);
        var days = Enumerable.Range(0, 5).Select(d => Biographies.Today(able, monday.AddDays(d))).ToArray();
        Expect(days.All(d => d.Quest != 0 && d.Biographies.Length > 0) && days.Select(d => d.Quest).Distinct().Count() == 5 && Biographies.IsOpen(able, days[0].Biographies[0], days[0].Biographies), "Biografien: jeden Tag andere, und die sind offen");
        able.Weekly = ((int)Loot.Period(2, monday), 1, (int)Loot.Period(1, monday));
        Expect(Biographies.Today(able, monday).Quest == 0 && Biographies.Today(able, monday.AddDays(1)).Quest != 0, "Biografien: nur eine am Tag");
        able.Weekly = able.Weekly with { Count = Biographies.PerWeek };
        Expect(Biographies.Today(able, monday.AddDays(2)).Quest == 0 && Biographies.Today(able, monday.AddDays(3)).Quest != 0, "Biografien: drei in der Woche, am Donnerstag geht es weiter");
        Expect(Biographies.Today(new Quests.State(1), monday).Quest == 0, "Biografien: am Anfang gibt es noch keine");
    }

    /// <summary>Gives what a biography asks for beyond level and quests.</summary>
    static void Fulfil(Connection c, Quests.State s, int id)
    {
        s.Marks[id] = -1_000_000_000_000; // long ago
        foreach (var need in Biographies.List[id].Needs) s.Standing.Add(need.Faction, 100_000);
        foreach (int need in Biographies.List[id].Collections)
            if (need == Spirits.Lantern) c.Items!.LanternGift = true;
            else if (!Collectibles.IsApart(need)) c.Collected!.Add(need);
        foreach (var need in Friendship.Data.Needs.GetValueOrDefault(id, [])) c.Items!.Claim(0, Bag.Favour, need.Npc, 100_000);
    }

    static void BiographyConditionRules()
    {
        const int Masters = 103, Sword = 35, Mourning = 45, Clouds = 49;
        const long Hour = 3_600_000;
        var s = new Quests.State(1) { Level = Levels.Last };
        var bag = Bag.From(null, 1);
        bool Allows(int id, long online = 0, params int[] today) => Biographies.Allows(s, bag, online, id, today, _ => true);
        void Pay(int id) { foreach (var need in Biographies.List[id].Needs) s.Standing.Add(need.Faction, 100_000); }
        var asking = Biographies.List.Where(b => b.Value.Needs.Length > 0 && b.Key is not (Sword or Mourning or Clouds) && !Friendship.Data.Needs.ContainsKey(b.Key)).ToArray();

        int reputed = asking.First(b => b.Value.Needs.All(Reputations.CanEarn)).Key;
        Expect(!Allows(reputed) && Allows(reputed, 0, reputed), $"Biografien: {reputed} braucht Ruf, als eine des Tages nicht");
        Pay(reputed);
        Expect(Allows(reputed), "Biografien: mit dem Ruf geht sie auf");
        int waived = asking.First(b => !b.Value.Needs.Any(Reputations.CanEarn)).Key;
        Expect(Allows(waived), $"Biografien: {waived} verlangt Ruf, den es nicht genug gibt, und bleibt offen");

        Expect(!Allows(Masters) && Allows(Masters, 0, Masters), "Biografien: ohne Freundschaft bleibt sie zu");
        foreach (var need in Friendship.Data.Needs[Masters]) bag.Claim(0, Bag.Favour, need.Npc, 100_000);
        Expect(Allows(Masters), "Biografien: mit der Freundschaft geht sie auf");

        foreach (int id in new[] { Sword, Mourning, Clouds }) Pay(id);
        Expect(!Allows(Sword, 100 * Hour) && !Biographies.Note(s, 1, 0), "Biografien: vor dem Schritt zählt keine Zeit");
        s.Done.Add(138);
        Expect(Biographies.Note(s, 1, 100) && !Biographies.Note(s, 1, 200), "Biografien: der Schritt wird einmal gemerkt");
        Expect(!Allows(Sword, 100 + 15 * Hour - 1) && !Allows(Sword, 100 + 15 * Hour - 1, Sword) && Allows(Sword, 100 + 15 * Hour), "Biografien: fünfzehn Stunden nach der Aufgabe");
        s.Told[44] = 1;
        Expect(Biographies.Note(s, 1, 500) && !Allows(Mourning, 500 + 2 * Hour - 1) && Allows(Mourning, 500 + 2 * Hour), "Biografien: zwei Stunden nach der Biografie davor");
        Expect(!Allows(Clouds) && Biographies.Note(s, 16, 0) && Allows(Clouds), "Biografien: nach dem Besuch der Karte");
        var loaded = Quests.State.From(s.Save(), 1);
        Expect(loaded.Marks.SequenceEqual(s.Marks), "Biografien: die gemerkten Zeitpunkte werden gespeichert");

        s = new Quests.State(1) { Biography = reputed };
        Expect(Allows(reputed), "Biografien: was läuft, bleibt offen");
        (s.Biography, s.Told[reputed]) = (0, 1);
        Expect(Allows(reputed), "Biografien: was zu Ende ist, auch");
    }

    static async Task OneBiography(string dir, Accounts accounts, CancellationToken all)
    {
        const int Wedding = 84, Island = 101; // the first one needs only a level, the second one leads to a map without a travel point
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<List<object?[]>> Until(Peer p)
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
            }
        }
        static async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static async Task<(long Map, LuaTable At, List<object?[]> Said)> Arrive(Peer p)
        {
            var m = await Get(p, 772);
            await p.Send(World.ClientEnter, new byte[21]);
            return ((long)((LuaTable)m[2]!)["scene_tid"]!, (LuaTable)m[3]!, await Until(p));
        }
        static object?[]? One(List<object?[]> said, long id) => said.FirstOrDefault(m => Equals(m[0], id));
        static bool Accepted(List<object?[]> said, long quest) => said.Any(m => m is [636L, LuaTable t] && Equals(t["ID"], quest) && ((LuaTable)t["templ"]!)["IconType"] is 3L);

        accounts.SetPassword("Leser", "ein gutes Wort", true);
        var (a, tcp, _) = await Enter((IPEndPoint)listener.LocalEndpoint, accounts.Issue(accounts.Find("Leser")!, IPAddress.Loopback), "Leser", all);
        using var closing = tcp;
        a.WithBiographies = true;
        await Say(a, 304, new LuaTable().Set("prop_base_name", "Leser").Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
        long pid = (long)((LuaTable)(await Get(a, 628))[1]!)["pid"]!;
        await Say(a, 10, pid);
        var first = One((await Arrive(a)).Said, Biographies.All);
        Expect(first is [_, 0L, LuaTable states, LuaTable limits, 0L, LuaTable] && states[(long)Wedding] is 0L && limits[(long)Wedding] is 7L, "Biografien: beim Betreten sind alle zu");
        Expect(One(await Do(a, 27, true), 784) is [_, LuaTable book, LuaTable, true] && book[1L] is LuaTable master && master["favor_lv"] is 1L, "Book of Aeons: open with a new character");
        Expect(One(await Do(a, Biographies.Start, Wedding), Biographies.Started) is null, "Biografien: eine verschlossene beginnt nicht");
        var grown = await Do(a, 115, 0, "!level 10");
        Expect(grown.Any(m => m is [152L, (long)Wedding, 1L]), "Biografien: mit der Stufe geht eine auf");
        var begun = await Do(a, Biographies.Start, Wedding);
        int[] steps = Biographies.List[Wedding].Playable;
        Expect(One(begun, Biographies.Started) is [_, (long)Wedding, 1L] && Accepted(begun, steps[0]), "Biografien: der Knopf im Fenster gibt die erste Aufgabe");

        long uid(int tid) => Quests.On(2).First(n => n.Tid == tid).Uid;
        var c = game.PlayerForTest(pid)!;
        async Task<List<object?[]>> Play()
        {
            var said = new List<object?[]>();
            foreach (int id in steps)
            {
                var q = Quests.All[id];
                if (q.AcceptNpc != 0) { await Say(a, 115, 0, $"!npc {q.AcceptNpc}"); await Arrive(a); said.AddRange(await Do(a, 11, uid(q.AcceptNpc))); said.AddRange(await Do(a, 307, id, uid(q.AcceptNpc))); }
                Expect(c.Quests!.Active.ContainsKey(id), $"Biografien: Aufgabe {id} ist angenommen");
                foreach (var g in q.Goals)
                    if (g.Hunt) { c.Defeated.Enqueue((g.Tids[0], 46, 1)); said.AddRange(await Do(a, 97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z))); }
                    else if (g.Tids.Length > 0) { await Say(a, 115, 0, $"!npc {g.Tids[0]}"); await Arrive(a); said.AddRange(await Do(a, 11, uid(g.Tids[0]))); }
                    else { c.Place = c.Place with { X = g.Place![0], Y = g.Place[1], Z = g.Place[2] }; await Task.Delay(600, all); said.AddRange(await Do(a, 97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z))); }
                await Say(a, 115, 0, $"!npc {q.SubmitNpc}");
                await Arrive(a);
                said.AddRange(await Do(a, 172, id, 0, uid(q.SubmitNpc)));
                Expect(!c.Quests.Active.ContainsKey(id), $"Biografien: Aufgabe {id} ist abgegeben");
            }
            return said;
        }
        int Coins() => c.Items!.Count(Biographies.List[Wedding].Items[0].Id);
        int before = Coins();
        c.Quests!.Standing.Add(52, 0);
        int liked = c.Quests.Standing.PointsOf(52);
        var over = await Play();
        Expect(over.Where(m => Equals(m[0], (long)Reputations.Changed)).ToArray() is [[_, LuaTable faction, 60L]] && faction["orgid"] is 52L && Equals(faction["repute_val"], liked + 60L) && faction["versus_val"] is 0L
            && faction["unlock"] is true, "Reputation: the first run of a biography gives what the client promises");
        Expect(One(over, Biographies.Ended) is [_, (long)Wedding, (1L << 32 | 3)] && c.Quests!.Biography == 0, "Biografien: mit der letzten Aufgabe ist sie zu Ende");
        int won = Coins() - before;
        Expect(won == Biographies.List[Wedding].Items[0].Count, $"Biografien: die Belohnung kommt von selbst ({won})");

        // Once more, without a reward
        var again = await Do(a, Biographies.Start, Wedding);
        Expect(steps.All(q => again.Any(m => m is [231L, long id, false] && id == q)) && Accepted(again, steps[0]), "Biografien: noch einmal von vorn, die Aufgaben sind wieder offen");
        over = await Play();
        Expect(One(over, Biographies.Ended) is [_, (long)Wedding, (2L << 32 | 3)] && Coins() - before == won && One(over, Reputations.Changed) is null, "Biografien: beim zweiten Mal gibt es nichts mehr");

        await Reputed(a, c, (p, m) => Do(p, m));

        // Given up, and changed for another one
        await Do(a, Biographies.Start, Wedding);
        var given = await Do(a, Biographies.Stop, Wedding);
        Expect(One(given, Biographies.QuestStopped) is [_, long gone] && gone == steps[0] && One(given, Biographies.Stopped) is [_, (long)Wedding, _] && c.Quests!.Active.Count(q => Biographies.Of(q.Key) != 0) == 0
            && steps.All(q => given.Any(m => m is [231L, long id, true] && id == q)), "Biografien: aufgeben nimmt die Aufgabe weg, getan bleibt getan");
        Expect(One(await Do(a, Biographies.Stop, Wedding), Biographies.Stopped) is null, "Biografien: aufgeben geht nur, was läuft");

        // A step on a map without a travel point: the server brings the player there
        c.Quests!.Told[68] = c.Quests.Told[64] = 1;
        await Do(a, 115, 0, "!level 73");
        var story = Biographies.List[Island].Playable;
        int hidden = Array.FindIndex(story, q => Biographies.IsHidden(Quests.All[q].Map));
        c.Quests.Done.UnionWith(story[..hidden]);
        await Do(a, Biographies.Start, Wedding);
        var other = await Do(a, Biographies.Start, Island);
        Expect(other.FindIndex(m => m[0] is (long)Biographies.Stopped) is >= 0 and var ended && other.FindIndex(m => m[0] is (long)Biographies.Started) > ended && Accepted(other, story[hidden]), "Biografien: eine andere löst die laufende ab, ein erster Durchgang geht weiter");
        await Task.Delay(600, all);
        await Say(a, 97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z));
        Expect((await Arrive(a)).Map == Quests.All[story[hidden]].Goals[0].Map, "Biografien: an einen Ort ohne Reisepunkt führt der Server");
        await Say(a, 115, 0, "!map 4");
        await Arrive(a);
        await Task.Delay(600, all);
        Expect(One(await Do(a, 97, new LuaTable().Set("x", c.Place.X).Set("y", c.Place.Y).Set("z", c.Place.Z)), 772) is null, "Biografien: wer dort weggeht, wird nicht wieder geholt");
        await Say(a, 115, 0, "!biography");
        Expect((await Arrive(a)).Map == Quests.All[story[hidden]].Goals[0].Map, "Biografien: !biography bringt zurück");
        var inventory = c.Items!;
        inventory.Claim(0, Bag.Favour, 1, 115);
        inventory.Give(16780186, 1);
        var tea = ((LuaTable)inventory.Save()["items"]!).Array.OfType<LuaTable>().First(i => i.Array[3] is 16780186L);
        var sent = await Do(a, 188, new LuaTable(tea.Array[2]), 1, null);
        Expect(One(sent, 719) is [_, 1L, LuaTable, 30L, 1L, _] && One(sent, 268) is [_, 1L, 30L], "Friendship: gift and points over the connection");
        Expect(One(await Do(a, 479, 1, 2), 342) == null, "Friendship: a locked picture stays locked");
        Expect(One(await Do(a, 63, 1), 757) is [_, 1L, LuaTable, LuaTable, LuaTable] && One(await Do(a, 479, 1, 2), 342) is [_, 1L, 2L], "Friendship: unlock and select a picture");
        // A condition that is met while playing opens the biography at once
        var (reputed, need) = Biographies.List.Where(b => b.Value.Needs is [_] && (b.Value.Vocations & 1 << 1) != 0 && b.Value.Level <= 80 && b.Key is not (35 or 45 or 49) && !Friendship.Data.Needs.ContainsKey(b.Key)
            && b.Value.Collections.Length == 0 && Reputations.CanEarn(b.Value.Needs[0]) && !c.Quests!.Standing.Meets(b.Value.Needs[0])).Select(b => (b.Key, b.Value.Needs[0])).First();
        c.Quests!.Done.UnionWith(Biographies.List[reputed].Quests);
        foreach (int before2 in Biographies.List[reputed].Before) c.Quests.Told.TryAdd(before2, 1);
        var shut = await Do(a, 115, 0, "!level 80");
        Expect(!shut.Any(m => m is [152L, long id, _] && id == reputed), "Biografien: ohne Ruf bleibt sie zu");
        var earned = await Do(a, 115, 0, $"!reputation {need.Faction} 100000");
        Expect(earned.Any(m => m is [152L, long id, 1L] && id == reputed), "Biografien: mit dem Ruf geht sie gleich auf");

        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(3));
        using var saved = new Database(dir);
        var savedBag = Bag.From(saved.Load("Leser").Single()[IStorage.ItemKey] as LuaTable, 1);
        Expect(savedBag.MasterValue(Bag.Portrait, 1) == 2 && savedBag.MasterValue(Bag.Favour, 1) == 145 && savedBag.Count(16780186) == 0, "Friendship: portrait, points and cost stored together");
        var kept = Quests.State.From(saved.Load("Leser").Single()[IStorage.QuestKey] as LuaTable, 1);
        Expect(kept.Biography == Island && kept.Told[Wedding] == 2 && kept.Round.IsSupersetOf(story[..hidden]) && kept.Standing.PointsOf(52) == liked + 60 + 30 && kept.Standing.PointsOf(26) > 51600 && kept.Standing.Settle(kept).Count == 0, "Biografien: der Stand ist gespeichert");
    }
}
