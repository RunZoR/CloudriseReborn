namespace CloudriseReborn;

/// <summary>
/// What of the equipment and the clothes is to be seen: the small eyes in the character window (message 510), the clothes from the wardrobe as a whole (147), ears and tail of a Fox Mage (358),
/// and whether the weapon is away outside of a fight (79). Kept with the other settings of a character, by the number of the property.
/// </summary>
static class Visible
{
    public const int Part = 510, Clothes = 147, Fox = 358, WeaponAway = 79;
    /// <summary>By slot, as in the client (modules/player/player, tEquipAndExteriorSlotToProp). What the client shows in the end is a property of its own, 19 higher.</summary>
    static readonly Dictionary<long, int> Slots = new()
    {
        [1] = Head, [2] = 110, [3] = 111, [6] = 112, [11] = 113, [15] = 114, [16] = 115, [12] = 116, [36] = 117, [37] = 118, [38] = 119, [13] = 120, [14] = 121, [32] = 123, [33] = 122, [34] = 124, [35] = 125,
    };
    const int Head = 109, Ears = 126, Tail = 127, Wardrobe = 145, Hides = 167, InTheEnd = 19;

    public static bool IsAbout(int msg) => msg is Part or Clothes or Fox or WeaponAway;

    /// <summary>What the player wants to change, null if the message is not as it should be.</summary>
    public static (int Property, bool On)? Of(int msg, object?[] a) => (msg, a) switch
    {
        (Part, [long slot, bool on, ..]) when Slots.TryGetValue(slot, out int property) => (property, on),
        (Clothes, [bool on, ..]) => (Wardrobe, on),
        (Fox, [0L, bool on, ..]) => (Ears, on),
        (Fox, [1L, bool on, ..]) => (Tail, on),
        (WeaponAway, [bool on, ..]) => (Hides, on),
        _ => null,
    };

    /// <summary>One of them as the clients hear of it.</summary>
    public static void Add(Props p, int property, bool on)
    {
        p.Add(property, on);
        if (property is >= Head and < Ears) p.Add(property + InTheEnd, on);
    }

    /// <summary>All of them, for somebody who comes into view. The equipment on the head stays hidden unless the player wants to see it, hair from the shop does not.</summary>
    public static void AddHead(Props p, LuaTable? preferences, bool hair) => Add(p, Head, Wish(preferences, Head) ?? hair);
    public static void AddFirst(Props p, LuaTable? preferences) { for (int part = 110; part <= 113; part++) Add(p, part, Wish(preferences, part) ?? true); }
    public static void AddRest(Props p, LuaTable? preferences)
    {
        for (int part = 114; part < Ears; part++) Add(p, part, Wish(preferences, part) ?? true); // pendants, cloak, robe, footprint
        Add(p, Wardrobe, Wish(preferences, Wardrobe) ?? true);
        foreach (int fox in (int[])[Ears, Tail]) Add(p, fox, Wish(preferences, fox) ?? true); // without them the small body of the Fox Mage has none
        if (Wish(preferences, Hides) is true) Add(p, Hides, true);
    }

    static bool? Wish(LuaTable? preferences, int property) => preferences?[(long)property] as bool?;

    /// <summary>The property of an NPC that makes the clients dress it as a player (modules/model/npc_model_handle, refresh_equips_as_player).</summary>
    public const int AsPlayer = 223;

    /// <summary>How a player looks, for an NPC that takes his shape: the same table the client makes of a player (GetPlayerEquips in modules/player/player), and what of it is to be seen.</summary>
    public static LuaTable Of(LuaTable actor, LuaTable worn)
    {
        long Int(string key, long usual) => actor[key] is long n ? n : usual;
        long body = Int("prop_base_skeleton", 1);
        var preferences = actor[IStorage.PreferenceKey] as LuaTable;
        var (looks, shown) = (new LuaTable(), new LuaTable());
        foreach (var (slot, item) in worn.Hash) looks.Set(slot, item);
        for (int i = 0; i < worn.Array.Count; i++) looks.Set(i + 1L, worn.Array[i]);
        foreach (var (slot, property) in Slots) shown.Set(slot, Wish(preferences, property) ?? (property != Head || worn[25L] is not null));
        return looks.Set("base_face", Int("prop_sys_avatar_feature", 0)).Set("feature_face", actor["prop_sys_avatar_feature_face"] as string ?? "").Set("gender", body == 1 ? 0 : 1).Set("skl_name", body)
            .Set("role_skel", body).Set("vocation", Int("prop_base_vocation", 0)).Set("show_ears", Wish(preferences, Ears) ?? true).Set("show_tail", Wish(preferences, Tail) ?? true)
            .Set("show_exterior", Wish(preferences, Wardrobe) ?? true).Set("hide_hair", 0).Set("is_other", true).Set("show_equips", shown);
    }
}
