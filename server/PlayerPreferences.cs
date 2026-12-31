namespace CloudriseReborn;

/// <summary>Private client settings. Modified tables are copied before handing them to the storage writer.</summary>
static class PlayerPreferences
{
    public const int Game = 388, Chat = 389, ItemShortcuts = 422, MouseSkills = 426, Bars = 430, HudSelected = 460, HudFirst = 461, HudSecond = 462;
    public const int SaveGame = 274, SaveChat = 422, SaveHud = 462, SelectHud = 390, SaveItemShortcuts = 109, SetSlot = 334, SetSkill = 487, SlotChanged = 139;
    /// <summary>The player's own keys: which of the two sets is in use, and the keys of both that differ from the usual ones.</summary>
    public const int KeySet = 418, KeysFirst = 419, KeysSecond = 420, SaveKeys = 413, SelectKeys = 59;
    /// <summary>By group of skills: whether holding the key goes on casting, and how the skill finds its target. By way of fighting and configuration: its name.</summary>
    public const int Held = 431, Aimed = 432, ConfigurationNames = 496, HoldSkill = 535, AimSkill = 202, NameConfiguration = 498;
    public const int LongestName = 40;
    public const int MaxBar = 23, MaxSlot = 12;

    /// <summary>Settings the client gets back at every login just as it sent them.</summary>
    public static bool IsKept(long property) => property is Game or Chat or ItemShortcuts or HudSelected or HudFirst or HudSecond or KeySet or KeysFirst or KeysSecond or Held or Aimed or Hints.Seen;

    /// <summary>The name of one skill configuration.</summary>
    public static LuaTable WithName(LuaTable? names, int mastery, int configuration, string name)
    {
        names = Combat.ConfigNames(names);
        return AtSlot(names, mastery, AtSlot(names.Array.ElementAtOrDefault(mastery - 1) as LuaTable, configuration, name.Length == 0 ? null : name));
    }

    /// <summary>A choice for one group of skills. Groups that take each other's place share it, as in the client.</summary>
    public static LuaTable WithGroup(LuaTable? choices, int group, long choice)
    {
        foreach (int one in Combat.Together(group)) choices = With(choices, (long)one, choice);
        return choices!;
    }

    public static LuaTable With(LuaTable? old, object key, object? value)
    {
        var copy = new LuaTable();
        if (old is not null)
        {
            copy.Array.AddRange(old.Array);
            copy.Hash.AddRange(old.Hash.Where(pair => !Equals(pair.Key, key)));
        }
        return value is null ? copy : copy.Set(key, value);
    }

    /// <summary>Game and chat settings vary by client version. Bound the structure and accept plain data only.</summary>
    public static bool IsSettings(LuaTable table, int most = 16_384)
    {
        int left = 3000;
        bool Plain(object? value, int depth)
        {
            if (--left < 0 || depth > 7) return false;
            return value switch
            {
                null or bool or long => true,
                double n => double.IsFinite(n),
                string text => text.Length <= 1024 && !text.Contains('\0'),
                LuaTable t => t.Array.Count + t.Hash.Count <= left
                    && t.Array.All(v => Plain(v, depth + 1))
                    && t.Hash.All(pair => pair.Key is string { Length: > 0 and <= 128 } or long && Plain(pair.Value, depth + 1)),
                _ => false,
            };
        }
        if (!Plain(table, 0)) return false;
        try { Pickle.PackUpTo(most, table); return true; }
        catch (InvalidDataException) { return false; }
    }

    public static LuaTable WithSlot(LuaTable bars, long mastery, long bar, long slot, LuaTable? entry, bool single, int configuration = 1)
    {
        if (single)
        {
            var shared = bars["singleBars"] as LuaTable;
            return With(bars, "singleBars", With(shared, bar, AtSlot(shared?[bar] as LuaTable, (int)slot, entry)));
        }
        var configs = bars[mastery] as LuaTable;
        var config = configs?.Array.ElementAtOrDefault(configuration - 1) as LuaTable;
        var slots = config?.Array.ElementAtOrDefault((int)bar - 1) as LuaTable;
        return With(bars, mastery, AtSlot(configs, configuration, AtSlot(config, (int)bar, AtSlot(slots, (int)slot, entry))));
    }

    public static LuaTable BarLayout(LuaTable? saved, int vocation, Combat.Growth? growth = null)
    {
        var bars = saved?[(long)Bars] as LuaTable ?? Combat.Bars(vocation, growth);
        if (saved?[(long)Game] is not LuaTable settings || settings["tShortcutBar"] is not LuaTable options) return bars;

        var shared = bars["singleBars"] as LuaTable;
        var active = (bars[0L] as LuaTable)?.Array.FirstOrDefault() as LuaTable;
        // The layout editor can mark a bar shared without sending its existing slots. Keep those slots on the first switch.
        var updated = shared;
        foreach (var (index, option) in options.Array.Take(MaxBar).Index())
            if (option is LuaTable barOptions && barOptions["isSingle"] is true && updated?[(long)index + 1] is null
                && active?.Array.ElementAtOrDefault(index) is LuaTable bar)
                updated = With(updated, (long)index + 1, bar);
        return ReferenceEquals(shared, updated) ? bars : With(bars, "singleBars", updated);
    }

    public static LuaTable WithMouseSkill(LuaTable? skills, int mastery, int slot, long? group, int configuration = 1)
    {
        // The mouse-skill table numbers masteries from one, unlike the quickbar table.
        skills ??= new LuaTable(new LuaTable(new LuaTable()), new LuaTable(new LuaTable()));
        var configs = skills.Array.ElementAtOrDefault(mastery) as LuaTable;
        var current = configs?.Array.ElementAtOrDefault(configuration - 1) as LuaTable;
        return AtSlot(skills, mastery + 1, AtSlot(configs, configuration, AtSlot(current, slot, group)));
    }

    /// <summary>[way of fighting][configuration][button]. Where a saved one is only what an older version has put there, today's takes its place.</summary>
    public static LuaTable MouseLayout(LuaTable? saved, int vocation)
    {
        var usual = Combat.MouseSkills(vocation);
        if (saved?[(long)MouseSkills] is not LuaTable own) return usual;
        var former = Combat.FormerMouseSkills(vocation);
        static LuaTable? Page(LuaTable of, int way, int configuration) => (of.Array.ElementAtOrDefault(way) as LuaTable)?.Array.ElementAtOrDefault(configuration) as LuaTable;
        return new([.. own.Array.Select((ways, way) => ways is not LuaTable configurations ? ways : new LuaTable([.. configurations.Array.Select((page, configuration) =>
            page is LuaTable buttons && Page(former, way, configuration) is { } old && buttons.Array.SequenceEqual(old.Array) ? Page(usual, way, configuration) : page)]))]);
    }

    /// <summary>A configuration that was never used begins as a copy of the one before, or the bars would be empty.</summary>
    public static LuaTable Copied(LuaTable? configurations, int from, int to) =>
        configurations?.Array.ElementAtOrDefault(to - 1) is not null ? configurations : AtSlot(configurations, to, configurations?.Array.ElementAtOrDefault(from - 1));

    /// <summary>The same for the bars (masteries count from 0) and the mouse skills (from 1).</summary>
    public static (LuaTable Bars, LuaTable Mouse) Opened(LuaTable? saved, int vocation, int mastery, int from, int to, Combat.Growth? growth = null)
    {
        LuaTable bars = BarLayout(saved, vocation, growth), mouse = MouseLayout(saved, vocation);
        return (With(bars, (long)mastery - 1, Copied(bars[(long)mastery - 1] as LuaTable, from, to)),
            AtSlot(mouse, mastery, Copied(mouse.Array.ElementAtOrDefault(mastery - 1) as LuaTable, from, to)));
    }

    static LuaTable AtSlot(LuaTable? old, int index, object? value)
    {
        var copy = new LuaTable();
        if (old is not null) copy.Array.AddRange(old.Array);
        while (copy.Array.Count < index) copy.Array.Add(null);
        copy.Array[index - 1] = value;
        return copy;
    }

    public static void Write(Props props, int property, object value)
    {
        if (value is LuaTable table) props.Add(property, table);
        else if (value is bool active) props.Add(property, active);
        else if (value is string text) props.Add(property, text);
        else if (value is byte[] bytes) props.AddStringBytes(property, bytes);
    }
}
