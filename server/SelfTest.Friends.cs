using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Friends, requests and ignored players.</summary>
static partial class SelfTest
{
    /// <summary>A database from before there were friends, then what is kept over a restart.</summary>
    static void FriendDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..6]);
        Outside(dir, "INSERT INTO characters (id, account, slot, name, class, level, saved_at) VALUES (1, 'a', 1, 'Ärmel', 1, 5, '2026-01-01 00:00:00'), (2, 'b', 1, 'Der Ärmste', 2, 1, '2026-01-01 00:00:00'), (3, 'c', 1, 'Arm', 3, 1, '2026-01-01 00:00:00')");
        static string List(Database db, long pid) => string.Join(" ", db.Contacts(pid).Select(k => $"{k.Pid}-{k.Other}-{k.Relation}").Order());
        using (var db = new Database(dir))
        {
            Expect(db.Load("a").Single()["prop_base_name"] is "Ärmel" && db.Contacts(1).Count == 0, "Freunde: ältere Datenbank erweitert, Charaktere unverändert");
            Expect(db.Search("äRM", 10).Select(p => p.Pid).SequenceEqual([1, 2]) && db.Search("ärm", 1).Count == 1 && db.Search("%", 10).Count == 0 && db.Search("' OR 1=1 --", 10).Count == 0, "Freunde: Suche nach Teilen des Namens, auch mit Umlaut");
            Expect(db.People([1, 1, 99]) is { Count: 1 } found && found[1].Level == Levels.First + 4 && found[1].Seen.Year == 2026, "Freunde: Angaben zu Abgemeldeten");
            var chosen = new LuaTable().Set(Honors.Key, new LuaTable().Set("portrait", 357L << 16 | 105));
            foreach (var settings in new[] { chosen, chosen, new LuaTable() }) // twice, then the one from the beginning again
            {
                db.Save(1, IStorage.PreferenceKey, settings);
                Expect(SpinWait.SpinUntil(() => db.People([1])[1].Portrait == Honors.Shown(settings), 5000), "Freunde: auch wer abgemeldet ist, zeigt sein Porträt");
            }
            using (db.Together())
            {
                db.SaveContact(1, 2, Contact.Friend);
                db.SaveContact(2, 1, Contact.Friend);
                db.SaveContact(3, 1, Contact.Requested);
                Expect(List(db, 1) == "1-2-friend 2-1-friend 3-1-requested" && List(db, 3) == "3-1-requested", "Freunde: schon vor dem Schreiben lesbar");
            }
            db.SaveContact(3, 2, Contact.Ignored);
            db.SaveContact(3, 77, Contact.Friend); // nobody has this number
            // A new character and what belongs to it, saved in one go
            using (db.Together())
            {
                db.SaveContact(4, 1, Contact.Ignored);
                db.Add("d", new LuaTable().Set("prop_base_name", "Neu").Set("prop_base_vocation", 1L).Set("pid", 4L).Set("slot", 1L));
                Expect(db.Search("neu", 5) is [{ Pid: 4 }] && db.People([4]).Count == 1, "Freunde: neue Figur sofort gefunden");
            }
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && List(db, 3) == "3-1-requested 3-2-ignored" && List(db, 4) == "4-1-ignored", "Freunde: gespeichert, Unbekannte fallen weg");
            db.SaveContact(4, 1, null);
            db.Delete(2);
            Expect(db.People([2]).Count == 0 && db.Search("Ärmste", 5).Count == 0, "Freunde: gelöschte Figur sofort weg");
        }
        using (var db = new Database(dir))
        {
            Expect(List(db, 1) == "3-1-requested" && List(db, 2) == "", "Freunde: nach einem Neustart noch da, mit einer Figur verschwindet alles zu ihr");
            Outside(dir, "UPDATE character_contacts SET relation = 'friend' WHERE character_id = 3");
            Expect(List(db, 1) == "3-1-friend", "Freunde: eine Änderung von Hand gilt sofort");
            Outside(dir, "UPDATE character_contacts SET relation = 'requested', since = '2026-01-01 00:00:00'");
        }
        using (var db = new Database(dir)) Expect(List(db, 1) == "", "Freunde: alte Anfragen verfallen");
    }

    static async Task Befriending(IPEndPoint game, Accounts accounts, Game running, string dir, CancellationToken stop)
    {
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        // Everything up to the answer to a clock message
        async Task<List<object?[]>> Until(Peer p)
        {
            var all = new List<object?[]>();
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return all;
                if (p.LastType == 0) all.Add(Pickle.Unpack(f));
            }
        }
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static object?[]? Of(List<object?[]> all, long id) => all.LastOrDefault(m => Equals(m[0], id));
        async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        async Task Fails(Peer p, long error, string what, params object?[] m) => Expect(Of(await Do(p, m), Friends.Error)?[1] is long e && e == error, what);
        static LuaTable To(long pid) => new LuaTable().Set("pid", pid).Set("name", "Freundin Anna@Unknown"); // as the client names whom a whisper is for
        static LuaTable BoxIn(object?[]? m) => (LuaTable)((LuaTable)m![1]!).Array[0]!;
        async Task<(Peer P, TcpClient Tcp, long Pid, List<object?[]> Said)> Join(string name, long pid = 0)
        {
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(name.Replace(" ", ""))!, IPAddress.Loopback), name.Replace(" ", ""), stop);
            p.WithFriends = true;
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            return (p, tcp, pid, await Until(p));
        }
        foreach (var (name, admin) in new[] { ("Freundin Anna", true), ("Freund Bert", true), ("Carla", false) }) accounts.SetPassword(name.Replace(" ", ""), "ein gutes Wort", admin);

        var (a, tcpA, pidA, said) = await Join("Freundin Anna");
        using var closingA = tcpA;
        int[] order = [.. new[] { Friends.About, Friends.FriendList, Friends.IgnoredList }.Select(id => said.FindIndex(m => Equals(m[0], (long)id)))];
        Expect(order[0] >= 0 && order[0] < order[1] && order[1] < order[2] && Of(said, 370)![2] is LuaTable && Of(said, 387)![2] is 200L, "Freunde: leere Listen beim Eintritt (665, 370, 387)");
        var (b, tcpB, pidB, _) = await Join("Freund Bert");
        var (c, tcpC, pidC, _) = await Join("Carla");
        tcpC.Dispose(); // offline from here on

        // Search
        var hits = (LuaTable)Of(await Do(a, 7, "fREUND@CloudriseReborn", null), Friends.Found)![2]!;
        var bert = hits.Array.Cast<LuaTable>().Single();
        Expect(Equals(bert["pid"], pidB) && bert["name"] is "Freund Bert" && bert["is_online"] is true && bert["scene_tid"] is null && bert["social_rank_list"] is LuaTable, "Freunde: Suche findet andere, ohne Ort");
        Expect(((LuaTable)Of(await Do(a, 7, "f"), Friends.Found)![2]!).Array.Count == 0 && ((LuaTable)Of(await Do(a, 7, "Freund", 1), Friends.Found)![2]!).Array.Count == 0, "Freunde: ein Buchstabe und Kampfgruppen ohne Treffer");

        // Asking, refusing
        said = await Do(a, 503, pidB);
        var info = (LuaTable)((LuaTable)Of(said, Friends.About)![1]!)[pidB]!;
        Expect(said.FindIndex(m => Equals(m[0], 665L)) < said.FindIndex(m => Equals(m[0], 313L)) && ((LuaTable)Of(said, Friends.Added)![1]!)["is_mutual"] is false && info["is_online"] is false && info["scene_tid"] is null,
            "Freunde: Anfrage steht einseitig in der Liste und verrät nichts");
        var box = BoxIn(await Get(b, Friends.Box));
        Expect(box["tag"] is "friend" && box["func"] is true && Equals(((LuaTable)box["pinfo"]!).Array[0], pidA) && ((LuaTable)box["pinfo"]!).Array[1] is "Freundin Anna", "Freunde: Anfragefenster beim anderen (656)");
        await Fails(a, -3608030731303636118, "Freunde: zweimal fragen geht nicht", 503, pidB);
        await Do(b, 104, 1L); // a box of something else
        Expect(Of(await Until(a), Friends.Removed) is null, "Freunde: ein fremdes Fenster lehnt nichts ab");
        await Say(b, 104, box["msg_id"]);
        Expect(Equals((await Get(a, Friends.Removed))[1], pidB), "Freunde: Ablehnen nimmt die Anfrage weg (541)");

        // Asking, accepting
        await Say(a, 503, pidB);
        box = BoxIn(await Get(b, Friends.Box));
        await Say(b, 503, pidA);
        await Say(b, 104, box["msg_id"]);
        said = await Until(b);
        Expect(((LuaTable)Of(said, Friends.Added)![1]!)["is_mutual"] is true && ((LuaTable)((LuaTable)Of(said, Friends.About)![1]!)[pidA]!)["scene_tid"] is 5L && Equals(Of(said, Friends.BoxGone)?[1], box["msg_id"]), "Freunde: Annehmen macht beide zu Freunden");
        said = await Until(a);
        Expect(((LuaTable)Of(said, Friends.Added)![1]!)["is_mutual"] is true && ((LuaTable)((LuaTable)Of(said, Friends.About)![1]!)[pidB]!)["is_online"] is true && Of(said, Friends.Removed) is null, "Freunde: der Fragende sieht den Freund online");
        await Fails(a, -2535452324771773159, "Freunde: schon befreundet", 503, pidB);
        await Do(b, 115, 0, "!level 20");
        Expect((await Until(a)).Any(m => m is [657L, long grown, "lv", long lv] && grown == pidB && lv == Levels.First + 19), "Freunde: eine neue Stufe kommt sofort an");

        // Going and coming back
        tcpB.Dispose();
        Expect(await Get(a, Friends.Change) is [_, long left, "is_online", false] && left == pidB, "Freunde: Abmelden wird gemeldet (657)");
        (b, tcpB, _, said) = await Join("Freund Bert", pidB);
        using var closingB = tcpB;
        Expect(((LuaTable)((LuaTable)Of(said, Friends.FriendList)![1]!)[pidA]!)["is_mutual"] is true && ((LuaTable)((LuaTable)Of(said, Friends.About)![1]!)[pidA]!)["is_online"] is true, "Freunde: Liste nach neuer Anmeldung");
        Expect((await Until(a)).Any(m => m is [657L, long who, "is_online", true] && who == pidB), "Freunde: Anmelden wird gemeldet");
        await Say(b, 115, 0, "!map 5");
        await Get(b, 772);
        await b.Send(3, new byte[21]);
        Expect(Of(await Until(b), Friends.FriendList) is null && !(await Until(a)).Any(m => m is [657L, _, "is_online", _]), "Freunde: ein Kartenwechsel meldet niemanden ab oder an");

        // Somebody who is not there
        said = await Do(a, 503, pidC);
        Expect(((LuaTable)((LuaTable)Of(said, Friends.About)![1]!)[pidC]!)["name"] is "Carla" && Of(said, Friends.Added) is not null, "Freunde: Anfrage an einen Abgemeldeten");
        (c, tcpC, _, said) = await Join("Carla", pidC);
        Expect(Equals(((LuaTable)BoxIn(Of(said, Friends.Box))["pinfo"]!).Array[0], pidA), "Freunde: er bekommt sie beim Anmelden");
        await Do(c, 503, pidA);
        Expect(((LuaTable)Of(await Until(a), Friends.Added)![1]!)["is_mutual"] is true, "Freunde: und nimmt sie an");
        await Say(c, 401, pidA);
        Expect(Equals((await Get(a, Friends.Removed))[1], pidC) && Equals(Of(await Until(c), Friends.Removed)?[1], pidA), "Freunde: Entfernen gilt für beide");
        await Fails(a, -5609258526165782669, "Freunde: wer keiner ist, lässt sich nicht entfernen", 401, pidC);

        // Ignoring
        said = await Do(a, 396, pidB);
        Expect(Equals(Of(said, Friends.Removed)?[1], pidB) && Of(said, Friends.IgnoredAdded) is [_, long whom, LuaTable entry] && whom == pidB && entry["name"] is "Freund Bert", "Ignorieren beendet die Freundschaft (109)");
        Expect(Equals(Of(await Until(b), Friends.Removed)?[1], pidA), "auch beim Ignorierten");
        await Fails(b, Friends.IgnoredByTarget, "Ignorierte können nicht flüstern", 115, 1, "Leise", To(pidA));
        await Fails(b, Friends.IgnoredByTarget, "Ignorierte können keine Freundschaft anfragen", 503, pidA);
        Expect(Equals(Of(await Do(b, 195, pidA), 559)?[2], pidA), "Ignorierte können nicht in die Gruppe einladen");
        Expect(Equals(Of(await Do(b, 415, pidA), 512)?[1], pidA), "Ignorierte können keinen Handel anfragen");
        await Say(b, 159, 1, pidA);
        Expect(Of(await Do(b, 85, Gestures.GuessId), 378)?[3] is string no && no.Contains("not possible"), "Ignorierte können nicht zu Schere, Stein, Papier einladen");
        Expect(Of(await Do(b, 115, 0, "Umgebung"), 378) is not null && Of(await Do(b, 115, 5, "Welt"), 378) is not null, "der Ignorierte sieht seine eigenen Zeilen");
        bert = ((LuaTable)Of(await Do(b, 7, "Anna"), Friends.Found)![2]!).Array.Cast<LuaTable>().Single();
        Expect(bert["is_online"] is false, "für Ignorierte sieht man abgemeldet aus");
        said = await Until(a);
        Expect(Of(said, 378) is null && Of(said, 656) is null, "beim Ignorierenden kommt nichts davon an");
        await Fails(a, -5022690620041485192, "wen man ignoriert, den fragt man nicht", 503, pidB);
        await Fails(a, -5022690620041485192, "zweimal ignorieren geht nicht", 396, pidB);
        Expect(Of(await Do(a, 435, pidB), 270) is null, "Hinweis des Clients auf einen Ignorierten (435)");
        // The leader of a group decides who asks to join, also when somebody else of it is asked
        await Say(a, 195, pidC);
        await Say(c, 24, BoxIn(await Get(c, 656))["msg_id"], 0);
        await Get(c, 572);
        Expect(Of(await Do(b, 195, pidC), 559) is not null && Of(await Until(a), 557) is null, "Ignorierte können nicht um Aufnahme bitten");
        await Do(a, 9);
        Expect(Equals(Of(await Do(a, 375, pidB), Friends.IgnoredRemoved)?[1], pidB), "nicht mehr ignorieren (328)");
        await Fails(a, -9013608145805813273, "wer nicht ignoriert wird", 375, pidB);
        await Do(b, 115, 1, "Leise", To(pidA));
        Expect(Of(await Until(a), 378)?[3] is "Leise", "danach kommt Flüstern wieder an");
        // Typed by hand the client knows only the name, and adds a server it calls unknown
        said = await Do(b, 115, 1, "Getippt", new LuaTable().Set("name", "freundin aNNA@Unknown"));
        Expect(Of(said, 378) is [_, 1L, string by, "Getippt", string whomTo] && by.Contains($"pid=\"{pidB}\"") && whomTo.Contains($"pid=\"{pidA}\""), "Flüstern nach Namen: der Absender sieht seine Zeile mit dem Empfänger");
        Expect(Of(await Until(a), 378) is [_, 1L, string heard, "Getippt", ..] && heard.Contains($"pid=\"{pidB}\"") && Of(await Until(c), 378) is null, "und nur der Empfänger bekommt sie");
        await Do(b, 115, 1, "Ohne Server", new LuaTable().Set("name", "Freundin Anna"));
        Expect(Of(await Until(a), 378)?[3] is "Ohne Server", "Flüstern nach Namen ohne Server");
        said = await Do(b, 115, 9, "Unter uns", To(pidA));
        Expect(Of(said, Game.PrivateLine) is [_, null, LuaTable mine] && Equals(mine["send_id"], pidB) && Equals(mine["rec_id"], pidA) && mine["rec_name"] is "Freundin Anna" && mine["content"] is "Unter uns" && Of(said, 378) is null
            && Of(await Until(a), Game.PrivateLine) is [_, null, LuaTable hers] && Equals(hers["send_id"], pidB) && hers["content"] is "Unter uns" && Of(await Until(c), Game.PrivateLine) is null, "das Fenster für einen Freund: beide hören die Zeile, sonst niemand");
        await Do(b, 115, 15, "Guten Abend");
        Expect(Of(await Until(a), 378) is [_, 15L, _, "Guten Abend", ..] && Of(await Until(c), 378) is [_, 15L, _, "Guten Abend", ..], "die Kanäle für eine Sprache hört jeder");
        foreach (var nobody in new object?[] { new LuaTable().Set("name", "Niemand@Unknown"), new LuaTable().Set("name", "@"), To(987654321), new LuaTable(), "Freundin Anna", null })
            await Fails(b, Game.ReceiverOffline, "Flüstern an jemanden, der nicht da ist, wird gemeldet", 115, 1, "Leise", nobody);
        Expect(Of(await Until(a), 378) is null, "und kommt bei niemandem an");
        await Do(b, 85, Gestures.GuessId);
        Expect(BoxIn(Of(await Until(a), 656))["tag"] is "finger_guess", "und die Einladung zu Schere, Stein, Papier");

        // Nonsense
        await Fails(a, -7530857148045573211, "Freunde: nicht sich selbst", 503, pidA);
        await Fails(a, -7530857148045573211, "auch nicht ignorieren", 396, pidA);
        await Fails(a, 3269929951126051813, "Freunde: unbekannte Figur", 503, 123L);
        await Fails(a, 3269929951126051813, "unbekannte Figur ignorieren", 396, 123L);
        foreach (int id in new[] { 7, 503, 401, 396, 375, 435, 104 })
            foreach (var value in new object?[] { null, "x", 1.5, new LuaTable(pidB), long.MinValue, true, new string('x', 5000) })
                await Say(a, id, value);
        await Until(a);

        // Full lists. The characters for that exist only in the file.
        Expect(running.FlushPlayerData(TimeSpan.FromSeconds(10)), "Freunde: Charaktere stehen vor dem externen Schreiben in SQLite");
        Outside(dir, "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 200) INSERT INTO characters (id, account, slot, name, class, saved_at) SELECT 5000000 + i, 'viele', i, 'Statist ' || i, 1, '2026-01-01 00:00:00' FROM n");
        Outside(dir, $"INSERT INTO character_contacts (character_id, contact_id, relation) SELECT {pidA}, id, 'friend' FROM characters WHERE account = 'viele'");
        await Fails(a, -7867868057988383741, "Freunde: höchstens 200", 503, pidB);
        Expect(((LuaTable)Of(await Do(a, 7, "Statist"), Friends.Found)![2]!).Array.Count == 20, "Freunde: höchstens 20 Treffer");
        Outside(dir, $"UPDATE character_contacts SET relation = 'ignored' WHERE character_id = {pidA}");
        await Fails(a, 8783356935692675592, "höchstens 200 Ignorierte", 396, pidB);
        Outside(dir, $"DELETE FROM character_contacts WHERE character_id = {pidA}");
        Outside(dir, $"INSERT INTO character_contacts (character_id, contact_id, relation) SELECT id, {pidB}, 'requested' FROM characters WHERE account = 'viele' LIMIT 50");
        await Fails(a, 76768738400039393, "Freunde: höchstens 50 offene Anfragen an einen", 503, pidB);
        Outside(dir, "DELETE FROM characters WHERE account = 'viele'");

        // A character with an open request is deleted
        await Do(c, 503, pidA);
        box = BoxIn(Of(await Until(a), Friends.Box));
        await c.Send(World.ClientLeave, []);
        await Say(c, 166, pidC);
        Expect(Equals((await Get(a, Friends.BoxGone))[1], box["msg_id"]), "Freunde: mit der Figur verschwindet ihre Anfrage");
        tcpC.Dispose();
        (c, tcpC, pidC, _) = await Join("Carla");
        using var closingC = tcpC;
        for (int i = 0; i < 20; i++) await Say(c, 401, 1L);
        Expect((await Until(c)).Any(m => m is [270L, 7910471324988166748]), "Freunde: zu viele Anfragen auf einmal werden gebremst");
    }
}
