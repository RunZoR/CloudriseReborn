namespace CloudriseReborn;

/// <summary>
/// Portraits and titles. The client has the tables of both and asks the server who owns which of them (modules/portrait and modules/title). The portraits of a class and the plain frames belong to everybody from
/// the beginning, the others and all titles come with items. What somebody owns and wears is kept with the settings of the character.
/// </summary>
static class Honors
{
    public const string FileName = "honors.json", Key = "honors", Actor = "prop_sys_portrait";
    /// <summary>Properties: the portrait somebody shows (picture * 65536 + frame), the titles he wears, the portraits he owns, and whether the window may change something.</summary>
    public const int Portrait = 105, Worn = 175, Owned = 394, MayChange = 1049;
    // What the client sends, and what it is told: a new portrait, all titles, a new one
    public const int UsePortrait = 4, Wear = 500, TakeOff = 184, NewPortrait = 423, AllTitles = 461, NewTitle = 242;

    /// <summary>Classes: one bit for each. Free: everybody of these classes has it.</summary>
    public sealed record Picture(bool Frame, int Classes, bool Free);
    /// <summary>Place: 1 before the name, 2 the other line. By number of the title.</summary>
    public sealed class Book
    {
        public SortedDictionary<int, Picture> Portraits { get; init; } = [];
        public SortedDictionary<int, int> Titles { get; init; } = [];
    }
    public static readonly Book Data = Content.Load<Book>(FileName);

    static LuaTable? Mine(LuaTable? preferences) => preferences?[Key] as LuaTable;
    static LuaTable? Part(LuaTable? preferences, string part) => Mine(preferences)?[part] as LuaTable;
    static LuaTable With(LuaTable? preferences, string part, object? value) => PlayerPreferences.With(preferences, Key, PlayerPreferences.With(Mine(preferences), part, value));

    // ---- portraits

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

    // ---- titles

    public static bool HasTitle(LuaTable? preferences, long id) => Part(preferences, "titles")?[id] is not null;

    /// <summary>All titles of a character. None of them ends.</summary>
    public static LuaTable Titles(LuaTable? preferences)
    {
        var t = new LuaTable();
        foreach (var (id, _) in Part(preferences, "titles")?.Hash ?? []) t.Set(id, new LuaTable());
        return t;
    }

    public static LuaTable? AddTitle(LuaTable? preferences, int id) =>
        !Data.Titles.ContainsKey(id) || HasTitle(preferences, id) ? null : With(preferences, "titles", PlayerPreferences.With(Part(preferences, "titles"), (long)id, true));

    /// <summary>The settings with this title on, in the place it belongs to. Null if the character does not have it.</summary>
    public static LuaTable? PutOn(LuaTable? preferences, long id) => HasTitle(preferences, id) && Data.Titles.TryGetValue((int)id, out int place) ? With(preferences, "worn", PlayerPreferences.With(Part(preferences, "worn"), (long)place, id)) : null;
    public static LuaTable? PutOff(LuaTable? preferences, long place) => Part(preferences, "worn")?[place] is null ? null : With(preferences, "worn", PlayerPreferences.With(Part(preferences, "worn"), place, null));

    /// <summary>The titles somebody wears, for everybody who sees him. The client looks only at the numbers.</summary>
    public static LuaTable OnShow(LuaTable? preferences)
    {
        var t = new LuaTable();
        foreach (var (_, id) in Part(preferences, "worn")?.Hash ?? []) if (id is long title && HasTitle(preferences, title)) t.Set(title, true);
        return t;
    }
}
