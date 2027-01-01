using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>
/// Plays the client's side as read from its code. This shows that the server is consistent with
/// that reading; it does not prove that the reading matches the real client.
/// Each topic has its own file (SelfTest.Quests.cs ...). The steps share one connection and run in the order given here.
/// </summary>
static partial class SelfTest
{
    /// <summary>The parts do not touch each other and run at the same time. The name of one of them runs only this one.</summary>
    public static async Task<bool> Run(string part)
    {
        if (part.StartsWith("load-", StringComparison.Ordinal)) return await Apart(() => LoadRun(part));
        Config.Now = Config.Now with { Bosses = new() { Health = 0.05 }, Enemies = new() { Attack = false, Stroll = false }, Events = new() { Enabled = false }, SkillsByLevel = false }; // the fights should not take minutes
        Loot.Now = new() { Field = Loot.FieldRules.Off };
        if (part.Split(':')[0] == "rundgang") return await EveryDungeon(part); // these two take long and only run when asked for
        if (part.Split(':')[0] == "kaempfe") return await EveryFight(part);
        // The groups start together and block threads while they read their tables. With one thread per processor everything else then waited
        // for up to two seconds, although the computer had time: the pool only adds a thread now and then. This counts for the self-test alone.
        ThreadPool.GetMinThreads(out int workers, out int ports);
        ThreadPool.SetMinThreads(Math.Max(workers, 64), ports);
        var parts = new List<Task<bool>>();
        bool Wanted(string name) => part == name || part is not ("ereignisse" or "angeln" or "spiel" or "lektionen" or "schutz" or "post" or "auktion" or "gilden" or "schmiede" or "dungeons" or "housing" or "sterne" or "dinge" or "fenster" or "bosse" or "biografien" or "geschichten" or "hauptgeschichte" or "fortschritt" or "laterne" or "karten" or "taten" or "lager" or "sammlungen" or "begleiter" or "helfer" or "erkundung" or "sets" or "nachruecken" or "zauber");
        if (Wanted("spiel")) parts.Add(Apart(Playing));
        if (Wanted("schutz")) parts.Add(Apart(Protection));
        if (Wanted("post")) parts.Add(Apart(Post));
        if (Wanted("auktion")) parts.Add(Apart(Auction));
        if (Wanted("gilden")) parts.Add(Apart(GuildPart));
        if (Wanted("dungeons")) parts.Add(Apart(DungeonPart));
        if (Wanted("housing")) parts.Add(Apart(HousingPart));
        if (Wanted("schmiede")) parts.Add(Apart(Smithy));
        if (Wanted("sterne")) parts.Add(Apart(StarPart));
        if (Wanted("fortschritt")) parts.Add(Apart(ProgressPart));
        if (Wanted("geschichten")) parts.Add(Apart(StoryPart));
        if (Wanted("hauptgeschichte")) parts.Add(Apart(MainStoryPart));
        if (Wanted("biografien")) parts.Add(Apart(BiographyPart));
        if (Wanted("dinge")) parts.Add(Apart(ThingPart));
        if (Wanted("fenster")) parts.Add(Apart(WindowPart));
        if (Wanted("bosse")) parts.Add(Apart(HeartDemonPart));
        if (Wanted("laterne")) parts.Add(Apart(LanternPart));
        if (Wanted("karten")) parts.Add(Apart(TreasurePart));
        if (Wanted("angeln")) parts.Add(Apart(FishingPart));
        if (Wanted("lektionen")) parts.Add(Apart(LessonPart));
        if (Wanted("taten")) parts.Add(Apart(ActivityPart));
        if (Wanted("sammlungen")) parts.Add(Apart(CollectionPart));
        if (Wanted("begleiter")) parts.Add(Apart(PearlPart));
        if (Wanted("helfer")) parts.Add(Apart(AllyPart));
        if (Wanted("lager")) parts.Add(Apart(SharedBankPart));
        if (Wanted("erkundung")) parts.Add(Apart(ExplorationPart));
        if (Wanted("sets")) parts.Add(Apart(SetPart));
        if (Wanted("nachruecken")) parts.Add(Apart(RefillPart));
        if (Wanted("ereignisse")) parts.Add(Apart(EventPart));
        bool ok = (await Task.WhenAll(parts)).All(x => x);
        if (Wanted("zauber")) ok &= await Spells(); // hundreds of fights at once would slow the others down
        Console.WriteLine(ok ? "Selbsttest bestanden" : "Selbsttest FEHLGESCHLAGEN, siehe oben");
        return ok;
    }

    /// <summary>A part with settings of its own: what it changes in <see cref="Config"/>, <see cref="Loot"/> and the times of the game counts for its own servers only.</summary>
    static Task<bool> Apart(Func<Task<bool>> part) => Task.Run(() => { Group.Begin(); return part(); });

    static async Task<bool> Playing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cloudrise-selftest-" + Guid.NewGuid().ToString("N"));
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            CheckPickle();
            Expect(new[] { "127.0.0.1", "192.168.1.20", "10.0.0.5", "172.31.0.1" }.All(a => Program.IsPrivate(IPAddress.Parse(a)))
                && !new[] { "8.8.8.8", "172.32.0.1", "192.169.0.1", "2001:db8::1", "a00::1" }.Any(a => Program.IsPrivate(IPAddress.Parse(a))), "nur Adressen aus dem Heimnetz");
            var listener = new TcpListener(IPAddress.Loopback, 0);
            var game = new Game(dir);
            using var running = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            var serve = Program.Serve(listener, game, running.Token);
            using var tcp = new TcpClient();
            await tcp.ConnectAsync((IPEndPoint)listener.LocalEndpoint, stop.Token);
            var c = new Peer(tcp.GetStream(), stop.Token);
            await c.Start();

            var auth = new byte[22].Concat(Pickle.Pack("ticket", 0, "tester", 1, 1, "2.1.19", "", 0, new string('x', 3000), "de")).ToArray();
            await c.Send(0, auth);
            Expect((await c.Next()).AsSpan().SequenceEqual("ok"u8), "Anmeldung angenommen");
            Expect(Id(await c.Next()) == 414, "Nachricht 414 (verbunden)");
            await c.Ping();
            await c.Send(0xFF, Pickle.Pack(402));
            Expect(Id(await c.Next()) == 495, "Nachricht 495 (Serverliste)");
            Expect(c.Pings == 1, "Ping beantwortet");
            await c.Send(World.ClientScript, Pickle.Pack(World.Unstuck)); // ignored outside the world
            await c.Send(0xFF, Pickle.Pack(292));
            var list = Pickle.Unpack(await c.Next());
            Expect((long)list[0]! == 228 && ((LuaTable)list[2]!).Array.Count == 0, "leere Charakterliste");
            await c.Send(0xFF, Pickle.Pack(304, new LuaTable().Set("prop_base_name", "Tester").Set("prop_base_vocation", 1).Set("blob", new string('y', 9000))));
            Expect(Id(await c.Next()) == 628, "Charakter erstellt");
            await c.Ping();
            await c.Send(0xFF, Pickle.Pack(292));
            list = Pickle.Unpack(await c.Next());
            var actor = (LuaTable)((LuaTable)list[2]!).Array[0]!;
            Expect((string)actor["prop_base_name"]! == "Tester" && ((string)actor["blob"]!).Length == 9000, "Charakter in der Liste, großes Paket geteilt");
            Expect(c.Pings == 2, "zweiter Ping beantwortet");
            await c.Send(0xFF, Pickle.Pack(10, actor["pid"]));
            var load = Pickle.Unpack(await c.Next());
            Expect((long)load[0]! == 772 && Equals(load[1], actor["pid"]) && (long)load[4]! == 4706187382722034291, "Karte laden (772)");
            await c.Send(3, new byte[21]);
            var enter = await c.Next();
            Expect(c.LastType == 7 && BinaryPrimitives.ReadInt64LittleEndian(enter) == (long)actor["pid"]!, "Charakter betritt die Welt");
            Expect(BinaryPrimitives.ReadUInt16LittleEndian(enter.AsSpan(14)) == (1 | 9 << 12) && enter[16] == 6 && enter[23] == 0, "Name im Eigenschaftsblock");
            Expect((await c.Next()).Length == 8 && c.LastType == 8, "Eintritt abgeschlossen");
            Check();
            MapParts();
            Spots();
            Looting(dir);
            FieldLooting();
            Professions(dir);
            CombatRules();
            Attributes();
            await Programs(stop.Token);
            await Forms(stop.Token);
            await Hurrying(stop.Token);
            await Reckoning(stop.Token);
            // No loot by chance in the steps below, they do not expect new items. The group step sets its own.
            Loot.Now = new() { Listed = new(), Common = new(), Field = Loot.FieldRules.Off };
            await Quest(c);
            await Travelling(c, (long)actor["pid"]!);
            await Preferences(c, (long)actor["pid"]!);
            await Places(c);
            await Mausoleum(c);
            await Scripted(c);
            await Fighting(c, game.FightForTest);
            await EnemiesAndTalents(c, (long)actor["pid"]!);
            await Carrying(c);
            await Trading(c);
            await CoinTrading(c);
            await SightRequests(c);
            await c.Send(2, new byte[13]);
            byte[] sync;
            do { sync = await c.Next(); } while (c.LastType == World.SyncUpdate || c.LastType == 0 && Id(sync) == Buffs.End);
            Expect(sync.Length == 12 && c.LastType == World.TimeSync, "Zeitabgleich");
            await Working(c);
            await Together(c, (long)actor["pid"]!, (IPEndPoint)listener.LocalEndpoint, stop.Token);
            running.Cancel();
            await serve;
            await game.Closed(TimeSpan.FromSeconds(3));
            using (var reopened = new Database(dir))
            {
                Expect(OnlineTime.From(reopened.Load("tester").Single(t => Equals(t["pid"], actor["pid"]))[IStorage.OnlineKey] as LuaTable).Milliseconds is > 0 and < 600_000, "Online time: saved when the character signs in a second time");
                var saved = (LuaTable)reopened.Load("tester").Single(t => Equals(t["pid"], actor["pid"]))[IStorage.PreferenceKey]!;
                Expect(saved[(long)PlayerPreferences.Game] is LuaTable gameSettings && gameSettings["CameraSensX"] is 64L
                    && saved[(long)PlayerPreferences.HudSelected] is true && saved[(long)PlayerPreferences.Bars] is LuaTable,
                    "Einstellungen und Leiste stehen nach dem Neustart in SQLite");
            }
            await Crowd(dir, stop.Token);
            Console.WriteLine("Teil Spiel bestanden");
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Spiel FEHLGESCHLAGEN: " + e); return false; }
        finally { stop.Cancel(); if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch (IOException) { } } // the players' file may still be open
    }

    static long Id(byte[] p) => (long)Pickle.Unpack(p)[0]!;
    /// <summary>Waits for something that has to come. A busy computer may take long for it, so the limit is generous: it only costs time when a check fails.</summary>
    static async Task<bool> Comes(Func<bool> there, int ms = 20_000) { for (int i = 0; i < ms / 20 && !there(); i++) await Task.Delay(20); return there(); }

    /// <summary>A player closes the game. The server needs a moment to notice and to save, which takes longer on a busy computer.</summary>
    static async Task Closes(Game game, TcpClient client)
    {
        int there = game.SignedInForTest;
        client.Dispose();
        if (!await Comes(() => game.SignedInForTest < there)) throw new Exception("the server never noticed that a player has left");
    }

    static readonly Lock Settings = new();
    /// <summary>Changes one setting. Each part has its own, but some of its steps run at the same time, so nobody puts back more than he has changed.</summary>
    static void Rule(Func<Config, Config> change) { lock (Settings) Config.Now = change(Config.Now); }
    static void Expect(bool ok, string what) { Console.WriteLine((ok ? "ok   " : "FEHL ") + what); if (!ok) throw new Exception(what); }

    static void CheckPickle()
    {
        var v = new object?[] { 0, 127, -127, 128, 40000, -40000, 1L << 40, 1.5, "äß", true, false, null, new LuaTable(1, "x").Set("k", new LuaTable()) };
        Expect(Pickle.Pack(Pickle.Unpack(Pickle.Pack(v))).AsSpan().SequenceEqual(Pickle.Pack(v)), "Werte hin und zurück");
    }
}
