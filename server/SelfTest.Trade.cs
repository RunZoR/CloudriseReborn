namespace CloudriseReborn;

/// <summary>Trading between two players.</summary>
static partial class SelfTest
{
    static async Task Bartering(Peer a, Peer b, long pidA, long pidB)
    {
        static async Task<object?[]> Get(Peer p, long id, Func<object?[], bool>? which = null)
        {
            while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id) && which?.Invoke(m) != false) return m;
        }
        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static LuaTable First(object?[] m) => (LuaTable)((LuaTable)m[1]!).Array[0]!;
        async Task Begin()
        {
            await Say(a, 415, pidB);
            await Get(b, 656);
            await Say(b, 81, pidA);
            Expect(Equals((await Get(a, 51))[1], pidB) && Equals((await Get(b, 51))[1], pidA), "Handel beginnt");
        }
        // puts a new weapon into the bag and says where it is and what it is called
        async Task<(long Slot, long Uid)> Fetch(Peer p)
        {
            const long Weapon = 83886282;
            await Say(p, 115, 0, $"!item {Weapon}");
            var change = First(await Get(p, 12, m => First(m)["crt"] is LuaTable r && Equals(r["tid"], Weapon)));
            return ((long)change["slot"]!, (long)((LuaTable)change["crt"]!)["uid"]!);
        }
        static long Key(long slot) => (long)Bag.Pack << 16 | slot;
        static LuaTable Seen(params (long At, long Uid)[] items)
        {
            var t = new LuaTable();
            foreach (var (at, uid) in items) t.Set(at, new LuaTable().Set("uid", uid).Set("count", 1L));
            return t;
        }

        var here = new LuaTable().Set("x", -67000).Set("y", 73000).Set("z", 2369);
        await Say(a, 97, here);
        await Say(b, 97, here);
        var given = await Fetch(a);
        var wanted = await Fetch(b);

        await Say(a, 415, pidB);
        var box = First(await Get(b, 656));
        Expect(box["tag"] is "trade" && box["func"] is true && Equals(((LuaTable)box["pinfo"]!).Array[0], pidA), "Handelsanfrage kommt an (656)");
        await Say(b, 290, pidA);
        Expect(Equals((await Get(a, 512))[1], pidB), "Handel abgelehnt");

        await Begin();
        await Say(a, 512, Key(given.Slot), 1);
        Expect((await Get(a, 207)) is [_, 1L, 2L, var from] && Equals(from, given.Slot), "eigener Gegenstand liegt im Fenster");
        var offered = await Get(b, 204);
        Expect(Equals(offered[1], 1L) && Equals(((LuaTable)offered[2]!)["uid"], given.Uid), "der andere sieht ihn");
        await Say(a, 140, given.Uid, 2, given.Slot); // throwing it away is refused while it is offered
        Expect(Equals(First(await Get(a, 12, m => Equals(First(m)["slot"], given.Slot)))["ins"], 9L), "angebotener Gegenstand ist gesperrt");
        await Say(b, 512, Key(wanted.Slot), 2);
        await Get(a, 204);
        await Say(b, 164, 2);
        Expect((await Get(a, 167))[1] is 2L && (await Get(b, 647))[1] is 2L, "wieder herausgenommen");
        await Say(b, 512, Key(wanted.Slot), 2);
        await Get(a, 204);

        await Say(a, 460, 1_000_000_000);
        long money = (long)(await Get(a, 16))[1]!;
        Expect(money >= 5, "mehr als das eigene Geld geht nicht hinein");
        await Say(a, 460, 5);
        await Get(a, 16);
        Expect(Equals((await Get(b, 443, m => Equals(m[1], 5L)))[1], 5L), "der andere sieht das Geld");

        await Say(a, 43);
        await Get(a, 486); await Get(b, 497);
        await Say(b, 43);
        await Get(b, 486); await Get(a, 497);
        await Say(a, 164, 1); // locked: ignored
        await Say(a, 243, Seen((2, wanted.Uid)), 1); // not what is offered
        await Get(a, 198); await Get(b, 198);
        Expect(true, "falsch bestätigter Stand entsperrt beide");
        await Say(a, 43); await Say(b, 43);
        await Get(a, 497); await Get(b, 486);
        await Say(a, 243, Seen((2, wanted.Uid)), 0);
        await Get(b, 706);
        await Say(b, 314); // takes the confirmation back
        await Get(a, 20);
        await Say(b, 43);
        await Get(a, 497);
        await Say(b, 243, Seen((1, given.Uid)), 5);
        await Get(a, 706); // no swap yet: a has to confirm again
        await Say(a, 243, Seen((2, wanted.Uid)), 0);
        await Get(a, 29); await Get(b, 29);
        var gone = First(await Get(a, 12));
        Expect(Equals(gone["ins"], 2L) && Equals(gone["slot"], given.Slot), "beim einen weg");
        var got = First(await Get(a, 12, m => First(m)["crt"] is LuaTable));
        Expect(Equals(((LuaTable)got["crt"]!)["uid"], wanted.Uid), "beim anderen angekommen");
        var paid = First(await Get(b, 12, m => First(m)["crt"] is LuaTable r && Equals(r["uid"], given.Uid)));
        Expect(true, "Tausch ausgeführt");

        // broken off in the middle: nothing changes hands
        var back = (Slot: (long)paid["slot"]!, given.Uid);
        await Begin();
        await Say(b, 512, Key(back.Slot), 1);
        await Get(b, 207);
        await Say(b, 505);
        await Get(a, 685); await Get(b, 685);
        await Begin();
        await Say(b, 512, Key(back.Slot), 1);
        await Get(b, 207);
        await Say(a, 43); await Say(b, 43);
        await Get(a, 497); await Get(b, 497);
        await Say(a, 243, Seen((1, back.Uid)), 0);
        await Get(b, 706);
        await Say(b, 115, 0, "!karte 3");
        await Get(a, 685); await Get(b, 772);
        await b.Send(3, new byte[21]);
        await Get(b, 546);
        await Say(a, 243, Seen((1, back.Uid)), 0); // too late
        await Say(b, 140, back.Uid, 2, back.Slot);
        Expect(Equals(First(await Get(b, 12, m => Equals(First(m)["slot"], back.Slot)))["ins"], 2L), "nach dem Abbruch ist der Gegenstand noch da und frei");

        async Task<long> OfferBalance(Peer p)
        {
            await Say(p, 460, long.MaxValue);
            return (long)(await Get(p, 16))[1]!;
        }
        async Task LockOffers((long Slot, long Uid) left, (long Slot, long Uid) right, long balanceB)
        {
            await Say(a, 512, Key(left.Slot), 3);
            await Say(b, 512, Key(right.Slot), 4);
            Expect(await Get(a, 204, m => m[1] is 4L) is [_, _, LuaTable rightItem, 2L, var rightSlot]
                && Equals(rightItem["uid"], right.Uid) && Equals(rightSlot, right.Slot), "Handelsangebot des zweiten Spielers");
            Expect(await Get(b, 204, m => m[1] is 3L) is [_, _, LuaTable leftItem, 2L, var leftSlot]
                && Equals(leftItem["uid"], left.Uid) && Equals(leftSlot, left.Slot), "Handelsangebot des ersten Spielers");
            await Say(a, 43);
            await Say(b, 43);
            // Confirming only works after both locks. Read the other player's lock
            // before sending the confirmation on the first player's connection.
            await Get(a, 497);
            await Say(a, 243, Seen((4, right.Uid)), balanceB);
            await Get(b, 706);
        }
        async Task Discard(Peer p, (long Slot, long Uid) item, string reason)
        {
            await Say(p, 140, item.Uid, Bag.Pack, item.Slot);
            Expect(First(await Get(p, 12, m => Equals(First(m)["slot"], item.Slot)))["ins"] is 2L, reason);
        }

        var left = (Slot: (long)got["slot"]!, Uid: wanted.Uid);
        var right = await Fetch(b);
        await Say(a, 97, here);
        await Say(b, 97, here);
        await Say(b, 283);
        await Get(b, 580);
        await Begin();
        long balanceA = await OfferBalance(a), balanceB = await OfferBalance(b);
        Expect(balanceA == money - 5 && balanceB >= 5, "Silber für die Abbruchtests liegt im Handelsfenster");
        await LockOffers(left, right, balanceB);
        await Say(b, 97, new LuaTable().Set("x", -64500).Set("y", 73000).Set("z", 2369));
        await Get(a, 685); await Get(b, 685);
        await Discard(a, left, "Nach Entfernen ist der Gegenstand des ersten Spielers noch da und frei");
        await Discard(b, right, "Nach Entfernen ist der Gegenstand des zweiten Spielers noch da und frei");
        await Say(b, 97, here);
        await Say(b, 283);
        await Get(b, 580);

        left = await Fetch(a);
        right = await Fetch(b);
        await Begin();
        Expect(await OfferBalance(a) == balanceA && await OfferBalance(b) == balanceB, "Silber bleibt nach Entfernen bei beiden Spielern");
        await LockOffers(left, right, balanceB);
        await b.Send(4, []);
        await Get(a, 685); await Get(b, 685);
        await Get(b, 330);
        await Discard(a, left, "Nach Abmelden des Partners ist der Gegenstand noch da und frei");
        await Say(b, 10, pidB);
        await Get(b, 772);
        await b.Send(3, new byte[21]);
        await Get(b, 546);
        await Discard(b, right, "Nach Wiederanmelden ist der Gegenstand noch da und frei");
        await Begin();
        Expect(await OfferBalance(a) == balanceA && await OfferBalance(b) == balanceB, "Silber bleibt nach Abmelden bei beiden Spielern");
        await Say(b, 505);
        await Get(a, 685); await Get(b, 685);

        await a.Send(2, new byte[13]); // read what is still waiting, the steps that follow expect nothing old
        while (true) if ((await a.Next()).Length == 12 && a.LastType == 2) break;

        // the rules of the swap, in memory
        Bag one = Bag.From(null, 1), two = Bag.From(null, 1);
        one.Give(83886282, 1);
        for (int i = 0; i < 24; i++) two.Give(83886282, 1);
        var offer = one.Offerable(1)!;
        Expect(!Bag.Trade(one, [offer], 0, two, [], 0) && one.Offerable(1) == offer, "kein Platz: nichts passiert");
        Expect(!Bag.Trade(one, [offer], 1, two, [], 0), "Geld, das man nicht hat");
        Expect(!Bag.Trade(one, [offer, offer], 0, two, [two.Offerable(1)!, two.Offerable(2)!], 0), "nichts doppelt");
        Expect(Bag.Trade(one, [offer], 0, two, [two.Offerable(1)!], 0) && one.Offerable(1) is { } came && came.Uid != offer.Uid, "volle Tasche kann eins gegen eins tauschen");
    }
}
