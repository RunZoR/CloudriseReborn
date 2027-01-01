using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// What skills put on the ground and whom they call, the golden shell of the bosses, ways around a wall and room between people. The programs are our own, written for this
/// test and compiled like those in SelfTest.Programs.cs. The source stands above each.
/// </summary>
static partial class SelfTest
{
    //   function OnLaunchStart(process, skill, owner)
    //     process:CreateDummy(900501, owner:GetPositionByPolarCoordinates(0, 200), { strength = 4 })
    //     process:LaunchEffect(900111, skill:GetSkillTarget(), nil, nil, nil, nil, nil, true)
    //     return false
    //   end
    const string PutsThing = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzExAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQOT25MYXVuY2hTdGFydAEAAAABAAEAAAAAAQAAAAUAAAADAA0TAAAAzABAAEFBAACM" +
        "gUABAcIAAEECAQCkgQACy0EAAMqBwYLkQIACzMBBAEEBAgCMQcIApIEAAcQBAAIDA4AA5EAABcMAAADmAAABJgCAAAoAAAAEDENyZWF0ZUR1bW15E5W9DQAAAAAABB5HZXRQb3NpdGlvbkJ5UG9sYXJDb29yZGluYXRlcxMAAAAAAAAAABPI" +
        "AAAAAAAAAAQJc3RyZW5ndGgTBAAAAAAAAAAEDUxhdW5jaEVmZmVjdBMPvA0AAAAAAAQPR2V0U2tpbGxUYXJnZXQAAAAAAAAAABMAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMA" +
        "AAADAAAABAAAAAQAAAAFAAAAAwAAAAhwcm9jZXNzAAAAABMAAAAGc2tpbGwAAAAAEwAAAAZvd25lcgAAAAATAAAAAAAAAAMAAAAFAAAAAQAAAAUAAAAAAAAAAQAAAAVfRU5W";

    //   function OnDummyStart(process, dummy, owner)
    //     owner:SetCombatCustomValue("thing", "strength", dummy:GetDummyCustomData().strength)
    //   end
    //   function OnDummyCollision(process, dummy, owner, inside)
    //     for _, who in pairs(inside) do
    //       if who:GetUID() == owner:GetUID() and not who:HasBuff(1090001) then
    //         process:AddBuff(1090001, who, nil, nil, 1, nil, nil, nil, { points = owner:GetCombatCustomValue("thing", "strength") - 1 })
    //       end
    //     end
    //   end
    const string AThing = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvZHVtbXkvOTAwNTAxAAAAAAAAAAAAAQIFAAAALAAAAAgAAIAsQAAACACAgCYAgAACAAAABA1PbkR1bW15U3RhcnQEEU9uRHVtbXlDb2xsaXNpb24BAAAAAQACAAAA" +
        "AAEAAAADAAAAAwAJCAAAAMwAQAFBQQAAgYEAAMzBwADkgQABx4HAA+RAgAImAIAABAAAAAQVU2V0Q29tYmF0Q3VzdG9tVmFsdWUEBnRoaW5nBAlzdHJlbmd0aAQTR2V0RHVtbXlDdXN0b21EYXRhAAAAAAAAAAAIAAAAAgAAAAIAAAACAAAA" +
        "AgAAAAIAAAACAAAAAgAAAAMAAAADAAAACHByb2Nlc3MAAAAACAAAAAZkdW1teQAAAAAIAAAABm93bmVyAAAAAAgAAAAAAAAAAAQAAAAKAAAABAAYIAAAAAYBQABAAYABJAEBAR4ABoBMQkAEZIIAAYxCQAGkggABH4CCBB6ABIBMgkAEwcIA" +
        "AGSCgAFiQgAAHkADgEwCQQDBwgAAAAMABEQDgADBQwEABAQAActEAAAMxUEBgQUCAMFFAgAkhQACDkVBCsoEBYNkQoAFKYEAAKoB+X8mAIAACgAAAAQGcGFpcnMEB0dldFVJRAQISGFzQnVmZhPRoRAAAAAAAAQIQWRkQnVmZhMBAAAAAAAA" +
        "AAQHcG9pbnRzBBVHZXRDb21iYXRDdXN0b21WYWx1ZQQGdGhpbmcECXN0cmVuZ3RoAQAAAAAAAAAAACAAAAAFAAAABQAAAAUAAAAFAAAABgAAAAYAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAHAAAABwAAAAcAAAAH" +
        "AAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAABwAAAAUAAAAFAAAACgAAAAkAAAAIcHJvY2VzcwAAAAAgAAAABmR1bW15AAAAACAAAAAGb3duZXIAAAAAIAAAAAdpbnNpZGUAAAAAIAAAABAoZm9yIGdlbmVyYXRvcikD" +
        "AAAAHwAAAAwoZm9yIHN0YXRlKQMAAAAfAAAADihmb3IgY29udHJvbCkDAAAAHwAAAAJfBAAAAB0AAAAEd2hvBAAAAB0AAAABAAAABV9FTlYFAAAAAwAAAAEAAAAKAAAABAAAAAoAAAAAAAAAAQAAAAVfRU5W";

    //   function OnBuffStart(process, buff, owner, master)
    //     owner:SetPropertyValue(768, buff:GetCustomData().points)
    //   end
    const string ThingBuff = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvYnVmZi8xMDkwMDAxAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQMT25CdWZmU3RhcnQBAAAAAQABAAAAAAEAAAADAAAABAAJBwAAAAwBQAGBQQAAzIHA" +
        "AOSBAAHHwcADJEEAAiYAgAAEAAAABBFTZXRQcm9wZXJ0eVZhbHVlEwADAAAAAAAABA5HZXRDdXN0b21EYXRhBAdwb2ludHMAAAAAAAAAAAcAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAADAAAABAAAAAhwcm9jZXNzAAAAAAcAAAAFYnVm" +
        "ZgAAAAAHAAAABm93bmVyAAAAAAcAAAAHbWFzdGVyAAAAAAcAAAAAAAAAAwAAAAMAAAABAAAAAwAAAAAAAAABAAAABV9FTlY=";

    static async Task<bool> ThingPart()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            await GreenHearts(stop.Token);
            Ways();
            RoomForAll();
            await AroundTheWall(stop.Token);
            await Hearts(stop.Token);
            await Things(stop.Token);
            await Beasts(stop.Token);
            await Listening(stop.Token);
            await Laws(stop.Token);
            Wardrobe();
            StoryChapters();
            Pauses();
            await GoldenShell(stop.Token);
            if (Library.Open() is { } library) await CalledSword(library, stop.Token);
            await Grown(stop.Token);
            await EnemyPrograms(stop.Token);
            await ControlPart(stop.Token);
            await PlacesPart(stop.Token);
            await Patrols(stop.Token);
            return true;
        }
        catch (Exception e) { Console.WriteLine("Teil Dinge FEHLGESCHLAGEN: " + e); return false; }
    }

    static async Task Things(CancellationToken stop)
    {
        Expect(Pickle.Unpack(Pickle.Pack(5, new Float4(1, -2.5, 3, 90)))[1] is Float4 { X: 1, Y: -2.5, Z: 3, W: 90 }, "Dinge: ein Ort, wie ihn die Programme des Clients kennen");

        const long pid = 78, mate = 79;
        var at = new Place(5, 0, 0, 0, 0);
        var (sent, frames) = (new List<object?[]>(), new List<(int Type, byte[] Frame)>());
        var purse = new Resources(3, false);
        var fight = new Fight((_, _, type, frame) => { lock (sent) frames.Add((type, frame)); }, (_, _, m) => { lock (sent) sent.Add(m); }, (_, _) => { }, id => id is pid or mate ? at : null, (_, _, _) => { },
            _ => Stats.Bare, id => id == pid ? purse : null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]);
        var enemy = fight.Add(new Quests.Npc(615, 900078, 1000, 0, 0, 0, [], Levels.Last), 5);
        enemy.Hp = 1e9;
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table Set(params (long Number, object? Value)[] all) { var t = new Lua.Table(); foreach (var (n, value) in all) t[n] = value; return t; }
        static long[] One(long id) => [id];
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", 900311) => Row(("launch_time", 20L), ("cast_distance", 2000L), ("ie_id", Lua.Table.Of(900111L))),
            // Its table puts a thing half a metre before the target, turned to it, and calls the cauldron 1.5 m to the left of the player
            ("effect", 900111) => Row(("effect_type", 4L), ("IFF", 1L), ("range_type", 1L), ("ratio1", 1.0), ("resource", 1L),
                ("addition_result1", 6L), ("addition_params1", Set((1, 900502L), (2, 50L), (4, "目标到自己"), (5, "面对目标"))),
                ("addition_result2", 7L), ("addition_params2", Set((1, 5810L), (3, 150L), (4, "相对自己"), (5, "同自己")))),
            ("dummy", 900501) => Row(("life_time", 900L), ("collision_param1", 500L), ("collision_interval", 100L), ("run_script_on_client", true)),
            ("dummy", 900502) => Row(("life_time", 300L), ("run_script_on_client", true), ("speed", 100L), ("motion_type", 0L)),
            ("buff", 1090001) => Row(("duration", 5000L), ("max_stack", 1L)),
            // Calls an animal beside the player that leaps at the target, such as the golden bird of the Summoner (dummy with skill 1054005)
            ("skill", 900313) => Row(("launch_time", 20L), ("cast_distance", 2000L), ("ie_id", Lua.Table.Of(900113L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900113) => Row(("IFF", 1L), ("range_type", 1L), ("addition_result1", 6L), ("addition_params1", Set((1, 900503L), (3, 100L), (4, "相对自己"), (5, "面对目标")))),
            // A blow that is seen through moves nobody, so this one is certain (forced_state 1)
            ("dummy", 900503) => Row(("life_time", 900L), ("run_script_on_client", true), ("invoke_skill", 900314L)),
            ("skill", 900314) => Row(("launch_time", 20L), ("cast_distance", 3000L), ("ie_id", Lua.Table.Of(900114L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900114) => Row(("IFF", 1L), ("forced_state", 1L), ("target_require", 2L), ("target_relation", 1L), ("range_type", 1L), ("addition_result1", 4L), ("addition_params1", Set((1, 50L), (3, "目标到自己"), (4, "面对目标"), (5, 0.08), (7, 1L)))),
            _ => null,
        };
        var mine = new Dictionary<string, string> { ["combat/skill/900311"] = PutsThing, ["combat/dummy/900501"] = AThing, ["combat/buff/1090001"] = ThingBuff };
        Expect(fight.UsePrograms(true, new Library(name => mine.TryGetValue(name, out var code) ? Convert.FromBase64String(code) : null, RowOf)), "Dinge: eigene Programme");
        var body = new byte[45];
        BinaryPrimitives.WriteInt32LittleEndian(body, 900311);
        async Task<bool> Until(Func<bool> done, int ms = 3000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        byte[][] Came(int tid) { lock (sent) return [.. frames.Where(f => f.Type == World.SyncEnter && BinaryPrimitives.ReadInt32LittleEndian(f.Frame.AsSpan(10)) == tid).Select(f => f.Frame)]; }
        bool Left(long uid) { lock (sent) return frames.Any(f => f.Type == World.SyncLeave && f.Frame.SequenceEqual(World.Leave(One(uid)))); }
        fight.Cast(pid, at, new World.Cast(900311, enemy.Npc.Uid, body));
        Expect(await Until(() => Came(900501).Length > 0 && Came(900502).Length > 0 && Came(5810).Length > 0), "Dinge: das Programm legt eins hin, die Tabelle der Wirkung ein zweites und ruft den Kessel");
        var (thing, second, pot) = (Came(900501)[0], Came(900502)[0], Came(5810)[0]);
        Expect(thing[8] == 4 && second[8] == 4 && pot[8] == 2, "Dinge: als Dinge am Boden, der Kessel als NPC");
        long lies = BinaryPrimitives.ReadInt64LittleEndian(thing), flies = BinaryPrimitives.ReadInt64LittleEndian(second), stands = BinaryPrimitives.ReadInt64LittleEndian(pot);
        bool Told(Func<object?[], bool> what) { lock (sent) return sent.Any(what); }
        Expect(Told(m => m is [151L, 900111L, ..]), "Dinge: die Clients hören von der Wirkung (151), sonst zeigen sie ihr Bild nicht");
        bool Given(long who, long buff) => Told(m => Equals(m[0], Buffs.Begin) && Convert.ToInt64(m[1]) == who && Convert.ToInt64(m[10]) == buff);
        // The second one starts 50 before the enemy, looks at it and flies there
        byte[]? flight;
        Expect(await Until(() => { lock (sent) return frames.Any(f => f.Type == World.MoveToPosition && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == flies); }), "Dinge: es fliegt los");
        lock (sent) flight = frames.First(f => f.Type == World.MoveToPosition && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == flies).Frame;
        Expect(BinaryPrimitives.ReadInt32LittleEndian(flight.AsSpan(17)) == 950, $"Dinge: von da, wo die Tabelle es hinstellt ({BinaryPrimitives.ReadInt32LittleEndian(flight.AsSpan(17))})");
        Expect(await Until(() => Given(pid, 1090001)) && await Until(() => purse.Points == 3), $"Dinge: wer darin steht, bekommt den Buff. Was die Fähigkeit dem Ding mitgibt, kommt bis zum Programm des Buffs ({purse.Points})");
        Expect(await Until(() => Left(lies) && Left(flies)) && !Left(stands), "Dinge: nach ihrer Zeit verschwinden sie, der Kessel bleibt");
        Expect(!fight.Take(pid, 12345) && fight.Take(mate, stands) && !Given(mate, 1041023), "Dinge: wer nicht zur Gruppe gehört, bekommt nichts aus dem Kessel");
        Expect(fight.Take(pid, stands) && Given(pid, 1041023), "Dinge: ein Klick auf den Kessel gibt die Pille");
        // An animal leaps at the enemy, and its master stays where he is
        bool Moves(long who) { lock (sent) return frames.Any(f => f.Type == World.MoveToPosition && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == who); }
        lock (sent) frames.Clear();
        BinaryPrimitives.WriteInt32LittleEndian(body, 900313);
        for (int i = 0; i < 3 && Came(900503).Length == 0; i++) { fight.Cast(pid, at, new World.Cast(900313, enemy.Npc.Uid, body)); await Until(() => Came(900503).Length > 0, 1000); } // the skill before may still be going on
        // Any of them: a second try can end the skill of the first one
        bool leaps = await Until(() => Came(900503).Any(f => Moves(BinaryPrimitives.ReadInt64LittleEndian(f))));
        Expect(leaps && !Moves(pid), $"Dinge: ein gerufenes Tier springt zum Gegner, und sein Herr bleibt, wo er ist ({Came(900503).Length} gerufen, gesprungen: {leaps}, der Herr: {Moves(pid)})");
        fight.Abandon(pid);
        Expect(Left(stands) && !fight.Take(pid, stands), "Dinge: verlässt der Spieler die Karte, geht der Kessel mit");
        fight.UsePrograms(false);
    }

    /// <summary>With the programs of the client: the great skill of a class calls its sword when it meets a broken shell. Only the server knows, so the player's own client has to hear of it too.</summary>
    static async Task CalledSword(Library library, CancellationToken stop)
    {
        const long pid = 79, foe = 990_079;
        var at = new Place(5, 200, 0, 0, 180);
        foreach (var (vocation, calls, sword) in new[] { (3, 1043118, 1043119), (1, 1023025, 1023026) })
        {
            var begun = new System.Collections.Concurrent.ConcurrentQueue<(long Who, int Skill, long Began)>();
            var purse = new Resources(vocation, false); purse.Fill();
            var fight = new Fight((_, _, type, frame) => { if (type == World.MoveCombat) begun.Enqueue((BinaryPrimitives.ReadInt64LittleEndian(frame), BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(31)), BinaryPrimitives.ReadInt64LittleEndian(frame.AsSpan(9)))); },
                (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => purse, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { AimOf = _ => foe, ShellReturns = 20_000 };
            if (!fight.UsePrograms(true, library) || library.Row("skill", calls) is null) return;
            fight.Know(pid, new("x", vocation, 0, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            var enemy = fight.Add(new(615, foe, 0, 0, 0, 0, []) { Size = 1e6, Boss = true, Level = Levels.Last }, 5);
            using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            var running = fight.Run(end.Token);
            async Task<bool> Until(Func<bool> done, int ms) { for (int i = 0; i < ms / 20 && !done(); i++) await Task.Delay(20, stop); return done(); }
            void Cast() { var body = new byte[68]; BinaryPrimitives.WriteInt32LittleEndian(body, calls); BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), foe); fight.Cast(pid, at, new(calls, foe, body)); }
            Cast();
            bool early = await Until(() => begun.Any(b => b.Skill == sword), 2500);
            fight.DentForTest(enemy, 1e9);
            fight.Restore(pid); purse.Fill();
            Cast();
            bool comes = await Until(() => begun.Any(b => b == (pid, sword, b.Began)), 4000);
            Expect(!early && comes && begun.Count(b => b.Who == pid && b.Skill == sword) == 1 && begun.All(b => b.Who != pid || b.Skill != calls), $"Goldkörper: {calls} ruft bei einem zerbrochenen {sword}, und der Spieler sieht es selbst ({early}, {comes})");
            await end.CancelAsync();
            await running;
        }
    }

    /// <summary>The golden shell: every blow dents it. Broken, the boss falls, does nothing and gets up with a new one.</summary>
    static async Task GoldenShell(CancellationToken stop)
    {
        const long pid = 80;
        var at = new Place(5, 150, 0, 0, 180);
        long fell = 0; // when the boss fell
        var (sent, frames) = (new List<object?[]>(), new List<(long Uid, int Type, byte[] Frame)>());
        var fight = new Fight((_, who, type, frame) => { lock (sent) frames.Add((who, type, frame)); }, (_, _, m) => { if (m is [726L, _, 5L, ..]) fell = Environment.TickCount64; lock (sent) sent.Add(m); }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { },
            _ => Stats.Bare, _ => null, (_, type, frame) => { if (type == World.ScriptFrame) lock (sent) sent.Add(Pickle.Unpack(frame)); }, (_, _, _) => { }, _ => [pid]) { ShellReturns = 3000 };
        var boss = fight.Add(new(990020, 990020, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Level = Levels.Last }, 5);
        boss.Hp = boss.MaxHp;
        async Task<bool> Until(Func<bool> done, int ms = 3000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        bool Shows(byte[] shell) { lock (sent) return frames.Any(f => f.Uid == boss.Npc.Uid && f.Type == World.SyncUpdate && f.Frame.SequenceEqual(shell)); }
        bool Lies(long how) { lock (sent) return sent.Any(m => m is [726L, long who, long what, Float4, ..] && who == boss.Npc.Uid && what == how); }
        void Blow()
        {
            var body = new byte[60];
            BinaryPrimitives.WriteInt32LittleEndian(body, Combat.AnyBlow);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), boss.Npc.Uid);
            fight.Cast(pid, at, new(Combat.AnyBlow, boss.Npc.Uid, body));
        }
        double whole = boss.Shell;
        Blow();
        Expect(await Until(() => boss.Shell < whole && Shows(World.Shell(boss.Npc.Uid, boss.Shell, boss.MostShell, true))) && !boss.ShellBroken, $"Goldkörper: ein Treffer nimmt etwas weg ({whole:0} → {boss.Shell:0})");
        await Task.Delay(300, stop);
        long life = boss.Life;
        boss.Shell = 1;
        Blow();
        Expect(await Until(() => boss.ShellBroken && Shows(World.Shell(boss.Npc.Uid, 0, boss.MostShell, false))), "Goldkörper: er zerbricht");
        Expect(await Until(() => Lies(5) && Told(m => m is [694L, long who, 3L] && who == boss.Npc.Uid)) && boss.Life > life && boss.NextAct - fell > 3000, "Goldkörper: der Boss bricht ab, was er tut, und fällt um");
        Expect(await Until(() => boss.Shell > boss.MostShell * 0.4) && boss.ShellBroken, "Goldkörper: im Liegen füllt er sich wieder");
        Expect(await Until(() => !boss.ShellBroken && Lies(6), 6000) && boss.Shell == boss.MostShell && await Until(() => Lies(0)), "Goldkörper: ist er voll, steht der Boss wieder auf");
        bool Told(Func<object?[], bool> what) { lock (sent) return sent.Any(what); }

        // As long as it is broken the great skill of whoever fights the boss has a mark on the bar, a Bard's is Yin and Yang
        bool Marks(bool on) => Told(m => m is [714L, "ActionBar", "Recommend", 1043118L, bool is_] && is_ == on);
        fight.Know(pid, new("x", 3, 0, Levels.Last, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        fight.Provoke(boss, pid);
        fight.DentForTest(boss, 1);
        Expect(!Marks(true), "Goldkörper: solange er hält, leuchtet nichts");
        fight.DentForTest(boss, boss.MostShell);
        Expect(boss.ShellBroken && Marks(true) && !Marks(false), "Goldkörper: ist er zerbrochen, leuchtet die große Fähigkeit in der Leiste auf");
        Expect(await Until(() => !boss.ShellBroken && Marks(false), 6000), "Goldkörper: und mit dem neuen erlischt sie");
        var post = fight.Add(new(615, 5_000_998, 0, 0, 0, 0, []) { Dummy = true, Size = 1 }, 5);
        Expect(post.MostShell > 0 && fight.Add(new(615, 990021, 0, 0, 0, 0, []), 5).MostShell == 0, "Goldkörper: ein Übungspfosten hat auch einen, ein gewöhnlicher Gegner nicht");
    }

    /// <summary>A boss on a copy has health for as many players as are there. While it is whole it follows their number both ways, once it is hurt only upwards.</summary>
    static async Task Grown(CancellationToken stop)
    {
        const int scene = 900;
        var at = new Place(5, 150, 0, 0, 180);
        at = at with { Copy = new(scene, 5, 2, "player:81", at) };
        long[] there = [81];
        var frames = new List<(long Uid, int Type, byte[] Frame)>();
        var fight = new Fight((_, who, type, frame) => { lock (frames) frames.Add((who, type, frame)); }, (_, _, _) => { }, (_, _) => { }, id => there.Contains(id) ? at : null, (_, _, _) => { },
            _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => there);
        var boss = fight.Add(new(990030, 990030, 0, 0, 0, 0, []) { Boss = true, Size = 60, Power = 0.01, Level = Levels.Last }, 5, scene);
        var outside = fight.Add(new(990031, 990031, 0, 0, 0, 0, []) { Boss = true, Size = 60, Level = Levels.Last }, 5);
        double one = boss.MaxHp;
        async Task<bool> Until(Func<bool> done, int ms = 3000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        bool Told(double most, double part) { lock (frames) return frames.Any(f => f.Uid == boss.Npc.Uid && f.Type == World.SyncUpdate && f.Frame.SequenceEqual(World.Vigour(boss.Npc.Uid, most, part))); }
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var running = fight.Run(end.Token);
        there = [81, 82, 83, 84, 85];
        Expect(await Until(() => boss.For == 5 && Told(one * 5, 1)) && boss.MaxHp == one * 5 && boss.Hp == boss.MaxHp, $"Bossleben: für fünf Spieler fünfmal so viel ({one:0} → {boss.MaxHp:0})");
        there = [81, 82];
        Expect(await Until(() => boss.For == 2 && Told(one * 2, 1)) && boss.Hp == one * 2, "Bossleben: gehen vor dem Kampf welche, ist es wieder weniger");
        boss.Hp = one; // half
        there = [81];
        fight.Taunt(boss.Npc.Uid, 81, 3000);
        await Task.Delay(700, stop);
        Expect(boss.For == 2 && boss.Hp == one, "Bossleben: im Kampf wird es nicht weniger");
        there = [81, 82, 83, 84];
        fight.Taunt(boss.Npc.Uid, 83, 3000);
        Expect(boss.For == 4 && Math.Abs(boss.Hp - one * 2) < 1 && Told(one * 4, 0.5), "Bossleben: kommt im Kampf jemand dazu, wächst es, und die Hälfte bleibt die Hälfte");
        Expect(outside.For == 1, "Bossleben: in der offenen Welt bleibt es gleich");
        end.Cancel();
        await running;
    }

    /// <summary>Ways around a wall, made up: a field of 2000 x 2000 with a wall that has one gap, and a platform nobody gets up to.</summary>
    static void Ways()
    {
        var field = new Walkways();
        for (int x = 0; x <= 2000; x += 50)
            for (int y = 0; y <= 2000; y += 50)
                if (x is not (1000 or 1050) || y >= 1700) field.Add(x, y, x is >= 1600 && y <= 300 ? 400 : 100);
        var back = Walkways.Read(Walkways.Write([(990, field)]))[990];
        Expect(back.Count == field.Count && back.At(525, 525, 100) is > 99 and < 101 && back.At(1700, 100, 380) is > 399 and < 401 && back.At(9000, 0, 0) is null && back.Has(500, 500, 120) && !back.Has(1000, 500, 100), "Wege: gepackt und wieder da");
        Expect(back.IsStraight(100, 100, 100, 900, 900) && !back.IsStraight(500, 500, 100, 1500, 500) && !back.IsStraight(1300, 100, 100, 1800, 100), "Wege: eine Wand und eine Stufe sind im Weg, freies Feld nicht");
        var way = back.Route(500, 500, 100, 1500, 500, 100);
        double length = 0;
        var from = (X: 500.0, Y: 500.0, Z: 100.0);
        bool free = way is { Count: > 1 and < 12 };
        foreach (var next in way ?? []) { free &= back.IsStraight(from.X, from.Y, from.Z, next.X, next.Y); length += Math.Sqrt(Math.Pow(next.X - from.X, 2) + Math.Pow(next.Y - from.Y, 2)); from = next; }
        Expect(free && way![^1] is (1500, 500, _) && length is > 2500 and < 3200, $"Wege: durch die Lücke um die Wand herum ({length:0} statt 1000, {way?.Count} Ecken)");
        var below = back.Route(1300, 100, 100, 1800, 100, 400)?[^1];
        Expect(below is (_, _, 100) && Math.Sqrt(Math.Pow(below.Value.X - 1800, 2) + Math.Pow(below.Value.Y - 100, 2)) is > 200 and < 300, $"Wege: wo keiner hinaufführt, geht es bis darunter ({below})");
        Expect(back.Route(1550, 100, 100, 1800, 100, 400) is { Count: 0 } && back.Route(2000, 1900, 100, 5000, 1900, 100) is null, "Wege: näher geht es nicht, und über unbekanntes Gelände wird nichts behauptet");
    }

    /// <summary>Blade Heart: one of a group makes everybody on its map stronger, and only once in eight minutes.</summary>
    static async Task Hearts(CancellationToken stop)
    {
        if (Combat.AnyHeart(true) is not { } skill) return; // exported by an older version
        var places = new Dictionary<long, Place> { [1] = new(5, 0, 0, 0, 0), [2] = new(5, 9000, 0, 0, 0), [3] = new(2, 0, 0, 0, 0) };
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, places.GetValueOrDefault, (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, scene => [.. places.Where(p => p.Value.Scene == scene).Select(p => p.Key)]);
        fight.Cast(1, places[1], new World.Cast(skill, 0, new byte[233]));
        Expect(!fight.Carries(1, Combat.Heartened), "Schwertherz: erst nach dem Singen");
        for (int i = 0; i < 80 && !fight.Carries(2, Combat.Heartened); i++) await Task.Delay(50, stop);
        Expect(new long[] { 1, 2 }.All(p => fight.Carries(p, Combat.Heartened) && fight.Carries(p, Combat.HeartSpent) && fight.Adds(p, "prop_num_rat_pd") > 0.05 && fight.Adds(p, Buffs.CriticalChance) > 0.05) && !fight.Carries(3, Combat.Heartened),
            "Schwertherz: alle auf der Karte werden stärker, und keiner kann es so bald noch einmal");
    }

    /// <summary>An enemy with a wall between itself and its target goes around it.</summary>
    static async Task AroundTheWall(CancellationToken stop)
    {
        const int map = 991;
        var field = new Walkways();
        for (int x = 0; x <= 1200; x += 50) for (int y = 0; y <= 1200; y += 50) if (x is not (500 or 550) || y >= 700) field.Add(x, y, 100);
        Walkways.Others[map] = field;
        try
        {
            const long pid = 81;
            var at = new Place(map, 800, 500, 100, 0);
            var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { OtherRules = new() };
            var enemy = fight.Add(new(1, 990030, 250, 500, 100, 0, []), map);
            enemy.Attackers.Add(pid);
            using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            var running = fight.Run(end.Token);
            bool through = false;
            double most = 0;
            for (int i = 0; i < 400 && Math.Abs(enemy.Npc.X - 800) + Math.Abs(enemy.Npc.Y - 500) > 280; i++)
            {
                await Task.Delay(20, stop);
                through |= enemy.Npc.X is > 480 and < 570 && enemy.Npc.Y < 640;
                most = Math.Max(most, enemy.Npc.Y);
            }
            Expect(!through && most is > 690 and < 900 && enemy.Npc.X > 600, $"Wege: ein Gegner läuft um die Wand herum, nicht hindurch ({enemy.Npc.X:0} {enemy.Npc.Y:0}, über {most:0})");
            end.Cancel();
            await running;
        }
        finally { Walkways.Others.TryRemove(map, out _); }
    }

    /// <summary>People whose place is only guessed get one of their own, and enemies one outside.</summary>
    static void RoomForAll()
    {
        static Quests.Npc Who(int tid, float x, string from) => new(tid, 990_000 + tid, x, 0, 0, 0, []) { From = from };
        static IEnumerable<(int, int, int)> Field(double x, double y, double z, double far) =>
            from i in Enumerable.Range(-20, 41) from k in Enumerable.Range(-20, 41) let d = Math.Sqrt(i * i + k * k) * 100 where d <= far orderby d select ((int)x + i * 100, (int)y + k * 100, (int)z);
        Quests.Npc[] crowd = [Who(1, 0, "map"), Who(2, 0, "guess"), Who(3, 0, "guess"), Who(4, 10, "guess"), Who(5, 3000, "guess")];
        var spread = CloudriseReborn.Crowd.Spread(crowd, new Place(1, 500, 0, 0, 0), n => n.Tid == 4 ? 0 : 1, Field);
        double Apart(Quests.Npc a, Quests.Npc b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        Expect(spread.Length == 5 && spread[0] == crowd[0] && spread[4] == crowd[4] && spread.SelectMany((a, i) => spread.Skip(i + 1).Select(b => Apart(a, b))).Min() >= 260, "Platz für alle: niemand steht im anderen, und wer einen bekannten Platz hat, bleibt dort");
        Expect(Apart(spread[3], crowd[0]) <= Apart(spread[1], crowd[0]) && spread.Skip(1).All(n => Math.Abs(n.X - 500) + Math.Abs(n.Y) >= 350), "Platz für alle: die wichtigen am nächsten, und niemand dort, wo man ankommt");
        Quests.Npc[] scene = [Who(1, 0, "guide"), Who(2, 20, "scene"), Who(3, 20, "scene"), Who(4, 60, "scene"), Who(5, 400, "scene"), Who(6, 30, "guess")];
        spread = CloudriseReborn.Crowd.Spread(scene, null, _ => 0, Field, n => n.Tid == 1 ? 0 : n.Tid, n => n.Tid is 2 or 3 ? "one" : null);
        Expect(spread[0] == scene[0] && spread[4].From == "scene" && spread.SelectMany((a, i) => spread.Skip(i + 1).Where(b => (a.Tid, b.Tid) != (2, 3)).Select(b => Apart(a, b))).Min() >= 150 && spread.All(n => Apart(n, scene[0]) < 1000),
            "Platz für alle: wen eine Szene auf denselben Fleck stellt, der tritt zur Seite, dieselbe Person unter zwei Nummern stört sich nicht");
        float[][] people = [[0, 0, 0]], enemies = [[4000, 0, 0]];
        var ways = Enumerable.Range(1, 100).Select(i => (At: new float[] { i * 100, 0, 0 }, Far: i * 100.0));
        Expect(CloudriseReborn.Crowd.Outdoors(ways, people, enemies) is [3000, ..] && CloudriseReborn.Crowd.Outdoors(ways, people, [[3000, 0, 0]]) is [3500, ..] && CloudriseReborn.Crowd.Outdoors(ways.Take(20), people, enemies) is [2000, ..] && CloudriseReborn.Crowd.Outdoors(ways.Take(5), people, enemies) is null,
            "Platz für alle: ein Gegner steht draußen, nicht in einem anderen, sonst so weit weg wie möglich");
        Expect(CloudriseReborn.Crowd.IsNear([crowd[0]], Who(9, 1400, "guess")) && !CloudriseReborn.Crowd.IsNear([crowd[0]], Who(9, 1600, "guess")), "Platz für alle: mitten unter Leuten lässt er Spieler in Ruhe");
    }
}
