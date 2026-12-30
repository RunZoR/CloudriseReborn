using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The storage the characters of an account share. With a server of its own.</summary>
static partial class SelfTest
{
    static async Task<bool> SharedBankPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            Directory.CreateDirectory(dir);
            SharedBankDatabase(Path.Combine(dir, "lager-datenbank"));
            var accounts = new Accounts(dir);
            var game = new Game(dir, accounts);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var serve = Program.Serve(listener, game, stop.Token);
            await Sharing((IPEndPoint)listener.LocalEndpoint, accounts, dir, stop.Token);
            Expect(!serve.IsCompleted, "Lager: der Server läuft nach allem noch");
            stop.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            Console.WriteLine("Teil Lager bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Lager FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>A database from before there was a shared storage, then what is kept over a restart.</summary>
    static void SharedBankDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..21]);
        Outside(dir, "INSERT INTO characters (id, account, slot, name, class, level, money, saved_at) VALUES (1, 'a', 1, 'Anna', 1, 5, 700, '2026-01-01 00:00:00')");
        var sword = Bag.Parcel.New(Weapon, 1) with { Up = new Upgrade(3) };
        using (var db = new Database(dir))
        {
            Expect(db.Load("a").Single()["prop_base_name"] is "Anna" && db.AccountBank("a").Count == 0, "Lager: ältere Datenbank erweitert, Charaktere unverändert");
            db.SaveAccountBank("a", new() { [16] = sword, [2] = Bag.Parcel.New(Stacking, 4) });
            db.SaveAccountBank("b", new() { [1] = Bag.Parcel.New(Stacking, 1) });
            Expect(db.AccountBank("a").Count == 2, "Lager: schon vor dem Schreiben lesbar");
        }
        using (var db = new Database(dir))
        {
            var bank = db.AccountBank("A"); // names of accounts do not care about capitals
            Expect(bank.Count == 2 && bank[2].Count == 4 && Pickle.Dump(bank[16].Shown()) == Pickle.Dump(sword.Shown()), "Lager: nach einem Neustart gleich, die Waffe mit Nummer, Werten und Verstärkung");
            db.Delete(1);
            Expect(db.Flush(TimeSpan.FromSeconds(5)) && Ask(dir, "SELECT count(*) FROM account_bank_items") == 3, "Lager: bleibt, wenn eine Figur gelöscht wird");
        }
    }

    static async Task Sharing(IPEndPoint game, Accounts accounts, string dir, CancellationToken stop)
    {
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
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
        async Task Fails(Peer p, long error, string what, params object?[] m) => Expect(Of(await Do(p, m), Guilds.Error)?[1] is long e && e == error, "Lager: " + what);
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string account, string name, long pid = 0)
        {
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(account)!, IPAddress.Loopback), account, stop);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            await Until(p);
            return (p, tcp, pid);
        }
        var keeper = Shops.On(3).First(m => m.Shop == Shops.Bank).Npc;
        async Task ToKeeper(Peer p)
        {
            await Say(p, 115, 0, $"!npc {keeper.Tid}");
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            await Until(p);
        }
        async Task<bool> Saved(string sql, long wanted)
        {
            for (int i = 0; i < 60; i++) { if (Ask(dir, sql) == wanted) return true; await Task.Delay(50, stop); }
            Program.Log($"{sql}: {Ask(dir, sql)}");
            return false;
        }
        async Task<LuaTable> Look(Peer p)
        {
            await Do(p, 11, keeper.Uid);
            var said = await Do(p, SharedBank.Chosen, "npc", SharedBank.Shared, null, null);
            Expect(Equals(Of(said, SharedBank.Open)?[1], keeper.Uid) && Of(said, 1) is null, "Lager: das gemeinsame Lager öffnet sich (45, 536)");
            return (LuaTable)((LuaTable)Of(said, SharedBank.All)![1]!)["zone_bank"]!;
        }
        static LuaTable? In(LuaTable bank, int slot) => bank[(long)slot] as LuaTable;
        static int Filled(LuaTable bank) => Enumerable.Range(1, 16).Count(s => In(bank, s) is not null);
        static string InBag(long pid, int tid) => $"SELECT coalesce(sum(count), 0) FROM character_items WHERE character_id = {pid} AND place = 2 AND item_id = {tid}";
        static long SlotOf(List<object?[]> all, int tid) => (long)all.Where(m => m is [12L, LuaTable]).SelectMany(m => ((LuaTable)m[1]!).Array).OfType<LuaTable>().Last(t => t["crt"] is LuaTable i && Equals(i["tid"], (long)tid))["slot"]!;

        foreach (var name in new[] { "Familie", "Fremd" }) accounts.SetPassword(name, "ein gutes Wort", true);
        accounts.SetPassword("Fernab", "ein gutes Wort", false);
        var (a, tcpA, pidA) = await Join("Familie", "Mutter");
        using var closingA = tcpA;
        var (b, tcpB, pidB) = await Join("Familie", "Tochter");
        var (x, tcpX, _) = await Join("Fremd", "Nachbar");
        using var closingX = tcpX;
        var (far, tcpFar, _) = await Join("Fernab", "Weitweg");
        using var closingFar = tcpFar;
        await Fails(far, Guilds.TooFarAway, "nur beim Verwalter einlagern", SharedBank.Put, 0, 2, 1, 1);
        await Fails(far, Guilds.TooFarAway, "nur beim Verwalter herausnehmen", SharedBank.Take, 0, 1, 2, -1);
        await Fails(far, Guilds.TooFarAway, "nur beim Verwalter umräumen", SharedBank.Move, 0, 1, 2);
        Expect(Of(await Do(far, SharedBank.Chosen, "npc", SharedBank.Shared, null, null), SharedBank.Open) is null, "Lager: ohne Frage keine Antwort");
        await ToKeeper(a);
        await ToKeeper(b);
        await ToKeeper(x);

        // The question
        await Do(a, 11, keeper.Uid);
        Expect(Of(await Do(a, 11, keeper.Uid), 1) is [_, long same, ..] && same == keeper.Uid, "Lager: ein zweiter Klick öffnet das eigene Lager");
        Expect(Of(await Do(a, 11, keeper.Uid), SharedBank.Choice) is not null && Of(await Do(a, SharedBank.Chosen, "npc", 7, null, null), 1) is null, "Lager: eine unbekannte Antwort öffnet nichts");
        await Do(a, SharedBank.Chosen, "npc", SharedBank.Own, null, null);
        Expect(Filled(await Look(a)) == 0, "Lager: anfangs leer");

        // In with one character, out with the other
        long sword = SlotOf(await Do(a, 115, 0, $"!item {Weapon}"), Weapon), potions = SlotOf(await Do(a, 115, 0, $"!item {Stacking} 5"), Stacking);
        var said = await Do(a, SharedBank.Put, 0, 2, sword, 3);
        var shown = Of(said, SharedBank.Changed) is [_, 0L, 3L, LuaTable put] ? put : new LuaTable();
        Expect(Equals(shown["tid"], (long)Weapon), "Lager: Waffe eingelagert (546, 98)");
        Expect((await Until(b)).Any(m => m is [98L, 0L, 3L, LuaTable]), "Lager: die andere Figur des Kontos erfährt es");
        Expect((await Until(x)).All(m => !Equals(m[0], (long)SharedBank.Changed)), "Lager: ein fremdes Konto erfährt nichts");
        await Do(a, SharedBank.Put, 0, 2, potions, -1);
        var bank = await Look(b);
        Expect(In(bank, 1)?["count"] is 5L && Pickle.Dump(In(bank, 3)) == Pickle.Dump(shown), "Lager: die andere Figur sieht dasselbe, ohne Platz kommt es auf den ersten freien");
        Expect(Filled(await Look(x)) == 0, "Lager: ein fremdes Konto sieht nichts");
        Expect(Of(await Do(x, SharedBank.Take, 0, 3, 2, -1), SharedBank.Changed) is [_, 0L, 3L, null] && await Saved("SELECT count(*) FROM account_bank_items", 2), "Lager: ein fremdes Konto nimmt nichts heraus");
        await Do(b, SharedBank.Take, 0, 3, 2, 24);
        Expect(await Saved($"SELECT count(*) FROM character_items WHERE character_id = {pidB} AND place = 2 AND slot = 24 AND item_id = {Weapon} AND uid = {shown["uid"]}", 1) && await Saved(InBag(pidA, Weapon), 0)
            && await Saved("SELECT count(*) FROM account_bank_items", 1), "Lager: dieselbe Waffe liegt am gewünschten Platz der anderen Figur (421)");
        Expect((await Until(a)).Any(m => m is [98L, 0L, 3L] or [98L, 0L, 3L, null]), "Lager: der Platz ist auch bei der ersten Figur leer");

        // Stacks, moving, wrong wishes
        potions = SlotOf(await Do(a, 115, 0, $"!item {Stacking} 2"), Stacking);
        await Do(a, SharedBank.Put, 0, 2, potions, 1);
        Expect(await Saved("SELECT sum(count) FROM account_bank_items WHERE account = 'Familie' AND slot = 1", 7) && await Saved(InBag(pidA, Stacking), 0), "Lager: gleicher Stapel wächst");
        sword = SlotOf(await Do(a, 115, 0, $"!item {Weapon}"), Weapon);
        await Fails(a, -3531986097323846841, "nicht auf etwas anderes", SharedBank.Put, 0, 2, sword, 1);
        await Fails(a, -3531986097323846841, "kein Platz 17", SharedBank.Put, 0, 2, sword, 17);
        await Do(a, SharedBank.Put, 1, 2, sword, 1); // the bank for all regions is not there
        await Do(a, SharedBank.Put, 0, 2, sword, 16);
        await Do(a, SharedBank.Move, 0, 16, 1);
        bank = await Look(a);
        Expect(In(bank, 16)?["count"] is 7L && Equals(In(bank, 1)?["tid"], (long)Weapon) && Filled(bank) == 2, "Lager: zwei Plätze getauscht (17)");
        await Do(a, SharedBank.Move, 0, 16, 17);
        await Do(a, SharedBank.Move, 0, 5, 16); // nothing there
        Expect(Filled(await Look(a)) == 2, "Lager: falsche Plätze ändern nichts");
        await Say(a, 395, 11, 2, null, false); // the weapon from the start is bound
        await Until(a);
        long bound = 0;
        for (int i = 0; i < 60 && bound == 0; i++) { bound = Ask(dir, $"SELECT coalesce(max(slot), 0) FROM character_items WHERE character_id = {pidA} AND place = 2 AND bound = 1"); await Task.Delay(50, stop); }
        await Fails(a, 1699746178299897401, "nichts Gebundenes", SharedBank.Put, 0, 2, bound, 2);

        // A full bag, then again with room
        await Saved($"SELECT count(*) FROM character_items WHERE character_id = {pidB} AND item_id = {Weapon} AND place = 2", 1);
        await Do(b, 115, 0, $"!item {Weapon} {24 - Ask(dir, $"SELECT count(*) FROM character_items WHERE character_id = {pidB} AND place = 2")}");
        await Fails(b, Mail.BagFull, "volle Tasche", SharedBank.Take, 0, 16, 2, -1);
        Expect(In(await Look(b), 16)?["count"] is 7L && await Saved(InBag(pidB, Stacking), 0), "Lager: bei voller Tasche bleibt alles liegen");
        await Do(b, 140, shown["uid"], 2, 24);
        await Do(b, SharedBank.Take, 0, 16, 2, -1);
        Expect(await Saved(InBag(pidB, Stacking), 7) && Filled(await Look(b)) == 1, "Lager: mit Platz klappt es");

        // Both take the same
        await Do(b, 140, Ask(dir, $"SELECT max(uid) FROM character_items WHERE character_id = {pidB} AND place = 2 AND item_id = {Weapon}"), 2,
            Ask(dir, $"SELECT slot FROM character_items WHERE character_id = {pidB} AND place = 2 AND item_id = {Weapon} ORDER BY uid DESC LIMIT 1"));
        string swords = $"SELECT count(*) FROM character_items WHERE place = 2 AND item_id = {Weapon} AND character_id IN ({pidA}, {pidB})";
        await Until(b);
        await Task.Delay(1500, stop); // everything written
        long before = Ask(dir, swords);
        await Task.WhenAll(Say(a, SharedBank.Take, 0, 1, 2, -1), Say(b, SharedBank.Take, 0, 1, 2, -1));
        await Until(a);
        await Until(b);
        Expect(await Saved("SELECT count(*) FROM account_bank_items", 0) && await Saved(swords, before + 1), "Lager: zwei Figuren zugleich bekommen es nur einmal");

        // After signing in again
        potions = Ask(dir, $"SELECT slot FROM character_items WHERE character_id = {pidB} AND place = 2 AND item_id = {Stacking}");
        await Do(b, SharedBank.Put, 0, 2, potions, 9);
        tcpB.Dispose();
        await Task.Delay(200, stop);
        (b, tcpB, _) = await Join("Familie", "Tochter", pidB);
        using var closingB = tcpB;
        await ToKeeper(b);
        Expect(In(await Look(b), 9)?["count"] is 7L, "Lager: nach dem Wiederkommen noch da");
    }
}
