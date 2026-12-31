using System.Globalization;
using Microsoft.Data.Sqlite;

namespace CloudriseReborn;

/// <summary>The database: taking over the old files, changes by another program, a locked or damaged file, new versions. In a directory of its own.</summary>
static partial class SelfTest
{
    /// <summary>The same text for tables with the same content, in whatever order their keys are.</summary>
    static string Canon(object? v) => v switch
    {
        LuaTable t => "{" + string.Join(",", t.Array.Select(Canon)) + "|" + string.Join(",", t.Hash.Where(kv => kv.Value is not null).Select(kv => Canon(kv.Key) + "=" + Canon(kv.Value)).Order(StringComparer.Ordinal)) + "}",
        byte[] b => "<" + Convert.ToHexString(b) + ">",
        string s => "\"" + s + "\"",
        _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "nil",
    };

    static void Outside(string dir, string sql)
    {
        using var c = Database.Open(Path.Combine(dir, Database.FileName), false);
        using var command = c.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>accounts.json from before the database, here damaged with a good copy next to it.</summary>
    static void OldAccounts(string dir)
    {
        const string text = """{"chef":{"Name":"Chef","Salt":"AAAA","Hash":"AAAA","Rounds":5,"Admin":true,"Created":"2025-12-01T10:00:00.5Z"},"gast":{"Name":"Gast","Salt":"AAAA","Hash":"AAAA","Rounds":5,"Admin":false,"Created":"2025-12-02T10:00:00Z","Banned":true}}""";
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, Accounts.OldFileName);
        File.WriteAllBytes(file, new byte[4]);
        File.WriteAllText(file + ".bak", text);
        var a = new Accounts(dir);
        Expect(a.Find("CHEF") is { Name: "Chef", Admin: true, Banned: false, Rounds: 5 } chef && chef.Created == new DateTime(2025, 12, 1, 10, 0, 0, 500, DateTimeKind.Utc)
            && a.Find("gast") is { Admin: false, Banned: true } && File.ReadAllText(file) == text, "alte Konten kommen mit Rolle und Sperre in die Datenbank, notfalls aus der Sicherung");
        a.SetPassword("Neu", "ein gutes Wort", false);
        Outside(dir, "UPDATE accounts SET role = 'admin' WHERE name = 'neu'; DELETE FROM accounts WHERE name = 'gast'");
        a = new Accounts(dir);
        Expect(a.Find("Neu") is { Admin: true } && a.Find("Gast") is null && a.List().Length == 2, "von Hand geänderte Rollen gelten, gelöschte Konten kommen nicht aus der alten Datei zurück");
    }

    static void Databases(string dir)
    {
        Directory.CreateDirectory(dir);
        string Old(string account) => Path.Combine(dir, $"actors_{Database.Unnamed(account)[1..]}.bin");
        static LuaTable Actor(string name, long pid) => new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1L).Set("face", "v:5;ä").Set("flag", true).Set("part", 0.25)
            .Set("raw", new byte[] { 0xFF, 0 }).Set("deep", new LuaTable(1L, "x").Set("k", 2L)).Set("pid", pid).Set("slot", 1L);

        // The files of today and of earlier versions
        var bag = Bag.From(null, 1);
        bag.SetLevel(56);
        bag.Claim(1028, 3, 10000273, 12345);
        bag.Pay(1234);
        bag.Give(Items.Extension, 1);
        bag.NameSet(2, "Für den Boss", "B");
        int[] some = [.. Quests.All.Where(q => q.Value.Pre.Length == 0).Select(q => q.Key).Order().Take(4)]; // nothing before them that counts as done on loading
        var quests = new Quests.State(1);
        var online = new OnlineTime();
        Expect(online.Count(500, false) is null, "Online time: nothing counts before the world is entered");
        online.Begin(1000);
        online.Count(2500, false);
        online.Begin(3000); // a map load
        var time = online.Count(4000, true)!;
        Expect(online.Count(9000, true) is null && online.Milliseconds == 3000, "Online time: map loads count, being away does not, a second end adds nothing");
        var again = OnlineTime.From(time);
        again.Begin(10000);
        again.Count(12000, true);
        Expect(again.Milliseconds == 5000 && OnlineTime.From(null).Milliseconds == 0, "Online time: goes on after a return, a new character begins at zero");
        quests.Done.UnionWith(some[..2]);
        quests.Active[some[2]] = 3;
        quests.Got[some[2]] = 1;
        quests.Active[some[3]] = 4;
        quests.Seen.UnionWith([7, 12]);
        quests.Standing.Add(26, 700);
        var (story, told) = Biographies.List.First(b => b.Value.Playable.Length > 2 && Quests.All[b.Value.Playable[0]].Pre.Length == 0);
        (quests.Biography, quests.Weekly) = (story, (739000, 2, 739001));
        quests.Told[story] = 1;
        quests.Told[Biographies.List.Keys.Last()] = 3;
        quests.Round.Add(told.Playable[0]);
        quests.Marks[35] = 123_456_789;
        quests.Done.Add(told.Playable[0]);
        var full = Actor("Alt", 1001).Set("prop_base_lv", 56L).Set(IStorage.QuestKey, quests.Save()).Set(IStorage.ItemKey, bag.Save()).Set(IStorage.PlaceKey, new Place(5, 1.5, -2, 3, 90).Save()).Set(IStorage.OnlineKey, time);
        var early = Actor("Früh", 1001).Set(IStorage.QuestKey, new LuaTable().Set("done", new LuaTable([.. Quests.All.Keys.Take(40).Select(q => (object?)(long)q)])));
        SafeFile.Write(Old("local"), Pickle.Pack(new LuaTable(full)));
        File.SetCreationTimeUtc(Old("local"), DateTime.UtcNow.AddHours(-1));
        SafeFile.Write(Old("Gast"), Pickle.Pack(new LuaTable(early)));
        File.WriteAllBytes(Old("kaputt"), new byte[9]);
        var before = Directory.GetFiles(dir).ToDictionary(f => f, File.ReadAllBytes);

        using (var db = new Database(dir))
        {
            OldSaves.Import(dir, db);
            var (came, was) = (Canon(db.Load("local").Single()), Canon(full));
            if (came != was) Console.WriteLine($"  war {was}\n  ist {came}");
            Expect(came == was, "Datenbank: alter Charakter kommt vollständig an");
            Expect(before.All(f => File.ReadAllBytes(f.Key).AsSpan().SequenceEqual(f.Value)), "die alten Dateien bleiben unverändert");
            var guest = db.Load("Gast").Single();
            Expect((long)guest["pid"]! == 1002 && (long)((LuaTable)guest[IStorage.ItemKey]!)["level"]! > Levels.First && Equals(guest["prop_base_lv"], ((LuaTable)guest[IStorage.ItemKey]!)["level"]),
                "doppelte Kennung ersetzt, Stufe aus den alten Quests nachgetragen");
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && db.Load("Gast").Count == 1 && db.HasCharacters("Gast") && !db.HasCharacters("niemand"), "Konto ohne bekannten Namen findet seinen Charakter");
            Expect(db.HasCharacters("kaputt") && Throws<InvalidDataException>(() => db.Load("kaputt")), "beschädigter alter Spielstand sperrt nur dieses Konto");
        }
        using (var db = new Database(dir))
        {
            SafeFile.Write(Old("kaputt"), Pickle.Pack(new LuaTable(Actor("Repariert", 1001))));
            OldSaves.Import(dir, db);
            Expect(db.Load("local").Count == 1 && (long)db.Load("kaputt").Single()["pid"]! == 1003 && db.LastId() == 1003, "nichts wird zweimal übernommen, eine reparierte Datei nachträglich");

            // Somebody works in the file with another program
            Outside(dir, "UPDATE characters SET level = 1 / (level = 20) * 21 WHERE id = 1001"); // fails if it is not the level the player sees
            Outside(dir, "UPDATE characters SET money = money - 1157, name = 'Neu' WHERE id = 1001; INSERT INTO character_items (character_id, place, slot, item_id) SELECT 1001, 2, 20, item_id FROM character_items WHERE character_id = 1001 AND place = 9 LIMIT 1");
            var changed = db.Load("local").Single();
            var mine = Bag.From((LuaTable)changed[IStorage.ItemKey]!, 1);
            Expect(mine.Claimed(1028, 3, 10000273, 12345) && !mine.Claimed(1028, 3, 10000273, 12346), "Dungeon claims survive a database restart and expire");
            var added = ((LuaTable)mine.Save()["items"]!).Array.Cast<LuaTable>().Single(i => i.Array[0] is 2L && i.Array[1] is 20L);
            Expect((string)changed["prop_base_name"]! == "Neu" && mine.Money == 77 && mine.Level == Levels.First + 20 && (long)added.Array[2]! > 0 && ((LuaTable)added.Array[6]!).Array.Count > 0, "von Hand geänderte Werte gelten, ein neuer Gegenstand bekommt Kennung und Werte");
            Expect(Throws<SqliteException>(() => Outside(dir, "UPDATE characters SET level = 'zehn' WHERE id = 1001")) && Throws<SqliteException>(() => Outside(dir, "UPDATE characters SET money = -1 WHERE id = 1001")), "unmögliche Werte nimmt die Datenbank nicht an");

            using (var other = Database.Open(Path.Combine(dir, Database.FileName), false))
            {
                using var open = other.BeginTransaction();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                mine.Pay(23);
                db.Save(1001, IStorage.ItemKey, mine.Save());
                Expect(((LuaTable)db.Load("local").Single()[IStorage.ItemKey]!)["money"] is 100L && clock.ElapsedMilliseconds < 1000 && !db.Flush(TimeSpan.FromMilliseconds(300)), "hält ein anderes Programm die Datei fest, läuft das Spiel weiter");
            }
            Expect(db.Flush(TimeSpan.FromSeconds(8)), "danach wird gespeichert");

            using (db.Together())
            {
                db.Save(1001, IStorage.PlaceKey, new Place(5, 7, 7, 7, 7).Save());
                Expect(!db.Flush(TimeSpan.FromMilliseconds(250)), "was zusammengehört, wird nicht einzeln gespeichert");
                db.Save(1002, IStorage.PlaceKey, new Place(5, 7, 7, 7, 7).Save());
            }
            Outside(dir, "DELETE FROM characters WHERE id = 1003");
            db.Save(1003, IStorage.PlaceKey, Place.Birth.Save());
            db.Delete(1002);
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && db.Load("kaputt").Count == 0 && db.Load("Gast").Count == 0 && ((LuaTable)db.Load("local").Single()[IStorage.PlaceKey]!).Array[1] is 7.0, "gelöschte Charaktere kommen nicht wieder");
        }

        // Damage
        var file = Path.Combine(dir, Database.FileName);
        Database.Copy(dir, Path.Combine(dir, "backup", "test", Database.FileName));
        File.WriteAllBytes(file, new byte[5000]);
        using (var db = new Database(dir)) Expect(db.Load("local").Count == 1 && Directory.GetFiles(dir, "*.defekt-*").Length >= 1, "eine beschädigte Datenbank wird durch die Sicherung ersetzt und aufgehoben");
        var alone = Path.Combine(dir, "allein");
        Directory.CreateDirectory(alone);
        File.WriteAllBytes(Path.Combine(alone, Database.FileName), new byte[5000]);
        Expect(Throws<InvalidDataException>(() => new Database(alone).Dispose()) && new FileInfo(Path.Combine(alone, Database.FileName)).Length == 5000, "ohne Sicherung bleibt sie liegen und der Server startet nicht");

        var previous = Path.Combine(dir, "before-claims");
        Directory.CreateDirectory(previous);
        using (var legacy = Database.Open(Path.Combine(previous, Database.FileName)))
        {
            Database.Upgrade(legacy, previous, Database.Steps[..17]);
            Database.Upgrade(legacy, previous, Database.Steps);
            Expect(Ask(previous, "SELECT count(*) FROM character_dungeon_loot") == 0 &&
                File.Exists(Path.Combine(previous, "backup", $"vor-version-{Database.Steps.Length}", Database.FileName)),
                "An upgraded database starts with no claims and keeps the previous save");
        }

        // A later version of the server
        string[] steps = ["CREATE TABLE a (x INTEGER)", "ALTER TABLE a ADD COLUMN y INTEGER NOT NULL DEFAULT 4"];
        var upgraded = Path.Combine(dir, "version");
        Directory.CreateDirectory(upgraded);
        using (var c = Database.Open(Path.Combine(upgraded, Database.FileName)))
        {
            Database.Upgrade(c, upgraded, steps[..1]);
            Outside(upgraded, "INSERT INTO a VALUES (1)");
            Expect(Throws<SqliteException>(() => Database.Upgrade(c, upgraded, [steps[0], steps[1] + "; UNSINN"])), "ein gescheiterter Umbau ändert nichts");
            Database.Upgrade(c, upgraded, steps);
            Outside(upgraded, "UPDATE a SET y = y + x");
            Expect(File.Exists(Path.Combine(upgraded, "backup", "vor-version-2", Database.FileName)), "eine ältere Datenbank wird beim Start gesichert und umgebaut");
        }
        Outside(dir, "PRAGMA user_version = 1000");
        Expect(Throws<NotSupportedException>(() => new Database(dir).Dispose()), "eine Datenbank einer neueren Version wird nicht angefasst");
    }
}
