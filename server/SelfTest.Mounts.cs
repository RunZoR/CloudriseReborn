using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Mounts: unlocking with an item or in the shop, riding on the ground and where flying is allowed, what others see, and the database.</summary>
static partial class SelfTest
{
    /// <summary>A database from before there were mounts.</summary>
    static void MountDatabase(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var c = Database.Open(Path.Combine(dir, Database.FileName))) Database.Upgrade(c, dir, Database.Steps[..2]);
        Outside(dir, "INSERT INTO characters (id, account, slot, name, class, money, saved_at) VALUES (7, 'local', 1, 'Alt', 1, 55, '2026-01-01 00:00:00')");
        int[] ids = [.. Mounts.All.Where(m => m.Value.Fits(1)).Select(m => m.Key).Take(2)];
        int foreign = Mounts.All.First(m => !m.Value.Fits(1)).Key;
        using (var db = new Database(dir))
        {
            var wallet = Wallet.From(db.LoadAccount("local"));
            var s = Mounts.State.From(wallet, null, 1);
            Expect(!s.Ids.Any() && s.Unlock(ids[0]) && s.Unlock(ids[1]) && !s.Unlock(ids[1]) && !s.Unlock(foreign) && !s.Unlock(1), "Mounts: jedes nur einmal und nur passende");
            Expect(s.Favourites().Array is [long first] && first == ids[0] && !s.Toggle(ids[0]) && s.Toggle(ids[1]) && s.Toggle(ids[0]) && !s.Toggle(foreign), "Mounts: ein Favorit bleibt immer");
            s.Gift = true;
            db.Save(7, IStorage.MountKey, s.Save());
            db.SaveAccount("local", wallet.Save());
            Expect(db.LoadAccount("local")["mounts"] is LuaTable { Array.Count: 2 } && db.Flush(TimeSpan.FromSeconds(5)), "Mounts: gespeichert");
        }
        using (var db = new Database(dir))
        {
            var wallet = Wallet.From(db.LoadAccount("local"));
            Expect(Mounts.State.From(wallet, null, 1).Favourites().Array.Count == 1, "Mounts: eine neue Figur des Kontos hat gleich einen Favoriten");
            var s = Mounts.State.From(wallet, (LuaTable)db.Load("local").Single()[IStorage.MountKey]!, 1);
            Expect(s.Gift && !Mounts.State.From(wallet, null, 1).Gift, "Mounts: vom Verwalter erlaubtes Fliegen bleibt gespeichert");
            Expect(s.Ids.SequenceEqual(ids.Order()) && s.Favourites().Array is [long one] && one == ids[1] && (long)s.Record(ids[0])["stamp"]! > 1_700_000_000, "Mounts: nach einem Neustart noch da");
            db.Delete(7);
            Expect(db.Flush(TimeSpan.FromSeconds(5)), "Mounts: Charakter gelöscht");
            Outside(dir, "CREATE TABLE left_over (n INTEGER CHECK (n = 0)); INSERT INTO left_over SELECT count(*) FROM character_favourite_mounts"); // fails if something is left
        }
    }

    /// <summary>A blow of an enemy throws the rider off, a dead player cannot mount.</summary>
    static async Task RiderInFight(CancellationToken stop)
    {
        const long pid = 5;
        var place = new Place(5, 0, 0, 0, 0);
        var (mount, blows, died) = (Mounts.All.Values.First(m => m.Open), 0, new TaskCompletionSource());
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { if (m[0] is 612 or 612L) blows++; }, (_, _) => { }, id => id == pid ? place : null, (_, _, _) => died.TrySetResult(),
            _ => Bag.From(null, 1).Stats(), _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]);
        Expect(fight.Mount(pid, mount) && !fight.Mount(pid, mount) && fight.PaceOf(pid) == 1 + mount.Ground, "Mounts: nur eines zugleich");
        var enemy = fight.Add(new Quests.Npc(615, 900001, 0, 0, 0, 0, [], Levels.Last), 5);
        enemy.Attackers.Add(pid);
        using var over = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(over.Token);
        while (fight.Ridden(pid) is not null) await Task.Delay(20, stop);
        Expect(blows == 2 && fight.PaceOf(pid) == 1 && !fight.Mount(pid, mount), "Mounts: ein Treffer wirft ab, im Kampf geht Aufsteigen nicht");
        await died.Task.WaitAsync(TimeSpan.FromSeconds(30), stop);
        over.Cancel();
        await running;
        Expect(!fight.Mount(pid, mount), "Mounts: tot geht Aufsteigen nicht");
        fight.Arrived(pid);
        Expect(fight.Mount(pid, mount), "Mounts: nach der Wiederbelebung wieder");
    }

    const int Lesson = 4891; // the quest for flying of the first six classes

    static async Task Riders(IPEndPoint game, Accounts accounts, CancellationToken stop)
    {
        accounts.SetPassword("Reiterin", "ein gutes Wort", false);
        accounts.SetPassword("Stallmeister", "ein gutes Wort", true);
        async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        // Everything up to the answer to a clock message
        async Task<(List<object?[]> Said, List<byte[]> Updates)> Until(Peer p)
        {
            var (said, updates) = (new List<object?[]>(), new List<byte[]>());
            await p.Send(2, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.TimeSync) return (said, updates);
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
                if (p.LastType == World.SyncUpdate) updates.Add(f);
            }
        }
        async Task<(Peer P, TcpClient Tcp, long Pid, List<object?[]> Said)> Join(string name, long pid = 0)
        {
            var (p, tcp, _) = await Enter(game, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, stop);
            p.WithMall = true;
            if (pid == 0)
            {
                await p.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1).Set(IStorage.MountKey, new LuaTable(new LuaTable(2523L, "2026-01-01", 1L)))));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await p.Send(0xFF, Pickle.Pack(10, pid));
            await Get(p, 772);
            await p.Send(3, new byte[21]);
            return (p, tcp, pid, (await Until(p)).Said);
        }
        static object?[]? Of(List<object?[]> all, long id) => all.LastOrDefault(m => Equals(m[0], id));
        static (int Mounts, int Gestures) Listed(object?[]? m) { var ids = ((LuaTable)m![1]!).Array.Select(e => (int)(long)((LuaTable)e!).Array[0]!).ToArray(); return (ids.Count(Mounts.All.ContainsKey), ids.Count(Gestures.Own.ContainsKey)); }
        static int Count(List<object?[]> all, long id) => all.Count(m => Equals(m[0], id));
        bool Has(List<byte[]> all, byte[] frame) => all.Any(f => f.AsSpan().SequenceEqual(frame));

        var (viewer, tcpViewer, _, _) = await Join("Stallmeister");
        using var closingViewer = tcpViewer;
        var (rider, tcpRider, pid, said) = await Join("Reiterin");
        using var closingRider = tcpRider;
        Expect(said.FindIndex(m => Equals(m[0], 713L)) is >= 0 and var clear && said.FindIndex(m => Equals(m[0], 587L)) > clear && Listed(Of(said, 587)) == (0, Gestures.Own.Count) && Of(said, 471) is not null, "Mounts: Liste beim Eintritt, mitgeschickte gelten nicht");
        Expect(((LuaTable)Of(said, 587)![1]!).Array.OfType<LuaTable>().Any(e => e.Array[0] is (long)WorldBosses.Seal), "Bounties: everybody has the seal, without it the map shows none");
        await Until(viewer);

        // Two items that unlock a mount, one on the ground and one that flies
        const int FoxItem = 16777872, FishItem = 16783917;
        int fox = Items.UseOf(FoxItem)!.Mount, fish = Items.UseOf(FishItem)!.Mount;
        var (foxes, fishes) = (Mounts.All[fox], Mounts.All[fish]);
        Expect(Mounts.All.Count > 80 && !foxes.Flies && foxes.Ground > 0 && fishes is { Flies: true, Air: > 0 } && !Mounts.CanFlyOn(5) && Mounts.CanFlyOn(2), "Mounts: Tempo, Modell und Karten ohne Fliegen aus den Daten");
        async Task<List<object?[]>> Use(int item)
        {
            await viewer.Send(0xFF, Pickle.Pack(115, 0, $"!item {item} 1 Reiterin"));
            var change = (LuaTable)((LuaTable)(await Get(rider, 12))[1]!).Array[0]!;
            await rider.Send(0xFF, Pickle.Pack(502, ((LuaTable)change["crt"]!)["uid"], 2, change["slot"]));
            return (await Until(rider)).Said;
        }
        static bool Told(List<object?[]> all, long ins) => all.Any(m => Equals(m[0], 12L) && Equals(((LuaTable)((LuaTable)m[1]!).Array[0]!)["ins"], ins));
        said = await Use(FoxItem);
        Expect(Of(said, 277) is [_, long got, LuaTable record, ..] && got == fox && record["clv"] is 1L && record["stamp"] is > 0L && Told(said, 2), "Mounts: Gegenstand benutzt, Mount freigeschaltet");
        said = await Use(FoxItem);
        Expect(Of(said, 277) is null && Told(said, 9) && !Told(said, 2), "Mounts: ein zweiter Gegenstand wird nicht verbraucht");
        await Use(FishItem);

        async Task<(List<object?[]> Said, List<byte[]> Updates)> Ask(params object?[] m) { await rider.Send(0xFF, Pickle.Pack(m)); return await Until(rider); }
        Expect(Of((await Ask(85, Mounts.All.Keys.First(k => k != fox && k != fish))).Said, 542) is null, "Mounts: ein fremdes geht nicht");
        await Until(viewer);
        var own = await Ask(85, fox);
        bool Up((List<object?[]> Said, List<byte[]> Updates) w, Mounts.Mount m, bool flying) =>
            Of(w.Said, 542) is [_, long who, long bind, long action, bool, ..] && who == pid && bind == m.Bind && action == m.Action
            && w.Said.Any(b => Equals(b[0], 567L) && Equals(b[10], (long)m.Buff)) && w.Said.Any(b => Equals(b[0], 567L) && Equals(b[10], 10105L) && Equals(((LuaTable)b[3]!)["buff.dwBindID"], (long)m.Bind))
            && w.Said.Any(b => Equals(b[0], 567L) && Equals(b[10], 1090064L)) == flying && Has(w.Updates, World.Wings(pid, true)) == flying && w.Said.Where(b => Equals(b[0], 567L)).All(b => b[6] is true) && Has(w.Updates, World.Pace(pid, 1 + m.Ground)) && Has(w.Updates, World.Riding(pid, m));
        bool Down((List<object?[]> Said, List<byte[]> Updates) w, int buffs) => Of(w.Said, 542)?[2] is 0L && Count(w.Said, 612) == buffs && Has(w.Updates, World.Pace(pid, 1)) && Has(w.Updates, World.Riding(pid, null));
        Expect(Mounts.All.Values.All(m => m.Action > 0), "Mounts: jedes hat eine Bewegungsliste, sonst wäre das Tier starr");
        Expect(Up(own, foxes, false) && Up(await Until(viewer), foxes, false), "Mounts: aufgestiegen, schneller, der andere Spieler sieht es");
        Expect(Down(await Ask(85, fish), 2) && Down(await Until(viewer), 2), "Mounts: abgestiegen, wieder normales Tempo");
        Expect(Up(await Ask(85, fish), fishes, false), "Mounts: auf einer Karte ohne Fliegen nur am Boden");

        // To a map where it may fly. The mount comes along.
        long there = Travel.Stations.First(s => s.Value.Map == 2).Key;
        await rider.Send(0xFF, Pickle.Pack(262, there));
        await Get(rider, 772);
        await rider.Send(3, new byte[21]);
        var arrived = await Until(rider);
        Expect(Up(arrived, fishes, false), "Mounts: nach dem Kartenwechsel noch im Sattel, ohne die Quest kein Fliegen");
        await viewer.Send(0xFF, Pickle.Pack(115, 0, "!fly on Reiterin"));
        await Until(viewer);
        var allowed = await Until(rider);
        Expect(Has(allowed.Updates, World.MayFly(pid, true)) && allowed.Said.Any(b => Equals(b[0], 567L) && Equals(b[10], 1090064L) && b[6] is true) && Has(allowed.Updates, World.Wings(pid, true)), "Mounts: Verwalter erlaubt das Fliegen, auch im Sattel");
        arrived.Said.AddRange(allowed.Said);
        await viewer.Send(0xFF, Pickle.Pack(115, 0, "!tp Reiterin"));
        await Get(viewer, 772);
        await viewer.Send(3, new byte[21]);
        Expect(Up(await Until(viewer), fishes, true), "Mounts: wer dazukommt, sieht die Reiterin auf ihrem Mount");
        long uid = (long)arrived.Said.First(b => Equals(b[0], 567L) && Equals(b[10], (long)fishes.Buff))[11]!;
        Expect(Of((await Ask(96, uid + 1000)).Said, 542) is null && await Ask(96, uid) is var ended && Down(ended, 3) && Has(ended.Updates, World.Wings(pid, false)), "Mounts: Absteigen im Laufen (96)");

        // 200 metres within two seconds: too fast on foot, not in the air
        async Task<double> Stride()
        {
            await viewer.Send(0xFF, Pickle.Pack(115, 0, "!where Reiterin"));
            string text = "";
            while (System.Text.RegularExpressions.Regex.Match(text, "x (-?\\d+)") is not { Success: true }) text = string.Join(" ", (await Get(viewer, World.ChatMessage)).OfType<string>());
            return double.Parse(System.Text.RegularExpressions.Regex.Match(text, "x (-?\\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }
        async Task<double> Leap(double from)
        {
            for (int i = 1; i <= 4; i++)
            {
                await Task.Delay(600, stop);
                await rider.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", from + i * 5000).Set("y", Travel.Stations[(int)there].Y).Set("z", Travel.Stations[(int)there].Z)));
            }
            await Until(rider);
            return await Stride() - from;
        }
        double here = await Stride();
        Expect(await Leap(here) < 11000, "Mounts: zu Fuß geht es nicht so schnell");
        await Ask(85, fish);
        here = await Stride();
        Expect(await Leap(here) == 20000, "Mounts: im Flug schon");
        // Up, down again and still: it flies in between
        var (_, baseX, baseY, baseZ) = (0, await Stride(), Travel.Stations[(int)there].Y, Travel.Stations[(int)there].Z);
        async Task<List<byte[]>> Heights(params double[] all)
        {
            foreach (double z in all) { await rider.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", baseX).Set("y", baseY).Set("z", baseZ + z))); await Task.Delay(60, stop); }
            return (await Until(rider)).Updates;
        }
        Expect(!Has(await Heights(0, 10, 20, 0), World.Soars(pid, true)), "Mounts: ein kleiner Absatz ist kein Flug");
        Expect(Has(await Heights(0, 40, 80, 120, 200), World.Soars(pid, true)), "Mounts: wer steil steigt, fliegt (232)");
        Expect(!Has(await Heights(200, 200, 200, 200, 200, 200, 200, 200), World.Soars(pid, false)), "Mounts: und bleibt in der Luft stehen");
        Expect(Has(await Heights(120, 60, 0, 0, 0, 0, 0, 0, 0, 0, 0), World.Soars(pid, false)), "Mounts: unten angekommen ist er gelandet");
        var cast = new byte[233];
        async Task<(List<object?[]>, List<byte[]>)> Cast(int skill) { BinaryPrimitives.WriteInt32LittleEndian(cast.AsSpan(165), skill); await rider.Send(9, cast); return await Until(rider); }
        Expect(Of((await Cast(1000036)).Item1, 542) is null && Of((await Cast(1000129)).Item1, 542) is null && Of((await Cast(2004)).Item1, 542) is null, "Mounts: Abheben und eigene Bewegungen bleiben im Sattel");
        // The boost: a buff, it costs breath, ends by hand or by its skill and needs a rest then
        static object? Begun(List<object?[]> all) => all.LastOrDefault(m => Equals(m[0], 567L) && Equals(m[10], (long)Mounts.Boost))?[11];
        var soar = await Cast(Mounts.BoostSkill);
        Expect(fishes.Dash && Begun(soar.Item1) is long && Has(soar.Item2, World.Pace(pid, 1 + fishes.Ground + 2)), "Mounts: Boost im Flug, wirklich schneller");
        await Task.Delay(1200, stop);
        var brake = await Ask(96, Begun(soar.Item1));
        Expect(Has(brake.Updates, World.Pace(pid, 1 + fishes.Ground)), "Mounts: nach dem Boost wieder das übliche Tempo");
        static bool Less(List<byte[]> all, long pid) => Enumerable.Range(80, 19).Any(left => all.Any(f => f.AsSpan().SequenceEqual(World.Breath(pid, left))));
        Expect(Of(brake.Said, 612) is not null && Of(brake.Said, 548) is [_, _, long rests, long, ..] && rests == Mounts.BoostSkill && Of(brake.Said, 542) is null && Less(brake.Updates, pid), "Mounts: der Boost kostet Ausdauer, endet von Hand und braucht eine Pause");
        soar = await Cast(Mounts.BoostSkill);
        static string Seen(List<object?[]> said, List<byte[]> updates) => $"{string.Join(" ", said.Select(m => m[0]))} | {string.Join(' ', updates.Where(f => f.Length > 9).Select(f => BinaryPrimitives.ReadInt64LittleEndian(f) + ":" + (BinaryPrimitives.ReadUInt16LittleEndian(f.AsSpan(8)) & 0xFFF)))}";
        Expect(Begun(soar.Item1) is null && Of(soar.Item1, 548) is not null, $"Mounts: kein neuer Boost in der Pause ({Seen(soar.Item1, soar.Item2)})");
        await Task.Delay(Combat.SharedBy(Mounts.BoostSkill).Select(s => s.Time - 500).Append(3200).Max(), stop); // three seconds from the end of the first one, and it shares a cooldown that began with it
        Expect(Begun((await Cast(Mounts.BoostSkill)).Item1) is not null && Of((await Cast(Mounts.BrakeSkill)).Item1, 612) is not null, "Mounts: Boost nach der Pause, Bremsen beendet ihn");
        Expect(Down(await Cast(1020001), 3), "Mounts: eine andere Fähigkeit wirft ab");

        static bool Favourite((List<object?[]> Said, List<byte[]> Updates) w, long pid, params long[] ids) { var p = new Props(); p.Add(466, new LuaTable([.. ids.Cast<object?>()])); return w.Updates.Any(f => f.AsSpan(8).SequenceEqual(p.ToArray())); }
        bool liked = Favourite(await Ask(167, fish), pid, fox, fish) && Favourite(await Ask(167, fox), pid, fish);
        var third = await Ask(167, fish);
        Expect(liked && third.Updates.Count == 0, $"Mounts: Favoriten für die Reittaste ({liked}, {Seen(third.Said, third.Updates)})");

        // The shop
        await rider.Send(0xFF, Pickle.Pack(177, 0));
        var goods = ((LuaTable)(await Get(rider, 778))[1]!).Hash.Select(kv => (LuaTable)kv.Value!).Where(g => g["class"] is 5L).ToArray();
        var wanted = goods.First(g => g["discount_price"] is -1L && (long)g["customID"]! != fox && (long)g["customID"]! != fish && Mounts.All[(int)(long)g["customID"]!].Fits(1));
        long price = (long)wanted["price"]!, bought = (long)wanted["customID"]!;
        object?[] order = [34, 1, price, 0, new LuaTable(new LuaTable().Set("id", wanted["id"]).Set("num", 1).Set("price", price)), null, null];
        said = (await Ask(order)).Said;
        Expect(Of(said, 667)?[1] is 0L && Of(said, 277)?[1] is long now && now == bought && Of(said, 368)?[2] is long rest && rest == Config.Now.Shop.StartCoins - price && ((LuaTable)Of(said, 745)![1]!)[wanted["id"]!] is 1L, "Mounts: im Shop gekauft");
        Expect(Of((await Ask(order)).Said, 667)?[1] is 308L, "Mounts: nicht zweimal");
        await viewer.Send(0xFF, Pickle.Pack(115, 0, "!tp Reiterin")); // to see it leave
        await Get(viewer, 772);
        await viewer.Send(3, new byte[21]);
        await Until(viewer);
        tcpRider.Dispose();
        while (true) { await viewer.Next(); if (viewer.LastType == World.SyncLeave) break; }
        var (_, tcpAgain, _, back) = await Join("Reiterin", pid);
        using var closingAgain = tcpAgain;
        Expect(Listed(Of(back, 587)) == (3, Gestures.Own.Count) && Of(back, 542) is null, "Mounts: nach neuer Anmeldung noch da, zu Fuß");

        // The quest: handing it in gives the flying sword and the right to fly, for good
        accounts.SetPassword("Fliegerin", "ein gutes Wort", false);
        (rider, var tcpPupil, pid, said) = await Join("Fliegerin", 990002);
        var done = await Ask(172, Lesson);
        Expect(Has(done.Updates, World.MayFly(pid, true)), "Mounts: die Quest der Klasse erlaubt das Fliegen");
        var sword = done.Said.Where(m => Equals(m[0], 12L)).SelectMany(m => ((LuaTable)m[1]!).Array.OfType<LuaTable>()).First(x => x["crt"] is LuaTable t && Equals(t["tid"], (long)Mounts.FlyingSword));
        var learned = await Ask(502, ((LuaTable)sword["crt"]!)["uid"], 2, sword["slot"]);
        int flying = Items.UseOf(Mounts.FlyingSword)!.Mount;
        Expect(Of(learned.Said, 277)?[1] is long blade && blade == flying && Mounts.CanFlyOn(Quests.All[Lesson].SubmitMap) && Up(await Ask(85, flying), Mounts.All[flying], true), "Mounts: das Flugschwert aus der Quest fliegt");
        tcpPupil.Dispose();
        await Task.Delay(500, stop);
        (rider, tcpPupil, pid, said) = await Join("Fliegerin", 990002);
        using var closingPupil = tcpPupil;
        Expect(Up(await Ask(85, flying), Mounts.All[flying], true), "Mounts: wer die Quest schon hat, fliegt nach der Anmeldung weiter");
    }
}
