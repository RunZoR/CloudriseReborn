using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The Astral Essence and the companions: the client's tables, the rules, and both with two clients on a server of its own. Stars and looks are made up for the test.</summary>
static partial class SelfTest
{
    static Table Of(params (object Key, object? Value)[] all) => all.ToDictionary(p => p.Key, p => p.Value);
    static Table ListOf(params object[] all) => all.Select((v, i) => (Key: (object)(long)(i + 1), Value: (object?)v)).ToDictionary(p => p.Key, p => p.Value);

    /// <summary>A map as the client's table has it. 1 leads to 2, 2 to 3, and 5 can be reached over 4 or 2.</summary>
    static Dictionary<string, Table> StarTables()
    {
        static Table Star(long[] parents, long[] costs, long[] levels, params (string Prop, double Value)[] gains) => Of(("parent_id", ListOf([.. parents.Cast<object>()])), ("level_cost", ListOf([.. costs.Cast<object>()])),
            ("level_condition", ListOf([.. levels.Cast<object>()])), ("level_gain", ListOf([.. gains.Select(g => ListOf(Of(("prop1", g.Prop), ("prop1_value", g.Value), ("prop2", ""))))])));
        var first = Of((1L, Star([], [1], [], ("prop_num_add_main_3", 100))), (2L, Star([1], [1, 2], [0, 0], ("prop_num_add_hp_max", 50), ("prop_num_add_hp_max", 120))),
            (3L, Star([2], [2], [109], ("prop_num_galaxy_1", 0.5))), (4L, Star([], [1], [], ("prop_num_eadd_cri", 0.05))), (5L, Star([4, 2], [1], [], ("prop_num_add_hp_max", 7))), (6L, Star([6], [1], [], ("prop_x", 1))));
        var ranked = Star([], [3], [], ("prop_num_add_hp_max", 1000));
        ranked["pve_level_condition"] = ListOf(40L);
        return new()
        {
            ["galaxy"] = Of((1L, Of((1L, first), (2L, Of((21L, ranked)))))),
            ["items"] = Of((816L, Of(("tid", 816L), ("effects", Of(("Effect_pet_illusion", "31")))))),
            ["pets"] = Of(("pet_show_sheet", Of((11L, Of(("name", "a"), ("slot", 1L), ("slot_limit", Of((2L, true), (3L, 0L))))), (12L, Of(("name", "b"), ("slot", 1L))), (31L, Of(("name", "hat"), ("slot", 2L))), (32L, Of(("name", "bag"), ("slot", 3L)))))),
        };
    }

    static void AstralRules()
    {
        var file = Content.AstralContent(StarTables(), new() { ["prop_num_galaxy_1"] = [2101999] });
        Expect(file.Maps[1][1].Length == 6 && file.Maps[1][2].Single().Costs is [3] && file.Maps[1][1].Single(s => s.Id == 2) is { Parents: [1], Costs: [1, 2], Gains.Length: 2 } two && two.Gains[1]["prop_num_add_hp_max"] == 120, "Sterne: aus den Tabellen des Clients");
        Expect(Content.AstralContent([], []).Maps.Count == 0 && Content.PetContent(new() { ["items"] = [] }).Looks.Count == 0, "Sterne und Begleiter: fehlende Tabellen halten nichts auf");
        Astral.Replace(file);
        Expect(Astral.Ranks is (40, 1), "Sterne: den Rang, den ein Stern verlangt, hat jeder");
        Expect(Astral.PointsAt(Levels.First) == 0 && Astral.PointsAt(Levels.First + 12) == 1 && Astral.PointsAt(Levels.First + 35) == 5 && Astral.PointsAt(Levels.Last - 1) == 23 && Astral.PointsAt(Levels.Last) == 24, "Sterne: 24 Punkte bis zur letzten Stufe");
        static string Way(Dictionary<int, int> lit, int star, int points, int level) => Astral.Way(1, 1, lit, star, points, level) is { } way ? string.Join(' ', way.Select(w => $"{w.Id}.{w.Level}")) : "";
        Expect(Way([], 3, 4, 109) == "1.1 2.1 3.1" && Way([], 3, 3, 109) == "" && Way([], 3, 9, 108) == "", "Sterne: ein Klick beleuchtet den Weg dorthin, wenn Punkte und Stufe reichen");
        Expect(Way(new() { [1] = 1, [2] = 1 }, 2, 4, 50) == "2.2" && Way(new() { [1] = 1, [2] = 2 }, 2, 99, 109) == "" && Way(new() { [1] = 1, [2] = 1 }, 5, 3, 50) == "5.1", "Sterne: höhere Stufe eines Sterns, ein beleuchteter davor genügt");
        Expect(Way([], 77, 99, 109) == "" && Way([], 6, 99, 109) == "" && Astral.Way(2, 1, [], 1, 99, 109) is null, "Sterne: unbekannte und im Kreis verbundene nicht");
        var kept = PlayerPreferences.With(null, Astral.Key, Astral.With(null, 1, 1, new() { [1] = 1, [2] = 9, [3] = 1, [88] = 1 }));
        kept = PlayerPreferences.With(kept, Astral.Key, Astral.With(kept, 1, 2, new() { [4] = 1 }));
        var gains = Astral.Gains(1, (LuaTable)Pickle.Unpack(Pickle.Pack(kept))[0]!);
        Expect(gains.Count == 3 && gains["prop_num_add_hp_max"] == 120 && gains["prop_num_add_main_3"] == 100 && Astral.SpentNow(1, kept) == 6 && Astral.Gains(2, kept).Count == 0, "Sterne: es zählt nur die Karte in Gebrauch, und was es gibt");
        Expect(Astral.Specials(gains).Single() is (695, 0.5, [2101999]), "Sterne: eine besondere Wirkung führt zu ihrem Programm");
        var bag = Bag.From(null, 1);
        var plain = bag.Stats();
        bag.Stars = gains;
        Expect(bag.Stats().Health == plain.Health + 120 && bag.Stats().Attack - plain.Attack is > 200 and < 400, "Sterne: Werte zählen wie auf der Ausrüstung");
        kept = PlayerPreferences.With(kept, Astral.Key, Astral.Won(kept, 1028, 1));
        Expect(Astral.Won(kept, 1028, 1) is null && Astral.Won(kept, 1028, 2) is not null && Astral.BossPoints(kept) == 1 && Astral.PointsOf(kept, Levels.Last) == 25 && Astral.SpentNow(1, kept) == 6
            && Astral.Won(PlayerPreferences.With(kept, Astral.Key, Astral.WithBossPoints(kept, 74)), 1028, 2) is null, "Sterne: ein Boss gibt seinen Punkt einmal, 74 sind genug");

        Pets.Replace(Content.PetContent(StarTables()));
        Expect(Pets.All[31] is { Item: 816, Slot: 2 } && Pets.All[11].With is [2] && Pets.First == 11 && Pets.Of(null).SequenceEqual([11]), "Begleiter: Aussehen aus den Tabellen, das erste hat jeder");
        var saved = PlayerPreferences.With(null, Pets.Key, Pets.With(null, 31));
        saved = PlayerPreferences.With(saved, Pets.Key, Pets.With(saved, 32));
        Expect(Pets.Checked(new LuaTable(11L, 31L), saved) is [11, 31, 0, 0] && Pets.Checked(new LuaTable().Set(1L, 11L).Set(3L, 32L), saved) is null && Pets.Checked(new LuaTable(12L), saved) is null
            && Pets.Checked(new LuaTable(31L), saved) is null && Pets.Checked(new LuaTable(null, 31L), saved) is null && Pets.Checked(new LuaTable(), saved) is [0, 0, 0, 0], "Begleiter: nur was man hat und was zusammenpasst");
        saved = PlayerPreferences.With(saved, Pets.Key, Pets.Wearing(saved, [11, 31, 0, 0]));
        Expect(Pets.Shown((LuaTable)Pickle.Unpack(Pickle.Pack(saved))[0]!) is [11, 31, 0, 0] && Pets.Shown(null) is [0, 0, 0, 0] && ((LuaTable)Pets.Everything(saved)["pet_show_list"]!).Hash.Count == 3, "Begleiter: gespeichert und wieder da");
    }

    static async Task<bool> StarPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            Directory.CreateDirectory(dir);
            AstralRules();
            DaylightRules();
            AgendaRules();
            AlmanacRules();
            var practice = PracticeRules();
            var reach = ReachRules();
            var music = MusicRules();
            var accounts = new Accounts(dir);
            using (var db = new Database(dir)) AddLearner(db);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            await StarsAndCompanions((IPEndPoint)listener.LocalEndpoint, accounts, dir, stop.Token);
            await Rescued((IPEndPoint)listener.LocalEndpoint, accounts, stop.Token);
            await LearningRespawn((IPEndPoint)listener.LocalEndpoint, accounts, stop.Token);
            await practice;
            await reach;
            await music;
            await SpiritsAndLentLives(stop.Token);
            await HealersForMany(stop.Token);
            await Hiding(stop.Token);
            await TakenAlong(stop.Token);
            await RidingTogether(stop.Token);
            await OtherNumbersBetweenPlayers(stop.Token);
            Expect(!serve.IsCompleted, "Sterne: der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            using (var db = new Database(dir))
            {
                var mine = db.Load("Sternig").Single();
                var bag = Bag.From(mine[IStorage.ItemKey] as LuaTable, 1, (mine[IStorage.PreferenceKey] as LuaTable)?[Bag.RestKey] as LuaTable);
                int locks = bag.Gear().Hash.Select(g => g.Value).OfType<LuaTable>().Count(g => bag.RecordOf((long)g["uid"]!)?["mplock"] is true);
                string order = string.Join(' ', bag.SetNames().Array.OfType<LuaTable>().Select(s => s["loc"]));
                Expect(locks == 1 && order == "10 9 11 12 13 14", $"Neustart: Schlösser und die Reihenfolge der Ausrüstungssätze sind gespeichert ({locks}, {order})");
                Expect(Almanac.SignedToday(mine[IStorage.PreferenceKey] as LuaTable, DateTimeOffset.Now), "Neustart: die Anmeldung des Tages auch");
            }
            Console.WriteLine("Teil Sterne bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Sterne FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); Astral.Replace(null); Pets.Replace(null); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static async Task StarsAndCompanions(IPEndPoint server, Accounts accounts, string dir, CancellationToken stop)
    {
        // Everything up to the answer to a clock message
        static async Task<(List<object?[]> Said, List<byte[]> Frames)> Until(Peer p)
        {
            var (said, frames) = (new List<object?[]>(), new List<byte[]>());
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, frames);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f)); else if (p.LastType is World.SyncUpdate or World.SyncEnter or World.MoveCombat or World.MoveToPosition or World.MoveStop) frames.Add(f);
            }
        }
        static async Task<(List<object?[]> Said, List<byte[]> Frames)> Do(Peer p, params object?[] m) { await p.Send(0xFF, Pickle.Pack(m)); return await Until(p); }
        static bool Has(List<byte[]> frames, byte[] wanted) => frames.Any(f => f.AsSpan().SequenceEqual(wanted));
        static bool Within(List<byte[]> frames, Action<Props> what) { var p = new Props(); what(p); var part = p.ToArray(); return frames.Any(f => f.AsSpan().IndexOf(part) >= 0); }
        // The health the last of these messages gives the figure, 0 if none does
        static long Health(List<byte[]> frames)
        {
            foreach (var f in Enumerable.Reverse(frames))
                foreach (var (some, size) in new[] { (20_000L, 2), (70_000L, 4) }) // the number behind the name of the property has two or four bytes
                {
                    var p = new Props();
                    p.Add(304, some);
                    if (f.AsSpan().LastIndexOf(p.ToArray().AsSpan(0, 2)) is >= 0 and var at && at + 2 + size <= f.Length) return size == 2 ? BitConverter.ToInt16(f, at + 2) : BitConverter.ToInt32(f, at + 2);
                }
            return 0;
        }
        async Task<(Peer, TcpClient, long, List<object?[]>, List<byte[]>)> Player(string name)
        {
            accounts.SetPassword(name, "ein gutes Wort", true);
            var (p, tcp, _) = await SelfTest.Enter(server, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, stop);
            (p.WithTalents, p.WithLight) = (true, true);
            async Task<object?[]> Get(long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
            await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1)));
            long pid = (long)((LuaTable)(await Get(628))[1]!)["pid"]!;
            await p.Send(0xFF, Pickle.Pack(10, pid));
            await Get(772);
            await p.Send(3, new byte[21]);
            var (said, frames) = await Until(p);
            return (p, tcp, pid, said, frames);
        }
        var (a, tcpA, pidA, said, frames) = await Player("Sternig");
        using var closeA = tcpA;
        static LuaTable? Stars(List<object?[]> said, int mastery, int configuration) => said.LastOrDefault(m => Equals(m[0], (long)Astral.All)) is [_, LuaTable all] ? (LuaTable?)((LuaTable?)((LuaTable?)all[(long)mastery])?[(long)configuration])?["distribution"] : null;
        Expect(Content.Bytes("lights.json") is null || said.Any(m => m is [(long)Daylight.Shines, string, 0L]), "Tageszeit: beim Betreten der Welt erfährt der Client, welches Licht scheint (402)");
        static bool Synced(List<object?[]> messages, long first, long second) =>
            messages.FindIndex(m => m is [(long)Astral.All, _]) is >= 0 and var maps
            && messages.FindIndex(m => m is [(long)Combat.ConfigurationSync, LuaTable { Array: [long x, long y] }] && x == first && y == second) > maps;
        Expect(Synced(said, 1, 1), "Star selectors receive both indices after the maps (187)");
        Expect(Stars(said, 1, 5) is { Hash.Count: 0 } && Stars(said, 2, 1) is not null && said.First(m => Equals(m[0], (long)Astral.All)) is [_, LuaTable first] && ((LuaTable)first["level_points"]!)[(long)Levels.Last] is 24L
            && ((LuaTable)((LuaTable)first["unlocks"]!)[1L]!)[2L] is 3L, "Sterne: beim Betreten der Welt kommen alle Karten (369)");
        Expect(Within(frames, p => { p.Add(1022, 1); p.Add(Astral.Switch, 1); p.Add(Pets.Switch, 1); }) && Within(frames, p => { p.Add(Pets.Tier, 60L); p.Add(Pets.Debris, new LuaTable()); p.Add(Pets.Energy, 0L); }) && Within(frames, p => p.Add(Pets.Shows, new LuaTable())), "Sterne und Begleiter: die Fenster gehen auf, noch ist kein Begleiter zu sehen");

        (said, frames) = await Do(a, Astral.Light, 3);
        Expect(said.All(m => !Equals(m[0], (long)Astral.Lit)), "Sterne: ohne Punkte bleibt alles dunkel");
        (_, frames) = await Do(a, 115, 0, "!level 73");
        Expect(Within(frames, p => p.Add(Astral.Total, 24L)), "Sterne: mit der Stufe kommen Punkte");
        (said, frames) = await Do(a, Astral.Light, 3);
        Expect(said.Single(m => Equals(m[0], (long)Astral.Lit)) is [_, LuaTable { Array: [LuaTable one, LuaTable, LuaTable three] }, 1L] && one["id"] is 1L && three["id"] is 3L && three["lv"] is 1L && Within(frames, p => p.Add(Astral.Used, 4L)), "Sterne: beleuchtet mit dem Weg dorthin (564), Punkte verbraucht");
        long strong = Health(frames);
        foreach (var bad in new object?[][] { [Astral.Light], [Astral.Light, "x"], [Astral.Light, long.MaxValue], [Astral.Light, -1], [Astral.Look], [Astral.Look, 5] })
            Expect((await Do(a, bad)).Said.All(m => m[0] is not ((long)Astral.Lit or (long)Astral.Theirs)), "Sterne: ungültige Anfrage bewirkt nichts");

        // Another configuration has its own stars, and the first one keeps its own
        (_, frames) = await Do(a, Combat.ChangeConfiguration, 1, 2);
        Expect(Within(frames, p => p.Add(Astral.Used, 0L)), "Sterne: eine andere Konfiguration ist noch dunkel");
        (_, frames) = await Do(a, Combat.ChangeConfiguration, 1, 1);
        Expect(Within(frames, p => p.Add(Astral.Used, 4L)), "Sterne: zurück ist alles wieder da");

        // Companions: a look, and somebody else sees it
        (said, _) = await Do(a, Pets.Open);
        Expect(said.Single(m => Equals(m[0], (long)Pets.Whole)) is [_, LuaTable all] && ((LuaTable)all["pet_show_list"]!).Hash.Select(p => p.Key).SequenceEqual([11L]) && ((LuaTable)all["pet"]!)["shows"] is LuaTable { Hash.Count: 0 }, "Begleiter: das Fenster bekommt, was da ist (383)");
        var (b, tcpB, pidB, _, _) = await Player("Zuschauer");
        using var closeB = tcpB;
        await Until(a);
        (said, frames) = await Do(a, Pets.Change, new LuaTable(11L));
        Expect(said.Any(m => m is [(long)Pets.Changed, Pets.Done]) && said.Any(m => m is [(long)Pets.News, LuaTable, "shows"]) && Has(frames, World.PetLook(pidA, [11, 0, 0, 0])), "Begleiter: anderes Aussehen (397, 442)");
        Expect(Has((await Until(b)).Frames, World.PetLook(pidA, [11, 0, 0, 0])), "Begleiter: ein anderer Spieler sieht ihn");
        Expect((await Do(a, Pets.Change, new LuaTable(12L))).Said.All(m => !Equals(m[0], (long)Pets.Changed)) && (await Do(a, Pets.Change, "x")).Said.Count == 0, "Begleiter: was man nicht hat, geht nicht");
        (said, _) = await Do(a, 115, 0, "!pet 12");
        Expect(said.Any(m => m is [(long)Pets.Got, 12L, true]) && Has((await Until(b)).Frames, World.PetLook(pidA, [12, 0, 0, 0])), "Begleiter: neues Aussehen (455)");
        (said, _) = await Do(b, Pets.Look, pidA);
        Expect(said.Single(m => Equals(m[0], (long)Pets.Theirs)) is [_, long whose, LuaTable theirs] && whose == pidA && ((LuaTable)theirs["shows"]!)[1L] is 12L, "Begleiter: den eines anderen ansehen");
        (said, _) = await Do(b, Astral.Look, pidA);
        Expect(said.Single(m => Equals(m[0], (long)Astral.Theirs)) is [_, long, LuaTable maps] && ((LuaTable)((LuaTable)((LuaTable)maps[1L]!)[1L]!)["distribution"]!).Hash.Count == 3, "Sterne: die eines anderen ansehen (505)");
        await Inspected(dir, a, pidA, b, Do);
        DeedRules();
        await Achieved(a, pidA, Do);
        a.WithCalendar = true;
        await Everyday(a, pidA, b, Do);
        a.WithCalendar = false;
        await Followed(a, pidA, b, pidB, Do);
        await Guided(a, b, dir, Do);
        (_, frames) = await Do(a, 115, 0, "!astral points 3");
        Expect(Within(frames, p => p.Add(Astral.Total, 27L)), "Sterne: Punkte zum Testen");
        (said, frames) = await Do(a, 115, 0, "!astral reset");
        Expect(Stars(said, 1, 1) is { Hash.Count: 0 } && Within(frames, p => p.Add(Astral.Used, 0L)), "Sterne: gelöscht, die Punkte sind wieder frei");
        Expect(strong > 1000 && Health(frames) == strong - 50, $"Sterne: die Werte der Figur ändern sich mit ({strong}, {Health(frames)})");

        // After logging in again
        await Do(a, Astral.Light, 1);
        await Do(a, PlayerPreferences.NameConfiguration, "Raid", 1, 5);
        await Do(a, Combat.ChangeConfiguration, 2, 3);
        (said, frames) = await Do(a, Combat.ChangeConfiguration, 1, 5);
        Expect(said.Any(m => m is [(long)Combat.ConfigurationChanged, 1L, 5L]) && Within(frames, p => p.Add(Astral.Used, 0L)), "Fifth star map starts empty");
        (said, frames) = await Do(a, Astral.Light, 2);
        Expect(said.Any(m => m is [(long)Astral.Lit, _, 5L]) && Health(frames) == strong && Within(frames, p => p.Add(Astral.Used, 2L)), "Fifth map gains health and spends its own points");
        for (int i = 0; i < 100 && Ask(dir, $"SELECT count(*) FROM characters WHERE id = {pidA} AND length(preferences) > 20") != 1; i++) await Task.Delay(50, stop);
        closeA.Close();
        await Task.Delay(300, stop);
        var (again, tcpAgain, _) = await SelfTest.Enter(server, accounts.Issue(accounts.Find("Sternig")!, IPAddress.Loopback), "Sternig", stop);
        using var closeAgain = tcpAgain;
        again.WithTalents = true;
        await again.Send(0xFF, Pickle.Pack(10, pidA));
        while (true) if (await again.Next() is var f && again.LastType == 0 && Id(f) == 772) break;
        await again.Send(3, new byte[21]);
        (said, frames) = await Until(again);
        Expect(Stars(said, 1, 1) is { Hash: [{ Key: 1L, Value: 1L }] } && Within(frames, p => p.Add(Astral.Used, 2L)) && Within(frames, p => p.Add(Pets.Shows, Pets.Table([12, 0, 0, 0]))), "Sterne und Begleiter: nach neuem Anmelden noch da");
        Expect(Synced(said, 5, 3) && Stars(said, 1, 5)?[2L] is 1L
            && Within(frames, p => p.Add(PlayerPreferences.ConfigurationNames, PlayerPreferences.WithName(null, 1, 5, "Raid"))),
            "Login restores both selectors, the custom label and the fifth map");
        (_, frames) = await Do(again, Combat.ChangeConfiguration, 1, 1);
        Expect(Health(frames) == strong - 50 && Within(frames, p => p.Add(Astral.Used, 1L)), "Switching back removes only the fifth map bonus");
        (said, _) = await Do(again, 115, 0, "!astral reset");
        Expect(Stars(said, 1, 1) is { Hash.Count: 0 } && Stars(said, 1, 5)?[2L] is 1L, "Reset leaves the other map intact");
        await Duelled(again, pidA, b, pidB, Do, closeB.Close);
        await GivenUp(again, Do);
    }
}
