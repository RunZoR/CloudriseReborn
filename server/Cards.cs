namespace CloudriseReborn;

/// <summary>
/// The card of a player (modules/visitingcard): a figure put together from parts, a background with its frame, stickers, labels and a line about oneself. The menu of a player shows it, the own one is designed in
/// a window of its own. What everybody can use from the start comes from the client's tables, the rest was sold or earned and is not given out here.
/// </summary>
static class Cards
{
    /// <summary>Client: opens the own card, saves it. Server: the own card with what can be used for it (the third value: "saved"), the window, the card of somebody else.</summary>
    public const int Open = 410, Save = 251, Mine = 651, Window = 716, Mood = 458, MoodOf = 108;
    /// <summary>Part: where it belongs, 1 hair behind to 14 the robe, or the layer of the background. Body: for which skeleton, 0 for all.</summary>
    public sealed record Piece(int Id, int Part, int Body);
    public sealed record File(Piece[] Figure, Piece[] Background, int[] Labels);

    static readonly Lazy<File> _all = new(() => Content.Bytes("cards.json") is null ? new([], [], []) : Content.Load<File>("cards.json"));
    const string Key = "card"; // among the settings of the character
    const int MostLabels = 3, LongestMood = 65, Colours = 18;

    static IEnumerable<Piece> FigureOf(long body) => _all.Value.Figure.Where(p => p.Body == 0 || p.Body == body);

    /// <summary>One piece for each part: the one that was chosen, or the first one, as everybody has it who has never changed anything.</summary>
    static LuaTable Chosen(IEnumerable<Piece> pieces, LuaTable? kept)
    {
        var t = new LuaTable();
        foreach (var part in pieces.GroupBy(p => p.Part).OrderBy(g => g.Key)) t.Set((long)part.Key, kept?[(long)part.Key] as long? ?? part.First().Id);
        return t;
    }

    /// <summary>What can be used: by kind (1 labels, 2 parts of the figure, 3 backgrounds, 5 stickers), each number with true.</summary>
    public static LuaTable Owned(LuaTable actor)
    {
        static LuaTable All(IEnumerable<int> ids) { var t = new LuaTable(); foreach (int id in ids) t.Set((long)id, true); return t; }
        return new LuaTable().Set(1L, All(_all.Value.Labels)).Set(2L, All(FigureOf(BodyOf(actor)).Select(p => p.Id))).Set(3L, All(_all.Value.Background.Select(p => p.Id))).Set(4L, new LuaTable()).Set(5L, new LuaTable());
    }

    static long BodyOf(LuaTable actor) => actor["prop_base_skeleton"] as long? ?? 1;
    public static string MoodIn(LuaTable? preferences) => preferences?[(long)MoodOf] as string ?? "";

    /// <summary>
    /// About the player, the figure, the background and the stickers. A sticker with the number 0 says where the figure lies between the others, without it the client stops.
    /// </summary>
    public static LuaTable Of(LuaTable actor, int level, double gear)
    {
        var preferences = actor[IStorage.PreferenceKey] as LuaTable;
        var kept = preferences?[Key] as LuaTable;
        var about = new LuaTable()
            .Set("player_info", new LuaTable().Set("name", actor["prop_base_name"] as string ?? "").Set("portrait", actor["prop_sys_portrait"] as long? ?? 0L).Set("server", 1L)
                .Set("vocation", actor["prop_base_vocation"] as long? ?? 0L).Set("level", (long)level).Set("camp", 0L).Set("desc", MoodIn(preferences)).Set("is_online", true))
            .Set("score_info", new LuaTable().Set(4L, (long)gear)) // 4 is the best equipment
            .Set("relation_info", new LuaTable().Set("target_pid", 0L).Set("desc", "")).Set("tags_info", kept?["labels"] as LuaTable ?? new())
            .Set("achieve_info", new LuaTable()).Set("mount_info", new LuaTable()).Set("exterior_info", new LuaTable());
        about.Set("frame_color", kept?["colour"] as long? ?? 1L); // without one the window stops halfway while it opens
        return new(about, Chosen(FigureOf(BodyOf(actor)), kept?["figure"] as LuaTable), Chosen(_all.Value.Background, kept?["background"] as LuaTable), new LuaTable(new LuaTable().Set("ID", 0L)));
    }

    /// <summary>What of a card is kept: only what belongs to it and can be used.</summary>
    public static LuaTable Checked(LuaTable actor, LuaTable sent)
    {
        var parts = sent.Array;
        static IEnumerable<(long Part, long Id)> Pairs(object? v)
        {
            if (v is not LuaTable t) yield break;
            foreach (var (i, item) in t.Array.Index()) if (item is long id) yield return (i + 1, id);
            foreach (var (key, item) in t.Hash) if (key is long part && item is long id) yield return (part, id);
        }
        static LuaTable Fitting(object? v, IEnumerable<Piece> can)
        {
            var (t, all) = (new LuaTable(), can.Select(p => ((long)p.Part, (long)p.Id)).ToHashSet());
            foreach (var pair in Pairs(v)) if (all.Contains(pair)) t.Set(pair.Part, pair.Id);
            return t;
        }
        var about = parts.ElementAtOrDefault(0) as LuaTable;
        var kept = new LuaTable().Set("figure", Fitting(parts.ElementAtOrDefault(1), FigureOf(BodyOf(actor)))).Set("background", Fitting(parts.ElementAtOrDefault(2), _all.Value.Background));
        kept.Set("labels", new LuaTable([.. Pairs(about?["tags_info"]).OrderBy(p => p.Part).Select(p => p.Id).Where(id => _all.Value.Labels.Contains((int)id)).Distinct().Take(MostLabels).Select(id => (object?)id)]));
        if (about?["frame_color"] is long colour and >= 1 and <= Colours) kept.Set("colour", colour);
        return kept;
    }

    /// <summary>The line about oneself, null if it cannot be one.</summary>
    public static string? MoodFrom(object? said) => said is string line && line.Trim() is { Length: <= LongestMood } mood && !mood.Any(char.IsControl) ? mood : null;

    public static LuaTable With(LuaTable? preferences, LuaTable card) => PlayerPreferences.With(preferences, Key, card);
}
