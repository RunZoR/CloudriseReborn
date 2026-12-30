namespace CloudriseReborn;

/// <summary>
/// Titles over the head (place 1) and beside the name (place 2). One of each can be worn. Which there are, for how long and who may have them comes from the
/// client, as do the items that give one. Read from modules/title, addons/Avatar and addons/BillBoard.
/// </summary>
static class Titles
{
    /// <summary>Time: how long it lasts in milliseconds, 0 for good. Bodies: one bit for each kind of body. Camps: the sides of the war of the factions that may wear it, 0 is none.</summary>
    public sealed record Title(string Name, int Place, long Time, int Bodies, int[] Camps)
    {
        public bool Fits(int skeleton) => (Bodies & 1 << skeleton) != 0 && Camps.Contains(0); // nobody has joined a side here
    }

    /// <summary>Quests: the titles of achievements that need nothing but one quest.</summary>
    public sealed record File(SortedDictionary<int, Title> All, SortedDictionary<int, int> Items, SortedDictionary<int, int> Quests);

    static readonly File Data = Content.Load<File>("titles.json");
    public static IReadOnlyDictionary<int, Title> All => Data.All;
    /// <summary>The title an item gives, 0 for none.</summary>
    public static int Of(int item) => Data.Items.GetValueOrDefault(item);
    public static IReadOnlyDictionary<int, int> ByItem => Data.Items;
    public static IReadOnlyDictionary<int, int> ByQuest => Data.Quests;

    /// <summary>Client: wear one, take off the one at a place. Server: all, a new one, one is gone, one lasts longer.</summary>
    public const int Wear = 500, TakeOff = 184, Whole = 461, Added = 242, Removed = 751, Changed = 661;
    /// <summary>prop_sys_title_enabled_list: {[title] = text} of those that are worn, for everybody. prop_sys_title_list: those one has, for oneself.</summary>
    public const int Worn = 175, Owned = 436;
    public const int Places = 2;

    /// <summary>What the client keeps about a title. It adds both numbers for the date it writes behind the name.</summary>
    public static LuaTable About(int title, long ends) => ends == Bag.ForGood ? new() : new LuaTable().Set("start_time", ends - All[title].Time).Set("exist_time", All[title].Time);

    public static LuaTable ListOf(Bag bag)
    {
        var list = new LuaTable();
        foreach (var (title, ends) in bag.Titles()) if (All.ContainsKey(title)) list.Set((long)title, About(title, ends));
        return list;
    }

    public static LuaTable OwnedBy(Bag bag)
    {
        var list = new LuaTable();
        foreach (var (title, _) in bag.Titles()) if (All.ContainsKey(title)) list.Set((long)title, true);
        return list;
    }

    public static LuaTable WornBy(Bag bag)
    {
        var worn = new LuaTable();
        for (int place = 1; place <= Places; place++)
            if (bag.TitleAt(place) is not 0 and var title && All.TryGetValue(title, out var t)) worn.Set((long)title, new LText(t.Name));
        return worn;
    }
}
