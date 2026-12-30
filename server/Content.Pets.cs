namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The looks of the companions, see <see cref="Pets"/>.</summary>
static partial class Content
{
    static void WritePets(Source from)
    {
        Pets.File all;
        try { all = PetContent(from.Tables); }
        catch (Exception e) when (e is not OutOfMemoryException) { Program.Log("The companions cannot be read: " + e.Message); all = new([]); }
        Write(Pets.FileName, all);
        Program.Log($"{all.Looks.Count} looks for companions, {all.Looks.Values.Count(l => l.Item != 0)} of them come from an item. {all.Food?.Count ?? 0} kinds of food, {all.Parts?.Count ?? 0} pieces come apart");
    }

    /// <summary>The table "pets" holds several sheets. That of the looks names the slot, the item and with slot_limit the slots a body leaves free.</summary>
    public static Pets.File PetContent(Dictionary<string, Table> t)
    {
        var items = PetItems(t);
        var looks = new SortedDictionary<int, Pets.Kind>();
        foreach (var (key, v) in Sub(t.GetValueOrDefault("pets"), "pet_show_sheet") ?? [])
            if (v is Table look && int.TryParse(key.ToString(), out int id) && id > 0)
                looks[id] = new(Str(look, "name"), items.GetValueOrDefault(id), Math.Clamp(Int(look, "slot"), 1, 4),
                    [.. (Sub(look, "slot_limit") ?? []).Where(s => s.Value is not (null or false or 0L) && int.TryParse(s.Key.ToString(), out _)).Select(s => int.Parse(s.Key.ToString()!)).Where(s => s > 1).Order()]);
        var lowest = (Sub(t.GetValueOrDefault("pets"), "pet_level_sheet") ?? []).Values.OfType<Table>().OrderBy(l => Int(l, "level")).FirstOrDefault();
        var food = new Dictionary<int, int>();
        HashSet<int> parts = [], clothes = [];
        var yields = t.GetValueOrDefault("equip_breakinfo") ?? [];
        foreach (var i in t["items"].Values.OfType<Table>())
        {
            int tid = Int(i, "tid");
            if (Int(i, "exterior_chip") > 0) { clothes.Add(tid); continue; }
            if (int.TryParse(Str(Sub(i, "effects"), "Effect_pet_exp"), out int energy) && energy > 0) food[tid] = energy;
            // CanFeedPet of the client: always with "breakup", with "breakitem" only at the levels with a yield of their own
            if (tid >> 24 is 5 or 6 or 7 && (i.GetValueOrDefault("breakup") is true || i.GetValueOrDefault("breakitem") is true && Int(i, "templ_lv") >= YieldsFrom(yields))) parts.Add(tid);
        }
        return new(looks, food, parts, clothes, Int(lowest, "level"), Int(lowest, "max_energy"));
    }

    /// <summary>The lowest level of equipment in the table of yields.</summary>
    static int YieldsFrom(Table yields) => yields.Keys.OfType<long>().Select(k => (int)k).DefaultIfEmpty(int.MaxValue).Min();

    /// <summary>Which item brings a look: its effect says so.</summary>
    static Dictionary<int, int> PetItems(Dictionary<string, Table> t)
    {
        var items = new Dictionary<int, int>();
        foreach (var i in t["items"].Values.OfType<Table>()) if (PetLook(Sub(i, "effects")) is > 0 and var look) items.TryAdd(look, Int(i, "tid"));
        return items;
    }

    static int PetLook(Table? effects) => int.TryParse(Str(effects, "Effect_pet_illusion"), out int look) ? look : 0;
}
