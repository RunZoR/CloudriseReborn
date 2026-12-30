using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>What programs wait for and what holds while a skill runs: targets, shields, charges, control that is refused. The programs are our own, compiled like those in SelfTest.Programs.cs.</summary>
static partial class SelfTest
{
    //   function OnPassiveSkillStart(process, passive, owner)
    //     process:RegActorPropertyChanged(owner, 185, "OnTarget")
    //     process:RegActorPropertyChanged(owner, 299, "OnShield")
    //     process:RegActorPropertyChanged(owner, 767, "OnCost")
    //     process:RegActorPropertyChanged(owner, 1396, "OnCharges")
    //     process:RegEvent(owner, 344, "OnStunned")
    //     process:RegEvent(owner, 30, "OnRefused")
    //     process:RegEvent(owner, 80, "OnTalents")
    //     owner:AddPassiveSkill(900331)
    //     GetPlayerByActor(owner):StudySkill(900341)
    //   end
    //   function OnTarget(process, a, b, owner, was, now) owner:Say(63, _L("target " .. now)) end
    //   function OnShield(process, a, b, owner, was, now) owner:Say(63, _L("shield " .. math.floor(now))) end
    //   function OnCost(process, a, b, owner, was, now) owner:Say(63, _L("cost " .. now)) end
    //   function OnStunned(process, a, b, owner, was, now) owner:Say(63, _L("stunned " .. now)) end
    //   function OnRefused(process, a, b, owner, why, buff, from) owner:Say(63, _L("refused " .. buff)) end
    //   function OnTalents(process, a, b, owner) owner:Say(63, _L("talents")) end
    //   function OnCharges(process, a, b, owner, was, now)
    //     owner:Say(63, _L("charges " .. now[900350].curr_layer))
    //     if now[900350].curr_layer < 1 then owner:AddChargeLayers(900350, 1) end
    //   end
    const string Listens = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAF0Bjb21iYXQvcGFzc2l2ZS85MDAzMzAAAAAAAAAAAAABAhEAAAAsAAAACAAAgCxAAAAIAICALIAAAAgAAIEswAAACACAgSwAAQAIAACCLEABAAgAgIIsgAEACAAAgyzAAQAIAICD" +
        "JgCAAAgAAAAEFE9uUGFzc2l2ZVNraWxsU3RhcnQECU9uVGFyZ2V0BAlPblNoaWVsZAQHT25Db3N0BApPblN0dW5uZWQECk9uUmVmdXNlZAQKT25UYWxlbnRzBApPbkNoYXJnZXMBAAAAAQAIAAAAAAEAAAALAAAAAwAILQAAAMwAQABAAQAB" +
        "gUEAAMGBAADkQIACzABAAEABAAGBwQAAwQEBAORAgALMAEAAQAEAAYFBAQDBgQEA5ECAAswAQABAAQABgcEBAMEBAgDkQIACzEBCAEABAAGBgQIAwcECAORAgALMQEIAQAEAAYEBAwDBQQMA5ECAAsxAQgBAAQABgYEDAMHBAwDkQIACzABE" +
        "AUFBBADkQIABxoBEAAABAAHkgAABzMDEAUEBBQDkQIABJgCAABUAAAAEGFJlZ0FjdG9yUHJvcGVydHlDaGFuZ2VkE7kAAAAAAAAABAlPblRhcmdldBMrAQAAAAAAAAQJT25TaGllbGQT/wIAAAAAAAAEB09uQ29zdBN0BQAAAAAAAAQKT25D" +
        "aGFyZ2VzBAlSZWdFdmVudBNYAQAAAAAAAAQKT25TdHVubmVkEx4AAAAAAAAABApPblJlZnVzZWQTUAAAAAAAAAAECk9uVGFsZW50cwQQQWRkUGFzc2l2ZVNraWxsE+u8DQAAAAAABBFHZXRQbGF5ZXJCeUFjdG9yBAtTdHVkeVNraWxsE/W8" +
        "DQAAAAAAAQAAAAAAAAAAAC0AAAACAAAAAgAAAAIAAAACAAAAAgAAAAMAAAADAAAAAwAAAAMAAAADAAAABAAAAAQAAAAEAAAABAAAAAQAAAAFAAAABQAAAAUAAAAFAAAABQAAAAYAAAAGAAAABgAAAAYAAAAGAAAABwAAAAcAAAAHAAAABwAA" +
        "AAcAAAAIAAAACAAAAAgAAAAIAAAACAAAAAkAAAAJAAAACQAAAAoAAAAKAAAACgAAAAoAAAAKAAAACgAAAAsAAAADAAAACHByb2Nlc3MAAAAALQAAAAhwYXNzaXZlAAAAAC0AAAAGb3duZXIAAAAALQAAAAEAAAAFX0VOVgAMAAAADAAAAAYA" +
        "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";

    //   function OnPassiveSkillStart(process, passive, owner) owner:Say(63, _L("taught")) end
    //   function OnPassiveSkillEnd(process, passive, owner) owner:Say(63, _L("forgotten")) end
    const string Taught = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAF0Bjb21iYXQvcGFzc2l2ZS85MDAzMzEAAAAAAAAAAAABAgUAAAAsAAAACAAAgCxAAAAIAICAJgCAAAIAAAAEFE9uUGFzc2l2ZVNraWxsU3RhcnQEEk9uUGFzc2l2ZVNraWxsRW5k" +
        "AQAAAAEAAgAAAAABAAAAAQAAAAMACAcAAADMAEABQUEAAIaBQADBwQAApAEAAeRAAAAmAIAABAAAAAQEU2F5Ez8AAAAAAAAABANfTAQHdGF1Z2h0AQAAAAAAAAAAAAcAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAwAAAAhwcm9j" +
        "ZXNzAAAAAAcAAAAIcGFzc2l2ZQAAAAAHAAAABm93bmVyAAAAAAcAAAABAAAABV9FTlYAAgAAAAIAAAADAAgHAAAAzABAAUFBAACGgUAAwcEAAKQBAAHkQAAAJgCAAAQAAAAEBFNheRM/AAAAAAAAAAQDX0wECmZvcmdvdHRlbgEAAAAAAAAA" +
        "AAAHAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAMAAAAIcHJvY2VzcwAAAAAHAAAACHBhc3NpdmUAAAAABwAAAAZvd25lcgAAAAAHAAAAAQAAAAVfRU5WBQAAAAEAAAABAAAAAgAAAAIAAAACAAAAAAAAAAEAAAAFX0VOVg==";

    //   function OnSkillRequire(skill, owner) skill:GetCustomData().energy = owner:GetPropertyValue(301) end
    //   function OnSkillStart(process, skill, owner)
    //     process:AddPropScope(owner, nil, 0, 767, 0.5)
    //     owner:Say(63, _L("begins with " .. math.floor(skill:GetCustomData().energy) .. " and " .. owner:GetPropertyValue(1396)[900350].curr_layer))
    //   end
    //   function OnLaunchStart(process, skill, owner)
    //     owner:AddBuffExtendTime(1080017, nil, owner:GetUID(), 1)
    //     owner:AddBuffExtendTime(1080017, nil, owner:GetUID(), 2, 3000)
    //   end
    const string Lasts = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzQxAAAAAAAAAAAAAQIHAAAALAAAAAgAAIAsQAAACACAgCyAAAAIAACBJgCAAAMAAAAED09uU2tpbGxSZXF1aXJlBA1PblNraWxsU3RhcnQEDk9u" +
        "TGF1bmNoU3RhcnQBAAAAAQADAAAAAAEAAAABAAAAAgAGBwAAAIwAQACkgAABzIDAAEHBAADkgIABisCAgCYAgAAEAAAABA5HZXRDdXN0b21EYXRhBAdlbmVyZ3kEEUdldFByb3BlcnR5VmFsdWUTLQEAAAAAAAAAAAAAAAAAAAcAAAABAAAA" +
        "AQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAgAAAAZza2lsbAAAAAAHAAAABm93bmVyAAAAAAcAAAAAAAAAAAIAAAAFAAAAAwANGwAAAMwAQABAAQABhAEAAMFBAAABggAAQcIAAORAgAPMAEEBQUEBAIaBQQDBwQEABgJCAAdCQgRMgsIAZIIA" +
        "AUfCwgQkggABQQIDAIxCQwEBgwMApIKAAYfCQwWHAkQF3YGCA6QBAAHkQAAAJgCAABEAAAAEDUFkZFByb3BTY29wZRMAAAAAAAAAABP/AgAAAAAAAAMAAAAAAADgPwQEU2F5Ez8AAAAAAAAABANfTAQNYmVnaW5zIHdpdGggBAVtYXRoBAZm" +
        "bG9vcgQOR2V0Q3VzdG9tRGF0YQQHZW5lcmd5BAYgYW5kIAQRR2V0UHJvcGVydHlWYWx1ZRN0BQAAAAAAABP+vA0AAAAAAAQLY3Vycl9sYXllcgEAAAAAAAAAAAAbAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAAAwAAAAQAAAAEAAAABAAA" +
        "AAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAFAAAAAwAAAAhwcm9jZXNzAAAAABsAAAAGc2tpbGwAAAAAGwAAAAZvd25lcgAAAAAbAAAAAQAAAAVfRU5WAAYAAAAJAAAA" +
        "AwAKEAAAAMwAQAFBQQAAhAEAAMyBQAHkgQABAcIAAORAAAPMAEABQUEAAIQBAADMgUAB5IEAAQECAQBBQgEA5ECAAyYAgAAGAAAABBJBZGRCdWZmRXh0ZW5kVGltZRPRehAAAAAAAAQHR2V0VUlEEwEAAAAAAAAAEwIAAAAAAAAAE7gLAAAA" +
        "AAAAAAAAAAAAAAAQAAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAABwAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACQAAAAMAAAAIcHJvY2VzcwAAAAAQAAAABnNraWxsAAAAABAAAAAGb3duZXIAAAAAEAAAAAAAAAAHAAAA" +
        "AQAAAAEAAAAFAAAAAgAAAAkAAAAGAAAACQAAAAAAAAABAAAABV9FTlY=";

    static async Task Listening(CancellationToken stop)
    {
        const long pid = 83;
        const int Runs = 900341, Group = 900350, Petal = 1080017, Stun = 16;
        if (Buffs.KindOf(Petal) is not { Stacks: >= 5, Time: 6000 } || Buffs.KindOf(Stun) is not { Control: 2 }) { Console.WriteLine("     ohne Programme, die warten: dem Inhalt fehlen die Buffs"); return; }
        var sent = new List<object?[]>();
        var purse = new Resources(4, false);
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { lock (sent) sent.Add(m); }, (_, _) => { }, id => id == pid ? new(5, 0, 0, 0, 0) : null, (_, _, _) => { },
            _ => Stats.Bare, id => id == pid ? purse : null, (_, type, frame) => { if (type == World.ScriptFrame) lock (sent) sent.Add(Pickle.Unpack(frame)); }, (_, _, _) => { }, _ => [pid]);
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", Runs) => Row(("launch_time", 500L), ("group", (long)Group), ("charge_cost", 1L), ("duration_effects_type1", 9L), ("duration_effects_params1", new Lua.Table()), ("duration_effects_type2", 11L),
                ("duration_effects_params2", Lua.Table.Of(Buffs.Guard, 0.5))),
            ("charge", Group) => Row(("max_layer_num", 2L), ("layer_charge_time", 45_000L)),
            ("buff", Petal) => Row(("duration", 6000L), ("max_stack", 5L)), ("buff", Stun) => Row(("duration", 1000L), ("max_stack", 1L)),
            _ => null,
        };
        var mine = new Dictionary<string, string> { ["combat/passive/900330"] = Listens, ["combat/passive/900331"] = Taught, ["combat/skill/900341"] = Lasts };
        Expect(fight.UsePrograms(true, new Library(name => mine.TryGetValue(name, out var code) ? Convert.FromBase64String(code) : null, RowOf)), "Warten: eigene Programme");
        async Task<bool> Until(Func<bool> done, int ms = 3000) { for (int i = 0; i < ms / 10 && !done(); i++) await Task.Delay(10, stop); return done(); }
        string[] Said() { lock (sent) return [.. sent.Where(m => m is [(long)World.ChatMessage, 63L, "", LText, ..]).Select(m => ((LText)m[3]!).Code[3..^2])]; }
        async Task<bool> Says(string text) => await Until(() => Said().Contains(text));
        void Talents(int pick) => fight.Know(pid, new("Ear", 4, 0, Levels.Last, 1, new Dictionary<long, int> { [1] = pick }, new LuaTable(), new Dictionary<(int, bool), int>()));
        var skills = new List<(long, int, bool)>();
        fight.Taught = (who, skill, knows) => skills.Add((who, skill, knows));

        Talents(1);
        fight.Learn(pid, new([900330]));
        Expect(await Says("taught") && skills.SequenceEqual([(pid, Runs, true)]), "Warten: ein Passiv bringt ein anderes und eine Fähigkeit bei");
        fight.Chose(pid, 0, 77);
        Expect(await Says("target 77"), "Warten: wen der Spieler anwählt (185)");
        Talents(2);
        fight.Learn(pid, new([900330]));
        Expect(await Says("talents") && !Said().Contains("forgotten"), "Warten: andere Talente, und was beigebracht ist, bleibt");
        fight.ShieldForTest(pid, Petal, 250);
        Expect(await Says("shield 250"), "Warten: was der Schild wert ist (299)");

        // One of two charges is gone. While the skill begins it still counts as there, afterwards none is left, and the passive gives one back.
        fight.Cooling.Recharge(pid, new(Group, 2, 45_000, 1), -2);
        var body = new byte[45];
        BinaryPrimitives.WriteInt32LittleEndian(body, Runs);
        fight.Cast(pid, new(5, 0, 0, 0, 0), new World.Cast(Runs, 0, body));
        Expect(await Says($"begins with {(long)purse.Qi} and 1") && await Says("charges 0") && fight.Cooling.Charged(pid, new(Group, 2, 45_000, 1)).Left == 1, $"Warten: Ladungen und was die Prüfung sich merkt ({string.Join(", ", Said())})");
        Expect(await Says("cost 0.5") && fight.Adds(pid, Buffs.Guard) == 0.5, "Dauer: solange die Fähigkeit läuft, kommt nur die Hälfte an");
        fight.GiveKnown(pid, Stun);
        Expect(await Says("refused 16") && !Said().Contains("stunned 1"), "Dauer: und nichts hält ihn auf");
        Expect(await Until(() => fight.Adds(pid, Buffs.Guard) == 0) && await Says("cost 0.0"), "Dauer: danach ist alles wie vorher");
        fight.GiveKnown(pid, Stun);
        Expect(await Says("stunned 1") && await Says("stunned 0"), "Warten: betäubt und wieder frei (254)");
        object?[]? prolonged;
        lock (sent) prolonged = sent.LastOrDefault(m => Equals(m[0], Buffs.Begin) && Equals(m[10], Petal));
        Expect(prolonged?[4] is int and > 13_000 and <= 15_000 && fight.StacksOf(pid, Petal) == 4, $"Dauer: ein Buff wird verlängert statt neu begonnen ({fight.StacksOf(pid, Petal)}, {(prolonged is null ? "-" : prolonged[4])})");
        fight.Learn(pid, new([]));
        Expect(await Says("forgotten"), "Warten: mit dem Lehrer geht auch das Beigebrachte");
        fight.UsePrograms(false);
    }
}
