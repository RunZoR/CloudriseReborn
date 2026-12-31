namespace CloudriseReborn;

/// <summary>Titles and portraits as another line of this server kept them, with the settings of the character. Titles move to the bag, see <see cref="Titles"/>, portraits to the account, see <see cref="Portraits"/>.</summary>
static class Honors
{
    const string Key = "honors";

    static LuaTable? Mine(LuaTable? preferences) => preferences?[Key] as LuaTable;
    static LuaTable? Part(LuaTable? preferences, string part) => Mine(preferences)?[part] as LuaTable;
    static LuaTable With(LuaTable? preferences, string part, object? value) => PlayerPreferences.With(preferences, Key, PlayerPreferences.With(Mine(preferences), part, value));

    /// <summary>What is left of them: those somebody had, those he wore, and the settings without them. Null if there is nothing.</summary>
    public static (int[] Titles, int[] Worn, LuaTable Without)? OldTitles(LuaTable? preferences)
    {
        if (Part(preferences, "titles") is not { Hash.Count: > 0 } had) return null;
        int[] worn = [.. (Part(preferences, "worn")?.Hash ?? []).Select(w => w.Value).OfType<long>().Select(t => (int)t)];
        return ([.. had.Hash.Select(t => t.Key).OfType<long>().Select(t => (int)t)], worn, With(With(preferences, "titles", null), "worn", null));
    }

    /// <summary>The portraits and frames somebody had, the one he showed (0 for none), and the settings without them. Null if there is nothing.</summary>
    public static (int[] Portraits, long Shown, LuaTable Without)? OldPortraits(LuaTable? preferences)
    {
        long shown = Mine(preferences)?["portrait"] is long p and > 0 and <= uint.MaxValue ? p : 0;
        int[] had = [.. (Part(preferences, "portraits")?.Hash ?? []).Select(t => t.Key).OfType<long>().Where(id => id is > 0 and <= ushort.MaxValue).Select(id => (int)id)];
        return shown == 0 && had.Length == 0 ? null : (had, shown, With(With(preferences, "portraits", null), "portrait", null));
    }
}
