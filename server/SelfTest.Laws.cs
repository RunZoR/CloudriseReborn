using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// Rules of the original for buffs and cooldowns that the client brings along (combat/module/buff, combat/process/base_buff, combat/combat_require): how many stacks a program takes, why a
/// buff ends, what stays when its owner falls, skills that rest together, charges that only other skills give. The programs are our own, compiled like those in SelfTest.Programs.cs.
/// </summary>
static partial class SelfTest
{
    //   function OnPassiveSkillStart(process, passive, owner)
    //     process:RegEvent(owner, 29, "OnCome")
    //     process:RegEvent(owner, 31, "OnGo")
    //     process:RegEvent(owner, 33, "OnChange")
    //   end
    //   function OnCome(process, a, b, owner, uid, tid, stack, from) owner:Say(63, _L("comes " .. tid .. " " .. stack .. " " .. from)) end
    //   function OnGo(process, a, b, owner, uid, tid, stack, from) owner:Say(63, _L("goes " .. tid .. " " .. stack .. " " .. from)) end
    //   function OnChange(process, a, b, owner, uid, tid, was, now, from) owner:Say(63, _L("changes " .. tid .. " " .. was .. " " .. now .. " " .. from)) end
    const string Hears = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAF0Bjb21iYXQvcGFzc2l2ZS85MDAzNjAAAAAAAAAAAAABAgkAAAAsAAAACAAAgCxAAAAIAICALIAAAAgAAIEswAAACACAgSYAgAAEAAAABBRPblBhc3NpdmVTa2lsbFN0YXJ0BAdP" +
        "bkNvbWUEBU9uR28ECU9uQ2hhbmdlAQAAAAEABAAAAAABAAAABQAAAAMACBAAAADMAEAAQAEAAYFBAADBgQAA5ECAAswAQABAAQABgcEAAMEBAQDkQIACzABAAEABAAGBQQEAwYEBAORAgAImAIAABwAAAAQJUmVnRXZlbnQTHQAAAAAAAAAE" +
        "B09uQ29tZRMfAAAAAAAAAAQFT25HbxMhAAAAAAAAAAQJT25DaGFuZ2UAAAAAAAAAABAAAAACAAAAAgAAAAIAAAACAAAAAgAAAAMAAAADAAAAAwAAAAMAAAADAAAABAAAAAQAAAAEAAAABAAAAAQAAAAFAAAAAwAAAAhwcm9jZXNzAAAAABAA" +
        "AAAIcGFzc2l2ZQAAAAAQAAAABm93bmVyAAAAABAAAAAAAAAAAAYAAAAGAAAACAASDQAAAAwCwAGBQgAAxoJAAAHDAABAA4ACgQMBAMADAAMBBAEAQASAAx1DBAbkAgABJEIAACYAgAAFAAAABARTYXkTPwAAAAAAAAAEA19MBAdjb21lcyAE" +
        "AiABAAAAAAAAAAAADQAAAAYAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAGAAAABgAAAAYAAAAIAAAACHByb2Nlc3MAAAAADQAAAAJhAAAAAA0AAAACYgAAAAANAAAABm93bmVyAAAAAA0AAAAEdWlkAAAAAA0AAAAE" +
        "dGlkAAAAAA0AAAAGc3RhY2sAAAAADQAAAAVmcm9tAAAAAA0AAAABAAAABV9FTlYABwAAAAcAAAAIABINAAAADALAAYFCAADGgkAAAcMAAEADgAKBAwEAwAMAAwEEAQBABIADHUMEBuQCAAEkQgAAJgCAAAUAAAAEBFNheRM/AAAAAAAAAAQD" +
        "X0wEBmdvZXMgBAIgAQAAAAAAAAAAAA0AAAAHAAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAACAAAAAhwcm9jZXNzAAAAAA0AAAACYQAAAAANAAAAAmIAAAAADQAAAAZvd25lcgAAAAANAAAABHVp" +
        "ZAAAAAANAAAABHRpZAAAAAANAAAABnN0YWNrAAAAAA0AAAAFZnJvbQAAAAANAAAAAQAAAAVfRU5WAAgAAAAIAAAACQAVDwAAAEwCwAHBQgAABoNAAEHDAACAA4ACwQMBAAAEAANBBAEAgASAA8EEAQAABQAEXQOFBiQDAAFkQgAAJgCAAAUA" +
        "AAAEBFNheRM/AAAAAAAAAAQDX0wECWNoYW5nZXMgBAIgAQAAAAAAAAAAAA8AAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAJAAAACHByb2Nlc3MAAAAADwAAAAJhAAAAAA8A" +
        "AAACYgAAAAAPAAAABm93bmVyAAAAAA8AAAAEdWlkAAAAAA8AAAAEdGlkAAAAAA8AAAAEd2FzAAAAAA8AAAAEbm93AAAAAA8AAAAFZnJvbQAAAAAPAAAAAQAAAAVfRU5WCQAAAAUAAAABAAAABgAAAAYAAAAHAAAABwAAAAgAAAAIAAAACAAA" +
        "AAAAAAABAAAABV9FTlY=";

    //   function OnStackNumChanged(process, buff, owner, master, was, now) owner:Say(63, _L("stack " .. was .. " " .. now)) end
    //   function OnBuffEnd(process, buff, owner, master, why) owner:Say(63, _L("ends " .. why)) end
    const string Counted = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85MDAzNjEAAAAAAAAAAAABAgUAAAAsAAAACAAAgCxAAAAIAICAJgCAAAIAAAAEEk9uU3RhY2tOdW1DaGFuZ2VkBApPbkJ1ZmZFbmQBAAAAAQACAAAAAAEA" +
        "AAABAAAABgAOCwAAAIwBQAEBQgAARoJAAIHCAADAAgACAQMBAEADgAKdQgMFZAIAAaRBAAAmAIAABQAAAAQEU2F5Ez8AAAAAAAAABANfTAQHc3RhY2sgBAIgAQAAAAAAAAAAAAsAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAA" +
        "AAEAAAABAAAAAQAAAAYAAAAIcHJvY2VzcwAAAAALAAAABWJ1ZmYAAAAACwAAAAZvd25lcgAAAAALAAAAB21hc3RlcgAAAAALAAAABHdhcwAAAAALAAAABG5vdwAAAAALAAAAAQAAAAVfRU5WAAIAAAACAAAABQALCQAAAEwBQAHBQQAABoJA" +
        "AEHCAACAAgACXYKCBCQCAAFkQQAAJgCAAAQAAAAEBFNheRM/AAAAAAAAAAQDX0wEBmVuZHMgAQAAAAAAAAAAAAkAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAAFAAAACHByb2Nlc3MAAAAACQAAAAVidWZmAAAAAAkA" +
        "AAAGb3duZXIAAAAACQAAAAdtYXN0ZXIAAAAACQAAAAR3aHkAAAAACQAAAAEAAAAFX0VOVgUAAAABAAAAAQAAAAIAAAACAAAAAgAAAAAAAAABAAAABV9FTlY=";

    //   function OnBuffEnd(process, buff, owner, master, why) owner:Say(63, _L("leaves " .. why)) end
    const string Kept = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85MDAzNjIAAAAAAAAAAAABAgMAAAAsAAAACAAAgCYAgAABAAAABApPbkJ1ZmZFbmQBAAAAAQABAAAAAAEAAAABAAAABQALCQAAAEwBQAHBQQAABoJAAEHC" +
        "AACAAgACXYKCBCQCAAFkQQAAJgCAAAQAAAAEBFNheRM/AAAAAAAAAAQDX0wECGxlYXZlcyABAAAAAAAAAAAACQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAUAAAAIcHJvY2VzcwAAAAAJAAAABWJ1ZmYAAAAACQAA" +
        "AAZvd25lcgAAAAAJAAAAB21hc3RlcgAAAAAJAAAABHdoeQAAAAAJAAAAAQAAAAVfRU5WAwAAAAEAAAABAAAAAQAAAAAAAAABAAAABV9FTlY=";

    //   function OnSkillStart(process, skill, owner)
    //     owner:AddBuff(900361, nil, owner:GetUID(), 3)
    //     owner:AddBuff(900362)
    //   end
    const string Gives = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzYxAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQNT25Ta2lsbFN0YXJ0AQAAAAEAAQAAAAABAAAABAAAAAMACQsAAADMAEABQUEAAIQB" +
        "AADMgUAB5IEAAQHCAADkQAADzABAAUEBAQDkQIABJgCAAAUAAAAECEFkZEJ1ZmYTCb0NAAAAAAAEB0dldFVJRBMDAAAAAAAAABMKvQ0AAAAAAAAAAAAAAAAACwAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAADAAAAAwAAAAMAAAAE" +
        "AAAAAwAAAAhwcm9jZXNzAAAAAAsAAAAGc2tpbGwAAAAACwAAAAZvd25lcgAAAAALAAAAAAAAAAMAAAAEAAAAAQAAAAQAAAAAAAAAAQAAAAVfRU5W";

    //   function OnSkillStart(process, skill, owner) owner:RemoveBuffByTID(900361) end
    const string Takes = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzYyAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQNT25Ta2lsbFN0YXJ0AQAAAAEAAQAAAAABAAAAAQAAAAMABgQAAADMAEABQUEAAORA" +
        "gAEmAIAAAgAAAAQQUmVtb3ZlQnVmZkJ5VElEEwm9DQAAAAAAAAAAAAAAAAAEAAAAAQAAAAEAAAABAAAAAQAAAAMAAAAIcHJvY2VzcwAAAAAEAAAABnNraWxsAAAAAAQAAAAGb3duZXIAAAAABAAAAAAAAAADAAAAAQAAAAEAAAABAAAAAAAA" +
        "AAEAAAAFX0VOVg==";

    //   function OnSkillStart(process, skill, owner) owner:RemoveBuffByTID(900361, -1) end
    const string Empties = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzYzAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQNT25Ta2lsbFN0YXJ0AQAAAAEAAQAAAAABAAAAAQAAAAMABwUAAADMAEABQUEAAIGB" +
        "AADkQAACJgCAAAMAAAAEEFJlbW92ZUJ1ZmZCeVRJRBMJvQ0AAAAAABP//////////wAAAAAAAAAABQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAwAAAAhwcm9jZXNzAAAAAAUAAAAGc2tpbGwAAAAABQAAAAZvd25lcgAAAAAFAAAAAAAAAAMA" +
        "AAABAAAAAQAAAAEAAAAAAAAAAQAAAAVfRU5W";

    //   function OnSkillStart(process, skill, owner)
    //     owner:AddBuff(900361, true, owner:GetUID(), 1)
    //     owner:RemoveBuffByTID(900361, -1)
    //     owner:Say(63, _L("fixed " .. tostring(owner:HasBuff(900361))))
    //     owner:RemoveBuffByTID(900361, nil, true)
    //   end
    const string Fixes = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzY0AAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQNT25Ta2lsbFN0YXJ0AQAAAAEAAQAAAAABAAAABgAAAAMADB0AAADMAEABQUEAAIMB" +
        "gADMgUAB5IEAAQHCAADkQAADzABBAUFBAACBQQEA5EAAAsyAQQFBwQEAhgFCAMFBAgAGgkIATMJCAcFCAABkAoABJIIAAN0BggOkAQAB5EAAAMwAQQFBQQAAhAEAAMMBgADkQIACJgCAAAwAAAAECEFkZEJ1ZmYTCb0NAAAAAAAEB0dldFVJ" +
        "RBMBAAAAAAAAAAQQUmVtb3ZlQnVmZkJ5VElEE///////////BARTYXkTPwAAAAAAAAAEA19MBAdmaXhlZCAECXRvc3RyaW5nBAhIYXNCdWZmAQAAAAAAAAAAAB0AAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAADAAAA" +
        "AwAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAUAAAAFAAAABQAAAAUAAAAFAAAABgAAAAMAAAAIcHJvY2VzcwAAAAAdAAAABnNraWxsAAAAAB0AAAAGb3duZXIAAAAAHQAAAAEAAAAFX0VOVgMA" +
        "AAAGAAAAAQAAAAYAAAAAAAAAAQAAAAVfRU5W";

    //   function OnSkillStart(process, skill, owner)
    //     owner:AddBuff(900361, nil, owner:GetUID(), 1)
    //     local buff = owner:GetBuffByTID(900361)
    //     buff:SetStackNumber(0)
    //     buff:SetStackNumber(9)
    //     local ever = buff:GetRemainingTimeMS()
    //     buff:SetTotalTimeMS(5000)
    //     local five = buff:GetRemainingTimeMS()
    //     buff:SetTotalTimeMS(0)
    //     owner:Say(63, _L("time " .. ever .. " " .. (five > 4000 and five <= 5000 and 5 or five) .. " " .. buff:GetRemainingTimeMS() .. " stack " .. buff:GetStackNumber()))
    //   end
    const string Times = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzY1AAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQNT25Ta2lsbFN0YXJ0AQAAAAEAAQAAAAABAAAACwAAAAMAEzIAAADMAEABQUEAAIQB" +
        "AADMgUAB5IEAAQHCAADkQAADzABBAUFBAADkgIABDEHBAYGBAQAkQYABDEHBAYHBAQAkQYABDAHCASSBAAFMQcIBwYECAGRBgAFMAcIBZIEAAYxBwgEBggEApEGAAYzBQgEBAgMARkJDAIGCAwDAAgACAcMDACBAAYgeAAGAIYDCAh6AAIBB" +
        "QwQAYkMAAB4AAIBAA4ACgcMDAMwDwgHkgwABAYQEAEzExAFkhAABnUIEBWQCAAGkQQAAJgCAABQAAAAECEFkZEJ1ZmYTCb0NAAAAAAAEB0dldFVJRBMBAAAAAAAAAAQNR2V0QnVmZkJ5VElEBA9TZXRTdGFja051bWJlchMAAAAAAAAAABMJ" +
        "AAAAAAAAAAQTR2V0UmVtYWluaW5nVGltZU1TBA9TZXRUb3RhbFRpbWVNUxOIEwAAAAAAAAQEU2F5Ez8AAAAAAAAABANfTAQGdGltZSAEAiAToA8AAAAAAAATBQAAAAAAAAAECCBzdGFjayAED0dldFN0YWNrTnVtYmVyAQAAAAAAAAAAADIA" +
        "AAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAADAAAABAAAAAQAAAAEAAAABQAAAAUAAAAFAAAABgAAAAYAAAAHAAAABwAAAAcAAAAIAAAACAAAAAkAAAAJAAAACQAAAAoAAAAKAAAACgAAAAoAAAAKAAAACgAAAAoAAAAK" +
        "AAAACgAAAAoAAAAKAAAACgAAAAoAAAAKAAAACgAAAAoAAAAKAAAACgAAAAoAAAAKAAAACgAAAAoAAAAKAAAACwAAAAYAAAAIcHJvY2VzcwAAAAAyAAAABnNraWxsAAAAADIAAAAGb3duZXIAAAAAMgAAAAVidWZmCgAAADIAAAAFZXZlchIA" +
        "AAAyAAAABWZpdmUXAAAAMgAAAAEAAAAFX0VOVgMAAAALAAAAAQAAAAsAAAAAAAAAAQAAAAVfRU5W";

    static async Task Laws(CancellationToken stop)
    {
        const long pid = 84;
        const int Counts = 900361, Stays = 900362, Give = 900361, Take = 900362, Empty = 900363, Fix = 900364, Time = 900365;
        var sent = new List<object?[]>();
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { lock (sent) sent.Add(m); }, (_, _) => { }, id => id == pid ? new(5, 0, 0, 0, 0) : null, (_, _, _) => { },
            _ => Stats.Bare, _ => null, (_, type, frame) => { if (type == World.ScriptFrame) lock (sent) sent.Add(Pickle.Unpack(frame)); }, (_, _, _) => { }, _ => [pid]);
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", Give or Take or Empty or Fix or Time) => Row(("launch_time", 100L)),
            ("buff", Counts) => Row(("max_stack", 5L), ("die_clean", 1L), ("is_resetable", 1L)), ("buff", Stays) => Row(("max_stack", 1L), ("die_clean", 0L), ("is_resetable", 1L)),
            _ => null,
        };
        var mine = new Dictionary<string, string>
        {
            ["combat/passive/900360"] = Hears, ["combat/buff/900361"] = Counted, ["combat/buff/900362"] = Kept, ["combat/skill/900361"] = Gives, ["combat/skill/900362"] = Takes,
            ["combat/skill/900363"] = Empties, ["combat/skill/900364"] = Fixes, ["combat/skill/900365"] = Times,
        };
        Expect(fight.UsePrograms(true, new Library(name => mine.TryGetValue(name, out var code) ? Convert.FromBase64String(code) : null, RowOf)), "Regeln: eigene Programme");
        string[] Said() { lock (sent) return [.. sent.Where(m => m is [(long)World.ChatMessage, 63L, "", LText, ..]).Select(m => ((LText)m[3]!).Code[3..^2])]; }
        async Task<string> Does(int skill)
        {
            lock (sent) sent.Clear();
            var body = new byte[45];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            fight.Cast(pid, new(5, 0, 0, 0, 0), new World.Cast(skill, 0, body));
            await Comes(() => Said().Length > 0, 5000);
            await Task.Delay(150, stop);
            return string.Join(", ", Said());
        }
        fight.Know(pid, new("Law", 4, 0, Levels.Last, 1, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>()));
        fight.Learn(pid, new([900360]));

        string said = await Does(Give);
        Expect(said.Contains($"comes {Counts} 3 {pid}") && said.Contains("stack 0 3") && said.Contains($"changes {Counts} 0 3 {pid}"), $"Regeln: was ein neuer Buff mitgibt ({said})");
        said = await Does(Take);
        Expect(said == $"stack 3 2, changes {Counts} 3 2 {pid}" && fight.StacksOf(pid, Counts) == 2, $"Regeln: ohne Zahl nimmt ein Programm eine Lage, nicht alle ({said})");
        said = await Does(Empty);
        Expect(said.Contains("stack 2 0") && said.EndsWith("ends 0") && said.Contains($"goes {Counts} 2 {pid}") && fight.StacksOf(pid, Counts) == 0, $"Regeln: unter 0 nimmt es alle, Grund 0 ({said})");
        said = await Does(Fix);
        Expect(said.Contains("fixed true") && said.EndsWith("ends 1") && fight.StacksOf(pid, Counts) == 0, $"Regeln: ein fester Buff geht nur endgültig, Grund 1 ({said})");
        said = await Does(Time);
        Expect(said.Contains("time -1 5 -1 stack 5"), $"Regeln: Zeit für immer und auf Zeit, höchstens so viele Lagen ({said})");
        lock (sent) sent.Clear();
        fight.Fall(pid);
        said = string.Join(", ", Said());
        Expect(said.Contains("ends 5") && !said.Contains("leaves") && fight.StacksOf(pid, Stays) == 1, $"Regeln: was für immer zu ihm gehört, bleibt, wenn er fällt ({said})");
        Expect(fight.Rise(pid) && fight.StacksOf(pid, Stays) == 1, "Regeln: und ist danach noch da");
        fight.UsePrograms(false);

        // Long effects while the player is away: for one the time stands still, for one it goes on, one ends, one is too short to matter
        (int Tid, int Time, int Offline)[] away = [(900371, 120_000, 0), (900372, 120_000, 1), (900373, 120_000, 2), (900374, 20_000, 0)];
        foreach (var (tid, time, offline) in away) { Combat.Learn(tid, new(time, 3, 0, true, [], Offline: offline)); fight.Endow(pid, tid, tid == 900371 ? 2 : 1); }
        var kept = fight.Carried(pid);
        static LuaTable? Of(LuaTable all, long tid) => all.Array.OfType<LuaTable>().FirstOrDefault(x => Equals(x.Array[0], tid));
        fight.Left(pid);
        bool gone = away.All(b => fight.StacksOf(pid, b.Tid) == 0);
        await Task.Delay(1200, stop);
        fight.CarryBack(pid, kept);
        var back = fight.Carried(pid);
        Expect(gone && kept.Array.Count == 2 && away.Select(b => fight.StacksOf(pid, b.Tid)).SequenceEqual([2, 1, 0, 0]), $"Regeln: lange Buffs warten, bis der Spieler wiederkommt ({kept.Array.Count})");
        long before = (long)Of(kept, 900371)!.Array[2]!, later = (long)Of(back, 900371)!.Array[2]!, was = (long)Of(kept, 900372)!.Array[3]!, now = (long)Of(back, 900372)!.Array[3]!;
        Expect(Math.Abs(before - later) < 200 && Math.Abs(was - now) < 200, $"Regeln: bei einem steht die Zeit solange still, beim anderen läuft sie weiter ({before}, {later}, {was - now})");

        // Charges that only other skills give: ten for each use, twenty at most
        var cooling = new Cooldowns();
        var given = new Combat.Charge(900370, 20, -1, 10);
        Expect(!given.Returns && cooling.Recharge(pid, given, -12) is [(int)Cooldowns.SomeCharges, LuaTable told] && told[900370] is LuaTable { Hash.Count: 1 } only && only["curr_layer"] is 8, "Regeln: diese Ladungen haben keine Uhr");
        await Task.Delay(700, stop);
        Expect(cooling.Charged(pid, given) == (8, 0) && cooling.Recharge(pid, given, 1) is not null && cooling.Charged(pid, given).Left == 9, "Regeln: sie kommen nicht von allein, nur von anderen Fähigkeiten");

        // Skills that rest together, by the numbers of the game
        if (Combat.SharedBy(1063028).FirstOrDefault() is not (> 0 and var group, > 500 and var rest) || !Combat.SharingWith(1063026).Contains(group)) { Console.WriteLine("     ohne gemeinsame Pausen: der Inhalt ist älter"); return; }
        var perks = new Perks([]);
        Expect(cooling.Use(pid, 1063026, perks) is null, "Regeln: die erste ist bereit");
        var shared = cooling.Share(pid, group, rest);
        long until = (long)shared[3]!;
        Expect(Equals(shared[0], Cooldowns.Together) && Equals(shared[1], group) && until - (long)shared[2]! == rest, "Regeln: eine gemeinsame Pause beginnt (780)");
        Expect(cooling.Use(pid, 1063026, perks) is [(int)Cooldowns.One, pid, 1063026, long end] && end == until, "Regeln: solange geht keine der Fähigkeiten");
        await Task.Delay(rest, stop);
        Expect(cooling.Use(pid, 1063026, perks) is null, "Regeln: danach wieder");

        // A skill with a bar: broken off it is as ready as before, only a full bar makes it rest
        int slow = Combat.AllOf(4).First(s => !s.Passive && Combat.CooldownOf(s.Id) > 5000 && Combat.ChargeOf(s.Id) is null && !Combat.SharingWith(s.Id).Any()).Id;
        Expect(cooling.Use(pid, slow, perks, bar: true) is null && cooling.Use(pid, slow, perks, bar: true) is not null, "Regeln: während die Leiste läuft, zählt die Fähigkeit als benutzt");
        cooling.Filled(pid, slow, false);
        Expect(cooling.Left(pid, slow) == 0 && cooling.Use(pid, slow, perks, bar: true) is null, "Regeln: abgebrochen ist sie wieder bereit");
        await Task.Delay(60, stop);
        long early = cooling.Left(pid, slow);
        cooling.Filled(pid, slow, true);
        Expect(cooling.Left(pid, slow) > early, "Regeln: ihre Pause beginnt erst mit der vollen Leiste");
    }
}
