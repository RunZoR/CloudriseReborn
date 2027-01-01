using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>Travelling, and two players on one map.</summary>
static partial class SelfTest
{
    static int There(int map) => Quests.On(map).Length + Quests.Enemies.GetValueOrDefault(map, []).Count(n => !n.Rival) + WorldBosses.Standing.Count(b => b.Map == map)
        - Content.InMausoleum.Keys.Count(k => k.Map == map); // those only come with their vision

    /// <summary>What the client asks about the sight of others, in the shapes a real one sent. The time sync after it shows that the connection goes on.</summary>
    static async Task SightRequests(Peer c)
    {
        (int Type, string Body)[] real =
        [
            (World.ClientFilter, "24851E000000000020000000010000000000"),
            (World.ClientAskPlaces, "000000000200000023A6010000000000329C010000000000"),
            (World.ClientAskMoves, "0200000067AB01000000000068AB010000000000")
        ];
        foreach (var (type, body) in real)
        {
            var p = Convert.FromHexString(body);
            Expect(World.IsSightRequest(type, p), $"Sight: request {type} is known");
            Expect(!World.IsSightRequest(type, p[..^1]) && !World.IsSightRequest(type, []) && !World.IsSightRequest(type, [.. p, 0]), $"Sight: request {type} of a wrong length is not");
            await c.Send(type, p);
        }
        Expect(!World.IsSightRequest(World.ClientAskMoves, [0xFF, 0xFF, 0xFF, 0xFF]) && !World.IsSightRequest(11, new byte[18]), "Sight: a false count and other frames are not");
    }

    /// <summary>Those with a golden shell: the posts to practise on and the bosses.</summary>
    static int Shells(int map) => Quests.On(map).Count(n => n.Dummy) + WorldBosses.Standing.Count(b => b.Map == map);

    /// <summary>Walks a step, travels by map and by chat command, then leaves and enters again.</summary>
    static async Task Travelling(Peer c, long pid)
    {
        async Task Load(int map, double x, string what, bool travels = true)
        {
            if (travels && Config.Now.RebuildFigure) { await c.Next(); Expect(c.LastType == World.SyncLeave, "auf Wunsch wird die eigene Figur neu gebaut"); }
            else if (travels) // the own actor stays, the client takes the others away itself
                Expect(Pickle.Unpack(await c.Next()) is [(long)World.SwitchScene, true, long to, LuaTable spot] && c.LastType == 0 && to == map && Convert.ToDouble(spot.Array[0]) == x, "Kartenwechsel angekündigt (92)");
            var m = Pickle.Unpack(await c.Next());
            Expect((long)m[0]! == 772 && (long)((LuaTable)m[2]!)["scene_tid"]! == map && Convert.ToDouble(((LuaTable)m[3]!).Array[0]) == x, what);
            await c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", 1).Set("y", 2).Set("z", 3))); // still from the old map
            await c.Send(3, new byte[21]);
            await c.Next();
            Expect(c.LastType == 7, "Eintritt auf Karte " + map);
            await c.Next();
            Expect(Id(await c.Next()) == 399 && Id(await c.Next()) == 494, "Tasche und Bank");
            int npcs = 0;
            byte[] f;
            var came = new HashSet<long>();
            while ((f = await c.Next()) is not null && c.LastType != 0) { npcs++; if (c.LastType == World.SyncEnter) came.Add(BinaryPrimitives.ReadInt64LittleEndian(f)); }
            // Of a person with several numbers only those a quest needs are there, at least one.
            var doubles = Quests.DoublesFor(new Quests.State(1), map, _ => false).Select(d => d.Npc).ToArray();
            int away = doubles.Count(n => !came.Contains(n.Uid)) + Quests.PropsFor(new(1), map).Count(p => !p.Needed); // and what is only there for a quest
            Expect(npcs == (There(map) - away) * 2 + Shells(map) && Id(f!) == 154, $"nur NPCs dieser Karte ({npcs} statt {(There(map) - away) * 2} und {Shells(map)} Goldkörpern)");
            Expect(doubles.GroupBy(n => n.Text("prop_base_name")).All(g => g.Any(n => came.Contains(n.Uid))) && (doubles.Length == 0 || doubles.Any(n => !came.Contains(n.Uid))), "niemand steht doppelt da, und niemand fehlt ganz");
            Expect(Id(await c.Next()) == 546, "Quests dieser Karte");
        }
        await c.Send(0xFF, Pickle.Pack(262, 14));
        await Load(6, 16193, "Reisepunkt auf der Karte");
        await c.Send(0xFF, Pickle.Pack(115, 1, "!start"));
        await Load(5, 2366, "Befehl !start");
        await c.Send(0xFF, Pickle.Pack(115, 1, "!karte 3"));
        await Load(3, Travel.Stations[Travel.Maps[3].Station].X, "Befehl !karte");
        Rule(r => r with { RebuildFigure = true });
        await c.Send(0xFF, Pickle.Pack(115, 1, "!start"));
        await Load(5, 2366, "Befehl !start");
        Rule(r => r with { RebuildFigure = false });
        await c.Send(0xFF, Pickle.Pack(115, 1, "!karte 3"));
        await Load(3, Travel.Stations[Travel.Maps[3].Station].X, "Befehl !karte");
        await c.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", -67000).Set("y", 73000).Set("z", 2369)));
        await c.Send(4, []);
        Expect(Id(await c.Next()) == 330, "Spielwelt verlassen");
        await c.Send(0xFF, Pickle.Pack(292));
        var saved = (LuaTable)((LuaTable)Pickle.Unpack(await c.Next())[2]!).Array[0]!;
        Expect(saved["server_place"] is null && saved["server_quests"] is null && saved["server_items"] is null, "Serverdaten bleiben auf dem Server");
        await c.Send(0xFF, Pickle.Pack(10, pid));
        await Load(3, -67000, "gespeicherte Position", false);

        var fallen = World.Health(pid, 0, false);
        async Task NoFallBeforeTimeSync(string what)
        {
            bool fell = false;
            await c.Send(World.ClientTimeSync, new byte[13]);
            while (true)
            {
                var frame = await c.Next();
                if (c.LastType == World.TimeSync) break;
                fell |= c.LastType == World.SyncUpdate && frame.AsSpan().SequenceEqual(fallen);
            }
            Expect(!fell, what);
        }
        await c.Send(World.ClientScript, Pickle.Pack(World.Unstuck, 6));
        await NoFallBeforeTimeSync("Festgesteckt akzeptiert keine Zielkarte vom Client");
        await c.Send(World.ClientScript, Pickle.Pack(World.Unstuck));
        Expect((await c.Next()).AsSpan().SequenceEqual(fallen) && c.LastType == World.SyncUpdate, "Festgesteckt versetzt die eigene Figur in den schwer verletzten Zustand");
        async Task<LuaTable> Panel()
        {
            var shown = Pickle.Unpack(await c.Next()) is [714L, "RevivePanel", "Open", LuaTable t] ? t : new();
            Expect(shown["tCampRevive"] is LuaTable away && away["bIsEnable"] is true, "Fenster zur Wiederbelebung geht auf (714)");
            return (LuaTable)shown["tSelfRevive"]!;
        }
        Task Click(object? kind) => c.Send(World.ClientScript, Pickle.Pack(467, "scripts/common/player.lua", "OnPlayerClickReviveButton", new LuaTable().Set("nReviveType", kind)));
        async Task Closed() => Expect(Pickle.Unpack(await c.Next()) is [714L, "RevivePanel", "Close"], "und wieder zu");
        // The client keeps its figure from map to map, so it has to hear after the entry that it is no longer dead
        async Task StandsUp()
        {
            while (await c.Next() is var f) if (c.LastType == World.SyncUpdate && f.AsSpan().SequenceEqual(World.Risen(pid))) break;
            Expect(true, "Revival: the own figure stands up after the way back");
        }
        async Task FallAgain() { await c.Send(World.ClientScript, Pickle.Pack(World.Unstuck)); Expect((await c.Next()).AsSpan().SequenceEqual(fallen), "wieder schwer verletzt"); }
        double station = Travel.Stations[Travel.Maps[3].Station].X;
        Expect((await Panel())["dwCD"] is 0L, "am Ort aufstehen geht beim ersten Mal sofort");
        await c.Send(World.ClientScript, Pickle.Pack(World.Unstuck));
        foreach (var wrong in (object?[])[2, 4, 13, 0, "1", null]) await Click(wrong);
        await NoFallBeforeTimeSync("eine zweite Anfrage und fremde Knöpfe bewirken nichts");
        await Click(1);
        Expect((await c.Next()).AsSpan().SequenceEqual(World.Risen(pid)) && c.LastType == World.SyncUpdate, "am Ort wiederbelebt, ohne Kartenwechsel");
        await Closed();
        await FallAgain();
        Expect((await Panel())["dwCD"] is > 170L and <= 180L, "danach ist der Knopf eine Weile gesperrt");
        await Click(1);
        await c.Send(World.ClientTimeSync, new byte[13]);
        while (true) { var f = await c.Next(); if (f.AsSpan().SequenceEqual(World.Risen(pid))) throw new Exception("zu früh am Ort wiederbelebt"); if (c.LastType == World.TimeSync) break; }
        await Click(3);
        await Closed();
        await Load(3, station, "am Reisepunkt der eigenen Karte wiederbelebt");
        await StandsUp();
        int patience = Game.LongestFall;
        Game.LongestFall = 300;
        await FallAgain();
        await Panel();
        await Closed();
        Game.LongestFall = patience;
        await Load(3, station, "wer nicht wählt, steht von selbst am Reisepunkt auf");
        await StandsUp();
    }

    /// <summary>A second account joins the first one, who stands on map 3.</summary>
    static async Task Together(Peer a, long pidA, IPEndPoint server, CancellationToken stop)
    {
        // What may come at any time: qi that comes back, the end of a buff, and what the programs of somebody's passives change
        static bool Aside(Peer p, byte[] f) => p.LastType == World.SyncUpdate || p.LastType == 0 && Id(f) is Buffs.End or 523 or 711;
        async Task<byte[]> FromA() { while (true) if (await a.Next() is var f && !Aside(a, f)) return f; }
        async Task<Peer> Login(TcpClient tcp, string account)
        {
            await tcp.ConnectAsync(server, stop);
            var p = new Peer(tcp.GetStream(), stop);
            await p.Start();
            await p.Send(0, [.. new byte[22], .. Pickle.Pack("ticket", 0, account, 1, 1, "2.1.19", "", 0, "x", "de")]);
            await p.Next(); await p.Next();
            return p;
        }
        static long Who(byte[] f) => BinaryPrimitives.ReadInt64LittleEndian(f);
        using var tcpB = new TcpClient();
        var b = await Login(tcpB, "tester2");
        async Task<byte[]> FromB() { while (true) if (await b.Next() is var f && !Aside(b, f)) return f; }
        Task Create(string name) => b.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", name).Set("prop_base_vocation", 3)));
        await Create("  tESTER ");
        Expect(Pickle.Unpack(await b.Next()) is [270L, 5391046069930669593L], "vergebener Name auf anderem Konto (270)");
        await Create("Prüfung");
        long test = (long)((LuaTable)Pickle.Unpack(await b.Next())[1]!)["pid"]!;
        await Create("Pru\u0308fung");
        Expect(Pickle.Unpack(await b.Next()) is [270L, 5391046069930669593L], "derselbe Umlaut in zwei Schreibweisen");
        await b.Send(0xFF, Pickle.Pack(166, test));
        Expect(((LuaTable)Pickle.Unpack(await b.Next())[2]!).Array.Count == 0, "nur eine Figur angelegt und gelöscht");
        await Create("Prüfung");
        Expect(Id(await b.Next()) == 628, "nach dem Löschen ist der Name frei");
        await Create("Zweite [x]");
        long pidB = (long)((LuaTable)Pickle.Unpack(await b.Next())[1]!)["pid"]!;
        Expect(pidB != pidA, "Kennungen sind über Konten hinweg eindeutig");
        await b.Send(0xFF, Pickle.Pack(10, pidB));
        await b.Next();
        await b.Send(3, new byte[21]);
        while (true) if (await b.Next() is var f && b.LastType == 0 && Id(f) == 546) break;
        await b.Send(0xFF, Pickle.Pack(115, 0, "!karte 3"));
        await FromB(); await FromB();
        await b.Send(3, new byte[21]);
        byte[] first = await FromB();
        int kind = b.LastType; byte[] second = await b.Next();
        Expect(Who(first) == pidB && second.Length == 8, $"zweiter Spieler tritt ein ({kind} {first.Length}, {b.LastType} {second.Length}, {(kind == 0 ? Id(first) : Who(first))})");
        Expect(Who(await FromB()) == pidA && b.LastType == 7 && Who(await FromB()) == pidA, "er sieht den ersten");
        Expect(Who(await FromA()) == pidB && a.LastType == 7 && Who(await FromA()) == pidB, "der erste sieht ihn");
        while (true) if (await b.Next() is var f && b.LastType == 0 && Id(f) == 546) break;

        Expect(Pickle.Unpack(await FromB()) is [567L, long whose, ..] && whose == pidA, "er erfährt vom Buff des ersten");
        while (!(await b.Next()).AsSpan().SequenceEqual(World.Pace(pidA, 1.3))) { }
        Expect(b.LastType == World.SyncUpdate, "und dass er ihn schneller macht");
        var (merchant, _) = Shops.On(3).First(m => m.Shop == 3);
        var origin = Travel.Command($"!npc {merchant.Tid}", 3)!; // where Trading left the first player
        async Task Step(int offset, double height = 0)
        {
            await Task.Delay(130, stop);
            await b.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", origin.X + offset).Set("y", origin.Y).Set("z", origin.Z + height)));
        }
        await Step(500);
        var move = await FromA();
        Expect(a.LastType == 14 && move.Length == 75 && Who(move) == pidB && BinaryPrimitives.ReadInt32LittleEndian(move.AsSpan(17)) == (int)origin.X + 500 && (move[9] & 15) == 0, "Bewegung kommt beim anderen an");
        // The client names whole tens as long as it stands on something
        double tens = Math.Round(origin.Z / 10) * 10 - origin.Z;
        async Task<(int Flags, long Z)> Walks(int offset, double height)
        {
            await Task.Delay(130, stop);
            await b.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", origin.X + offset).Set("y", origin.Y).Set("z", origin.Z + height)));
            var f = await FromA();
            return (BinaryPrimitives.ReadUInt16LittleEndian(f.AsSpan(67)), BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(47)));
        }
        Expect(await Walks(460, tens) is (2 | 4 | 8, var low) && low == (long)Math.Round(origin.Z / 10) * 10 - 5, "auf dem Boden sehen die anderen ihn laufen, in der Mitte der obersten Schicht");
        Expect(await Walks(500, tens + 3.5) is (0x20, _), "in der Luft nicht");
        var turn = new byte[200];
        BinaryPrimitives.WriteInt16LittleEndian(turn.AsSpan(25), 75);
        await b.Send(8, turn);
        await Step(500);
        var faced = await FromA();
        Expect(a.LastType == 14 && BinaryPrimitives.ReadInt16LittleEndian(faced.AsSpan(29)) == 75 && BinaryPrimitives.ReadInt64LittleEndian(faced.AsSpan(55)) == 75, "Blickrichtung beim Anhalten");
        BinaryPrimitives.WriteInt16LittleEndian(turn.AsSpan(25), -45);
        await b.Send(8, turn);
        await Step(500);
        Expect(BinaryPrimitives.ReadInt64LittleEndian((await FromA()).AsSpan(55)) == -45 && a.LastType == 14, "Drehen im Stand");
        // Back on the ground, only there does anybody walk ahead, and at rest again
        async Task<byte[]> Seen() { while (true) if (await FromA() is var f && a.LastType == 14) return f; }
        await Step(490, tens); await Seen();
        await Step(490, tens); await Seen();
        await Step(530, tens);
        var walks = await Seen();
        Expect(BinaryPrimitives.ReadUInt16LittleEndian(walks.AsSpan(67)) == (2 | 4 | 8), "on the ground and with a direction, without them the client shows no steps");
        var legs = await a.Next();
        while (a.LastType != World.SyncUpdate || Who(legs) != pidB) legs = await a.Next();
        // What a class has learned can make somebody a little faster
        double pace = legs[^1] / 100.0, stretch = BinaryPrimitives.ReadInt64LittleEndian(walks.AsSpan(31)) - BinaryPrimitives.ReadInt32LittleEndian(walks.AsSpan(17));
        Expect(pace is >= 1 and <= 1.27 && legs.AsSpan().SequenceEqual(World.Pace(pidB, pace)), $"its pace comes with the walk: {pace}");
        Expect(Math.Abs(stretch - 150 * pace) <= 1, $"a runner sets off at the usual speed and does not stop before the next report: {stretch}");
        // Out and back at a steady speed: hardly anything to tell.
        int told = 0;
        var began = System.Diagnostics.Stopwatch.StartNew();
        async Task Stand(double x) => await b.Send(0xFF, Pickle.Pack(97, new LuaTable().Set("x", origin.X + x).Set("y", origin.Y).Set("z", origin.Z + tens)));
        while (began.ElapsedMilliseconds is var passed && passed < 1600)
        {
            await Stand(530 + (passed < 800 ? passed : 1600 - passed) * 0.5);
            await Task.Delay(20, stop);
        }
        for (int i = 0; i < 10; i++) { await Stand(530); await Task.Delay(20, stop); }
        using (var enough = CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            enough.CancelAfter(5000);
            for (bool halt = false; !halt;)
            {
                var next = await FromA().WaitAsync(enough.Token);
                if (a.LastType != 14) continue;
                told++;
                halt = BinaryPrimitives.ReadInt64LittleEndian(next.AsSpan(31)) == BinaryPrimitives.ReadInt32LittleEndian(next.AsSpan(17));
            }
        }
        Console.WriteLine($"     {told} messages for 1.6 s of running");
        Expect(told is >= 3 and <= 10, $"a steady run needs few messages: {told}");
        await Step(560);
        while (BinaryPrimitives.ReadInt32LittleEndian((await FromA()).AsSpan(17)) != (int)(origin.X + 560)) { }
        await Step(560);
        while (true) if (await FromA() is var stands && a.LastType == 14) { Expect(BinaryPrimitives.ReadInt64LittleEndian(stands.AsSpan(31)) == (long)(origin.X + 560) && BinaryPrimitives.ReadUInt16LittleEndian(stands.AsSpan(67)) == 4, "und hält dort, wo er wirklich steht"); break; }
        var newcomer = Bag.From(null, 3);
        const string Look = "v:5;1:-1371,0;2:65543,255,16777215|196656,51,12618100,0;3:9;6:7";
        var styled = World.Enter(1, new LuaTable().Set("prop_sys_avatar_feature_face", Look), new Place(3, 0, 0, 0, 0), World.Outfit.From(newcomer));
        Expect(styled.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(Look)) >= 0, "Frisur aus mehreren Teilen kommt in der Welt an");
        var entered = World.Enter(1, new LuaTable(), new Place(3, 0, 0, 0, 0), World.Outfit.From(newcomer), newcomer);
        var shown = World.Enter(1, new LuaTable(), new Place(3, 0, 0, 0, 0), World.Outfit.From(newcomer));
        foreach (int gate in new[] { World.ClassDisplay, 975, 976, 977, 978, 979, 980, 981, 982, 1022 })
        {
            byte[] on = [(byte)gate, (byte)(gate >> 8 | 0x30), 1];
            Expect(entered.AsSpan().IndexOf(on) >= 0 && shown.AsSpan().IndexOf(on) < 0, $"Schalter {gate} für die eigene Figur an");
        }
        byte[] beaten = [.. new[] { 458, 459 }.SelectMany(list => { var one = new Props(); one.Add(list, new LuaTable()); return one.ToArray(); })];
        Expect(entered.AsSpan().IndexOf(beaten) >= 0 && shown.AsSpan().IndexOf(beaten) < 0, "die Listen der besiegten Bosse sind da, sonst bleiben die Balken der Bosse stehen (458, 459)");
        Expect(Combat.IsShared(1000012) && Combat.Knows(3, 1043012), "Doppelsprung für alle, Ausweichen je Klasse");
        var learned = Combat.Learned(3, false);
        Expect(learned[1000001] is not null && learned[1000003] is not null && learned[1000012] is not null && learned[1000060] is not null, "Sprint, Sitzen, Doppelsprung und langsames Fallen gelten als gelernt");
        Expect(learned[1000036] is not null && learned[1000040] is not null, "Sprung aus dem Stand und Landen auf dem Mount gelten als gelernt");
        var dodge = new byte[218];
        BinaryPrimitives.WriteInt32LittleEndian(dodge.AsSpan(150), 1043012);
        Expect(World.Cast.From(dodge) is { Skill: 1043012 }, "Ausweichen aus der kürzeren Meldung gelesen");
        var jump = new byte[233];
        BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(165), 1000011);
        await b.Send(9, jump);
        var skill = await FromA();
        Expect(a.LastType == 15 && Who(skill) == pidB && BinaryPrimitives.ReadInt32LittleEndian(skill.AsSpan(31)) == 1000011, "Sprungfähigkeit in Sichtweite");
        foreach (int height in new[] { 150, 0 })
        {
            await Step(500, height);
            var arc = await FromA();
            Expect(a.LastType == 14 && BinaryPrimitives.ReadInt64LittleEndian(arc.AsSpan(47)) == (long)origin.Z + height,
                "Sprunghöhe und Landung ohne Überschießen");
        }
        var end = new byte[165]; // only the header: the end of the jump, looking the other way
        BinaryPrimitives.WriteInt16LittleEndian(end.AsSpan(25), 30);
        await b.Send(World.ClientChargeEnd, end);
        await b.Send(World.ClientChargeEnd, end);
        var over = await FromA();
        Expect(a.LastType == World.MoveChargeEnd && over.Length == 31 && Who(over) == pidB && BinaryPrimitives.ReadInt16LittleEndian(over.AsSpan(29)) == 30, "Ende des Sprungs kommt beim anderen an");
        await Step(500);
        Expect((await FromA()).Length == 75 && a.LastType == 14, "das Ende kommt kein zweites Mal, der Spieler steht");
        var rests = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) await Step(500); // the client reports its place all the time
        var rest = await FromA();
        Expect(a.LastType == 14 && Math.Abs(BinaryPrimitives.ReadInt64LittleEndian(rest.AsSpan(47)) - (long)origin.Z) <= 5 && rests.ElapsedMilliseconds > 500, "der Landeplatz kommt nach dem Sprung noch einmal");

        // Whom a player has chosen: only what it can see
        async Task Chooses(long whom) { await b.Send(0xFF, Pickle.Pack(159, 1, whom)); await Task.Delay(100, stop); await Step(500); }
        async Task Aims(long whom, string what) { while (!((await a.Next()).AsSpan().SequenceEqual(World.Aim(pidB, whom)) && a.LastType == World.SyncUpdate)) { } Expect(true, what); }
        await Chooses(pidA);
        await Aims(pidA, "das Ziel eines Spielers kommt beim anderen an (185)");
        await Chooses(123456789L);
        await Aims(0, "ein erfundenes Ziel gilt als keines");
        await Chooses(pidB);
        await Aims(pidB, "auch sich selbst kann man wählen");

        await b.Send(0xFF, Pickle.Pack(115, 0, "Hallo", null));
        foreach (var from in new Func<Task<byte[]>>[] { FromA, FromB })
        {
            var line = Pickle.Unpack(await from());
            Expect((long)line[0]! == 378 && (string)line[3]! == "Hallo" && ((string)line[2]!).Contains($"pid=\"{pidB}\" name=\"Zweite\\032\\091x\\093\""), "Chatzeile kommt an");
        }
        await Step(11000);
        Expect(Who(await FromA()) == pidB && a.LastType == 14, "bei 110 Metern bleibt der andere sichtbar");
        await Step(36000);
        Expect(Who(await FromA()) == pidB && a.LastType == 9 && Who(await b.Next()) == pidA && b.LastType == 9, "nach mehreren Zellen sehen beide den anderen verschwinden");
        await Step(11000);
        await b.Send(9, jump); // must not reach the other player
        await b.Send(0xFF, Pickle.Pack(115, 0, "Nur hier"));
        await b.Send(0xFF, Pickle.Pack(115, 4, "Auf der Karte"));
        Expect(Pickle.Unpack(await FromA())[3] is "Auf der Karte" && Pickle.Unpack(await FromB())[3] is "Nur hier"
            && Pickle.Unpack(await FromB())[3] is "Auf der Karte", "außerhalb der Sichtweite kein Umgebungschat, Kartenchat bleibt");
        await b.Send(0xFF, Pickle.Pack(115, 1, "Leise", new LuaTable().Set("pid", pidA).Set("name", "Erste@Unknown")));
        Expect(Id(await FromA()) == 378 && Id(await FromB()) == 378, "Flüstern");
        await Step(10000);
        Expect(Who(await FromA()) == pidB && a.LastType == 7 && Who(await FromA()) == pidB && a.LastType == 8
            && Who(await b.Next()) == pidA && b.LastType == 7 && Who(await b.Next()) == pidA && b.LastType == 8, "bei 100 Metern sehen sie einander wieder");
        await Aims(pidB, "wer dazukommt, erfährt das Ziel");
        Expect(Pickle.Unpack(await b.Next()) is [567L, long owner, ..] && owner == pidA && (await b.Next()).AsSpan().SequenceEqual(World.Pace(pidA, 1.3)), "Buff und Tempo nach der Rückkehr");
        await Step(500);
        Expect(Who(await FromA()) == pidB && a.LastType == 14, "wieder nah beieinander");

        await Gesturing(a, b, pidA, pidB);
        await Grouped(a, b, pidA, pidB, Login);
        await Bartering(a, b, pidA, pidB);
        await b.Send(4, []);
        while (!(Who(await FromA()) == pidB && a.LastType == 9)) { }
        Expect(true, "Abgemeldeter Spieler verschwindet");

        using var tcpC = new TcpClient();
        var again = await Login(tcpC, "tester");
        await again.Send(0xFF, Pickle.Pack(10, pidA));
        Expect(Id(await again.Next()) == 772, "zweite Anmeldung desselben Charakters");
        Expect(await Farewell(a) == "error duplicate-login", "die erste Verbindung wird mit dem Grund getrennt");
    }
}
