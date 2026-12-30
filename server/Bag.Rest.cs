namespace CloudriseReborn;

/// <summary>
/// What the tables of the database have no column for: the order of the sets, the pieces that belong to several of them, the values of the last meal, the locks on items, and which of the
/// items that wait for room are bound. It lies with the settings of the character, which are saved as they are.
/// </summary>
sealed partial class Bag
{
    /// <summary>Among the settings of the character.</summary>
    public const string RestKey = "bag";

    public LuaTable Rest()
    {
        var t = new LuaTable();
        void Add(string name, IEnumerable<object?> all) { if (new LuaTable([.. all]) is { Array.Count: > 0 } list) t.Set(name, list); }
        if (!_order.SequenceEqual(Enumerable.Range(0, Sets))) Add("order", _order.Select(s => (object?)(long)s));
        Add("shared", _shared.Select(s => (object?)new LuaTable((long)s.Key.Place, (long)s.Key.Slot, s.Value)));
        Add("meal", Meal.Select(m => (object?)new LuaTable(m.Key, m.Value)));
        Add("locked", _items.Values.Where(i => i.Locked).Select(i => i.Uid).Order().Select(uid => (object?)uid));
        Add("bound", _waiting.Index().Where(w => w.Item.Bound).Select(w => (object?)(long)w.Index));
        return t;
    }

    void TakeRest(LuaTable t)
    {
        IEnumerable<object?> All(string name) => (t[name] as LuaTable)?.Array ?? [];
        if (All("order").OfType<long>().ToArray() is { Length: Sets } order && order.Order().SequenceEqual(Enumerable.Range(0, Sets).Select(n => (long)n))) for (int i = 0; i < Sets; i++) _order[i] = (int)order[i];
        foreach (var x in All("shared"))
            if (x is LuaTable { Array: [long place, long slot, long uid] } && IsSet((int)place) && slot is >= 1 and <= WornSlots) _shared[((int)place, (int)slot)] = uid;
        Meal = All("meal").OfType<LuaTable>().Where(m => m.Array is [string, double]).DistinctBy(m => m.Array[0]).ToDictionary(m => (string)m.Array[0]!, m => (double)m.Array[1]!);
        var locked = All("locked").OfType<long>().ToHashSet();
        foreach (var i in _items.Values) i.Locked = locked.Contains(i.Uid);
        var bound = All("bound").OfType<long>().ToHashSet();
        foreach (var (n, w) in _waiting.ToArray().Index()) { _waiting.Dequeue(); _waiting.Enqueue((w.Tid, w.Count, w.Bound || bound.Contains(n))); }
    }
}
