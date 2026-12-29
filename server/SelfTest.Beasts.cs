using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>The spirit beast of a summoner, see Fight.Beasts.cs. The programs are our own, compiled like those in SelfTest.Programs.cs.</summary>
static partial class SelfTest
{
    //   function OnLaunchStart(process, skill, owner)
    //     local beast = owner:GetScene():CreateNpc(10000087, owner:GetUID(), owner:GetPositionByPolarCoordinates(90, 200), 0)
    //     beast:SetTarget(owner:GetUID(), 6)
    //     owner:SetCombatPetUID(beast:GetUID())
    //     process:AddBuff(1090002, beast)
    //   end
    const string CallsBeast = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzIxAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQOT25MYXVuY2hTdGFydAEAAAABAAEAAAAAAQAAAAYAAAADAAsaAAAAzABAAeSAAAHM" +
        "QMABQYEAAIzBQAGkgQABzAFBAUFCAQCBggEA5IEAAgHCAQDkgAADDAHCAYzBQAGkgQABwUECACRBAAIMgUIBjMHAAaQBAAEkQQAADMFCAIEBAwDAAYABJEEAAiYAgAANAAAABAlHZXRTY2VuZQQKQ3JlYXRlTnBjE9eWmAAAAAAABAdHZXRV" +
        "SUQEHkdldFBvc2l0aW9uQnlQb2xhckNvb3JkaW5hdGVzE1oAAAAAAAAAE8gAAAAAAAAAEwAAAAAAAAAABApTZXRUYXJnZXQTBgAAAAAAAAAEEFNldENvbWJhdFBldFVJRAQIQWRkQnVmZhPSoRAAAAAAAAAAAAAAAAAAGgAAAAIAAAACAAAA" +
        "AgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAMAAAADAAAAAwAAAAMAAAADAAAABAAAAAQAAAAEAAAABAAAAAUAAAAFAAAABQAAAAUAAAAGAAAABAAAAAhwcm9jZXNzAAAAABoAAAAGc2tpbGwAAAAAGgAAAAZvd25l" +
        "cgAAAAAaAAAABmJlYXN0DAAAABoAAAAAAAAAAwAAAAYAAAABAAAABgAAAAAAAAABAAAABV9FTlY=";

    //   function OnLaunchStart(process, skill, owner)
    //     local beast = GetActorByUID(owner:GetCombatPetUID())
    //     if beast:IsNpc() and not beast:IsDummy() and beast:GetMasterPlayer() == owner and GetNpcByActor(beast) == beast and beast:HasBuff(1090002) and #owner:GetDummys() == 0 then
    //       owner:SetPropertyValue(768, 2)
    //     end
    //     PetCommandCastSkill(beast, 1054027)
    //   end
    const string TellsBeast = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzIyAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQOT25MYXVuY2hTdGFydAEAAAABAAEAAAAAAQAAAAcAAAADAAgoAAAAxgBAAAxBQAEk" +
        "AQAB5IAAAAyBwAEkgQABIgEAAB6ABoAMwcABJIEAASJBAAAegAWADAHBASSBAAEfgAACHoAEgAZBQQBAAYABJIEAAR/AAAIeQAOADIHBAYHBAQAkgYABIgEAAB4AAoAMAUIBJIEAARwBAAIfQEICHsAAgAyBQgGBwQIAwQEDACRBAAIGQUMA" +
        "QAGAAYGBAwAkQYABJgCAAA8AAAAEDkdldEFjdG9yQnlVSUQEEEdldENvbWJhdFBldFVJRAQGSXNOcGMECElzRHVtbXkEEEdldE1hc3RlclBsYXllcgQOR2V0TnBjQnlBY3RvcgQISGFzQnVmZhPSoRAAAAAAAAQKR2V0RHVtbXlzEwAAAAAA" +
        "AAAABBFTZXRQcm9wZXJ0eVZhbHVlEwADAAAAAAAAEwIAAAAAAAAABBRQZXRDb21tYW5kQ2FzdFNraWxsE0sVEAAAAAAAAQAAAAAAAAAAACgAAAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAA" +
        "AwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAABAAAAAQAAAAEAAAABAAAAAYAAAAGAAAABgAAAAYAAAAHAAAABAAAAAhwcm9jZXNzAAAAACgAAAAGc2tpbGwA" +
        "AAAAKAAAAAZvd25lcgAAAAAoAAAABmJlYXN0BAAAACgAAAABAAAABV9FTlYDAAAABwAAAAEAAAAHAAAAAAAAAAEAAAAFX0VOVg==";

    static async Task Beasts(CancellationToken stop)
    {
        const long pid = 81, mate = 82;
        const int Healer = 10000087;
        Place? at = new(5, 0, 0, 0, 0);
        if (Combat.Create(Healer, at) is null) { Console.WriteLine("     ohne Begleittier: der Inhalt kennt es nicht"); return; }
        var (sent, frames) = (new List<(long Whose, object?[] Message)>(), new List<(long Whose, int Type, byte[] Frame)>());
        (int Type, byte[] Frame)[] shown = [];
        var purse = new Resources(4, false);
        var fight = new Fight((_, whose, type, frame) => { lock (sent) frames.Add((whose, type, frame)); }, (_, whose, m) => { lock (sent) sent.Add((whose, m)); }, (_, _) => { }, id => id is pid ? at : id is mate ? new(5, 0, 0, 0, 0) : null, (_, _, _) => { },
            _ => Stats.Bare, id => id == pid ? purse : null, (_, _, _) => { }, (_, _, state) => shown = state, _ => [pid]);
        var enemy = fight.Add(new Quests.Npc(615, 900081, 1000, 0, 0, 0, [], Levels.Last), 5);
        enemy.Hp = 1e9;
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", 900321 or 900322) => Row(("launch_time", 20L)),
            ("skill", 1054026 or 1054027) => Row(("launch_time", 300L), ("cast_target_relation", 1L), ("ie_id", Lua.Table.Of(900112L)), ("ie_time", Lua.Table.Of(50L))),
            ("skill", 900323) => Row(("launch_time", 20L), ("cast_distance", 2000L), ("ie_id", Lua.Table.Of(900113L)), ("ie_time", Lua.Table.Of(5L))),
            ("effect", 900113) => Row(("effect_type", 4L), ("IFF", 1L), ("range_type", 1L), ("ratio1", 1.0)),
            ("effect", 900112) => Row(("effect_type", 5L), ("IFF", 2L), ("range_type", 1L), ("target_relation", 2L), ("target_require", 2L), ("basic_value", 10L)),
            ("buff", 1090002) => Row(("duration", 0L), ("max_stack", 1L)),
            _ => null,
        };
        var mine = new Dictionary<string, string> { ["combat/skill/900321"] = CallsBeast, ["combat/skill/900322"] = TellsBeast };
        Expect(fight.UsePrograms(true, new Library(name => mine.TryGetValue(name, out var code) ? Convert.FromBase64String(code) : null, RowOf)), "Begleittier: eigene Programme");
        async Task<bool> Until(Func<bool> done, int ms = 4000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        void Cast(int skill, long target)
        {
            var body = new byte[45];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            fight.Cast(pid, at!, new World.Cast(skill, target, body));
        }
        (long Whose, int Type, byte[] Frame)[] Of(long uid, int type) { lock (sent) return [.. frames.Where(f => f.Type == type && f.Frame.Length >= 8 && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == uid)]; }
        int[] Skills(long uid) => [.. Of(uid, World.MoveCombat).Select(f => BinaryPrimitives.ReadInt32LittleEndian(f.Frame.AsSpan(31)))];

        Cast(900321, 0);
        Expect(await Until(() => fight.BeastsOf(pid).Any()), "Begleittier: das Programm ruft es");
        long beast = fight.BeastsOf(pid).Single();
        Expect(await Until(() => { lock (sent) return sent.Any(m => m.Whose == pid && Equals(m.Message[0], Buffs.Begin) && Equals(m.Message[1], beast)); }) && Of(beast, World.SyncEnter) is [{ Whose: pid } enters] && enters.Frame[8] == 2
            && BinaryPrimitives.ReadInt32LittleEndian(enters.Frame.AsSpan(10)) == Healer, "Begleittier: wer seinen Herrn sieht, sieht es auch, als NPC und mit seinen Buffs");
        Expect(Skills(beast).Length == 0, "Begleittier: ist nichts zu tun, tut es nichts");
        at = at with { X = 1000 };
        Expect(await Until(() => Of(beast, World.MoveToPosition).Any(f => BinaryPrimitives.ReadInt64LittleEndian(f.Frame.AsSpan(31)) == 1000)), "Begleittier: es geht seinem Herrn nach");
        Cast(900322, 0);
        Expect(await Until(() => Skills(beast).Contains(1054027)) && purse.Points == 2, $"Begleittier: es tut, was eine Fähigkeit ihm sagt, und die Programme kennen es ({purse.Points})");
        Cast(900323, enemy.Npc.Uid);
        Expect(await Until(() => Skills(beast).Contains(1054026)), "Begleittier: im Kampf heilt es von allein");
        fight.Show(mate, pid);
        Expect(shown.Any(f => f.Type == World.SyncEnter && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == beast) && shown.Any(f => f.Type == World.ScriptFrame && Pickle.Unpack(f.Frame) is [(long)Buffs.Begin, long who, ..] && who == beast),
            "Begleittier: wer den Herrn später trifft, sieht es ebenso");
        at = null;
        fight.Abandon(pid);
        Expect(!fight.BeastsOf(pid).Any(), "Begleittier: verlässt der Herr die Karte, geht es mit");
        fight.UsePrograms(false);
    }
}
