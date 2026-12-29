using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// Enemies whose skills run with their programs: leaps, shots, things that move, helpers, and random numbers that every client draws as well. The programs are our own,
/// written for this test and compiled like those in SelfTest.Programs.cs. The source stands above each.
/// </summary>
static partial class SelfTest
{
    //   function OnLaunchStart(process, skill, owner)
    //     skill:MarkProjectileRefPos(CreatePos(0, 0, 100))
    //     skill:DelayLaunchProjectile(0, 900601, nil, 0)
    //     skill:DelayLaunchProjectile(0, 900601, nil, 180)
    //     process:LaunchEffect(900412, nil, CreatePos(skill:SyncRandom(-50, 1000), skill:SyncRandom(-50, 1000), 0), nil, nil, nil, nil, true)
    //     local helper = owner:GetScene():CreateNpc(9014, nil, skill:GetTargetPos(), 90, 700)
    //     helper:SetNickName("helper")
    //   end
    //   function OnSkillEnd(process, skill, owner, how)
    //     owner:GetScene():SetCustomValue("ended", how)
    //     owner:GetScene():GetNpcByNickName("helper"):ServerPlayNewBeeFx("over", 6, how)
    //   end
    const string FrogSpits = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwNDExAAAAAAAAAAAAAQIFAAAALAAAAAgAAIAsQAAACACAgCYAgAACAAAABA5PbkxhdW5jaFN0YXJ0BAtPblNraWxsRW5kAQAAAAEAAgAAAAABAAAA" +
        "CAAAAAMADTIAAADMAMAARkFAAIGBAADBgQAAAcIAAGQBAALkQAAAzADBAEGBAACBQQEAxAEAAAGCAADkQAADzADBAEGBAACBQQEAxAEAAAGCAQDkQAADzMBBAEEBAgCEAQAAxkFAAAxCwgCBggIAwcICACSCAAJMQsIAwYICAAHDAgBkggAC" +
        "gYIAAOSBAAIEAoABAwOAAORAAAXMAEMB5IAAAcxAwwFBgQMAhAEAAMzBwwDkgQABAQIEAEFCBADkgIADDIHEAYHBBAAkQYABJgCAABQAAAAEFU1hcmtQcm9qZWN0aWxlUmVmUG9zBApDcmVhdGVQb3MTAAAAAAAAAAATZAAAAAAAAAAEFkRl" +
        "bGF5TGF1bmNoUHJvamVjdGlsZRP5vQ0AAAAAABO0AAAAAAAAAAQNTGF1bmNoRWZmZWN0Ezy9DQAAAAAABAtTeW5jUmFuZG9tE87/////////E+gDAAAAAAAABAlHZXRTY2VuZQQKQ3JlYXRlTnBjEzYjAAAAAAAABA1HZXRUYXJnZXRQb3MT" +
        "WgAAAAAAAAATvAIAAAAAAAAEDFNldE5pY2tOYW1lBAdoZWxwZXIBAAAAAAAAAAAAMgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAFAAAABQAA" +
        "AAUAAAAFAAAABQAAAAUAAAAFAAAABQAAAAUAAAAFAAAABQAAAAUAAAAFAAAABQAAAAUAAAAFAAAABQAAAAYAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAHAAAABwAAAAcAAAAIAAAABAAAAAhwcm9jZXNzAAAAADIA" +
        "AAAGc2tpbGwAAAAAMgAAAAZvd25lcgAAAAAyAAAAB2hlbHBlci4AAAAyAAAAAQAAAAVfRU5WAAkAAAAMAAAABAAJEQAAAAwBQAEkgQABDEFAAoGBAADAAYABJEEAAgwBQAEkgQABDMFAAoEBAQAkgYABDEFBAoGBAQDBwQEAAAKAASRBgAIm" +
        "AIAACAAAAAQJR2V0U2NlbmUED1NldEN1c3RvbVZhbHVlBAZlbmRlZAQRR2V0TnBjQnlOaWNrTmFtZQQHaGVscGVyBBNTZXJ2ZXJQbGF5TmV3QmVlRngEBW92ZXITBgAAAAAAAAAAAAAAAAAAABEAAAAKAAAACgAAAAoAAAAKAAAACgAAAAoA" +
        "AAALAAAACwAAAAsAAAALAAAACwAAAAsAAAALAAAACwAAAAsAAAALAAAADAAAAAQAAAAIcHJvY2VzcwAAAAARAAAABnNraWxsAAAAABEAAAAGb3duZXIAAAAAEQAAAARob3cAAAAAEQAAAAAAAAAFAAAACAAAAAEAAAAMAAAACQAAAAwAAAAA" +
        "AAAAAQAAAAVfRU5W";

    //   function OnLaunchStart(process, skill, owner)
    //     PlayBarrage(owner, skill:GetSkillTarget(), process, 900513, 20, 0, 3, -15, 15)
    //   end
    const string FansOut = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwNDQxAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQOT25MYXVuY2hTdGFydAEAAAABAAEAAAAAAQAAAAMAAAADAA0NAAAAxgBAAAABAAFM" +
        "QcAAZIEAAYABAADBgQAAAcIAAEECAQCBQgEAwYIBAAHDAQDkQAAFJgCAAAgAAAAEDFBsYXlCYXJyYWdlBA9HZXRTa2lsbFRhcmdldBOhvQ0AAAAAABMUAAAAAAAAABMAAAAAAAAAABMDAAAAAAAAABPx/////////xMPAAAAAAAAAAEAAAAA" +
        "AAAAAAANAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAAIcHJvY2VzcwAAAAANAAAABnNraWxsAAAAAA0AAAAGb3duZXIAAAAADQAAAAEAAAAFX0VOVgMAAAADAAAAAQAAAAMAAAAA" +
        "AAAAAQAAAAVfRU5W";

    //   function OnDummyStart(process, dummy, owner)
    //     dummy:MoveToPos(true, 0, CreatePos(300, 300, 0), "There", nil, nil, 1500)
    //   end
    //   function There(dummy)
    //     dummy:ServerPlayNewBeeFx("there", 10, dummy:GetPosition())
    //   end
    const string ThingRuns = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvZHVtbXkvOTAwNTEyAAAAAAAAAAAAAQIFAAAALAAAAAgAAIAsQAAACACAgCYAgAACAAAABA1PbkR1bW15U3RhcnQEBlRoZXJlAQAAAAEAAgAAAAABAAAAAwAAAAMA" +
        "DA0AAADMAMAAQwGAAIFBAADGgUAAAcIAAEHCAACBQgAA5IEAAgECAQBEAoAAwUIBAORAgAQmAIAABgAAAAQKTW92ZVRvUG9zEwAAAAAAAAAABApDcmVhdGVQb3MTLAEAAAAAAAAEBlRoZXJlE9wFAAAAAAAAAQAAAAAAAAAAAA0AAAACAAAA" +
        "AgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAADAAAAAwAAAAhwcm9jZXNzAAAAAA0AAAAGZHVtbXkAAAAADQAAAAZvd25lcgAAAAANAAAAAQAAAAVfRU5WAAQAAAAGAAAAAQAHBwAAAEwAQADBQAAAAYEAAEzB" +
        "QABkAQABZEAAACYAgAAEAAAABBNTZXJ2ZXJQbGF5TmV3QmVlRngEBnRoZXJlEwoAAAAAAAAABAxHZXRQb3NpdGlvbgAAAAAAAAAABwAAAAUAAAAFAAAABQAAAAUAAAAFAAAABQAAAAYAAAABAAAABmR1bW15AAAAAAcAAAAAAAAABQAAAAMA" +
        "AAABAAAABgAAAAQAAAAGAAAAAAAAAAEAAAAFX0VOVg==";

    static async Task EnemyPrograms(CancellationToken stop)
    {
        var same = new TinyMt(2784);
        long[] drawn = [.. Enumerable.Range(0, 6).Select(_ => same.Between(-50, 1000))];
        Expect(drawn.SequenceEqual([1L, 358, 992, 822, 450, 947]) && new TinyMt(5).Between(7L, 7L) == 7 && new TinyMt(9).Between(0.5, 2.0) is >= 0.5 and < 2, "Gegner: dieselben Zufallszahlen wie der Client (sein Maschinencode zieht sie so)");
        var usual = World.Casting(1, Place.Birth, 5, 6, Place.Birth);
        Expect(Convert.ToHexString(usual[60..]) == "E00A1300810000010B0000000008055F5F64697203000000000000000000001400000000000000", "Gegner: was der Client hinter die Richtung einer Fähigkeit schreibt");
        var other = World.Casting(1, Place.Birth, 5, 6, Place.Birth, 1_800_000_000_001, 77, new LuaTable().Set("nIndex", 3L));
        Expect(BinaryPrimitives.ReadInt64LittleEndian(other.AsSpan(9)) == 1_800_000_000_000 && BinaryPrimitives.ReadUInt16LittleEndian(other.AsSpan(60)) == 77
            && new World.Cast(5, 6, other[31..]) is { Seed: 77 } read && read.Aim()?.With?["nIndex"] is 3L, "Gegner: Anfang, Zufall und Beigabe einer Fähigkeit");

        const long pid = 81;
        var at = new Place(5, 1000, 0, 0, 180);
        var (sent, frames) = (new List<object?[]>(), new List<(long Uid, int Type, byte[] Frame)>());
        var fight = new Fight((_, who, type, frame) => { lock (sent) frames.Add((who, type, frame)); }, (_, _, m) => { lock (sent) sent.Add(m); }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { },
            _ => Stats.Bare, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]);
        var came = new List<Enemy>();
        fight.Returned += e => { lock (sent) came.Add(e); };
        var boss = fight.Add(new(990040, 990040, 0, 0, 0, 0, []) { Boss = true, Size = 1000, Level = Levels.Last }, 5);
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table Set(params (long Number, object? Value)[] all) { var t = new Lua.Table(); foreach (var (n, value) in all) t[n] = value; return t; }
        static Lua.Table Blow(long range, long needs, double ratio) => Row(("effect_type", 1L), ("IFF", 1L), ("target_relation", 1L), ("target_require", needs), ("range_type", range), ("range_param1", 300L), ("ratio1", ratio), ("resource", 1L), ("max_effected", 20L));
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            // Half a second after it leaps the frog strikes whoever is within three metres. Without the leap it would not reach anybody.
            ("skill", 900411) => Row(("launch_time", 650L), ("cast_target_relation", 1L), ("cast_target_require", 2L), ("ie_id", Lua.Table.Of(900414L, 900413L)), ("ie_time", Lua.Table.Of(0L, 500L))),
            ("effect", 900412) => Row(("range_type", 1L), ("target_require", 1L)),
            ("effect", 900413) => Blow(2, 3, 1),
            ("effect", 900414) => Row(("IFF", 2L), ("target_relation", 1L), ("target_require", 2L), ("range_type", 1L), ("addition_result1", 4L), ("addition_params1", Set((1, 100L), (3, "目标到自己"), (4, "面对目标"), (5, 0.3)))),
            ("effect", 900415) => Blow(1, 2, 0.5),
            ("projectile", 900601) => Row(("speed", 2000L), ("radius", 50L), ("life_span", 1200L), ("collision_interval", 100L), ("one_collision_per_cross", true), ("effects", Set((2, Lua.Table.Of(Row(("id", 900415L), ("remove_self_after_trigger", true))))))),
            // And one that only puts a thing somewhere, by its table
            ("skill", 900421) => Row(("launch_time", 100L), ("ie_id", Lua.Table.Of(900422L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900422) => Row(("target_relation", 5L), ("target_require", 3L), ("range_type", 1L), ("addition_result1", 6L), ("addition_params1", Set((1, 900512L), (4, "相对自己"), (5, "同自己")))),
            // And one that takes a quarter of all the health somebody has, whoever strikes
            ("skill", 900431) => Row(("launch_time", 100L), ("cast_target_relation", 1L), ("cast_target_require", 2L), ("ie_id", Lua.Table.Of(900432L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900432) => Row(("effect_type", 4L), ("IFF", 1L), ("target_relation", 1L), ("target_require", 2L), ("range_type", 1L), ("property1", 1001L), ("ratio1", 0.25), ("resource", 1L), ("max_effected", 1L)),
            ("dummy", 900512) => Row(("life_time", 900L), ("run_script_on_client", true)),
            // And one whose program throws three blades in a fan
            ("skill", 900441) => Row(("launch_time", 200L), ("cast_target_relation", 1L), ("cast_target_require", 2L)),
            ("dummy", 900513) => Row(("life_time", 400L), ("run_script_on_client", true), ("speed", 1000L)),
            _ => null,
        };
        var mine = new Dictionary<string, string> { ["combat/skill/900411"] = FrogSpits, ["combat/dummy/900512"] = ThingRuns, ["combat/skill/900441"] = FansOut };
        Expect(fight.Let(pid, 900411).StartsWith("There is no skill", StringComparison.Ordinal), "Gegner: ohne Programme kennt niemand diese Fähigkeit");
        Expect(fight.UsePrograms(false, new Library(name => mine.TryGetValue(name, out var code) ? Convert.FromBase64String(code) : null, RowOf), enemies: true) && fight.HasEnemyPrograms && !fight.HasPrograms, "Gegner: ihre Programme laufen auch, wenn die der Spieler aus sind");
        async Task<bool> Until(Func<bool> done, int ms = 3000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        bool Told(Func<object?[], bool> what) { lock (sent) return sent.Any(what); }
        bool Hit(int kind, int source, int effect) => Told(m => m is [World.CombatResult, long by, long who, ..] && by == boss.Npc.Uid && who == pid && Convert.ToInt32(m[8]) == kind && Convert.ToInt32(m[9]) == source && Convert.ToInt32(m[18]) == effect && Convert.ToDouble(m[7]) < 0);
        Expect(fight.Let(pid, 900411) == "NPC 990040 uses skill 900411", "Gegner: !cast lässt den nächsten Gegner eine Fähigkeit benutzen");
        byte[] cast;
        lock (sent) cast = frames.Last(f => f.Type == World.MoveCombat).Frame;
        var (began, seed) = (BinaryPrimitives.ReadInt64LittleEndian(cast.AsSpan(9)), new World.Cast(900411, pid, cast[31..]).Seed);
        Expect(await Until(() => Told(m => m is [77L, long who, long mark, Float4 { X: 0, Y: 0, Z: 100 }, ..] && who == boss.Npc.Uid && mark == (began << 8) + 1)), "Gegner: die Clients hören, von wo etwas abfliegt, mit dem Anfang der Fähigkeit als Nummer");
        var dice = new TinyMt(seed);
        var (x, y) = (dice.Between(-50, 1000), dice.Between(-50, 1000));
        Expect(seed != 0 && Told(m => m is [151L, 900412L, _, _, _, Float4 place, ..] && place.X == x && place.Y == y), $"Gegner: das Programm zieht die Zahlen, die auch die Clients ziehen ({x}, {y})");
        lock (sent) Expect(frames.Any(f => f.Type == World.MoveToPosition && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == boss.Npc.Uid && f.Frame[67] == 0x20 && BinaryPrimitives.ReadInt64LittleEndian(f.Frame.AsSpan(31)) == 900), "Gegner: er springt bis einen Meter vor das Ziel, wie es die Tabelle sagt");
        Expect(await Until(() => Hit(1, 900411, 900413)) && Math.Abs(boss.Npc.X - 900) < 2, $"Gegner: dort trifft sein Schlag ({boss.Npc.X:0})");
        Expect(await Until(() => Hit(6, 900601, 900415)) && await Until(() => Told(m => m is [122L, long who, long shot, 1L, long whom] && who == boss.Npc.Uid && shot == (began << 8) + 1 && whom == pid)), "Gegner: was fliegt, trifft und ist dann weg");
        lock (sent) Expect(sent.Count(m => m is [122L, ..]) == 1 && came is [{ Npc.Tid: 9014 } called] && called.CalledBy == boss.Npc.Uid && Math.Abs(called.Npc.X - 1000) < 1, "Gegner: was zur anderen Seite fliegt, trifft niemanden, und der Helfer steht, wo das Programm ihn hinstellt");
        Expect(await Until(() => Told(m => m is [469L, long who, "over", 6L, 1L] && who == came[0].Npc.Uid)) && await Until(() => fight.On(5).Length == 1), "Gegner: am Ende findet das Programm ihn unter seinem Namen, dann geht er");
        lock (sent) { sent.Clear(); frames.Clear(); }
        fight.Let(pid, 900421);
        Expect(await Until(() => Told(m => m is [469L, _, "there", 10L, Float4 { X: > 299 and < 301, Y: > 299 and < 301 }])), "Gegner: ein Ding geht, wohin sein Programm es schickt, und sagt, wenn es da ist");
        await Until(() => fight.Let(pid, 900431).StartsWith("NPC", StringComparison.Ordinal));
        Expect(await Until(() => Told(m => m is [World.CombatResult, long by, long who, ..] && by == boss.Npc.Uid && who == pid && Convert.ToInt32(m[18]) == 900432 && Convert.ToDouble(m[7]) == -Math.Round(Stats.Bare.Health * 0.25))),
            "Gegner: ein Treffer, der einen Teil des ganzen Lebens nimmt, hängt nicht davon ab, wie stark der Gegner ist");
        await Until(() => fight.Let(pid, 900441).StartsWith("NPC", StringComparison.Ordinal));
        long[] Blades() { lock (sent) return [.. frames.Where(f => f.Type == World.SyncEnter && BinaryPrimitives.ReadInt32LittleEndian(f.Frame.AsSpan(10)) == 900513).Select(f => BinaryPrimitives.ReadInt64LittleEndian(f.Frame))]; }
        double[] Ends() { lock (sent) return [.. frames.Where(f => f.Type == World.MoveToPosition && Blades().Contains(BinaryPrimitives.ReadInt64LittleEndian(f.Frame))).Select(f => (double)BinaryPrimitives.ReadInt64LittleEndian(f.Frame.AsSpan(39))).Distinct().Order()]; }
        Expect(await Until(() => Ends().Length == 3) && Ends() is [< -50, > -50 and < 50, > 50], $"Gegner: Klingen fliegen im Fächer davon ({string.Join(", ", Ends())})");
        boss.Attackers.Clear();
        fight.UsePrograms(false);
        Expect(!fight.HasEnemyPrograms, "Gegner: ihre Programme lassen sich abschalten");
    }
}
