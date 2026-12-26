namespace CloudriseReborn;

sealed partial class Game
{
    async Task<bool> PreferenceMessage(Connection c, int msg, object?[] args, CancellationToken stop)
    {
        if (msg is not (PlayerPreferences.SaveGame or PlayerPreferences.SaveChat or PlayerPreferences.SaveHud or PlayerPreferences.SelectHud
            or PlayerPreferences.SaveItemShortcuts or PlayerPreferences.SetSlot or PlayerPreferences.SetSkill)) return false;
        if (!c.InWorld || c.Selected is not { } actor || c.Items is not { } bag || !Holds(c)) return true;

        var saved = actor[IStorage.PreferenceKey] as LuaTable;
        async Task Save(int property, object value, bool updateClient = false)
        {
            long key = property;
            if (saved?[key] is { } previous && Pickle.Pack(previous).AsSpan().SequenceEqual(Pickle.Pack(value))) return;
            var next = PlayerPreferences.With(saved, key, value);
            c.Selected = PlayerPreferences.With(actor, IStorage.PreferenceKey, next); // a new table: other threads read the character at any time
            Store(c, IStorage.PreferenceKey, next);
            if (updateClient) await c.SendFrame(World.SyncUpdate, World.Preference(Pid(actor), property, value), stop);
        }

        async Task Slot(long mastery, long bar, long slot, LuaTable? entry, bool single)
        {
            var bars = PlayerPreferences.BarLayout(saved, bag.Vocation);
            await Save(PlayerPreferences.Bars, PlayerPreferences.WithSlot(bars, mastery, bar, slot, entry, single));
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
            case PlayerPreferences.SelectHud when args is [bool selected]:
                await Save(PlayerPreferences.HudSelected, selected, true);
                break;
            case PlayerPreferences.SaveItemShortcuts when args is [var packed] && ItemShortcuts(packed):
                await Save(PlayerPreferences.ItemShortcuts, packed!, true);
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
                var mouseSkills = saved?[(long)PlayerPreferences.MouseSkills] as LuaTable;
                await Save(PlayerPreferences.MouseSkills, PlayerPreferences.WithMouseSkill(mouseSkills, (int)mastery, (int)slot, value as long?), true);
                break;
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
