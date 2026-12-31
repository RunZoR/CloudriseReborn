namespace CloudriseReborn;

sealed partial class Game
{
    async Task<bool> PreferenceMessage(Connection c, int msg, object?[] args, CancellationToken stop)
    {
        if (msg is not (PlayerPreferences.SaveGame or PlayerPreferences.SaveChat or PlayerPreferences.SaveHud or PlayerPreferences.SelectHud
            or PlayerPreferences.SaveItemShortcuts or PlayerPreferences.SetSlot or PlayerPreferences.SetSkill or Combat.Choose or Combat.ChangeMastery or Combat.ChangeConfiguration or Combat.SwitchGlyph
            or PlayerPreferences.SaveKeys or PlayerPreferences.SelectKeys or PlayerPreferences.HoldSkill or PlayerPreferences.AimSkill or PlayerPreferences.NameConfiguration) && !Visible.IsAbout(msg)) return false;
        if (!c.InWorld || c.Selected is not { } actor || c.Items is not { } bag || !Holds(c)) return true;

        var saved = actor[IStorage.PreferenceKey] as LuaTable;
        async Task Save(int property, object value, bool updateClient = false)
        {
            long key = property;
            if (saved?[key] is { } previous && Pickle.Pack(previous).AsSpan().SequenceEqual(Pickle.Pack(value))) return;
            var next = PlayerPreferences.With(saved, key, value);
            c.Selected = actor = PlayerPreferences.With(actor, IStorage.PreferenceKey, next);
            saved = next; // a new table: other threads read the character at any time
            Store(c, IStorage.PreferenceKey, next);
            if (updateClient) await c.SendFrame(World.SyncUpdate, World.Preference(Pid(actor), property, value), stop);
        }

        async Task Slot(long mastery, long bar, long slot, LuaTable? entry, bool single)
        {
            var bars = PlayerPreferences.BarLayout(saved, bag.Vocation, GrowthOf(c));
            await Save(PlayerPreferences.Bars, PlayerPreferences.WithSlot(bars, mastery, bar, slot, entry, single, Combat.ConfigurationOf(saved, (int)mastery + 1)));
            await c.Send(stop, PlayerPreferences.SlotChanged, mastery, bar, slot, entry, single);
        }

        void Refuse() => c.Log($"Setting {msg} is not saved: unknown form or too much data");

        switch (msg)
        {
            case PlayerPreferences.SaveGame when args is [LuaTable game] && game["Version"] is long && PlayerPreferences.IsSettings(game):
                await Save(PlayerPreferences.Game, game);
                break;
            case PlayerPreferences.SaveChat when args is [LuaTable chat] && chat["version"] is long && chat["baseSetting"] is LuaTable
                && chat["tabSetting"] is LuaTable && PlayerPreferences.IsSettings(chat):
                await Save(PlayerPreferences.Chat, chat, true);
                break;
            case PlayerPreferences.SaveHud when args is [bool second, LuaTable hud] && PlayerPreferences.IsSettings(hud):
                await Save(second ? PlayerPreferences.HudSecond : PlayerPreferences.HudFirst, hud, true);
                break;
            case int look when Visible.IsAbout(look): // one of the small eyes in the character window
                if (Visible.Of(msg, args) is not { } eye) { Refuse(); break; }
                await Save(eye.Property, eye.On);
                c.Outfit = c.Outfit with { Preferences = saved };
                var seen = World.Seen(Pid(actor), eye.Property, eye.On);
                lock (_world) foreach (var o in Viewers(Pid(actor))) o.Post(World.SyncUpdate, seen);
                break;
            case PlayerPreferences.SelectHud when args is [bool selected]:
                await Save(PlayerPreferences.HudSelected, selected, true);
                break;
            case PlayerPreferences.SaveItemShortcuts when args is [var packed] && ItemShortcuts(packed):
                await Save(PlayerPreferences.ItemShortcuts, packed!, true);
                break;
            // The client throws its keys away when the version in them is not its own
            case PlayerPreferences.SaveKeys when args is [bool first, LuaTable keys, var version] && version is long or double && PlayerPreferences.IsSettings(keys):
                await Save(first ? PlayerPreferences.KeysFirst : PlayerPreferences.KeysSecond, PlayerPreferences.With(keys, "Version", version), true);
                break;
            case PlayerPreferences.SelectKeys when args is [bool first]:
                await Save(PlayerPreferences.KeySet, first, true);
                break;
            case PlayerPreferences.HoldSkill or PlayerPreferences.AimSkill when args is [long which and > 0 and <= int.MaxValue, long wish and >= 0 and <= 2]
                    && Allowed(c, Combat.KnowsGroup(bag.Vocation, (int)which), "setting for a skill of another class"):
            {
                int property = msg == PlayerPreferences.HoldSkill ? PlayerPreferences.Held : PlayerPreferences.Aimed;
                await Save(property, PlayerPreferences.WithGroup(saved?[(long)property] as LuaTable, (int)which, wish), true);
                break;
            }
            case PlayerPreferences.NameConfiguration when args is [string { Length: <= PlayerPreferences.LongestName } name, long way and (1 or 2), long configuration and >= 1 and <= Combat.Configurations]
                    && !name.Any(char.IsControl):
                await Save(PlayerPreferences.ConfigurationNames,
                    PlayerPreferences.WithName(saved?[(long)PlayerPreferences.ConfigurationNames] as LuaTable, (int)way, (int)configuration, name), true);
                break;
            case PlayerPreferences.SetSlot when args is [long mastery and (0 or 1), long bar and >= 1 and <= PlayerPreferences.MaxBar,
                    long slot and >= 1 and <= PlayerPreferences.MaxSlot, var value, bool single]:
                if (value is null) await Slot(mastery, bar, slot, null, single);
                else if (value is LuaTable entry && ShortcutEntry(c, bag.Vocation, entry) is { } clean) await Slot(mastery, bar, slot, clean, single);
                else Refuse();
                break;
            case PlayerPreferences.SetSkill when args is [long mastery and (0 or 1), long slot and (1 or 2), var value]:
                if (value is not null && (value is not long group || group is <= 0 or > int.MaxValue
                    || !Allowed(c, Combat.KnowsGroup(bag.Vocation, (int)group), "shortcut skill belongs to another class"))) { Refuse(); break; }
                await Save(PlayerPreferences.MouseSkills, PlayerPreferences.WithMouseSkill(PlayerPreferences.MouseLayout(saved, bag.Vocation), (int)mastery, (int)slot, value as long?,
                    Combat.ConfigurationOf(saved, (int)mastery + 1)), true);
                break;
            case Combat.Choose when args is [long choice, long pick, long way and (1 or 2), long configuration and >= 1 and <= Combat.Configurations, ..]
                    && Combat.OptionOf(bag.Vocation, choice, pick) is { } option:
                if (bag.Level < option.Level) { await Tell(c, $"This skill needs level {option.Level - Levels.First + 1}", stop); break; }
                var chosen = Combat.Choices(saved?[(long)Combat.Chosen] as LuaTable, way, configuration, choice, pick);
                await Save(Combat.Chosen, chosen);
                await c.Send(stop, Combat.ChoiceMade, choice, pick, way, configuration);
                await c.SendFrame(World.SyncUpdate, World.Learned(Pid(actor), bag.Vocation, saved, GrowthOf(c)), stop);
                await Relearn(c, stop);
                // The bars look up which skill stands in a place when they are built, so they come after everything else (as with the way of fighting).
                await c.SendFrame(World.SyncUpdate, World.Bars(Pid(actor), bag.Vocation, saved, GrowthOf(c)), stop);
                c.Log($"Skill choice {choice}: {pick}, learned {option.Skill.Id}, places {string.Join(", ", Combat.Variants(bag.Vocation, saved, GrowthOf(c)).Hash.Select(p => $"{p.Key}={p.Value}"))}");
                break;
            case Combat.ChangeMastery when args is [long way and (1 or 2), ..] && Combat.HasMastery(bag.Vocation, (int)way):
                if (_fight.IsFighting(Pid(actor))) { await Tell(c, "Not possible during a fight", stop); break; }
                if (Combat.MasteryOf(saved) == way - 1) break;
                NextTryout(c);
                await Save(Combat.Mastery, way - 1);
                // The client builds the bars anew as soon as it hears of the change. The passives of the old way have to be gone by then, they change which skill stands for a group.
                c.Resources = new(bag.Vocation, way == 2); // new passives read the new pool during initialization
                var gained = await Unlearn(c, stop);
                var fights = World.Fights(Pid(actor), way - 1);
                await c.SendFrame(World.SyncUpdate, fights, stop);
                lock (_world) foreach (var o in Viewers(Pid(actor))) if (o != c) o.Post(World.SyncUpdate, fights); // the symbol in the group goes by it
                _teams.WayChanged(c);
                await c.SendFrame(World.SyncUpdate, World.Resource(Pid(actor), c.Resources), stop);
                bag.Way = (int)way - 1;
                ShowOutfit(c, bag); // the same equipment gives something else now
                foreach (int id in gained) await c.Send(stop, Talents.Add, Pid(actor), id, 1);
                await c.SendFrame(World.SyncUpdate, World.Learned(Pid(actor), bag.Vocation, saved, GrowthOf(c)), stop);
                await c.SendFrame(World.SyncUpdate, World.Bars(Pid(actor), bag.Vocation, saved, GrowthOf(c)), stop); // once more, now that everything has changed
                await StarNews(c, stop);
                c.Log($"Way of fighting {way}");
                break;
            case Combat.ChangeConfiguration when args is [long way and (1 or 2), long configuration and >= 1 and <= Combat.Configurations, ..]:
            {
                if (_fight.IsFighting(Pid(actor))) { await Tell(c, "Not possible during a fight", stop); break; }
                int before = Combat.ConfigurationOf(saved, (int)way);
                if (before == configuration) break;
                var (bars, mouse) = PlayerPreferences.Opened(saved, bag.Vocation, (int)way, before, (int)configuration, GrowthOf(c));
                await Save(PlayerPreferences.Bars, bars, true);
                await Save(PlayerPreferences.MouseSkills, mouse, true);
                var used = Combat.ConfigurationsOf(saved);
                used.Array[(int)way - 1] = configuration;
                await Save(Combat.Configuration, used);
                await c.Send(stop, Combat.ConfigurationChanged, way, configuration);
                await c.SendFrame(World.SyncUpdate, World.Learned(Pid(actor), bag.Vocation, saved, GrowthOf(c)), stop);
                await Relearn(c, stop);
                await c.SendFrame(World.SyncUpdate, World.Bars(Pid(actor), bag.Vocation, saved, GrowthOf(c)), stop);
                await StarNews(c, stop);
                c.Log($"Way of fighting {way} uses configuration {configuration}");
                break;
            }
            case Combat.SwitchGlyph when args is [long glyph, bool on, ..]:
            {
                int way = args.ElementAtOrDefault(2) is long m and (1 or 2) ? (int)m : (int)Combat.MasteryOf(saved) + 1;
                int configuration = args.ElementAtOrDefault(3) is long n and >= 1 and <= Combat.Configurations ? (int)n : Combat.ConfigurationOf(saved, way);
                if (Combat.WithGlyph(saved, bag.Vocation, glyph, on, way, configuration) is not { } glyphs) { await Tell(c, "Not enough glyph points, or the glyph does not fit", stop); break; }
                await Save(Combat.GlyphPages, glyphs);
                await c.SendFrame(World.SyncUpdate, World.Glyphs(Pid(actor), bag.Vocation, saved), stop);
                await Relearn(c, stop);
                break;
            }
            default:
                Refuse();
                break;
        }
        return true;
    }

    static LuaTable? ShortcutEntry(Connection c, int vocation, LuaTable entry)
    {
        if (entry["type"] is not long type || type is < 1 or > 5) return null;
        var clean = new LuaTable().Set("type", type);
        if (type == 5) return entry["nSlot"] is long equip and >= 1 and <= 128 ? clean.Set("nSlot", equip) : null;
        if (entry["id"] is not long id || id is <= 0 or > int.MaxValue) return null;
        if (type == 1 && !Allowed(c, Combat.KnowsGroup(vocation, (int)id), "shortcut skill belongs to another class")) return null;
        if (type == 2 && Items.Of((int)id) is null) return null;
        clean.Set("id", id);
        if (type != 2 || entry["uid"] is not { } uid) return clean;
        // A position in this bar is a reference. Using an item still goes through the inventory checks.
        return uid is long and >= 0 ? clean.Set("uid", uid) : null;
    }

    // The old item-only bar uses MessagePack in a Lua string. It is never executed or interpreted by the server.
    static bool ItemShortcuts(object? packed) => packed switch
    {
        byte[] { Length: > 0 and <= 4096 } b => IsMessagePackContainer(b[0]),
        string { Length: > 0 and <= 4096 } s => IsMessagePackContainer(System.Text.Encoding.UTF8.GetBytes(s)[0]),
        _ => false,
    };

    static bool IsMessagePackContainer(byte tag) => tag is >= 0x80 and <= 0x9f or 0xdc or 0xdd or 0xde or 0xdf;
}
