namespace CloudriseReborn;

/// <summary>Titles as a version of this server kept them for two days, with the settings of the character. They move to the bag, see <see cref="Titles"/>.</summary>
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
}
