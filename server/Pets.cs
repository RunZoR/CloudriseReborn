namespace CloudriseReborn;

/// <summary>
/// The companion that follows a character, in the client "pet". Everybody has one, and it can take on different looks: a body and up to three things it wears.
/// Which looks there are and which item brings one comes from the client's table "pets". The client moves it on its own, it only has to hear how each player's companion looks.
/// Food for it, also equipment, becomes energy up to a limit. Version 2.0.5 of the game took feeding, energy and
/// skills away again and the window of 2.1 has no page for them. What the skills gave is in a collection, see <see cref="Collectibles.Pearl"/>. The energy players have is kept.
/// </summary>
static class Pets
{
    /// <summary>From the client: it wants to know the companion, another look, the companion of somebody else.</summary>
    public const int Open = 264, Create = 529, Change = 452, Look = 465;
    /// <summary>Also from the client: feeding (kind of item, number, whether the player agreed to more than fits), taking one piece apart (uid, whether it is clothing). The button of the bag sends the same.</summary>
    public const int Feed = 234, FeedGear = 550;
    /// <summary>Raising a skill and switching it on, which this version of the client has no button for any more. Refused.</summary>
    public const int Raise = 189, Apply = 527;
    /// <summary>To the client: everything, the companion after one of the two messages above, the answer to a new look, a look somebody has now, the companion of somebody else.</summary>
    public const int Whole = 383, Created = 367, Changed = 397, News = 442, Got = 455, Theirs = 593, Fed = 421;
    /// <summary>prop_sys_pet_shows, prop_sys_show_pet and prop_switch_pet, without which the client does not open the window.</summary>
    public const int Shows = 228, Visible = 146, Switch = 1024;
    /// <summary>prop_sys_pet_energy, the level that says how much of it fits, and the progress to the next level, which only grows in the Arcane Codex.</summary>
    public const int Energy = 464, Tier = 371, Debris = 372;
    /// <summary>The client's number for "it worked".</summary>
    public const long Done = 7399098717843740817;
    /// <summary>Where the settings of the character keep it, the number is that of the message.</summary>
    public const long Key = Whole;
    const int Slots = 4;

    /// <summary>Slot 1 is the body. With: the slots a body leaves free for more.</summary>
    public sealed record Kind(string Name, int Item, int Slot, int[] With);
    /// <summary>
    /// Food: the energy for one item. Parts: equipment that the button of the bag takes apart. Clothes: what would give Stardust, a currency the server does not have.
    /// Level and Most: the lowest level of the companion and how much energy fits then.
    /// </summary>
    public sealed record File(SortedDictionary<int, Kind> Looks, Dictionary<int, int>? Food = null, HashSet<int>? Parts = null, HashSet<int>? Clothes = null, int Level = 0, int Most = 0);

    public const string FileName = "pets.json";
    static readonly Lazy<File> _file = new(() => Content.Bytes(FileName) is null ? new([]) : Content.Load<File>(FileName));
    static File? _other;
    static File Data => _other ?? _file.Value;
    /// <summary>Only for the self test, with looks of its own. The food stays, other parts of the test need it at the same time.</summary>
    internal static void Replace(File? file) => _other = file is null ? null : _file.Value with { Looks = file.Looks };

    public static IReadOnlyDictionary<int, Kind> All => Data.Looks;
    /// <summary>The look everybody has: the first body. 0 if the client has none.</summary>
    public static int First => Data.Looks.FirstOrDefault(l => l.Value.Slot == 1).Key;

    public static int EnergyOf(int tid) => Data.Food?.GetValueOrDefault(tid) ?? 0;
    /// <summary>Whether this piece of equipment can be taken apart: with the button of the bag or as food in the window of the companion.</summary>
    public static bool ComesApart(int tid) => Items.IsEquip(tid) && !IsClothing(tid) && (EnergyOf(tid) > 0 || Data.Parts?.Contains(tid) == true);
    public static bool IsClothing(int tid) => Data.Clothes?.Contains(tid) == true;
    public static int Level => Data.Level;
    public static int MostEnergy => Data.Most;
    public static int FoodCount => Data.Food?.Count ?? 0;
    public static int PartCount => Data.Parts?.Count ?? 0;

    public static int EnergyIn(LuaTable? preferences) => (preferences?[Key] as LuaTable)?["energy"] is long n ? (int)Math.Clamp(n, 0, MostEnergy) : 0;
    public static LuaTable WithEnergy(LuaTable? preferences, long energy) => PlayerPreferences.With(preferences?[Key] as LuaTable, "energy", Math.Clamp(energy, 0, MostEnergy));

    /// <summary>The looks somebody has.</summary>
    public static SortedSet<int> Of(LuaTable? preferences)
    {
        var own = new SortedSet<int>();
        if (First != 0) own.Add(First);
        foreach (var (id, _) in ((preferences?[Key] as LuaTable)?["looks"] as LuaTable)?.Hash ?? []) if (id is long n && All.ContainsKey((int)n)) own.Add((int)n);
        return own;
    }

    /// <summary>How the companion looks at the moment: one look for each slot, 0 for none. Without a body it is not there.</summary>
    public static int[] Shown(LuaTable? preferences) => Checked((preferences?[Key] as LuaTable)?["shows"] as LuaTable, preferences) ?? new int[Slots];

    static int At(LuaTable? t, int slot) => (t?.Array.ElementAtOrDefault(slot - 1) ?? t?[(long)slot]) is long n and > 0 and < int.MaxValue ? (int)n : 0;

    /// <summary>The looks of a message, null if one does not belong to the player or does not go with the body.</summary>
    public static int[]? Checked(LuaTable? wanted, LuaTable? preferences)
    {
        int[] looks = [.. Enumerable.Range(1, Slots).Select(slot => At(wanted, slot))];
        if (looks[0] == 0) return looks.All(l => l == 0) ? looks : null;
        var own = Of(preferences);
        for (int slot = 1; slot <= Slots; slot++)
        {
            int look = looks[slot - 1];
            if (look != 0 && (!own.Contains(look) || All[look].Slot != slot || slot > 1 && !All[looks[0]].With.Contains(slot))) return null;
        }
        return looks;
    }

    public static LuaTable With(LuaTable? preferences, int look)
    {
        var own = preferences?[Key] as LuaTable;
        return PlayerPreferences.With(own, "looks", PlayerPreferences.With(own?["looks"] as LuaTable, (long)look, 1L));
    }

    public static LuaTable Wearing(LuaTable? preferences, int[] looks) => PlayerPreferences.With(preferences?[Key] as LuaTable, "shows", Table(looks));

    /// <summary>The looks as the client wants them, by slot.</summary>
    public static LuaTable Table(int[] looks)
    {
        var t = new LuaTable();
        for (int slot = 1; slot <= looks.Length; slot++) if (looks[slot - 1] != 0) t.Set((long)slot, (long)looks[slot - 1]);
        return t;
    }

    /// <summary>The companion itself. Without skills the client leaves that page empty.</summary>
    public static LuaTable Companion(LuaTable? preferences) => new LuaTable().Set("name", "").Set("level", 1L).Set("exp", 0L).Set("shows", Table(Shown(preferences))).Set("skills", new LuaTable());

    /// <summary>The companion and the looks its owner has, for message 383.</summary>
    public static LuaTable Everything(LuaTable? preferences)
    {
        var looks = new LuaTable();
        foreach (int look in Of(preferences)) looks.Set((long)look, true);
        return new LuaTable().Set("pet", Companion(preferences)).Set("pet_show_list", looks);
    }
}
