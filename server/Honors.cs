namespace CloudriseReborn;

/// <summary>
/// Portraits. The client has the table and asks the server who owns which of them (modules/portrait). Those of a class and the plain frames belong to everybody from the beginning, the others
/// come with items. What somebody owns and shows is kept with the settings of the character. For titles see <see cref="Titles"/>.
/// </summary>
static class Honors
{
    public const string FileName = "honors.json", Key = "honors", Actor = "prop_sys_portrait";
    /// <summary>Properties: the portrait somebody shows (picture * 65536 + frame), the portraits he owns, and whether the window may change something.</summary>
    public const int Portrait = 105, Owned = 394, MayChange = 1049;
    // What the client sends, and what it is told: a new portrait
    public const int UsePortrait = 4, NewPortrait = 423;

    /// <summary>Classes: one bit for each. Free: everybody of these classes has it.</summary>
    public sealed record Picture(bool Frame, int Classes, bool Free);
    public sealed class Book { public SortedDictionary<int, Picture> Portraits { get; init; } = []; }
    public static readonly Book Data = Content.Load<Book>(FileName);

    static LuaTable? Mine(LuaTable? preferences) => preferences?[Key] as LuaTable;
    static LuaTable? Part(LuaTable? preferences, string part) => Mine(preferences)?[part] as LuaTable;
    static LuaTable With(LuaTable? preferences, string part, object? value) => PlayerPreferences.With(preferences, Key, PlayerPreferences.With(Mine(preferences), part, value));

    public static bool HasPortrait(LuaTable? preferences, int vocation, int id) =>
        id == 0 || Data.Portraits.TryGetValue(id, out var p) && (p.Free && (p.Classes >> vocation & 1) != 0 || Part(preferences, "portraits")?[(long)id] is not null);

    /// <summary>All portraits and frames of a character, as the client wants them.</summary>
    public static LuaTable Portraits(LuaTable? preferences, int vocation)
    {
        var t = new LuaTable().Set(0L, true);
        foreach (int id in Data.Portraits.Keys) if (id != 0 && HasPortrait(preferences, vocation, id)) t.Set((long)id, true);
        return t;
    }

    /// <summary>The settings with another portrait, null if it does not belong to the character.</summary>
    public static LuaTable? Show(LuaTable? preferences, int vocation, long picture, long frame)
    {
        bool Mine(long id, bool isFrame) => id == 0 || id is > 0 and < 65536 && Data.Portraits.TryGetValue((int)id, out var p) && p.Frame == isFrame && HasPortrait(preferences, vocation, (int)id);
        return Mine(picture, false) && Mine(frame, true) ? With(preferences, "portrait", picture << 16 | frame) : null;
    }

    /// <summary>The character with the portrait it shows, where the client and the lists of players look for it.</summary>
    public static LuaTable Dressed(LuaTable actor) => Shown(actor[IStorage.PreferenceKey] as LuaTable) is not 0 and var shown ? PlayerPreferences.With(actor, Actor, shown) : actor;

    public static long Shown(LuaTable? preferences) => Mine(preferences)?["portrait"] as long? ?? 0;

    /// <summary>The settings with one more portrait, null if it is there already or unknown.</summary>
    public static LuaTable? AddPortrait(LuaTable? preferences, int vocation, int id) =>
        !Data.Portraits.ContainsKey(id) || HasPortrait(preferences, vocation, id) ? null : With(preferences, "portraits", PlayerPreferences.With(Part(preferences, "portraits"), (long)id, true));

    // ---- titles, as they were kept before

    /// <summary>What is left of them: those somebody had, those he wore, and the settings without them. Null if there is nothing.</summary>
    public static (int[] Titles, int[] Worn, LuaTable Without)? OldTitles(LuaTable? preferences)
    {
        if (Part(preferences, "titles") is not { Hash.Count: > 0 } had) return null;
        int[] worn = [.. (Part(preferences, "worn")?.Hash ?? []).Select(w => w.Value).OfType<long>().Select(t => (int)t)];
        return ([.. had.Hash.Select(t => t.Key).OfType<long>().Select(t => (int)t)], worn, With(With(preferences, "titles", null), "worn", null));
    }
}
