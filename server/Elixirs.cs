using System.Globalization;

namespace CloudriseReborn;

/// <summary>
/// Elixirs (丹枢), a page of the skill window. Each holds a supply that items fill, and every use takes some of it. What it does is a buff with a program of the client.
/// Numbers come from the tables medicine and collection, how strong one is from combat/extra_global_interface.share. See docs/03-Systems/Elixirs.md.
/// </summary>
static class Elixirs
{
    /// <summary>
    /// Collection: its number when it is used, as for a mount. Costs: from which level on a use takes how much of the supply, of which there can be Most. Cooldown in milliseconds,
    /// Together: the cooldowns it shares. Refills: full again whenever its owner gets up at a Dragonstar. Text: what it does, with {1} for how strong it is.
    /// </summary>
    public sealed record Elixir(int Id, int Collection, int Buff, double Worth, int Most, int Level, int[][] Costs, int Cooldown, int[] Together, bool Refills, string Name, string Text)
    {
        public int CostAt(int level) => Costs.LastOrDefault(c => c[0] <= level) is [_, var cost] ? cost : 0;
    }

    /// <summary>What a character has of them, for the client: { [number] = { dwValue, dwValueMax } }. One that is missing there stays grey.</summary>
    public const int Supply = 407;
    /// <summary>What makes all of them stronger. Nothing on this server gives it yet.</summary>
    public const int Bonus = 846;
    /// <summary>Where a character keeps them, among its preferences: { [number] = { left, most } }.</summary>
    public const string Key = "elixirs";
    /// <summary>The one that gives back the resource of a class. Its program asks for the strength itself, with the name of the resource.</summary>
    const int Spirit = 20;

    static Lazy<IReadOnlyDictionary<int, Elixir>> _all = new(() => Content.Load<Elixir[]>("elixirs.json").ToDictionary(e => e.Id));
    public static IReadOnlyDictionary<int, Elixir> All => _all.Value;
    public static Elixir? ByCollection(long collection) => All.Values.FirstOrDefault(e => e.Collection == collection);
    /// <summary>For the self-test: other elixirs than those of the game.</summary>
    public static void Use(params Elixir[] elixirs) => _all = new(() => elixirs.ToDictionary(e => e.Id));

    public static (int Left, int Most) Of(LuaTable? preferences, Elixir e) =>
        (preferences?[Key] as LuaTable)?[(long)e.Id] is LuaTable { Array: [long left, long most] } ? ((int)Math.Clamp(left, 0, int.MaxValue), (int)Math.Clamp(most, 1, int.MaxValue)) : (e.Refills ? e.Most : 0, e.Most);

    /// <summary>Whether the character knows it. One that refills by itself belongs to everybody, the others come with the first item that fills them.</summary>
    public static bool Has(LuaTable? preferences, Elixir e) => e.Refills || (preferences?[Key] as LuaTable)?[(long)e.Id] is LuaTable;

    /// <summary>The preferences with another supply of one of them.</summary>
    public static LuaTable With(LuaTable? preferences, Elixir e, int left) =>
        PlayerPreferences.With(preferences, Key, PlayerPreferences.With(preferences?[Key] as LuaTable, (long)e.Id, new LuaTable((long)Math.Clamp(left, 0, Of(preferences, e).Most), (long)Of(preferences, e).Most)));

    public static LuaTable ForClient(LuaTable? preferences)
    {
        var all = new LuaTable();
        foreach (var e in All.Values.Where(e => Has(preferences, e)).OrderBy(e => e.Id))
            all.Set((long)e.Id, new LuaTable().Set("dwValue", (long)Of(preferences, e).Left).Set("dwValueMax", (long)Of(preferences, e).Most));
        return all;
    }

    /// <summary>
    /// How strong an elixir is (GetMedicineBuffCoef). Some only go by the level, most by what the table says. Those of an earlier time do next to nothing for whoever has outgrown them.
    /// </summary>
    public static double Strength(int id, int level, double bonus = 0, string resource = "")
    {
        double more = 1 + bonus, step = ((Math.Max(level, 37) - 37) / 4 + 3) / 2.0;
        switch (id)
        {
            case 3: return 0.01 * more;
            case 13: return step * 5 * more;
            case 14: return 0.5 * more;
            case 15: return 10000;
            case 16: return 5000;
            case 17: return 0.3 * more;
            case Spirit: return (resource switch { "fMf1" => 0.5, "fMf2" or "fSm2" or "fZy2" or "fYf2" or "fLk2" => 0.2, _ => 0.8 }) * more;
            case 21: return step * 100 * more;
        }
        bool outgrown = id switch { >= 1 and <= 19 or >= 91 and <= 101 => level >= 74, >= 22 and <= 57 => level >= 145, >= 58 and <= 90 => level >= 146, _ => false };
        return (All.GetValueOrDefault(id)?.Worth ?? 0) * more * (outgrown ? 0.03 : 1);
    }

    /// <summary>What the program of the buff gets along: how strong, and of which elixir.</summary>
    public static Lua.Table Along(Elixir e, double strength)
    {
        var with = new Lua.Table { ["nMedicineIndex"] = (long)e.Id };
        if (e.Id != Spirit) with["nValue"] = strength;
        return with;
    }

    /// <summary>What the buff says about itself (GetMedicineDescription). Shares are written as such: "{1}%".</summary>
    public static string TextOf(int id, double strength)
    {
        if (All.GetValueOrDefault(id) is not { } e) return "";
        double shown = e.Text.Contains("{1}%") && strength is > 0 and <= 5 ? strength * 100 : strength;
        return e.Text.Replace("{1}", shown.ToString(shown < 1 ? "0.##" : "0", CultureInfo.InvariantCulture));
    }
}
