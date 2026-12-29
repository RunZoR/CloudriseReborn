using System.Collections.Immutable;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Homes with a server of their own: an owner, a guest and an administrator on the same planet.</summary>
static partial class SelfTest
{
    static async Task<bool> HousingPart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            Directory.CreateDirectory(dir);
            HomeData();
            await AtHome(dir, new Accounts(dir), stop.Token);
            Console.WriteLine("Teil Housing bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Housing FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    static void HomeData()
    {
        var d = HomeRules.Data;
        Expect(Enumerable.Range(1, HomeRules.Islands).All(i => HomeRules.BelowPlot(HomeRules.OnIsland(i, 4171, -262, -600), i)
            && !HomeRules.BelowPlot(HomeRules.OnIsland(i, -3914, 470, -498), i)), "Housing: Sturz unter die Baufläche, nicht an der Werkbank");
        Expect(d.Levels.Count == 10 && d.Facilities.Count == HomeRules.Facilities && d.Lands.Count == 3 && d.Seeds.Count == HomeRules.Kinds && d.Objects.Count > 1000 && d.Recipes.Count > 1000 && d.Lessons.Count > 500,
            $"Housing: {d.Objects.Count} Möbel, {d.Recipes.Count} Rezepte");
        Expect(d.Recipes.Values.All(r => d.Objects.ContainsKey(r.Object)) && d.Lessons.Values.SelectMany(l => l.Recipes).Count(d.Recipes.ContainsKey) > 500, "Housing: jedes Rezept ergibt ein bekanntes Möbelstück");
        Expect(Enumerable.Range(1, HomeRules.Islands).All(i => HomeRules.IslandAt(HomeRules.OnIsland(i), 0) == i && d.Stands.Count(s => s.Map == HomeRules.Map && s.Island == i) == HomeRules.Spots.Length), "Housing: 20 Inseln, auf jeder steht alles");
        Expect(Quests.On(HomeRules.Map).Select(n => n.Uid).Distinct().Count() == Quests.On(HomeRules.Map).Length && Quests.On(14).Any(n => n.Tid == HomeRules.Administrator), "Housing: jeder NPC hat eine eigene Nummer, der Verwalter steht auch auf Karte 14");
        Expect(HomeRules.IsPlanet(101) && !HomeRules.IsPlanet(100) && !HomeRules.IsPlanet(0) && !HomeRules.IsPlanet(1050) && HomeRules.IsPlanet(1101) && !HomeRules.IsPlanet(1_000_000), "Housing: nur Planeten, die der Client anbietet");
        var h = new Home(1, "x", 101, 1, "x", 1, "x", DateTime.UtcNow);
        var ripe = new Home.Soil(1, 0, 1_000, 0, 0);
        Expect(HomeRules.Harvest(h, ripe, 1_000).Sum() == 0 && HomeRules.Harvest(h, ripe, 1_000 + HomeRules.GrowTime / 2) is var half && HomeRules.Harvest(h, ripe, 1_000 + 2 * HomeRules.GrowTime) is var full
            && full[0] > 0 && half[0] == full[0] / 2 && HomeRules.Harvest(h, ripe with { Watered = 5 }, 1_000 + HomeRules.GrowTime)[0] == (int)(full[0] * 1.1 + 1e-6), "Housing: die Ernte wächst mit der Zeit und mit dem Gießen");
        Expect(h.Earn([1_000_000]).Has(1) == HomeRules.Limits(h)[0] && h.Spend([1]) is null, "Housing: Vorräte haben eine Grenze");
        var first = new Home.Piece(1, 1, 2, 0, 0, 0, 0, 0, 0, 0, 1, false);
        var second = first with { Uid = 2, Parent = 1 };
        var damaged = h with { Pieces = h.Pieces.Add(1, first).Add(2, second) };
        Expect(damaged.With(1).Select(p => p.Uid).SequenceEqual(new long[] { 1, 2 }), "Housing: ein Kreis in einem beschädigten Bauplan hängt den Server nicht auf");
    }

    static async Task AtHome(string dir, Accounts accounts, CancellationToken all)
    {
        const int Planet = 101, Island = 3;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(all);
        var game = new Game(dir, accounts);
        var homes = game.HomesForTest;
        var listener = new TcpListener(IPAddress.Loopback, 0);
        var serve = Program.Serve(listener, game, stop.Token);
        _ = game.RunWorld(stop.Token);
        var at = (IPEndPoint)listener.LocalEndpoint;

        static Task Say(Peer p, params object?[] m) => p.Send(0xFF, Pickle.Pack(m));
        static async Task<object?[]> Get(Peer p, long id) { while (true) if (await p.Next() is var f && p.LastType == 0 && Pickle.Unpack(f) is var m && Equals(m[0], id)) return m; }
        static async Task<List<object?[]>> Until(Peer p, List<byte[]>? updates = null)
        {
            var said = new List<object?[]>();
            await p.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var f = await p.Next();
                if (p.LastType == World.SyncUpdate) updates?.Add(f);
                if (p.LastType == World.TimeSync) return said;
                if (p.LastType == 0) said.Add(Pickle.Unpack(f));
            }
        }
        async Task<List<object?[]>> Do(Peer p, params object?[] m) { await Say(p, m); return await Until(p); }
        static bool Hears(List<object?[]> said, string part) => said.Any(m => m[0] is 378L && m[3] is string s && s.Contains(part, StringComparison.Ordinal));
        static object?[]? One(List<object?[]> said, long id) => said.LastOrDefault(m => Equals(m[0], id));
        static LuaTable Sub(LuaTable t, object key) => (LuaTable)t[key]!;
        async Task<(long Copy, long Map, long Kind, List<object?[]> Said)> Arrive(Peer p, Action<LuaTable>? checkPosition = null)
        {
            var m = await Get(p, 772);
            checkPosition?.Invoke((LuaTable)m[3]!);
            await p.Send(World.ClientEnter, new byte[21]);
            var t = (LuaTable)m[2]!;
            byte[] player;
            do player = await p.Next(); while (p.LastType != World.SyncEnter);
            var movement = new Props();
            movement.Add(242, true);
            movement.Add(1325, 100);
            bool localCollision = player.AsSpan(14).IndexOf(movement.ToArray()) >= 0;
            Expect(localCollision == Equals(t["scene_tid"], (long)HomeRules.Map), "Housing: lokale Kollisionsprüfung nur auf Karte 4001");
            return ((long)t["scene_uid"]!, (long)t["scene_tid"]!, (long)t["scene_type"]!, await Until(p));
        }
        async Task<(Peer P, TcpClient Tcp, long Pid)> Join(string name, bool admin = false, long pid = 0)
        {
            accounts.SetPassword(name, "ein gutes Wort", admin);
            var (p, tcp, _) = await Enter(at, accounts.Issue(accounts.Find(name)!, IPAddress.Loopback), name, all);
            if (pid == 0)
            {
                await Say(p, 304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 1).Set("prop_base_skeleton", 1));
                pid = (long)((LuaTable)(await Get(p, 628))[1]!)["pid"]!;
            }
            await Say(p, 10, pid);
            return (p, tcp, pid);
        }
        static object?[] Button(string function, params object?[] values) => [467, "scripts/common/home/home_common.lua", function, .. values];
        static object?[] Summary(long id = 4869) => [467, "scripts/common/home/guide/quest_custom.lua", "ModifyQuest", id, 1, 1];
        static object?[] Claim(long slot) => [467, "scripts/common/home/home_quest.lua", "CheckSendReward", slot];
        static LuaTable Vector(double x, double y, double z) => new LuaTable().Set("x", x).Set("y", y).Set("z", z);
        static object?[] Put(long tid, double x, long parent = 0, double scale = 1) => [15, 1, tid, Vector(x, 100, 0), Vector(0, 90, 0), scale, false, parent];

        var (a, tcpA, pidA) = await Join("Hausherr");
        var (b, tcpB, pidB) = await Join("Besucher");
        var (d, tcpD, _) = await Join("Verwalterin", true);
        using var closingA = tcpA; using var closingB = tcpB; using var closingD = tcpD;
        foreach (var p in new[] { a, b, d }) await Arrive(p);

        object?[] Guide(long id) => [467, "scripts/activities/guide.lua", "AcceptGuideQuest", id, new LuaTable(4876, 4877)];
        Expect(One(await Do(a, Guide(4875)), 636) is null, "Housing: Einführung beachtet die Stufe");
        Expect(One(await Do(d, Summary()), 744) is null, "Housing: opening the summary cannot skip the introduction");
        await Do(d, 115, 0, "!level 73");
        Expect(One(await Do(d, Guide(4876)), 636) is null, "Housing: keine fremde Quest über die Einführung");
        Expect(One(await Do(d, Guide(4875)), 636) is [_, LuaTable guideStart] && guideStart["ID"] is 4875L && One(await Do(d, Guide(4875)), 636) is null, "Housing: Strg+J beginnt die Einführung einmal");
        await Say(d, 262, HomeRules.Cloudrise);
        await Arrive(d);
        long manager = Quests.On(14).Single(n => n.Tid == HomeRules.Administrator).Uid;
        Expect(One(await Do(d, 11, manager), 714) is [_, "HomeSystem", "OpenHomeTransportUI", ..], "Housing: Verwalter in Cloudrise öffnet die Reise");
        await Do(d, 172, 4875);
        await Do(d, 172, 4876);
        var entrance = Quests.On(14).Single(n => n.Tid == HomeRules.WorldPortal);
        Expect(entrance is { X: -32294, Y: 6900, Z: 39680 }, "Housing: Portal in Cloudrise am gemessenen Platz");
        Expect(One(await Do(d, 11, entrance.Uid), 100) is [_, LuaTable goal] && goal["ID"] is 4877L, "Housing: Portal zählt für die Einführung");
        await Say(d, 262, 202);
        await Arrive(d);
        Expect(One(await Do(d, 11, Quests.On(HomeRules.Map).Single(n => n.Tid == HomeRules.Administrator).Uid), 356) is [_, "quest_submit", 4877L, ..], "Housing: Abgabe vor dem Kauf");
        Expect(One(await Do(d, 172, 4877), 744) is [_, _, LuaTable intro, true, null] && intro["\0\0HomeSystem.HomeIntro"] is 4L, "Housing: Einführung abgeschlossen");
        Expect(One(await Do(d, Summary()), 744) is [_, _, LuaTable initial, true, null]
            && Sub(initial, "\0\0HomeSystem.QuestIDs").Array is [1L, 10L, 13L]
            && Sub(initial, "\0\0HomeSystem.QuestProgress").Array is [0L, 0L, 0L]
            && One(await Do(d, Summary(4865)), 744) is null, "Housing: one initialization per summary open");
        long lou = Quests.On(HomeRules.Map).Single(n => n.Tid == HomeRules.Administrator).Uid;
        Expect(One(await Do(d, 11, lou), 356) is [_, "quest_accept", 4872L, ..], "Housing: Lou offers the follow-up");
        await Do(d, 307, 4872);
        Expect(One(await Do(d, 11, lou), 356) is [_, "quest_submit", 4872L, ..], "Housing: follow-up goal and submission");
        Expect((await Do(d, 172, 4872)).Any(m => m is [636L, LuaTable next] && next["ID"] is 4871L), "Housing: next guide starts");
        var portal = HomeRules.Npcs.Single(n => n.Npc.Tid == HomeRules.WorldPortal && HomeRules.Of(n.Npc.Uid)?.Stand.Island == 1).Npc;
        Expect(Math.Abs(portal.X + 9263) < 0.1 && Math.Abs(portal.Y - 33594) < 0.1 && portal.Z == 96070, "Housing: Rückportal am gemessenen Platz");
        Expect(portal.Face == 331 && Enumerable.Range(1, HomeRules.Islands).All(i =>
        {
            var gates = HomeRules.Data.Stands.Where(s => s.Map == HomeRules.Map && s.Island == i && s.Tid is HomeRules.Portal or HomeRules.WorldPortal).ToArray();
            var travel = gates.Single(s => s.Tid == HomeRules.Portal).Place;
            var world = gates.Single(s => s.Tid == HomeRules.WorldPortal).Place;
            var arrival = HomeRules.OnIsland(i).Face;
            return gates.Length == 2 && travel[3] == (arrival + 29) % 360 && world[3] == (arrival + 90) % 360
                && Math.Abs(Math.Sqrt(Math.Pow(travel[0] - world[0], 2) + Math.Pow(travel[1] - world[1], 2)) - 653) < 1
                && travel[2] == world[2] - 15;
        }), "Housing: both portals use their own facing on every island");
        var island14 = HomeRules.Data.Stands.Single(s => s.Island == 14 && s.Tid == HomeRules.WorldPortal);
        Expect(Math.Abs(island14.Place[0] - 46305.52) < 0.1 && Math.Abs(island14.Place[1] + 29720.38) < 0.1
            && island14.Place[2] == 99070 && island14.Place[3] == 51, "Housing: keep the measured Cloudrise gate on island 14");
        Expect(HomeRules.Data.Stands.Any(s => s.Map == HomeRules.Map && s.Island == 0 && s.Tid == HomeRules.Portal),
            "Housing: the central transport menu remains available");
        var transport = HomeRules.Npcs.Single(n => n.Npc.Tid == HomeRules.Portal && HomeRules.Of(n.Npc.Uid)?.Stand.Island == 1).Npc;
        Expect(Math.Abs(transport.X + 8719) < 0.1 && Math.Abs(transport.Y - 33955) < 0.1 && transport.Z == 96055 && transport.Face == 270,
            "Housing: island travel at the measured position");
        await Do(d, 97, Vector(-8719, 33955, 96055));
        Expect(One(await Do(d, 11, transport.Uid), 714) is [_, "HomeSystem", "OpenHomeTransportUI", true, _, _],
            "Housing: the moved portal opens island travel");
        await Do(d, 97, Vector(-9263, 33594, 96070));
        await Say(d, 11, portal.Uid);
        var back = await Arrive(d);
        Expect(back.Map == 14 && One(back.Said, 744) is not null, "Housing: Rückweg nach Cloudrise und Einführung bleibt abgeschlossen");

        // ---- part 1: a plot
        await Say(a, 262, 202);
        var middle = await Arrive(a);
        Expect(middle.Map == HomeRules.Map && middle.Copy > Instances.FirstUid && middle.Kind == 4 && One(middle.Said, 21) is [_, LuaTable none, ..] && Sub(none, "base")["pid"] is 0L && Sub(none, "soils").Array.Count == 4 && Sub(none, "facilities").Array is [LuaTable house, ..] && house["level"] is 1L && house["upgrade_level"] is 1L, "Housing: der Reisepunkt führt auf eine Kopie der Karte, noch ohne Haus");
        long clerk = Quests.On(HomeRules.Map).First(n => n.Tid == HomeRules.Administrator).Uid;
        Expect((await Do(a, 11, clerk)).Any(m => m is [714L, "HomeSystem", "OpenHomePurchaseUI", true, (long)Planet, long n] && n == clerk), "Housing: der Verwalter öffnet das Fenster zum Kaufen");
        Expect(One(await Do(a, 94, Planet), 425) is [_, (long)Planet, LuaTable { Hash.Count: 0 }], "Housing: noch ist jeder Platz frei");
        Expect(Hears(await Do(a, 72, Planet, Island, "Blauberg"), "costs") && homes.Of("Hausherr") is null, "Housing: ohne Silber kein Haus");
        await Do(d, 115, 0, "!money 300000 Hausherr");
        await Until(a);
        Expect(Hears(await Do(a, 72, Planet, Island, "x"), "name") && Hears(await Do(a, 72, Planet, 21, "Blauberg"), "not free") && Hears(await Do(a, 72, 5, 1, "Blauberg"), "not free"), "Housing: Name und Platz werden geprüft");
        var bought = await Do(a, 72, Planet, Island, "Blauberg");
        Expect(One(bought, 134) is [_, (long)Planet, (long)Island, long, "Blauberg", null] && homes.Of("Hausherr") is { Stands: true }, "Housing: gekauft");
        Expect(Hears(await Do(a, 72, Planet, 4, "Zweites"), "already"), "Housing: ein Haus je Konto");
        Expect(One(await Do(a, 11, clerk), 714) is [_, "HomeSystem", "OpenHomeTransportUI", true, (long)Planet, _], "Housing: Lou öffnet nach dem Kauf die Reisekarte");
        Expect(One(await Do(a, 115, 0, "!relocate"), 714) is [_, "HomeSystem", "OpenHomePurchaseUI", ..], "Housing: Umzug bei Lou bleibt erreichbar");
        await Do(d, 115, 0, "!level 37 Hausherr");
        await Until(a);
        await Say(a, Button("PlayerTransport", Planet, Island));
        var home = await Arrive(a);
        Expect(home.Said.Any(m => m is [636L, LuaTable start] && start["ID"] is 4875L), "Housing: eigene Insel startet die verfügbare Einführung ohne Fenster");
        var ready = await Do(a, 379, HomeRules.Map);
        Expect(One(ready, 21) is [_, LuaTable readyHome, ..] && Sub(readyHome, "plans_info").Array.Count == 5,
            "Housing: blueprint slots after scene initialization");
        Expect(One(ready, 586) is [_, (long)Island, LuaTable snapshot] && Sub(snapshot, "facilities").Array.All(v => v is LuaTable f && f["upgrade_level"] is long level && Equals(f["level"], level))
            && One(await Do(a, 379, HomeRules.Map), 586) is null, "Housing: Boden nach Szenenaufbau einmal neu laden, alle Ausbaustufen gesetzt");
        Expect(home.Copy == middle.Copy && One(home.Said, 392) is [_, (long)Island, LuaTable mineView] && mineView["owner"] is 1L && Sub(mineView, "base")["name"] is "Blauberg" && Sub(Sub(mineView, "decorations"), "water_grid").Array.Count == 16, "Housing: zur eigenen Insel gereist, sie gehört mir");
        var below = HomeRules.OnIsland(Island, 4171, -262, -600);
        var arrival = HomeRules.OnIsland(Island, up: 60);
        await Say(a, 97, Vector(below.X, below.Y, below.Z));
        var rescued = await Arrive(a, pos => Expect(pos.Array.SequenceEqual(new object[] { arrival.X, arrival.Y, arrival.Z, arrival.Face }),
            "Housing: Sturzrettung nutzt den regulären Ankunftspunkt"));
        Expect(rescued.Copy == home.Copy && One(rescued.Said, 392) is [_, (long)Island, LuaTable], "Housing: Sturzrettung lädt die Figur und ihre Insel erneut");
        await Say(b, Button("PlayerTransport", Planet, Island));
        var visit = await Arrive(b);
        async Task<List<object?[]>> Step(Peer peer, Place point, int? style = null)
        {
            await Task.Delay(550, all);
            await Say(peer, 97, Vector(point.X, point.Y, point.Z));
            List<byte[]> updates = [];
            var messages = await Until(peer, updates);
            if (style is int expected)
                Expect(updates.Any(f => f.SequenceEqual(World.ShortcutStyle(pidA, expected))), "Housing: owner shortcut style " + expected);
            return messages;
        }
        var grass = HomeRules.OnIsland(Island, 250, up: 60);
        Expect(!home.Said.Any(m => m is [567L, .., 3082L, _]) && One(await Do(a, 115, 0, "!build"), 714) is null, "Housing: no building at arrival");
        var entered = await Step(a, grass, 134);
        var bar = entered.Single(m => m is [567L, .., 3082L, _]);
        Expect(One(entered, 714) is [_, "HOME", "OnTriggerEnter"] && Equals(bar[1], pidA)
            && One(await Do(a, 115, 0, "!build"), 714) is [_, "HOME", "ChangeToBuildHome"], "Housing: view before build on grass");
        var left = await Step(a, arrival, 0);
        Expect(One(left, 714) is [_, "HOME", "OnTriggerLeave"] && One(left, 612) is [_, long who, long uid]
            && who == pidA && Equals(uid, bar[^1]), "Housing: restore skills off the plot");
        Expect(One(await Step(a, grass), 714) is [_, "HOME", "OnTriggerEnter"]
            && !(await Step(b, grass)).Any(m => m is [567L, .., 3082L, _] or [714L, "HOME", "OnTriggerEnter"])
            && One(await Do(b, 115, 0, "!build"), 714) is null, "Housing: only the owner gets controls");
        Expect(visit.Copy == middle.Copy && One(visit.Said, 392) is [_, (long)Island, LuaTable theirView] && theirView["owner"] is long other && other != 1 && Sub(theirView, "base")["pid"] is long lord && lord == pidA, "Housing: der Besucher ist auf derselben Insel, sie gehört ihm nicht");
        Expect(One(await Do(b, 94, Planet), 425) is [_, _, LuaTable list] && list[(long)Island] is LuaTable plot && plot["name"] is "Blauberg" && plot["player_name"] is "Hausherr", "Housing: in der Liste des Planeten");
        long spot = Quests.On(HomeRules.Map).First(n => HomeRules.Of(n.Uid) is var (s, _) && s.Island == Island && s.Tid == HomeRules.Board).Uid;
        Expect((await Do(a, 11, spot)).Any(m => m is [714L, "HomeSystem", "ToggleMainUI", ..]) && Hears(await Do(b, 11, spot), "Hausherr"), "Housing: die Tafel öffnet nur dem Besitzer das Fenster");
        await Do(a, 13, "Rotberg");
        Expect(One(await Until(b), 116) is [_, "Rotberg"], "Housing: neuer Name kommt beim Besucher an");
        await Do(a, 67, "lied");
        Expect(One(await Until(b), 52) is [_, "lied"], "Housing: Musik kommt beim Besucher an");

        // ---- part 2: furniture
        long id = homes.Of("Hausherr")!.Id;
        int chair = HomeRules.Data.Seats.Keys.First(t => HomeRules.Data.Objects.ContainsKey(t));
        int lamp = HomeRules.Data.Objects.First(o => o.Value.Script.Contains("light")).Key, plain = HomeRules.Data.Objects.First(o => o.Value is { White: true, Prefab: true, Scalable: true } && o.Key > 1000).Key;
        Expect(One(await Do(a, Put(plain, 100)), 586) is not null && homes.Of("Hausherr")!.Pieces.Count == 0, "Housing: was man nicht besitzt, lässt sich nicht aufstellen");
        homes.Change(id, h => h with { Objects = h.Objects.SetItem(plain, 3).SetItem(chair, 1).SetItem(lamp, 1).SetItem(HomeRules.Water, 2) });
        Expect(One(await Do(a, Put(plain + (1L << 32), 100)), 444) is null && homes.Of("Hausherr")!.Pieces.Count == 0, "Housing: zu große Möbelnummer wird nicht auf eine gültige gekürzt");
        // Synthetic client frame with two typed vectors and the shared-table header.
        var position = new Float4(-125, 100, 30, 0);
        var orientation = new Float4(90, 0, 0, 0);
        byte[] place = [0x88, 0, 0, 2, .. Pickle.Pack(15, 1, plain, position, orientation, 1, false, 0)[1..]];
        await a.Send(World.ClientScript, place);
        Expect(One(await Until(a), 444) is [_, LuaTable first] && first["uid"] is 1L
            && Equals(first["pos"], position) && Equals(first["ori"], orientation)
            && homes.Of("Hausherr")!.Pieces[1] is { X: -125, Z: 30, Yaw: 90 }
            && One(await Until(b), 444) is [_, LuaTable seen] && Equals(seen["ori"], orientation),
            "Housing: typed placement reaches owner and visitor");
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity })
        {
            try { Pickle.Unpack(Pickle.Pack(position with { X = invalid })); Expect(false, "Housing: invalid vector accepted"); }
            catch (InvalidDataException) { }
        }
        await Do(a, Put(plain, 200, 1));
        await Do(a, Put(chair, 300, 2));
        await Do(a, Put(lamp, 400));
        Expect(homes.Of("Hausherr") is { Pieces: { Count: 4 } pieces } && pieces[3].Parent == 2, "Housing: Möbel stehen aufeinander");
        Expect(One(await Do(a, Put(plain, 20_000)), 586) is not null && One(await Do(a, Put(plain, 100, 77)), 586) is not null && homes.Of("Hausherr")!.Pieces.Count == 4, "Housing: zu weit weg oder auf nichts geht nicht");
        Expect(One(await Do(b, Put(plain, 100)), 586) is not null && One(await Do(b, 64, 1, 1L, true), 120) is null && homes.Of("Hausherr")!.Pieces.Count == 4, "Housing: der Besucher darf nicht bauen");
        await Until(a);
        Expect(One(await Do(a, 116, 1, 4L, Vector(500, 1, 2), Vector(1, 2, 3), 1.0, true, 1L), 89) is [_, LuaTable moved] && moved["parent"] is 1L && moved["wall"] is true && moved["pos"] is Float4 { X: 500 }, "Housing: verschoben");
        await Task.Delay(100, all);
        Expect(One(await Do(a, 116, 1, 1L, Vector(5, 1, 2), Vector(1, 2, 3), 1.0, false, 3L), 89) is null && homes.Of("Hausherr")!.Pieces[1].Parent == 0, "Housing: nichts steht auf sich selbst");
        Expect(One(await Do(a, 475, 1, 70, 1), 162) is [_, 70L, 1L] && homes.Of("Hausherr") is { PondCells: 1 } && One(await Do(a, 475, 1, 70, 0), 162) is not null, "Housing: Teich");
        foreach (int cell in new[] { 0, 1023 })
        {
            Expect(One(await Do(a, 475, 1, cell, 1), 162) is [_, long index, 1L] && index == cell
                && One(await Do(a, 475, 1, cell, 1), 162) is null && homes.Of("Hausherr")!.PondCells == 1,
                "Housing: water boundary and duplicate");
            Expect(One(await Do(a, 475, 1, cell, 2), 162) is null && homes.Of("Hausherr")!.PondCells == 1
                && One(await Do(a, 475, 1, cell, 0), 162) is [_, _, 0L], "Housing: water rejects unknown operations");
        }
        Expect(One(await Do(a, 475, 1, -1, 1), 162) is null && One(await Do(a, 475, 1, 1024, 1), 162) is null
            && homes.Of("Hausherr")!.PondCells == 0, "Housing: water outside the grid");
        await Do(a, 475, 1, 63, 1);
        await Do(a, 475, 1, 64, 1);
        Expect(One(await Do(a, 475, 1, 65, 1), 162) is null && homes.Of("Hausherr") is { PondCells: 2 }, "Housing: nur so viel Wasser wie vorhanden");
        await Until(b);

        // ---- part 4: what visitors do
        await Do(b, 21, 1, 4L, "interactive", "deactive");
        Expect(One(await Until(a), 217) is [_, 4L, "interactive", "deactive"] && homes.Of("Hausherr")!.Pieces[4].State == "deactive", "Housing: der Besucher schaltet die Lampe");
        Expect(One(await Do(b, 493, 3L), 133) is [_, long sitter, 3L, 1L] && sitter == pidB && One(await Do(b, 493, 3L), 133) is [_, _, 3L, null], "Housing: hinsetzen und aufstehen");
        await Do(a, 495, pidB, new LuaTable().Set("pid", pidB));
        Expect(One(await Until(b), 403) is [_, long friend, true] && friend == pidB
            && One(await Do(b, 115, 0, "!build"), 714) is null && One(await Do(b, Put(plain, 700)), 444) is null,
            "Housing: guest list does not grant editing");
        Expect(One(await Do(a, Put(plain, 700)), 444) is not null, "Housing: owner places the fifth piece");
        await Do(a, 552, pidB);
        await Until(b);
        Expect(One(await Do(b, 64, 1, 5L, true), 120) is null, "Housing: danach nicht mehr");
        await Do(a, 21, 1, 5L, "white", true);
        Expect(homes.Of("Hausherr")!.Placed(plain) == (2, 1), "Housing: als Modell zählt ein Stück nicht");
        Expect(One(await Do(a, 245, 1), 357) is [_, 1L, long] && homes.Of("Hausherr")!.Plans[(0, 1)].Pieces.Length == 5, "Housing: Bauplan gespeichert");
        Expect(One(await Do(a, 64, 1, 1L, true), 120) is [_, LuaTable { Array.Count: 4 }, true] && homes.Of("Hausherr")!.Pieces.Count == 1, "Housing: entfernt mit allem, was darauf steht");
        Expect(Hears(await Do(a, 245, 1), "wait") && One(await Do(a, 115, 0, "!blueprint save 2"), 357) is [_, 2L, long],
            "Housing: slot cooldown does not block a different slot");
        Expect(One(await Do(a, 115, 0, "!blueprint name 1 River Hall"), 502) is [_, 1L, "River Hall"]
            && One(await Do(a, 115, 0, "!blueprint"), 21) is [_, LuaTable own, ..]
            && Sub(own, "plans_info").Array is [LuaTable firstSlot, _, _, _, _] && firstSlot["name"] is "River Hall",
            "Housing: blueprint names and all slots refresh");
        await Do(a, 475, 1, 63, 0);
        await Until(b);
        var loaded = await Do(a, 555, 1);
        var restored = homes.Of("Hausherr")!;
        Expect(One(loaded, 136) is [_, 1L, 0L] && One(loaded, 586) is [_, _, LuaTable view]
            && Sub(view, "decorations")["water_num"] is 2L && restored.Pond[0] == long.MinValue && restored.Pond[1] == 1
            && restored.Plans[(0, 1)].Pieces.All(p => restored.Pieces[p.Uid] == p)
            && restored.Pieces.Count == 5 && restored.Placed(plain) == (2, 1)
            && One(await Until(b), 586) is [_, _, LuaTable observed] && Sub(observed, "decorations")["num"] is 5L,
            "Housing: blueprint restores transforms, children, models and water for visitors");
        Expect(Hears(await Do(a, 115, 0, "!blueprint load 2"), "wait"), "Housing: blueprint loads share a cooldown");
        await Do(a, 64, 1, 1L, true);
        var kit = new LuaTable(
            new LuaTable().Set("tid", 1).Set("uid", 1).Set("parent", 0).Set("pos", Vector(0, 0, 0)).Set("ori", Vector(0, 0, 0)).Set("scale", 1).Set("wall", false),
            new LuaTable().Set("tid", plain).Set("uid", 2).Set("parent", 1).Set("pos", Vector(10, 0, 0)).Set("ori", Vector(0, 0, 0)).Set("scale", 1).Set("wall", false));
        Expect(One(await Do(a, 124, 1, 1, 1, kit, "Ecke"), 104) is [_, 1L, 1L, 1L, long, _, _, "Ecke"] && One(await Do(a, 124, 1, 1, 11, kit, "Ecke"), 104) is null, "Housing: Vorlage gespeichert, nur auf vorhandenen Plätzen");
        Expect(One(await Do(a, 194, 1, Vector(50, 50, 0), Vector(0, 0, 0), 1.0, false, 0L, kit), 174) is [_, LuaTable { Array.Count: 1 }, LuaTable root] && root["tid"] is 1L && homes.Of("Hausherr")!.Pieces.Count == 3, "Housing: Vorlage aufgestellt");
        await Do(a, 563, false);
        await Do(b, Button("PlayerTransport", Planet, 0));
        await b.Send(World.ClientEnter, new byte[21]);
        await Until(b);
        Expect(Hears(await Do(b, Button("PlayerTransport", Planet, Island)), "closed"), "Housing: geschlossen für Besucher");

        // ---- part 3: growing and making
        await Say(d, Button("PlayerTransport", Planet, Island));
        await Arrive(d);
        // The fields are too far away to walk there in a test.
        Expect(One(await Do(a, 414, 1, 1), 179) is null, "Housing: zum Anpflanzen muss man am Feld stehen");
        homes.Change(id, h => h with { Soils = h.Soils.SetItem(1, new(1, 0, 5_000, 0, 0)) });
        // An administrator may take large steps, so this one has the garden.
        long garden = homes.Buy("Verwalterin", 0, "Verwalterin", Planet, 4, "Garten")!.Id;
        await Say(d, Button("PlayerTransport", Planet, 4));
        await Arrive(d);
        await Step(d, HomeRules.OnIsland(4, 300, up: 60));
        homes.Change(garden, h => h with { Objects = h.Objects.SetItem(plain, 1).SetItem(HomeRules.Water, 500) });
        // Seven full words plus 51 cells in the eighth word.
        homes.Change(garden, h => h with { Pond = [.. Enumerable.Repeat(-1L, 7), (1L << 51) - 1, .. Enumerable.Repeat(0L, 8)],
            Objects = h.Objects.SetItem(HomeRules.Water, 501) });
        Expect(One(await Do(d, 475, 1, 499, 1), 162) is [_, 499L, 1L] && One(await Do(d, 475, 1, 500, 1), 162) is null
            && homes.Of("Verwalterin")!.PondCells == 500, "Housing: water cap even with surplus stock");
        await Do(d, Button("PlayerClearDecorations"));
        Expect(homes.Of("Verwalterin")!.PondCells == 0, "Housing: pond cleared");
        await Do(d, Put(plain, 100));
        await Do(d, 475, 1, 1023, 1);
        Expect(One(await Do(d, 245, 5), 357) is [_, 5L, long], "Housing: blueprint slot five");
        await Do(d, Button("PlayerClearDecorations"));
        homes.Change(garden, h => h with { Objects = h.Objects.Remove(plain).Remove(HomeRules.Water) });
        Expect(One(await Do(d, 115, 0, "!blueprint load 5"), 136) is [_, 5L, 0L]
            && homes.Of("Verwalterin") is { PondCells: 0 } partialHome && partialHome.Placed(plain) == (0, 1),
            "Housing: blueprint uses permitted models and drops unaffordable water");
        Expect(One(await Do(d, 194, 1, Vector(50, 50, 0), Vector(0, 0, 0), 1.0, false, 0L, kit), 174) is null
            && homes.Of("Verwalterin")!.Pieces.Count == 1, "Housing: prefab rejected as a unit without stock");
        var field = HomeRules.OnIsland(4, -2523, 5572, -205);
        Expect(One(await Do(d, Claim(1)), 744) is null && One(await Do(d, Claim(4294967297)), 744) is null, "Housing: keine Belohnung vor Erfüllung oder mit ungültigem Index");
        await Do(d, 97, new LuaTable().Set("x", field.X).Set("y", field.Y).Set("z", field.Z));
        homes.Change(garden, h => h with { Essences = h.Essences.SetItem(6, 1) });
        Expect(One(await Do(d, 414, 1, 1 + (1L << 32), 6), 179) is null && One(await Do(d, 414, 1, 1, 6 + (1L << 32)), 179) is null
            && homes.Of("Verwalterin") is { Soils.Count: 0 } untouched && untouched.Essences.GetValueOrDefault(6) == 1, "Housing: ungültige Saat und Essenz verbrauchen nichts");
        Expect(One(await Do(d, 414, 1, 1, 6), 179) is [_, 1L, LuaTable grows] && grows["seed_id"] is 1L && grows["essence_id"] is 6L && homes.Of("Verwalterin")!.Essences.GetValueOrDefault(6) == 0, "Housing: angepflanzt mit Essenz");
        Expect(One(await Do(d, 414, 1, 1), 179) is null && One(await Do(d, 414, 2, 4), 179) is null, "Housing: nur auf leerem Feld und mit passender Saat");
        await Do(d, 115, 0, "!home grow");
        Expect(One(await Do(d, 99, 1, Planet, 3), 103) is null
            && One(await Do(d, Button("PlayerWaterSoil", Planet + 1, 4, 1)), 103) is null
            && homes.Of("Verwalterin")!.Soils[1].Watered == 0, "Housing: veraltetes Gießfenster ändert kein Feld auf der aktuellen Insel");
        Expect(One(await Do(d, Button("PlayerWaterSoil", Planet, 4, 1)), 103) is [_, 1L, 1L, long]
            && homes.Of("Verwalterin")!.Has(1) > 0, "Housing: über das Gießfenster gegossen, der Helfer bekommt etwas");
        Expect(Hears(await Do(d, 99, 1, Planet, 4), "water"), "Housing: gleich noch einmal braucht es kein Wasser");
        long earlier = homes.Of("Verwalterin")!.Has(1);
        Expect(One(await Do(d, 86, 1), 376) is not null && homes.Of("Verwalterin") is { } reaped && reaped.Has(1) > earlier && !reaped.Soils.ContainsKey(1), "Housing: geerntet");
        Expect(One(await Do(d, 414, 1, 1), 744) is [_, _, LuaTable tasks, ..]
            && Sub(tasks, "\0\0HomeSystem.QuestIDs").Array is [1L, 10L, 13L]
            && Sub(tasks, "\0\0HomeSystem.QuestProgress").Array is [2L, 1L, 0L], "Housing: drei Aufgaben, nur erfolgreiche Aktionen zählen");
        Expect(One(await Do(d, Claim(1)), 744) is [_, _, LuaTable rewards, ..]
            && Sub(rewards, "\0\0HomeSystem.QuestFinished").Array is [true, false, false]
            && One(await Do(d, Claim(1)), 744) is null, "Housing: Belohnung genau einmal");
        homes.Change(id, h => h with { Level = 3, Resources = Enumerable.Range(1, 12).ToImmutableSortedDictionary(i => i, _ => 400L) });
        Expect(One(await Do(a, 432, 4), 464) is [_, 4L, 2L, LuaTable { Array.Count: 12 }] && homes.Of("Hausherr") is { } built && built.Facility(4) == 2 && built.Has(1) == 400 - HomeRules.Data.Facilities[4][2].Cost[0], "Housing: Werkstatt ausgebaut");
        Expect(Hears(await Do(a, 432, 4), "level 5") && Hears(await Do(a, 106), "need"), "Housing: Ausbau hat Bedingungen");
        homes.Change(id, h => h with { Resources = Enumerable.Range(1, 12).ToImmutableSortedDictionary(i => i, _ => 400L) });
        Expect(One(await Do(a, 259), 696) is [_, 2L], "Housing: Baugrund erweitert");
        var (recipeId, recipe) = HomeRules.Data.Recipes.First(r => r.Value is { Count: > 0, Chant: > 0, Activity: 0, Money: > 0 and < 20_000, Items.Length: 0, Materials.Length: 0 } v && v.Need.All(n => n <= 1) && v.Resources.All(n => n <= 100) && v.Object != plain);
        Expect(One(await Do(a, 220, recipeId), 600) is not null && Hears(await Do(a, 220, recipeId), "learned"), "Housing: erst lernen, dann herstellen");
        homes.Change(id, h => h with { Recipes = h.Recipes.Add(recipeId) });
        long madeBefore = homes.Of("Hausherr")!.Objects.GetValueOrDefault(recipe.Object);
        Expect(One(await Do(a, 220, recipeId + (1L << 32)), 600) is not null && homes.Of("Hausherr")!.Objects.GetValueOrDefault(recipe.Object) == madeBefore, "Housing: übergroße Rezeptnummer stellt nichts her");
        var started = await Do(a, 220, recipeId);
        Expect(One(started, 519) is [_, 8L, long startId, long duration, _, false, false, false] && startId == recipeId && duration == recipe.Chant, "Housing: furniture progress starts with recipe and duration");
        List<object?[]> made = [];
        for (int i = 0; i < 100 && One(made, 544) is null; i++) { await Task.Delay(50, all); made.AddRange(await Until(a)); }
        Expect(One(made, 544) is [_, true, 8L, long endId, false] && endId == recipeId && One(made, 600) is null, "Housing: finish the same recipe without a failure event");
        Expect(One(made, 164) is [_, long thing, long count] && thing == recipe.Object && count == recipe.Count && homes.Of("Hausherr")!.Objects[recipe.Object] == recipe.Count, "Housing: Möbelstück hergestellt");
        homes.Change(garden, h => h with { Recipes = h.Recipes.Add(recipeId), Resources = Enumerable.Range(1, 12).ToImmutableSortedDictionary(i => i, _ => 400L) });
        await Do(d, 115, 0, "!money 300000");
        var crafted = await Do(d, 220, recipeId);
        var craftProgress = One(crafted, 744) ?? await Get(d, 744);
        Expect(craftProgress is [_, _, LuaTable updated, ..] && Sub(updated, "\0\0HomeSystem.QuestProgress").Array[2] is long madeCount
            && madeCount == Math.Min(recipe.Count, HomeRules.Data.Tasks[13].Target), "Housing: Herstellung zählt für die Residence-Aufgabe");
        Expect(One(await Do(d, Summary()), 744) is [_, _, LuaTable reopenedTasks, true, null]
            && Sub(reopenedTasks, "\0\0HomeSystem.QuestProgress").Array is [2L, 1L, long produced]
            && produced == Math.Min(recipe.Count, HomeRules.Data.Tasks[13].Target)
            && Sub(reopenedTasks, "\0\0HomeSystem.QuestFinished").Array is [true, false, false],
            "Housing: reopening shows saved progress and claims without changing counters");
        await Do(d, 115, 0, "!home grow");
        Expect(One(await Do(d, 86, 1), 744) is [_, _, LuaTable harvest, true, null]
            && Sub(harvest, "\0\0HomeSystem.QuestProgress").Array[1] is 2L, "Housing: second harvest completes slot two");
        int batches = (HomeRules.Data.Tasks[13].Target + recipe.Count - 1) / recipe.Count;
        for (int batch = 1; batch < batches; batch++)
        {
            var result = await Do(d, 220, recipeId);
            if (One(result, 744) is null) await Get(d, 744).WaitAsync(TimeSpan.FromSeconds(10), all);
        }
        Expect(One(await Do(d, Claim(2)), 744) is not null && One(await Do(d, Claim(3)), 744) is [_, _, LuaTable complete, true, null]
            && Sub(complete, "\0\0HomeSystem.QuestFinished").Array is [true, true, true]
            && One(await Do(d, Claim(2)), 744) is null && One(await Do(d, Claim(3)), 744) is null,
            "Housing: all daily rewards once");
        var lesson = HomeRules.Data.Lessons.First(l => l.Value is { Kind: 1, Home: <= 3 } && l.Value.Recipes.Any(r => HomeRules.Data.Recipes.ContainsKey(r) && r != recipeId));
        foreach (var need in lesson.Value.Items) await Do(d, 115, 0, $"!item {need[0]} {need[1]} Hausherr");
        await Until(a);
        int knownBefore = homes.Of("Hausherr")!.Recipes.Count;
        Expect(One(await Do(a, 423, lesson.Key + (1L << 32)), 337) is null && homes.Of("Hausherr")!.Recipes.Count == knownBefore, "Housing: übergroße Lehrnummer lernt nichts");
        Expect(One(await Do(a, 423, lesson.Key), 337) is not null && Hears(await Do(a, 423, lesson.Key), "already"), "Housing: Rezept gelernt, nur einmal");
        await Do(a, 146);
        Expect(homes.Of("Hausherr") is { Stands: false, Objects.Count: > 2 } && homes.At(Planet, Island) is null, "Housing: zurückgegeben, der Besitz bleibt");
        Expect(homes.Buy("Besucher", pidB, "Besucher", Planet, Island, "Neu") is not null && homes.Buy("Hausherr", pidA, "Hausherr", Planet, Island, "Neu") is null && homes.Buy("Hausherr", pidA, "Hausherr", Planet, 5, "Neu") is not null, "Housing: der Platz gehört dem Nächsten");
        var before = homes.Of("Hausherr")!;

        stop.Cancel();
        await serve;
        await game.Closed(TimeSpan.FromSeconds(5));
        using var reopened = new Database(dir);
        var after = reopened.Home(before.Id)!;
        var saved = Quests.State.From(reopened.Load("Verwalterin").Single()[IStorage.QuestKey] as LuaTable, 1);
        Expect(saved.Residence[1] is { Count: 2, Claimed: true } && saved.Residence[10] is { Count: 2, Claimed: true }
            && saved.Residence[13].Claimed && saved.Residence[13].Count == HomeRules.Data.Tasks[13].Target && reopened.Home(garden)!.Objects[recipe.Object] == batches * recipe.Count,
            "Housing: Aufgaben, Abholung und hergestelltes Möbel bleiben gespeichert");
        Expect(after.Plans[(0, 1)].Name == "River Hall" && after.Plans[(0, 1)].Pond[0] == long.MinValue
            && reopened.Home(garden)!.Plans[(0, 5)].Pond[15] == long.MinValue, "Housing: pond high bits survive restart in blueprints");
        Expect(after.Pieces.Count == before.Pieces.Count && before.Pieces.All(p => after.Pieces[p.Key] == p.Value) && after.Pond.SequenceEqual(before.Pond) && after.Objects.SequenceEqual(before.Objects) && after.Resources.SequenceEqual(before.Resources)
            && after.Recipes.SetEquals(before.Recipes) && after.Plans.Count == before.Plans.Count && after.Plans[(0, 1)].Pieces.SequenceEqual(before.Plans[(0, 1)].Pieces) && after.Soils.SequenceEqual(before.Soils)
            && (after.Level, after.Land, after.Music, after.Public, after.Island, after.LastPiece) == (before.Level, before.Land, before.Music, before.Public, before.Island, before.LastPiece), "Housing: nach dem Neustart steht alles wieder da");
        Expect(reopened.HomeEntries().Count == 3 && new Homes(reopened).At(Planet, Island)?.Account == "Besucher", "Housing: alle Häuser nach dem Neustart");
    }
}
