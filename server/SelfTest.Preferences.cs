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
        // All of these are ignored, and the old values are still there after the next login.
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
            (PlayerPreferences.HudSelected, true), (PlayerPreferences.ItemShortcuts, items), (PlayerPreferences.Bars, bars), (PlayerPreferences.MouseSkills, mouse) })
        {
            var expected = new Props();
            PlayerPreferences.Write(expected, prop, value);
            Expect(entered.AsSpan().IndexOf(expected.ToArray()) >= 0, $"Eigenschaft {prop} bleibt beim erneuten Anmelden erhalten");
        }
        await Next(World.ScriptFrame, 546);
        await SkillBook(c, pid);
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

        await Send(Combat.ChangeMastery, 2);
        await Update(World.Fights(pid, 1), "andere Kampfart gewählt");
        await Send(Combat.ChangeMastery, 1);
        await Update(World.Resource(pid, new(Class, true)), "Klassenpunkte der anderen Kampfart");
        await Update(World.Fights(pid, 0), "zurück zur ersten Kampfart");
        await Update(World.Resource(pid, new(Class, false)), "Klassenpunkte der ersten Kampfart");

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
        await Update(World.Learned(pid, Class, null), "gelernte Fähigkeiten der Konfiguration");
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
