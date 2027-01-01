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

    //   function OnLaunchStart(process, skill, owner)
    //     local like = GetNpcTemplate(615, 1)
    //     local spirit = owner:GetScene():CreateNpc(13265, owner:GetUID(), owner:GetPositionByPolarCoordinates(90, 200), 0, 900500)
    //     spirit:AI_ResetNpcAITemplate(615, 1)
    //     spirit:SetPropertyValue(2, like:GetPropertyValue(2))
    //     spirit:SetPropertyValue(67, false)
    //     spirit:SetPropertyValue(45, owner:GetName())
    //     owner:SetCombatPetUID(spirit:GetUID())
    //     owner:SetCustomValue("Combat.Vocation.dwSpecialTargetTID", 615)
    //     owner:Say(63, _L("caught"))
    //   end
    const string CallsSpirit = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzI0AAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQOT25MYXVuY2hTdGFydAEAAAABAAEAAAAAAQAAAAsAAAADAAwzAAAAxgBAAAFBAABB" +
        "gQAA5ICAAQzBQAEkgQABDAFBAoFBAQDMgUEB5IEAAQzCQQGBAgIAwUICACSCAAJBggIAgcICACSBgANMAUMCwUEAAAGCAABkQQACTEFDAsGBAwAMwsMBgYIDACQCgAFkQQAATEFDAsEBBAADAgAAZEEAAkxBQwLBQQQADIJEASQCAAFkQQAA" +
        "TMFEAcyBQQLkAQABZEEAAEwBRQHBQQUAAUIAAGRBAAJMgUUBwcEFAAYCRgBBQgYAJAIAAWRBAAAmAIAAGgAAAAQPR2V0TnBjVGVtcGxhdGUTZwIAAAAAAAATAQAAAAAAAAAECUdldFNjZW5lBApDcmVhdGVOcGMT0TMAAAAAAAAEB0dldFVJ" +
        "RAQeR2V0UG9zaXRpb25CeVBvbGFyQ29vcmRpbmF0ZXMTWgAAAAAAAAATyAAAAAAAAAATAAAAAAAAAAATlL0NAAAAAAAEFkFJX1Jlc2V0TnBjQUlUZW1wbGF0ZQQRU2V0UHJvcGVydHlWYWx1ZRMCAAAAAAAAAAQRR2V0UHJvcGVydHlWYWx1" +
        "ZRNDAAAAAAAAABMtAAAAAAAAAAQIR2V0TmFtZQQQU2V0Q29tYmF0UGV0VUlEBA9TZXRDdXN0b21WYWx1ZQQjQ29tYmF0LlZvY2F0aW9uLmR3U3BlY2lhbFRhcmdldFRJRAQEU2F5Ez8AAAAAAAAABANfTAQHY2F1Z2h0AQAAAAAAAAAAADMA" +
        "AAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAQAAAAEAAAABAAAAAQAAAAFAAAABQAAAAUAAAAFAAAABQAAAAUAAAAGAAAABgAAAAYAAAAGAAAABwAAAAcAAAAH" +
        "AAAABwAAAAcAAAAIAAAACAAAAAgAAAAIAAAACQAAAAkAAAAJAAAACQAAAAoAAAAKAAAACgAAAAoAAAAKAAAACgAAAAsAAAAFAAAACHByb2Nlc3MAAAAAMwAAAAZza2lsbAAAAAAzAAAABm93bmVyAAAAADMAAAAFbGlrZQQAAAAzAAAAB3Nw" +
        "aXJpdBEAAAAzAAAAAQAAAAVfRU5WAwAAAAsAAAABAAAACwAAAAAAAAABAAAABV9FTlY=";

    //   function OnLaunchStart(process, skill, owner)
    //     local spirit, target = GetNpcByUID(owner:GetCombatPetUID()), skill:GetSkillTarget()
    //     if target:IsFriendly(owner) then PetCommandFollowYF(target, spirit) else PetCommandAttackYF(owner, spirit, target) end
    //   end
    const string TellsSpirit = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzI1AAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQOT25MYXVuY2hTdGFydAEAAAABAAEAAAAAAQAAAAQAAAADAAkWAAAAxgBAAAxBQAEk" +
        "AQAB5IAAAAyBwAAkgQABTMFAAsABAAFkgYABYgEAAB4AAYBGAUEAgAEAAsABgAFkQYABHgABgEZBQQCAAQABwAGAAQACAAJkQQACJgCAAAYAAAAEDEdldE5wY0J5VUlEBBBHZXRDb21iYXRQZXRVSUQED0dldFNraWxsVGFyZ2V0BAtJc0Zy" +
        "aWVuZGx5BBNQZXRDb21tYW5kRm9sbG93WUYEE1BldENvbW1hbmRBdHRhY2tZRgEAAAAAAAAAAAAWAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAA" +
        "AAMAAAADAAAABAAAAAUAAAAIcHJvY2VzcwAAAAAWAAAABnNraWxsAAAAABYAAAAGb3duZXIAAAAAFgAAAAdzcGlyaXQGAAAAFgAAAAd0YXJnZXQGAAAAFgAAAAEAAAAFX0VOVgMAAAAEAAAAAQAAAAQAAAAAAAAAAQAAAAVfRU5W";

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
            _ => Stats.Bare, id => id == pid ? purse : null, (who, type, frame) => { if (type == World.ScriptFrame) lock (sent) sent.Add((who, Pickle.Unpack(frame))); }, (_, _, state) => shown = state, _ => [pid]);
        var enemy = fight.Add(new Quests.Npc(615, 900081, 1000, 0, 0, 0, [], Levels.Last), 5);
        enemy.Hp = 1e9;
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", 900321 or 900322 or 900324) => Row(("launch_time", 20L)),
            ("skill", 900325) => Row(("launch_time", 20L), ("cast_distance", 2500L), ("cost_buff_id", Lua.Table.Of(1080017L, 1090002L)), ("cost_buff_number", Lua.Table.Of(2L, 0L))),
            ("buff", 1080017) => Row(("duration", 6000L), ("max_stack", 5L)),
            ("skill", 1054026 or 1054027) => Row(("launch_time", 300L), ("cast_target_relation", 1L), ("ie_id", Lua.Table.Of(900112L)), ("ie_time", Lua.Table.Of(50L))),
            ("skill", 900323) => Row(("launch_time", 20L), ("cast_distance", 2000L), ("ie_id", Lua.Table.Of(900113L)), ("ie_time", Lua.Table.Of(5L))),
            ("effect", 900113) => Row(("effect_type", 4L), ("IFF", 1L), ("range_type", 1L), ("ratio1", 1.0)),
            ("effect", 900112) => Row(("effect_type", 5L), ("IFF", 2L), ("range_type", 1L), ("target_relation", 2L), ("target_require", 2L), ("basic_value", 10L)),
            ("buff", 1090002) => Row(("duration", 0L), ("max_stack", 1L)),
            _ => null,
        };
        var mine = new Dictionary<string, string> { ["combat/skill/900321"] = CallsBeast, ["combat/skill/900322"] = TellsBeast, ["combat/skill/900324"] = CallsSpirit, ["combat/skill/900325"] = TellsSpirit };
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

        // The spirit of a Fox Mage: in the shape of what she has caught, beside her enemy or beside whom she sends it to. Its waves come from a buff of the original.
        if (Combat.Create(13265, new(5, 0, 0, 0, 0)) is not null && Combat.Create(615, new(5, 0, 0, 0, 0)) is { } creature && Buffs.KindOf(1080017) is { Stacks: >= 5 })
        {
            at = new(5, 0, 0, 0, 0);
            var caught = new List<(long, int)>();
            fight.Caught = (who, tid) => { lock (sent) caught.Add((who, tid)); };
            void Way(int mastery) => fight.Know(pid, new("Fox", 7, mastery, Levels.Last, 1, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
            Way(0);
            Cast(900324, 0);
            Expect(await Until(() => fight.BeastsOf(pid).Any()), "Geist: das Programm ruft ihn");
            long spirit = fight.BeastsOf(pid).Single();
            Expect(await Until(() => { lock (sent) return caught.SequenceEqual([(pid, 615)]) && sent.Any(m => m.Whose == pid && m.Message is [(long)World.ChatMessage, 63L, "", LText { Code: "L(\"caught\")" }, ..]); }), "Geist: was gefangen ist, wird behalten, und das Programm sagt es nur dem Spieler");
            shown = [];
            fight.Show(mate, pid);
            var comes = shown.First(f => f.Type == World.SyncEnter && BinaryPrimitives.ReadInt64LittleEndian(f.Frame) == spirit).Frame;
            Expect(comes.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(creature.Text("prop_base_model_id"))) > 0 && comes.AsSpan().IndexOf("Fox"u8) > 0, "Geist: wer später kommt, sieht ihn in seiner neuen Gestalt und mit dem Namen seines Herrn");
            for (int i = 0; i < 4; i++) fight.GiveKnown(pid, 1080017);
            int Petals() => fight.StacksOf(pid, 1080017);
            Expect(Petals() == 4, "Geist: vier Stapel");
            Cast(900325, enemy.Npc.Uid);
            Expect(await Until(() => Petals() == 2), $"Kosten: eine Fähigkeit verbraucht die Stapel, die sie braucht ({Petals()})");
            Expect(await Until(() => Of(spirit, World.MoveToPosition).Any(f => BinaryPrimitives.ReadInt64LittleEndian(f.Frame.AsSpan(31)) > 300)), "Geist: er geht auf den Gegner los, zu dem er geschickt wird");
            if (Combat.AttacksOf(615).Any(a => a.Kind == "basic")) Expect(await Until(() => Skills(spirit).Length > 0) && Combat.AttacksOf(615).Any(a => a.Skill == Skills(spirit)[0]), "Geist: und schlägt zu wie das Wesen, das er war");
            // Whoever has fallen returns under the same number. He is forgotten until he is meant again, and so is an enemy his master has left behind.
            async Task<bool> Rests() { await Task.Delay(700, stop); int struck = Skills(spirit).Length; await Task.Delay(3000, stop); return Skills(spirit).Length == struck; }
            enemy.Hp = 0;
            await Task.Delay(1000, stop);
            enemy.Hp = 1e9;
            Expect(await Rests(), "Geist: wer gefallen ist und wiederkommt, wird nicht von allein angegriffen");
            for (int i = 0; i < 2; i++) fight.GiveKnown(pid, 1080017);
            Cast(900325, enemy.Npc.Uid);
            int already = Skills(spirit).Length;
            Expect(await Until(() => Skills(spirit).Length > already), "Geist: erst wieder, wenn er geschickt wird");
            at = at with { X = -6000 };
            Expect(await Rests() && Of(spirit, World.MoveToPosition).Any(f => BinaryPrimitives.ReadInt64LittleEndian(f.Frame.AsSpan(31)) < -5000), "Geist: geht sein Herr weit weg, lässt er vom Gegner ab und kommt nach");
            at = at with { X = 2000 };
            await Until(() => Petals() == 0, 8000); // the rest of them runs out
            for (int i = 0; i < 2; i++) fight.GiveKnown(pid, 1080017);
            Way(1);
            int before = Of(spirit, World.MoveToPosition).Length;
            Cast(900325, mate);
            Expect(await Until(() => Of(spirit, World.MoveToPosition).Length > before) && await Until(() => Petals() == 0), "Geist: bei einem Heiler geht er zu dem Freund");
            at = null;
            fight.Abandon(pid);
            Expect(!fight.BeastsOf(pid).Any(), "Geist: auch er geht mit");
        }
        fight.UsePrograms(false);
    }
}
