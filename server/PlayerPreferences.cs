namespace CloudriseReborn;

/// <summary>Private client settings. Modified tables are copied before handing them to the storage writer.</summary>
static class PlayerPreferences
{
    public const int Game = 388, Chat = 389, ItemShortcuts = 422, MouseSkills = 426, Bars = 430, HudSelected = 460, HudFirst = 461, HudSecond = 462;
    public const int SaveGame = 274, SaveChat = 422, SaveHud = 462, SelectHud = 390, SaveItemShortcuts = 109, SetSlot = 334, SetSkill = 487, SlotChanged = 139;
    public const int MaxBar = 23, MaxSlot = 12;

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
    public static bool IsSettings(LuaTable table)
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
        try { Pickle.PackUpTo(16_384, table); return true; }
        catch (InvalidDataException) { return false; }
    }

    public static LuaTable WithSlot(LuaTable bars, long mastery, long bar, long slot, LuaTable? entry, bool single)
    {
        if (single)
        {
            var shared = bars["singleBars"] as LuaTable;
            return With(bars, "singleBars", With(shared, bar, AtSlot(shared?[bar] as LuaTable, (int)slot, entry)));
        }
        var configs = bars[mastery] as LuaTable;
        var firstConfig = configs?.Array.FirstOrDefault() as LuaTable;
        var slots = firstConfig?.Array.ElementAtOrDefault((int)bar - 1) as LuaTable;
        return With(bars, mastery, AtSlot(configs, 1, AtSlot(firstConfig, (int)bar, AtSlot(slots, (int)slot, entry))));
    }

    public static LuaTable BarLayout(LuaTable? saved, int vocation)
    {
        var bars = saved?[(long)Bars] as LuaTable ?? Combat.Bars(vocation);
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

    public static LuaTable WithMouseSkill(LuaTable? skills, int mastery, int slot, long? group)
    {
        // The mouse-skill table numbers masteries from one, unlike the quickbar table.
        skills ??= new LuaTable(new LuaTable(new LuaTable()), new LuaTable(new LuaTable()));
        var configs = skills.Array.ElementAtOrDefault(mastery) as LuaTable;
        var current = configs?.Array.FirstOrDefault() as LuaTable;
        return AtSlot(skills, mastery + 1, AtSlot(configs, 1, AtSlot(current, slot, group)));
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
