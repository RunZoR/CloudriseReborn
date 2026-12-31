namespace CloudriseReborn;

/// <summary>Groups that look for members: advertise, find, apply, decide. Three players without a group.</summary>
static partial class SelfTest
{
    static async Task Advertised(Peer a, Peer b, Peer c, long pidA, long pidB, long pidC)
    {
        const long Dungeon = 2, Raid = 36, Duo = 66; // a dungeon for 5 to 10, a raid for 10 to 20 and an arena group of exactly 3
        Expect(Recruitment.All.Count > 100 && Recruitment.Of(Dungeon) is { Size: 10, Fewer: 5, Minutes: 15 } && Recruitment.Of(Raid) is { Size: 20, Minutes: 30, LeaderLevel: 72 }
            && Recruitment.Of(Duo) is { Size: 3, Fewer: 0 } && Recruitment.Of(1) is null && Recruitment.Of(-1) is null, "Listings: goals come from the client");

        static async Task<object?[]> Get(Peer p, params long[] ids)
        {
            while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && m[0] is long id && ids.Contains(id)) return m;
        }
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<LuaTable[]> Listed(Peer p, long tag)
        {
            await Say(p, 405, tag);
            var m = await Get(p, 349);
            Expect(m is [_, true, long same, LuaTable] && same == tag, "Listings: the list names its goal");
            return [.. ((LuaTable)m[3]!).Array.Cast<LuaTable>()];
        }
        static LuaTable Team(object?[] m) => (LuaTable)m[1]!;
        static bool Knows(LuaTable team, long pid) => ((LuaTable)team["members"]!)[pid] is LuaTable;
        static async Task<LuaTable> Own(Peer p) { await Say(p, 283); return Team(await Get(p, 580)); }

        // Alone, with a text that is too long and a size and filters that do not exist
        await Say(a, 425, 999_999, 5, "x", 0, false, null);
        await Say(a, 425, Dungeon, 99, "\n" + new string('x', 200), 255, false, 50);
        var made = Team(await Get(a, 572));
        long team = (long)made["team_id"]!;
        Expect(Knows(made, pidA) && Equals(made["leader_id"], pidA) && Equals(made["tag"], Dungeon) && Equals(made["max_num"], 10L) && made["desc"] is string { Length: 80 } text && text[0] == 'x'
            && Equals(made["tag_check"], 15L) && made["auto_team"] is false && made["equip_limit"] is 50L && made["timestamp"] is long, "Listings: one alone gets a group with its listing");
        long since = (long)made["timestamp"]!;
        await Say(a, 269, Dungeon, 1, "Welcome", 5, false, null);
        Expect(await Get(a, 654) is [_, long id, Dungeon, 5L, "Welcome", 5L, false, 0L, long still] && id == team && still == since, "Listings: changed, but not renewed");

        // The least equipment. The client of c locks its button, whoever sends the message anyway is told why
        await Say(a, 269, Dungeon, 1, "Welcome", 5, false, 9000);
        Expect((await Get(a, 654))[7] is 9000L && await Listed(c, Dungeon) is [var picky] && picky["equip_limit"] is 9000L, "Listings: a leader can ask for equipment");
        await Say(c, 139, team, "Hello", null);
        while (!(await Get(c, World.ChatMessage)).Any(v => v is string line && line.Contains("9000"))) { } // told why
        await Say(a, 269, Dungeon, 1, "Welcome", 5, false, null);
        Expect(await Get(a, 557, 654) is [654L, _, _, _, _, _, _, 0L, _], "Listings: whoever has too little does not reach the leader");

        Expect((await Listed(c, Raid)).Length == 0, "Listings: other goals stay empty");
        Expect(await Listed(c, Dungeon) is [var line] && Equals(line["team_id"], team) && Equals(line["leader_id"], pidA) && line["leader_name"] is string { Length: > 0 } && Equals(line["tag"], Dungeon)
            && Equals(line["tag_check"], 5L) && line[pidA] is LuaTable { Hash.Count: >= 2 } && line.Hash.Count(kv => kv.Key is long) == 1, "Listings: others see it with its members and filters");

        // apply, decline, apply again, accept
        await Say(c, 139, team, new string('m', 100), 1);
        Expect(await Get(a, 557) is [_, long asked, LuaTable card] && asked == team && card["is_recruit"] is true && card["is_asker"] is null && Equals(card.Array[0], pidC) && Equals(card.Array[7], 1L)
            && card.Array[8] is string gear && gear.Split('#') is [var pve, var pvp] && int.TryParse(pve, out _) && int.TryParse(pvp, out _) && card["msg"] is string { Length: 32 }, "Listings: the leader sees who applies, with role and words");
        Expect((await Own(a))["askers"] is LuaTable { Array: [LuaTable { Array: [long waiting, ..] }] } && waiting == pidC, "Listings: the leader keeps the applicants after loading a map");
        await Say(b, 508, pidC, 0); // does not lead this group
        await Say(a, 508, pidC, 1);
        Expect(await Get(c, 559, 580) is [559L, long no, long who, string { Length: > 0 }] && no == team && who == pidA, "Listings: the applicant hears of the refusal");
        await Say(c, 139, team, null, null);
        await Get(a, 557);
        await Say(a, 508, pidC, 0);
        var joined = Team(await Get(c, 580));
        Expect(Knows(joined, pidA) && Knows(joined, pidC) && Equals(joined["tag"], Dungeon) && joined["askers"] is null, "Listings: the applicant joins");
        await Say(c, 425, Raid, 20, "Mine", 0, false, null); // only the leader
        await Say(c, 269, null, 5, "", 0, false);
        Expect(await Listed(c, Dungeon) is [var both] && both.Hash.Count(kv => kv.Key is long) == 2, "Listings: a member changes nothing");

        // the leader changes: the listing stays, and the new one gets the applicants
        await Say(b, 139, team, "Hello", null);
        await Get(a, 557);
        await Say(a, 125, pidC);
        await Get(c, 702);
        Expect(await Get(c, 557) is [_, _, LuaTable { Array: [long passed, ..] }] && passed == pidB, "Listings: the new leader gets the applicants");
        Expect(await Listed(b, Dungeon) is [var led] && Equals(led["leader_id"], pidC), "Listings: the list names the new leader");
        await Say(a, 508, pidB, 0); // does not lead it now
        await Own(a); // answered, so this was refused before the leader leaves
        await Say(c, 131);
        await Get(a, 557);
        Expect(Knows(await Own(a), pidA) && await Listed(b, Dungeon) is [var again] && Equals(again["leader_id"], pidA) && again.Hash.Count(kv => kv.Key is long) == 1, "Listings: who stays alone goes on looking");

        // ended: gone from the list, applicants are free, and the group of one with it
        await Say(a, 269, null, 5, "Welcome", 5, false);
        await Get(b, 559);
        Expect(await Get(a, 654) is [_, _, null, ..] && await Get(a, 759) is [_, long over, true] && over == team, "Listings: ending it ends the group of one without a word");
        Expect((await Listed(b, Dungeon)).Length == 0, "Listings: an ended one is gone");
        await Say(b, 139, team, null, null);
        await Get(b, 559);

        // open for everybody, until the group is full
        await Say(a, 425, Duo, 3, "Come in", 0, true, null);
        team = (long)Team(await Get(a, 572))["team_id"]!;
        await Say(b, 139, team, null, null);
        Expect(Knows(Team(await Get(b, 580)), pidA), "Listings: everybody can join an open group");
        await Say(c, 139, team, null, 0);
        Expect(((LuaTable)Team(await Get(c, 580))["members"]!)[pidC] is LuaTable { } me && Equals(me["team_mastery"], 0L), "Listings: with the chosen role");
        Expect((await Listed(a, Duo)).Length == 0, "Listings: a full group is not shown");
        await Say(c, 131);
        await Get(a, 739);
        Expect((await Listed(a, Duo)).Length == 1, "Listings: with a free place it is shown again");

        // The client says itself when somebody has never worn anything better
        a.WithBounties = true; // the same kind of message
        await Say(a, 115, 0, "!gear 50");
        Expect(await Get(a, 744) is [_, long whose, LuaTable best, false, LuaTable news] && whose == pidA && best["\0\0Equip.PVEHistoryMaxEval"] is long level && level > 0 && news["MaxEvalChange|\0\0Equip.PVEHistoryMaxEval"] is true,
            "Listings: the client hears of the best equipment so far");
        a.WithBounties = false;

        // disbanded
        await Say(a, 9);
        foreach (var p in new[] { a, b }) await Get(p, 759);
        Expect((await Listed(c, Duo)).Length == 0, "Listings: a disbanded group is gone");
    }
}
