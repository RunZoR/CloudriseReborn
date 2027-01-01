namespace CloudriseReborn;

/// <summary>
/// Players with another body, what a healer drives out, a skill the client asks for instead of beginning it, and two bosses who are stronger side by side. The programs are our
/// own, written for this test and compiled like those in SelfTest.Programs.cs. The source stands above each.
/// </summary>
static partial class SelfTest
{
    // buff 900601
    //   function OnBuffEnd(process, buff, owner, master, why) owner:SetPropertyValue(768, why) end
    const string HearsWhy = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFEBjb21iYXQvYnVmZi85MDA2MDEAAAAAAAAAAAABAgMAAAAsAAAACAAAgCYAgAABAAAABApPbkJ1ZmZFbmQBAAAAAQABAAAAAAEAAAABAAAABQAJBQAAAEwBQAHBQQAAAAIAAmRB" +
        "AAImAIAAAgAAAAQRU2V0UHJvcGVydHlWYWx1ZRMAAwAAAAAAAAAAAAAAAAAABQAAAAEAAAABAAAAAQAAAAEAAAABAAAABQAAAAhwcm9jZXNzAAAAAAUAAAAFYnVmZgAAAAAFAAAABm93bmVyAAAAAAUAAAAHbWFzdGVyAAAAAAUAAAAEd2h5" +
        "AAAAAAUAAAAAAAAAAwAAAAEAAAABAAAAAQAAAAAAAAABAAAABV9FTlY=";

    // skill 900322
    //   function OnLaunchStart(process, skill, owner)
    //     owner:RemoveBuffByTID(900602)
    //     return false
    //   end
    const string TurnsBack = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzIyAAAAAAAAAAAAAQIDAAAALAAAAAgAAIAmAIAAAQAAAAQOT25MYXVuY2hTdGFydAEAAAABAAEAAAAAAQAAAAQAAAADAAYGAAAAzABAAUFBAADk" +
        "QIABwwAAAOYAAAEmAIAAAgAAAAQQUmVtb3ZlQnVmZkJ5VElEE/q9DQAAAAAAAAAAAAAAAAAGAAAAAgAAAAIAAAACAAAAAwAAAAMAAAAEAAAAAwAAAAhwcm9jZXNzAAAAAAYAAAAGc2tpbGwAAAAABgAAAAZvd25lcgAAAAAGAAAAAAAAAAMA" +
        "AAAEAAAAAQAAAAQAAAAAAAAAAQAAAAVfRU5W";

    // buff 1129901, with a number the classes have
    //   function OnBuffStart(process, buff, owner) owner:SetPropertyValue(27, 1025) end
    //   function OnBuffEnd(process, buff, owner) owner:SetPropertyValue(27, 1023) end
    const string StandsOtherwise = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvYnVmZi8xMTI5OTAxAAAAAAAAAAAAAQIFAAAALAAAAAgAAIAsQAAACACAgCYAgAACAAAABAxPbkJ1ZmZTdGFydAQKT25CdWZmRW5kAQAAAAEAAgAAAAABAAAAAQAAAAMABwUAAADMAEABQUEAAIGBAADkQAACJgCAAAMA" +
        "AAAEEVNldFByb3BlcnR5VmFsdWUTGwAAAAAAAAATAQQAAAAAAAAAAAAAAAAAAAUAAAABAAAAAQAAAAEAAAABAAAAAQAAAAMAAAAIcHJvY2VzcwAAAAAFAAAABWJ1ZmYAAAAABQAAAAZvd25lcgAAAAAFAAAAAAAAAAACAAAAAgAAAAMABwUAAADMAEABQUEAAIGBAADkQAACJgCAAAMAAAAEEVNl" +
        "dFByb3BlcnR5VmFsdWUTGwAAAAAAAAAT/wMAAAAAAAAAAAAAAAAAAAUAAAACAAAAAgAAAAIAAAACAAAAAgAAAAMAAAAIcHJvY2VzcwAAAAAFAAAABWJ1ZmYAAAAABQAAAAZvd25lcgAAAAAFAAAAAAAAAAUAAAABAAAAAQAAAAIAAAACAAAAAgAAAAAAAAABAAAABV9FTlY=";

    static async Task Forms(CancellationToken stop)
    {
        // A skill the client asks for (112) reads like one it has begun: with a chosen place that one counts, otherwise where the player stands
        var asked = World.Cast.Asked(900321, 5, new(0, 100, 200, 300, 40), new(0, 1, 2, 3, 90), new LuaTable().Set("nIndex", 3L), 77);
        var plain = World.Cast.Asked(900321, 5, null, new(0, 1, 2, 3, 90), null, 78);
        Expect(asked.Checked() is not null && asked.Aim() is (100, 200, 300, { } with) && with["nIndex"] is 3L && asked.Seed == 77 && plain.Aim() is (1, 2, 3, _) && plain.Seed == 78
            && World.Casting(9, Place.Birth, plain, 1_800_000_000_000).Length == World.Casting(9, Place.Birth, 900321, 5, Place.Birth).Length, "Gestalt: um was der Client bittet, sieht aus wie eine eigene Fähigkeit");

        const long pid = 78;
        var at = new Place(5, 0, 0, 0, 0);
        var purse = new Resources(3, false);
        var (his, seen, shown) = (new List<byte[]>(), new List<byte[]>(), new List<byte[]>());
        var fight = new Fight((_, who, type, frame) => { if (who == pid && type == World.SyncUpdate) lock (seen) seen.Add(frame); }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => purse,
            (_, type, frame) => { if (type == World.SyncUpdate) lock (his) his.Add(frame); }, (_, _, frames) => { foreach (var (type, frame) in frames) if (type == World.SyncUpdate) lock (shown) shown.Add(frame); }, _ => [pid]);
        var enemy = fight.Add(new Quests.Npc(615, 900078, 100, 0, 0, 0, [], Levels.Last), 5);
        enemy.Hp = 1e9;
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        static Lua.Table By(params (long At, object? Value)[] all) { var t = new Lua.Table(); foreach (var (n, value) in all) t[n] = value; return t; }
        var mine = new Dictionary<string, byte[]> { ["combat/buff/900601"] = Convert.FromBase64String(HearsWhy), ["combat/skill/900322"] = Convert.FromBase64String(TurnsBack), ["combat/buff/1129901"] = Convert.FromBase64String(StandsOtherwise) };
        Expect(fight.UsePrograms(true, new Library(mine.GetValueOrDefault, (kind, id) => (kind, id) switch
        {
            ("skill", 900321) => Row(("cast_target_relation", 2L), ("cast_distance", 2500L), ("launch_time", 20L), ("ie_id", Lua.Table.Of(900121L)), ("ie_time", Lua.Table.Of(0L))),
            ("skill", 900322) => Row(("launch_time", 20L)),
            ("skill", 900325) => Row(("cast_target_relation", 1L), ("cast_distance", 2500L), ("sing_time", 400L), ("launch_time", 1600L), ("ie_id", Lua.Table.Of(900122L)), ("ie_time", Lua.Table.Of(1200L))),
            ("skill", 900324) => Row(("cast_target_relation", 1L), ("cast_distance", 2500L), ("launch_time", 20L), ("ie_id", Lua.Table.Of(900122L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900121) => Row(("IFF", 2L), ("target_require", 2L), ("target_relation", 2L), ("range_type", 1L), ("addition_result1", 9L)),
            ("effect", 900122) => Row(("effect_type", 4L), ("IFF", 1L), ("target_relation", 1L), ("range_type", 1L), ("ratio1", 1.0), ("resource", 1L)),
            ("buff", 900601) => Row(("max_stack", 3L), ("stack_lose_on_driven_out", -1L)),
            ("buff", 900602) => Row(("max_stack", 1L), ("type", 10L), ("allow_manully_remove", true), ("transform_params", By((1, "fuchs"), (2, 1042L), (12, 1043L))), ("action_bar_params", By((1, 154L)))),
            ("buff", 900603) => Row(("max_stack", 5L), ("stack_lose_on_driven_out", 1L)),
            ("buff", 900604) => Row(("max_stack", 1L)),
            ("buff", 1129901) => Row(("max_stack", 1L), ("allow_manully_remove", true)),
            ("buff", 1082001) => Row(("max_stack", 1L)),
            ("bar", 154) => Row(("exit_enabled", true), ("skill_list", By((1, 900323L), (2, 900322L), (900323, 1L), (900322, 2L)))),
            _ => null,
        })), "Gestalt: die Programme laufen");
        World.Cast Using(int skill, long target) { var body = new byte[45]; System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, skill); return new(skill, target, body); }
        async Task<bool> Until(Func<bool> done) { for (int i = 0; i < 200 && !done(); i++) await Task.Delay(10, stop); return done(); }
        static bool Got(List<byte[]> all, byte[] frame) { lock (all) return all.Any(f => f.AsSpan().SequenceEqual(frame)); }
        int Stacks(int buff) => fight.StacksOf(pid, buff);

        // A healer drives out what the table says, so many stacks as it says, and the program of the buff hears why
        fight.GiveKnown(pid, 900601);
        for (int i = 0; i < 3; i++) fight.GiveKnown(pid, 900603);
        fight.GiveKnown(pid, 900604);
        Expect(Stacks(900601) == 1 && Stacks(900603) == 3 && Stacks(900604) == 1, "Austreiben: vorher trägt er alle drei");
        fight.Cast(pid, at, Using(900321, pid));
        Expect(await Until(() => Stacks(900601) == 0) && Stacks(900603) == 2 && Stacks(900604) == 1 && purse.Points == 2, $"Austreiben: eines ist weg, eines verliert einen Stapel, eines bleibt, und das Programm hört den Grund: {purse.Points}");

        // Another body with a bar of its own. Everybody sees the body, only he gets the bar, and his companion waits
        byte[] fox = World.Shape(pid, "fuchs", 1042), own = World.Shape(pid, "", 0), bar = World.OtherBar(pid, 154, [900323, 900322]), usual = World.OtherBar(pid, 0, []);
        Expect(!fight.Lends(pid, 900323) && fight.BarOf(pid) == 0 && !fight.LeaveForm(pid), "Gestalt: vorher hat er seine eigene");
        fight.GiveKnown(pid, 1082001);
        fight.GiveKnown(pid, 900602);
        Expect(Got(seen, fox) && Got(his, bar) && !Got(seen, bar) && fight.BarOf(pid) == 154 && fight.Lends(pid, 900323) && !fight.Lends(pid, 900324) && Stacks(1082001) == 0, "Gestalt: Körper für alle, die Leiste nur für ihn, das Begleittier wartet");
        fight.Show(pid + 1, pid);
        Expect(Got(shown, fox) && !Got(shown, bar), "Gestalt: wer später kommt, sieht sie auch");
        fight.Show(pid, pid);
        Expect(Got(shown, bar), "Gestalt: auf einer anderen Karte hat er seine Leiste wieder");
        fight.Cast(pid, at, Using(900324, enemy.Npc.Uid));
        Expect(await Until(() => Got(seen, World.Stance(pid, 1043))), "Gestalt: im Kampf bewegt sie sich anders");
        fight.Cast(pid, at, Using(900322, pid));
        Expect(await Until(() => Got(seen, own)) && Got(his, usual) && fight.BarOf(pid) == 0 && !fight.Lends(pid, 900323) && Stacks(900602) == 0 && Stacks(1082001) == 1, "Gestalt: eine Fähigkeit der Leiste beendet sie, und das Begleittier kommt wieder");
        void Clear() { lock (his) his.Clear(); }
        Clear();
        fight.GiveKnown(pid, 900602);
        Expect(fight.LeaveForm(pid) && Got(his, usual) && Stacks(900602) == 0, "Gestalt: der Knopf neben der Leiste auch (14)");
        Clear();
        fight.GiveKnown(pid, 900602);
        Expect(!fight.EndByHand(pid, fight.UidOf(pid, 900604)) && fight.EndByHand(pid, fight.UidOf(pid, 900602)) && Got(his, usual) && Stacks(900604) == 1, "Gestalt: ein Klick auf den Buff auch, wenn seine Tabelle es erlaubt (96)");

        // The Fox Mage keeps her body when she takes the nature of a fox, but she stands another way in a fight, for everybody and for who comes later
        byte[] asFox = World.Look(pid, 27, 1025L), usually = World.Look(pid, 27, 1023L);
        fight.GiveKnown(pid, 1129901);
        bool stands = await Until(() => Got(seen, asFox)) && !Got(seen, usually);
        lock (shown) shown.Clear();
        fight.Show(pid + 1, pid);
        Expect(stands && Got(shown, asFox), "Haltung: ein Zustand der Klasse gibt ihr im Kampf eine andere, auch wer später kommt, sieht sie");
        Expect(fight.EndByHand(pid, fight.UidOf(pid, 1129901)) && await Until(() => Got(seen, usually)), "Haltung: danach steht sie wieder wie immer");

        // A skill the player breaks off himself (461) does nothing, but what has left his hands arrives
        await Task.Delay(300, stop);
        double whole = enemy.Hp;
        fight.Cast(pid, at, Using(900325, enemy.Npc.Uid));
        await Task.Delay(150, stop);
        fight.BreakOff(pid, 3);
        await Task.Delay(2200, stop); // longer than the hit takes
        bool spared = enemy.Hp == whole;
        fight.Cast(pid, at, Using(900325, enemy.Npc.Uid));
        await Task.Delay(1000, stop); // it left after 400 ms and arrives after 1600, so a busy computer has room on both sides
        fight.BreakOff(pid, 3);
        Expect(spared && await Until(() => enemy.Hp < whole), "Abbrechen: beim Zaubern trifft es nicht, nach dem Loslassen schon (461)");
    }
}
