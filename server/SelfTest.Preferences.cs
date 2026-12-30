namespace CloudriseReborn;

static partial class SelfTest
{
    static async Task Preferences(Peer c, long pid)
    {
        Task Send(params object?[] values) => c.Send(World.ClientScript, Pickle.Pack(values));
        async Task<byte[]> Next(int type, int message = 0)
        {
            while (true)
            {
                var frame = await c.Next();
                if (c.LastType == type && (type != World.ScriptFrame || Id(frame) == message)) return frame;
            }
        }

        async Task Prop(int message, int property, object value, params object?[] values)
        {
            await Send([message, .. values]);
            var update = await Next(World.SyncUpdate);
            Expect(update.AsSpan().SequenceEqual(World.Preference(pid, property, value)), $"Einstellung {property} kommt sofort bei der eigenen Figur an");
        }

        var game = new LuaTable().Set("Version", 13L).Set("CameraSensX", 64L).Set("tShortcutBar", new LuaTable(new LuaTable().Set("isSingle", true)));
        var chat = new LuaTable().Set("version", 3L).Set("baseSetting", new LuaTable().Set("showTime", true))
            .Set("tabSetting", new LuaTable(new LuaTable().Set("name", "Probe")));
        var hud = new LuaTable().Set("PlayerHP", new LuaTable().Set("x", 140L).Set("y", 50L));
        byte[] items = [0x91, 0x80]; // MessagePack array with one empty map
        await Send(PlayerPreferences.SaveGame, game);
        await Prop(PlayerPreferences.SaveChat, PlayerPreferences.Chat, chat, chat);
        await Prop(PlayerPreferences.SaveHud, PlayerPreferences.HudSecond, hud, true, hud);
        await Prop(PlayerPreferences.SelectHud, PlayerPreferences.HudSelected, true, true);
        await Prop(PlayerPreferences.SaveItemShortcuts, PlayerPreferences.ItemShortcuts, items, items);

        var bars = PlayerPreferences.BarLayout(new LuaTable().Set((long)PlayerPreferences.Game, game), 1);
        var firstBar = (LuaTable)((LuaTable)((LuaTable)bars[0L]!).Array[0]!).Array[0]!;
        Expect(ReferenceEquals(((LuaTable)bars["singleBars"]!)[1L], firstBar), "eine gemeinsam genutzte Leiste übernimmt beim ersten Einschalten ihre Einträge");
        var skill = (LuaTable)firstBar.Array.First(s => s is LuaTable t && t["id"] is int id && Combat.KnowsGroup(1, id))!;
        async Task Slot(long bar, long slot, LuaTable? entry, bool single, params object?[] request)
        {
            await Send(request);
            var ack = Pickle.Unpack(await Next(World.ScriptFrame, PlayerPreferences.SlotChanged));
            Expect(ack is [139L, 0L, long sentBar, long sentSlot, var sentEntry, bool shared] && sentBar == bar && sentSlot == slot
                && shared == single && Pickle.Pack(sentEntry).AsSpan().SequenceEqual(Pickle.Pack(entry)), "Änderung der Leiste wird bestätigt");
            bars = PlayerPreferences.WithSlot(bars, 0, bar, slot, entry, single);
        }
        await Slot(4, 8, skill, true, PlayerPreferences.SetSlot, 0, 4, 8, skill, true);
        await Slot(1, 1, null, false, PlayerPreferences.SetSlot, 0, 1, 1, null, false);
        await Slot(1, 12, skill, false, PlayerPreferences.SetSlot, 0, 1, 12, skill, false);
        var mouse = PlayerPreferences.WithMouseSkill(Combat.MouseSkills(1), 0, 2, (int)skill["id"]!);
        await Prop(PlayerPreferences.SetSkill, PlayerPreferences.MouseSkills, mouse, 0, 2, skill["id"]);
        // The player's own keys. The version belongs to them, the client starts anew without it.
        var keys = new LuaTable().Set("ui.bag", new LuaTable(66L)).Set("move.dash", new LuaTable(null, 70L));
        var keptKeys = new LuaTable().Set("ui.bag", new LuaTable(66L)).Set("move.dash", new LuaTable(null, 70L)).Set("Version", 3.8);
        await Prop(PlayerPreferences.SaveKeys, PlayerPreferences.KeysFirst, keptKeys, true, keys, 3.8);
        await Prop(PlayerPreferences.SelectKeys, PlayerPreferences.KeySet, true, true);
        int group = (int)skill["id"]!;
        var held = PlayerPreferences.WithGroup(null, group, 2);
        var aimed = PlayerPreferences.WithGroup(null, group, 1);
        await Prop(PlayerPreferences.HoldSkill, PlayerPreferences.Held, held, group, 2);
        await Prop(PlayerPreferences.AimSkill, PlayerPreferences.Aimed, aimed, group, 1);
        var names = new LuaTable(new LuaTable(), new LuaTable(null, null, "Boss"));
        var oldNames = Combat.ConfigNames(new LuaTable(new LuaTable(""), new LuaTable("", null, "Boss")));
        Expect(oldNames.Array is [LuaTable { Array: [null] }, LuaTable { Array: [null, null, "Boss"] }], "Keep custom names and allow localized defaults");
        await Prop(PlayerPreferences.NameConfiguration, PlayerPreferences.ConfigurationNames, names, "Boss", 2, 3);
        var hints = await HintsForBeginners(c, pid);
        // All of these are ignored, and the old values are still there after the next login.
        await Send(PlayerPreferences.SaveKeys, true, new LuaTable());
        await Send(PlayerPreferences.SaveKeys, true, "keys", 3.8);
        await Send(PlayerPreferences.HoldSkill, 0, 1);
        await Send(PlayerPreferences.HoldSkill, group, 3);
        await Send(PlayerPreferences.NameConfiguration, "two\nlines", 1, 1);
        await Send(PlayerPreferences.NameConfiguration, "Boss", 3, 1);
        await Send(PlayerPreferences.NameConfiguration, new string('x', PlayerPreferences.LongestName + 1), 1, 1);
        await Send(Hints.Start, 0, null);
        await Send(Hints.Start, "131");
        await Send(Hints.End, 29, true);
        await Send(PlayerPreferences.SetSlot, 0, 24, 1, skill, false);
        await Send(PlayerPreferences.SetSlot, 0, 1, 13, skill, false);
        await Send(PlayerPreferences.SetSlot, 2, 1, 1, skill, false);
        await Send(PlayerPreferences.SetSlot, 0, 1, 1, new LuaTable().Set("type", 9).Set("id", 1), false);
        await Send(PlayerPreferences.SetSkill, 0, 3, skill["id"]);
        await Send(PlayerPreferences.SaveGame, new LuaTable().Set("Version", 13L).Set("Text", new LuaTable([.. Enumerable.Repeat((object?)new string((char)120, 1000), 20)])));
        await Send(PlayerPreferences.SaveChat, new LuaTable().Set("version", 3L));
        await Send(PlayerPreferences.SaveHud, true, new LuaTable().Set("x", double.NaN));
        await Send(PlayerPreferences.SaveItemShortcuts, "text");
        await c.Send(World.ClientTimeSync, new byte[13]);
        while (true)
        {
            var frame = await c.Next();
            if (c.LastType == World.TimeSync) break;
            if (c.LastType == World.SyncUpdate || c.LastType == World.ScriptFrame && Id(frame) == PlayerPreferences.SlotChanged) throw new Exception("ungültige Einstellung bestätigt");
        }

        await c.Send(World.ClientLeave, []);
        await Next(World.ScriptFrame, World.LogoutMessage);
        await Send(292);
        var actors = (LuaTable)Pickle.Unpack(await Next(World.ScriptFrame, 228))[2]!;
        Expect(actors.Array.OfType<LuaTable>().All(a => a[IStorage.PreferenceKey] is null), "Einstellungen bleiben aus der Charakterliste heraus");
        await Send(10, pid);
        await Next(World.ScriptFrame, World.LoadSceneMessage);
        await c.Send(World.ClientEnter, new byte[21]);
        var entered = await Next(World.SyncEnter);
        foreach (var (prop, value) in new (int, object)[] { (PlayerPreferences.Game, game), (PlayerPreferences.Chat, chat), (PlayerPreferences.HudSecond, hud),
            (PlayerPreferences.HudSelected, true), (PlayerPreferences.ItemShortcuts, items), (PlayerPreferences.Bars, bars), (PlayerPreferences.MouseSkills, mouse),
            (PlayerPreferences.KeysFirst, keptKeys), (PlayerPreferences.KeySet, true), (PlayerPreferences.Held, held), (PlayerPreferences.Aimed, aimed),
            (PlayerPreferences.ConfigurationNames, names), (Hints.Seen, hints) })
        {
            var expected = new Props();
            PlayerPreferences.Write(expected, prop, value);
            Expect(entered.AsSpan().IndexOf(expected.ToArray()) >= 0, $"Eigenschaft {prop} bleibt beim erneuten Anmelden erhalten");
        }
        await Next(World.ScriptFrame, 546);
        await SkillBook(c, pid);
    }

    /// <summary>The hints for beginners: the client asks for one, the server counts how often it was there. Returns what is counted at the end.</summary>
    static async Task<LuaTable> HintsForBeginners(Peer c, long pid)
    {
        c.WithHints = true;
        // The answers that belong to the hints until the server has worked off everything before
        async Task<List<object?[]>> Ask(params object?[] values)
        {
            await c.Send(World.ClientScript, Pickle.Pack(values));
            await c.Send(World.ClientTimeSync, new byte[13]);
            var answers = new List<object?[]>();
            while (true)
            {
                var frame = await c.Next();
                if (c.LastType == World.TimeSync) return answers;
                if (c.LastType == World.SyncUpdate) answers.Add([frame]);
                else if (c.LastType == World.ScriptFrame && Id(frame) is Hints.Started or Hints.Ended) answers.Add(Pickle.Unpack(frame));
            }
        }
        static LuaTable Seen(params (long Hint, long Count)[] all) => all.Aggregate(new LuaTable(), (t, h) => t.Set(h.Hint, h.Count));
        bool Counts(object?[] answer, LuaTable seen) => answer is [byte[] frame] && frame.AsSpan().SequenceEqual(World.Preference(pid, Hints.Seen, seen));

        await Ask(115, 0, "!hints off"); // without those the server began since the character entered
        await Ask(115, 0, "!hints on");
        Expect(await Ask(Hints.Start, 131, 5000) is [[278L, 131L, 0L, 5000L]], "Hinweise: der Server startet, worum der Client bittet, mit dessen Wert");
        var answers = await Ask(Hints.End, 131, true);
        Expect(answers.Count == 2 && Counts(answers[0], Seen((131, 1))) && answers[1] is [690L, 131L, 1L], "Hinweise: ein gezeigter zählt, auch wenn man ihn wegklickt");
        Expect((await Ask(Hints.End, 29, true)).Count == 0, "Hinweise: ein nie gezeigter zählt nicht, wenn nur das Fenster zugeht");
        answers = await Ask(Hints.End, 22);
        Expect(answers.Count == 1 && Counts(answers[0], Seen((131, 1), (22, 1))), "Hinweise: was man schon von selbst getan hat, braucht keinen mehr");
        Expect(await Ask(Hints.Start, 131, 5000) is [[278L, 131L, 1L, 5000L]], "Hinweise: der Client erfährt, wie oft er schon da war");
        answers = await Ask(115, 0, "!hints off");
        Expect(answers is [[690L, 131L, 1L]], "Hinweise: abschalten räumt den gezeigten weg");
        Expect((await Ask(Hints.Start, 6)).Count == 0, "Hinweise: abgeschaltet kommt keiner mehr");
        answers = await Ask(115, 0, "!hints on");
        Expect(answers.Count == 1 && Counts(answers[0], new LuaTable()) && await Ask(Hints.Start, 6) is [[278L, 6L, 0L, null]], "Hinweise: angeschaltet beginnen alle von vorn");
        answers = await Ask(Hints.End, 6, false);
        Expect(answers.Count == 2 && Counts(answers[0], Seen((6, 1))), "Hinweise: danach zählen sie neu");
        c.WithHints = false;
        return Seen((6, 1));
    }

    /// <summary>Way of fighting, glyphs, configurations and choices of the skill book. Ends with the first way and configuration again.</summary>
    static async Task SkillBook(Peer c, long pid)
    {
        const int Class = 1;
        Task Send(params object?[] values) => c.Send(World.ClientScript, Pickle.Pack(values));
        async Task Update(byte[] expected, string what)
        {
            byte[] frame;
            do { frame = await c.Next(); } while (c.LastType != World.SyncUpdate);
            Expect(frame.AsSpan().SequenceEqual(expected), what);
        }
        async Task<object?[]> Script(int message)
        {
            while (true) { var frame = await c.Next(); if (c.LastType == World.ScriptFrame && Id(frame) == message) return Pickle.Unpack(frame); }
        }
        // Nothing of these may arrive before the answer to the time request.
        async Task Nothing(string what, int answer)
        {
            await c.Send(World.ClientTimeSync, new byte[13]);
            bool quiet = true;
            while (true)
            {
                var frame = await c.Next();
                if (c.LastType == World.TimeSync) break;
                quiet &= c.LastType != World.SyncUpdate && !(c.LastType == World.ScriptFrame && Id(frame) == answer);
            }
            Expect(quiet, what);
        }

        // The client builds the bars when it hears of the other way. The passives of the old one have to be gone by then, and the bars come once more at the end.
        async Task Switch(int way, string what)
        {
            await Send(Combat.ChangeMastery, way);
            int late = 0;
            byte[] frame;
            bool changed = false;
            do
            {
                frame = await c.Next();
                if (c.LastType == World.ScriptFrame && Id(frame) == Talents.Remove) late += changed ? 1 : 0;
                changed |= c.LastType == World.SyncUpdate && frame.AsSpan().SequenceEqual(World.Fights(pid, way - 1));
            } while (!changed);
            await Update(World.Resource(pid, new(Class, way == 2)), "Klassenpunkte dazu");
            while (true)
            {
                frame = await c.Next();
                if (c.LastType == World.ScriptFrame && Id(frame) == Talents.Remove) late++;
                if (c.LastType == World.SyncUpdate && (System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(8)) & 0xFFF) == PlayerPreferences.Bars) break;
            }
            Expect(late == 0, what);
            do frame = await c.Next(); while (c.LastType != World.SyncUpdate);
            Expect((System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(8)) & 0xFFF) == 222, "then the values follow, because some of the equipment depend on the way of fighting");
        }
        await Switch(2, "andere Kampfart gewählt, die Leisten kommen zuletzt");
        await Switch(1, "zurück zur ersten Kampfart, genauso");

        long glyph = Combat.GlyphsOf(Class).First(g => g.Mastery == 0 && g.Cost > 0).Id, foreign = Combat.GlyphsOf(3).First(g => !g.Classes.Contains(Class)).Id;
        var saved = new LuaTable().Set((long)Combat.GlyphPages, Combat.WithGlyph(null, Class, glyph, true, 1, 1));
        await Send(Combat.SwitchGlyph, glyph, true, 1, null, null);
        await Update(World.Glyphs(pid, Class, saved), "Glyphe eingesetzt");
        await Send(Combat.SwitchGlyph, foreign, true, 1, null, null);
        await Nothing("Glyphe einer anderen Klasse abgelehnt", 0);
        await Send(Combat.SwitchGlyph, glyph, false, 1, null, null);
        await Update(World.Glyphs(pid, Class, null), "Glyphe herausgenommen");
        LuaTable? full = null;
        int used = 0;
        foreach (var g in Combat.GlyphsOf(Class).Where(g => g.Mastery == 0 && g.Cost == 1))
        {
            if (Combat.WithGlyph(full, Class, g.Id, true, 1, 1) is not { } next) break;
            full = new LuaTable().Set((long)Combat.GlyphPages, next);
            used++;
        }
        Expect(used == Combat.MostGlyphPoints, "nicht mehr Glyphen als Punkte");

        await Send(Combat.ChangeConfiguration, 1, 2);
        Expect(await Script(Combat.ConfigurationChanged) is [_, 1L, 2L], "zweite Konfiguration gewählt");
        await Send(Combat.ChangeConfiguration, 1, 1);
        Expect(await Script(Combat.ConfigurationChanged) is [_, 1L, 1L], "erste Konfiguration gewählt");
        await Update(World.Learned(pid, Class, null, new(Levels.First, false, new HashSet<int>())), "gelernte Fähigkeiten der Konfiguration");
        do await c.Next(); while (c.LastType == World.ScriptFrame);
        Expect(c.LastType == World.SyncUpdate, "danach kommen die Leisten noch einmal, sonst zeigen sie die alten Fähigkeiten");
        await Send(Combat.ChangeConfiguration, 1, Combat.Configurations + 1);
        await Nothing("unbekannte Konfiguration abgelehnt", Combat.ConfigurationChanged);

        var choice = Combat.ChoicesOf(Class).First(o => o.Options.Length > 1 && o.Options[0].Level > Levels.First);
        await Send(Combat.Choose, choice.Id, 1, 1, 1);
        await Nothing("Auswahl unter der nötigen Stufe abgelehnt", Combat.ChoiceMade);
        LuaTable With(long pick) => new LuaTable().Set((long)Combat.Chosen, Combat.Choices(null, 1, 1, choice.Id, pick));
        LuaTable Known(long pick) => Combat.Learned(Class, choice.Options[0].Skill.Passive, With(pick));
        Expect(Known(1)[choice.Options[0].Skill.Id] is not null && Known(1)[choice.Options[1].Skill.Id] is null && Known(2)[choice.Options[0].Skill.Id] is null,
            "von einer Auswahl ist nur die gewählte Fähigkeit gelernt");
    }
}
