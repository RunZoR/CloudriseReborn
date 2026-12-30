using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Groups: invitations, admission requests and membership.</summary>
static partial class SelfTest
{
    static async Task Grouped(Peer a, Peer b, long pidA, long pidB, Func<TcpClient, string, Task<Peer>> login)
    {
        static async Task<object?[]> Get(Peer p, long? id, Func<object?[], bool>? which = null)
        {
            while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && (id is null || Equals(m[0], id)) && which?.Invoke(m) != false) return m;
        }
        static async Task Frame(Peer p, int type, byte[] frame) { while (!((await p.Next()).AsSpan().SequenceEqual(frame) && p.LastType == type)) { } }
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static bool Has(object?[] m, long pid) => m[1] is LuaTable t && ((LuaTable)t["members"]!)[pid] is LuaTable;
        async Task<object?[]> Invite(Peer from, Peer to, long whom)
        {
            await Say(from, 195, whom);
            return await Get(to, 656);
        }
        async Task<long> Form()
        {
            var box = (LuaTable)((LuaTable)(await Invite(a, b, pidB))[1]!).Array[0]!;
            await Say(b, 24, box["msg_id"], 0);
            await Get(b, 569);
            var made = await Get(b, 572);
            Expect(Has(made, pidA) && Has(made, pidB) && Has(await Get(a, 572), pidB), "Gruppe gebildet, beide kennen einander");
            return (long)((LuaTable)made[1]!)["team_id"]!;
        }

        var ask = (LuaTable)((LuaTable)(await Invite(a, b, pidB))[1]!).Array[0]!;
        Expect(ask["tag"] is "team" && ask["func"] is true && Equals(((LuaTable)ask["pinfo"]!).Array[0], pidA), "Einladung kommt an (656)");
        await Say(b, 24, ask["msg_id"], 1);
        Expect(Equals((await Get(a, 559))[2], pidB), "Ablehnung kommt zurück");

        long team = await Form();
        // Both are of class 1, which makes everybody in its group hit harder: its sign lights up for both. Unknown to what an older version has exported.
        if (Combat.BuffOf(1557) is not null)
            foreach (var p in (Peer[])[a, b]) Expect((await Get(p, Buffs.Begin, m => Equals(m[10], 1557L)))[8] is long, "Klassen in der Gruppe stärken alle");
        await Say(a, 115, 2, "Gruppenchat", null);
        Expect((await Get(a, 378))[3] is "Gruppenchat" && (await Get(b, 378))[3] is "Gruppenchat", "Gruppenchat");
        await Say(b, 356, 300, pidB, pidA);
        Expect(Equals((await Get(b, 747))[1], pidA), "Standort eines Mitglieds");

        await Say(b, 263, 3); // only the leader may do that
        await Say(b, 420, pidA);
        await Say(a, 263, 1);
        Expect(Equals((await Get(b, 241, m => m[2] is "disp"))[3], 1L), "Einstellung nur vom Anführer");
        await Say(a, 455, pidA, 2);
        Expect(((LuaTable)(await Get(b, 241, m => m[2] is "slots"))[3]!) is var slots && Equals(slots.Array.Count > 0 ? slots.Array[0] : slots[1L], pidB), "Plätze getauscht");
        await Say(a, 331, 1, new LuaTable().Set("szType", "actor").Set("qwTargetUID", pidB).Set("junk", 1));
        Expect((await Get(b, 25))[3] is LuaTable mark && Equals(mark["qwTargetUID"], pidB) && mark["qwMapUID"] is long && mark["junk"] is null, "Zeichen über einem Ziel");
        await Say(a, 186);
        await Get(b, 93);
        await Say(b, 393, (object?)null); // "ready" in the client's window
        Expect((await Get(a, 189)) is [_, _, var who, null] && Equals(who, pidB), "Bereit: die leere Antwort des Clients kommt bei allen an");
        await Say(b, 393, "No");
        Expect((await Get(a, 189)) is [_, _, var whoNot, "No"] && Equals(whoNot, pidB), "Nicht bereit");

        // one defeats an enemy, both are paid: 20 and 10 % more, shared by two
        await Say(a, 115, 0, "!stufe 60");
        await Say(b, 97, new LuaTable().Set("x", -67000).Set("y", 73000).Set("z", 2369));
        await Say(a, 97, new LuaTable().Set("x", -67000).Set("y", 73000).Set("z", 2369));
        await Say(a, 115, 0, "!gegner 615"); // 3 meters in front of the player, who looks west. The skill below looks east, so it steps behind the enemy
        await Say(a, 97, new LuaTable().Set("x", -67500).Set("y", 73000).Set("z", 2369));
        var cast = new byte[233];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), 1032011);
        const int Potion = 17077317;
        Loot.Now = new() { Enemies = new() { [615] = [new() { Item = Potion, Chance = 100 }] } };
        var notices = new List<(long To, long Winner)>();
        async Task Watching(Peer p, long pid, Func<byte[], bool> until)
        {
            while (true)
            {
                var m = await p.Next();
                if (p.LastType == World.ScriptFrame && Pickle.Unpack(m) is [489L, long winner, LuaTable { Hash.Count: > 0 } found] && Equals(found["tid"], (long)Potion)) notices.Add((pid, winner));
                if (until(m)) return;
            }
        }
        var paid = Watching(b, pidB, m => b.LastType == World.SyncUpdate && m.AsSpan().SequenceEqual(World.Purse(pidB, 11)));
        for (int i = 0; i < 60 && !paid.IsCompleted; i++)
        {
            await a.Send(9, cast);
            await Say(b, 97, new LuaTable().Set("x", -67000).Set("y", 73000).Set("z", 2369));
            await Task.Delay(200);
        }
        Expect(paid.IsCompletedSuccessfully, "Belohnung wird geteilt");
        await a.Send(2, new byte[13]);
        await Watching(a, pidA, m => m.Length == 12 && a.LastType == World.TimeSync);
        await b.Send(2, new byte[13]);
        await Watching(b, pidB, m => m.Length == 12 && b.LastType == World.TimeSync);
        Expect(notices is [var told] && told.To != told.Winner && (told.Winner == pidA || told.Winner == pidB), "ein Fund für die Gruppe, der andere erfährt, wer ihn hat");

        // the group decides: "need before greed", then "the leader assigns"
        await Say(a, 283);
        long chief = (long)((LuaTable)(await Get(a, 580))[1]!)["leader_id"]!;
        var (boss, other) = chief == pidA ? (a, b) : (b, a);
        long otherPid = chief == pidA ? pidB : pidA;
        await Say(boss, 283);
        await Say(boss, 181, 2);
        await Say(boss, 111, 0);
        await Say(boss, 263, 2);
        static bool Is(byte[] m, long msg) => m.Length > 0 && Pickle.Unpack(m) is [long n, ..] && n == msg;
        async Task<object?[]> Script(Peer p, long msg)
        {
            while (true)
            {
                var m = await p.Next();
                if (p.LastType == World.ScriptFrame && Is(m, msg)) return Pickle.Unpack(m);
            }
        }
        async Task<object?[]> Slay(Peer watch, long msg)
        {
            await Say(a, 115, 0, "!gegner 615");
            var found = Script(watch, msg);
            for (int i = 0; i < 80 && !found.IsCompleted; i++)
            {
                await a.Send(9, cast);
                await Task.Delay(200);
            }
            Expect(found.IsCompletedSuccessfully, $"der Gegner lässt etwas liegen, über das entschieden wird ({msg})");
            return await found;
        }
        // The fight monitor of the client warns the others through the group
        await Say(boss, 473, "", new LuaTable());
        await Say(boss, 473, "CEN", new LuaTable().Set("szMessage", new string('x', 3000)));
        await Say(boss, 473, "CEN", new LuaTable().Set("eEffect", 3).Set("szMessage", "Away from him!"), false);
        Expect(await Script(other, 113) is [113L, long group, long sender, "CEN", LuaTable warning] && group > 0 && sender == chief && warning["szMessage"] is "Away from him!" && warning["eEffect"] is 3L, "Warnungen aus der Kampfüberwachung erreichen die Gruppe");
        // A click on the map: a bell for everybody in the group
        await Say(boss, 377, new LuaTable().Set("mapID", "x").Set("sceneX", 1.0).Set("sceneY", 2.0));
        await Say(boss, 377, new LuaTable().Set("mapID", 5L).Set("subMapID", 0L).Set("sceneX", double.NaN).Set("sceneY", 2.0));
        await Say(boss, 377, new LuaTable().Set("mapID", 5L).Set("subMapID", 0L).Set("sceneX", 12.5).Set("sceneY", -2.0).Set("more", "x"), false);
        Expect(await Script(other, 601) is [601L, LuaTable bell] && bell["mapID"] is 5L && bell["sceneX"] is 12.5 && bell["more"] is null, "ein Klick auf die Karte zeigt der Gruppe die Stelle");
        var offer = (LuaTable)(await Slay(a, 37))[1]!;
        long uid = (long)offer["uid"]!;
        Expect((long)offer["tid"]! == Potion && offer["roll_end"] is long, "das Würfelfenster nennt Gegenstand und Ende");
        await Script(b, 37);
        await Say(a, 160, uid + 1000, 1);
        await Say(a, 160, uid, 7);
        await Say(a, 160, uid, 1);
        await Say(b, 160, uid, 2);
        var won = await Script(a, 777);
        Expect((long)won[1]! == pidA && (long)((LuaTable)won[2]!)["uid"]! == uid, "Bedarf schlägt Gier");
        await Script(b, 777);
        await Say(b, 160, uid, 1); // too late, nothing happens

        await Say(boss, 263, 3);
        var window = await Slay(boss, 28);
        uid = (long)((LuaTable)window[1]!)["uid"]!;
        Expect((long)window[2]! == chief && ((LuaTable)window[3]!).Array.Count == 2 && ((LuaTable)window[4]!)[otherPid] is LuaTable { Hash.Count: 3 }, "der Anführer sieht, wem er geben kann");
        await Say(other, 138, uid, otherPid); // only the leader assigns
        await Say(boss, 138, uid, 999999L);
        await Say(boss, 138, uid, otherPid);
        var given = await Script(other, 55);
        Expect((long)given[2]! == otherPid && (long)((LuaTable)given[1]!)["uid"]! == uid, "der Anführer teilt zu");
        await Script(boss, 55);
        await Say(boss, 181, 1);
        Loot.Now = new() { Listed = new(), Common = new(), Field = Loot.FieldRules.Off };

        // The symbol in the group follows the way of fighting, also if somebody had chosen one for the way of before
        await Say(b, 506, 0);
        await Get(a, 241, m => m[2] is "mem" && ((LuaTable)m[3]!)["team_mastery"] is 0L);
        await Say(b, Combat.ChangeMastery, 2);
        bool seen = false;
        LuaTable? sign = null;
        while (sign is null)
        {
            var f = await a.Next();
            seen |= a.LastType == World.SyncUpdate && f.AsSpan().SequenceEqual(World.Fights(pidB, 1));
            if (a.LastType == World.ScriptFrame && Is(f, 241) && Pickle.Unpack(f) is [_, _, "mem", LuaTable news, ..] && news["skill_mastery"] is not null) sign = news;
        }
        Expect(seen && Equals(sign["pid"], pidB) && sign["skill_mastery"] is 1L && sign["team_mastery"] is 1L, "wechselt jemand die Kampfweise, ändert sich sein Zeichen in der Gruppe");

        // map change: the group stays, the player hears about it again
        await Say(b, 115, 0, "!start");
        await Get(b, 772);
        await b.Send(3, new byte[21]);
        Expect(Has(await Get(b, 580), pidA), "nach einem Kartenwechsel kommt die Gruppe wieder");
        Expect(((LuaTable)(await Get(a, 241, m => m[2] is "mem" && ((LuaTable)m[3]!)["scene"] is not null))[3]!)["scene"] is LuaTable { Array: [5L, ..] }, "der andere erfährt die neue Karte");

        // gone and back
        await b.Send(4, []);
        await Get(b, 330);
        Expect(Equals(((LuaTable)(await Get(a, 241, m => m[2] is "mem" && ((LuaTable)m[3]!)["sid"] is not null))[3]!)["sid"], 0L), "abgemeldetes Mitglied bleibt in der Gruppe");
        await Say(b, 10, pidB);
        await Get(b, 772);
        await b.Send(3, new byte[21]);
        Expect(Equals(((LuaTable)(await Get(b, 580))[1]!)["team_id"], team), "nach der Rückkehr ist es dieselbe Gruppe");
        await Say(b, 115, 0, "!karte 3");
        await Get(b, 772);
        await b.Send(3, new byte[21]);
        await Get(b, 580);

        await Say(a, 125, pidB);
        Expect(Equals((await Get(b, 702))[2], pidB), "Leitung übergeben");
        await Say(b, 131);
        await Get(a, 702, m => Equals(m[2], pidA));
        Expect(Equals((await Get(a, 739))[2], pidB) && Equals((await Get(a, 759))[1], team), "Austritt, zu zweit löst sich die Gruppe auf");
        await Frame(b, World.SyncUpdate, World.Team(pidB, 0));

        await Form();
        await Say(a, 420, pidB);
        Expect(Equals((await Get(b, 288))[2], pidB), "Mitglied entfernt");
        await Get(a, 759);
        await Form();
        await Say(a, 9);
        await Get(a, 759);
        await Get(b, 759);
        Expect(true, "Gruppe aufgelöst");

        team = await Form();
        using var tcpC = new TcpClient();
        var c = await login(tcpC, "gruppenbewerber");
        await Say(c, 304, new LuaTable().Set("prop_base_name", "Bewerber").Set("prop_base_vocation", 1));
        long pidC = (long)((LuaTable)(await Get(c, 628))[1]!)["pid"]!;
        await Say(c, 10, pidC);
        await Get(c, 772);
        await c.Send(3, new byte[21]);
        await Get(c, 546);

        // The applicant selects an ordinary member, but the request goes to the leader.
        await Say(c, 195, pidB);
        Expect(await Get(a, 557) is [557L, long requestedTeam, LuaTable card] && requestedTeam == team
            && card["is_asker"] is true && card.Array is [long applicant, "Bewerber", ..] && applicant == pidC, "Bitte um Aufnahme erreicht den Anführer");

        await Say(b, 508, pidC, 0);
        await Say(b, 283);
        Expect(!Has(await Get(b, 580), pidC), "Ein Mitglied ohne Leitung kann die Bitte nicht annehmen");
        await Say(a, 508, pidB, 0);
        await Say(a, 508, pidC, 2);
        await Say(a, 508, pidC);
        await Say(a, 283);
        var afterInvalid = await Get(a, null, m => m[0] is 424L or 580L);
        Expect(afterInvalid[0] is 580L && !Has(afterInvalid, pidC), "Falsche Kennung oder Antwort lässt die Bitte offen");
        await Say(c, 283);
        Expect(await Get(c, 580) is [580L, null], "Bewerber bleibt ohne Gruppe");

        await Say(a, 508, pidC, 1);
        Expect(await Get(a, 424) is [424L, long refusedTeam, long removed] && refusedTeam == team && removed == pidC,
            "Ablehnung entfernt die Bitte");
        Expect(await Get(c, 559) is [559L, long rejectingTeam, long leader, _] && rejectingTeam == team && leader == pidA,
            "Ablehnung der Bitte erreicht den Bewerber");

        await Say(a, 508, pidC, 0);
        await Say(a, 283);
        Expect(!Has(await Get(a, 580), pidC), "Eine erledigte Bitte kann nicht beantwortet werden");
        await Say(c, 195, pidB);
        await Get(a, 557);
        await Say(a, 508, pidC, 0);
        Expect(await Get(a, 424) is [424L, long acceptedTeam, long admitted] && acceptedTeam == team && admitted == pidC,
            "Annahme entfernt die Bitte");
        foreach (var member in new[] { a, b })
            Expect(await Get(member, 183) is [183L, long joinedTeam, LuaTable joined] && joinedTeam == team && Equals(joined["pid"], pidC),
                "Gruppe erfährt vom Beitritt");
        var detail = await Get(c, 580);
        Expect(Has(detail, pidA) && Has(detail, pidB) && Has(detail, pidC) && Equals(((LuaTable)detail[1]!)["team_id"], team),
            "Aufgenommener Bewerber erhält die bestehende Gruppe");

        await Say(a, 9);
        foreach (var member in new[] { a, b, c }) await Get(member, 759);

        // Looking for others (modules/team/recruitment): somebody alone begins, the others find him in the list
        const long Activity = 3;
        await Say(a, 425, Activity, 5, "Suche <b>Heiler", 0, false, 285);
        var alone = (LuaTable)(await Get(a, 572))[1]!;
        long looks = (long)alone["team_id"]!;
        Expect(alone["tag"] is Activity && alone["max_num"] is 5L && alone["desc"] is "Suche ‹b›Heiler" && alone["equip_limit"] is 285L && ((LuaTable)alone["members"]!).Hash.Count == 1, "Gruppensuche: wer allein ist, beginnt mit einer Gruppe");
        await Say(b, 405, Activity + 1);
        Expect(await Get(b, 349) is [349L, true, Activity + 1, LuaTable { Array.Count: 0 }], "Gruppensuche: für etwas anderes sucht niemand");
        await Say(b, 405, Activity);
        Expect(await Get(b, 349) is [349L, true, Activity, LuaTable { Array: [LuaTable entry] }] && Equals(entry["team_id"], looks) && Equals(entry["leader_id"], pidA) && entry["leader_name"] is string { Length: > 0 }
            && entry[pidA] is long && entry["timestamp"] is long since && Math.Abs(since - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) < 60_000, "Gruppensuche: andere finden sie in der Liste (349)");
        await Say(b, 139, looks, "Nehmt mich mit");
        Expect((await Get(a, 557))[2] is LuaTable wants && Equals(wants.Array[0], pidB) && wants["is_recruit"] is true && wants["msg"] is "Nehmt mich mit", "Gruppensuche: der Anführer sieht, wer mitwill");
        await Say(a, 508, pidB, 0);
        Expect(Has(await Get(b, 580), pidA), "Gruppensuche: er nimmt ihn auf");
        await Say(b, 131);
        await Get(b, 739);
        await Say(a, 269, Activity, 5, "Wer kommt?", 0, true, 0);
        Expect(await Get(a, 654) is [654L, long changed, Activity, 5L, "Wer kommt?", _, true, 0L, long] && changed == looks, "Gruppensuche: wieder allein sucht er weiter, jetzt darf jeder dazu");
        await Say(b, 139, looks);
        Expect(Has(await Get(b, 580), pidA), "Gruppensuche: ohne zu fragen dabei");
        await Say(a, 269, null, 5, "", 0, false);
        foreach (var member in new[] { a, b }) Expect((await Get(member, 654))[2] is null, "Gruppensuche: beendet, die Gruppe bleibt");
        await Say(b, 405, Activity);
        Expect(await Get(b, 349) is [349L, true, Activity, LuaTable { Array.Count: 0 }], "Gruppensuche: und steht nicht mehr in der Liste");
        await Say(b, 131);
        await Get(a, 759);
        await Say(a, 425, Activity, 5, "", 0, false);
        await Get(a, 572);
        await Say(a, 269, null, 5, "", 0, false);
        Expect((await Get(a, 759))[1] is long, "Gruppensuche: wer allein war und aufhört, hat keine Gruppe mehr");
    }
}
