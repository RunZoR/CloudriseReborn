namespace CloudriseReborn;

/// <summary>
/// The six sets of equipment of a character, one of which is worn. Their list can be put into another order, and a piece can belong to several of them (addons/Avatar/EquipSolution
/// and modules/item/equip_solution of the client). It lies in one set at a time and comes along when the player changes to another one it belongs to.
/// </summary>
sealed partial class Bag
{
    /// <summary>From the client: a worn piece belongs to another set as well, or no longer (place, set, yes or no). A set goes up or down in the list (number, up or down).</summary>
    public const int ShareSet = 231, OrderSet = 337;
    readonly int[] _order = [.. Enumerable.Range(0, Sets)]; // which set stands where in the list
    readonly SortedDictionary<(int Place, int Slot), long> _shared = []; // pieces that belong to a set but lie somewhere else, by their own number
    string _told = "";

    /// <summary>For prop_sys_equip_solutions, the names of the sets in the order of the list.</summary>
    public LuaTable SetNames() => new([.. _order.Select(s => (object?)new LuaTable().Set("loc", FirstSet + s).Set("name", _sets[s].Name).Set("simpleName", _sets[s].Short))]);

    /// <summary>For property 417: {[set] = {[slot] = number of the item}}. Without it the client cannot open the list of sets beside a piece.</summary>
    public LuaTable Pieces()
    {
        var sets = Enumerable.Range(FirstSet, Sets).ToDictionary(p => p, _ => new LuaTable());
        var own = new HashSet<long>();
        foreach (var ((place, slot), i) in _items) { own.Add(i.Uid); if (sets.TryGetValue(place, out var set)) set.Set((long)slot, i.Uid); }
        foreach (var ((place, slot), uid) in _shared) if (own.Contains(uid) && sets.TryGetValue(place, out var set) && set[(long)slot] is null) set.Set((long)slot, uid);
        var t = new LuaTable();
        foreach (var (place, set) in sets) t.Set((long)place, set);
        return t;
    }

    /// <summary>Whether the sets hold other pieces than when this was asked last.</summary>
    public bool PiecesChanged()
    {
        string now = string.Join(' ', _items.Where(i => IsSet(i.Key.Place)).Select(i => (i.Key.Place, i.Key.Slot, i.Value.Uid)).Concat(_shared.Select(s => (s.Key.Place, s.Key.Slot, s.Value))));
        if (now == _told) return false;
        _told = now;
        return true;
    }

    /// <summary>What is worn at this place belongs to another set as well, or no longer. A piece of the other set that lay there goes into the bag.</summary>
    public bool Share(int slot, int set, bool on)
    {
        if (!IsSet(set) || set == Worn || slot is < 1 or > WornSlots) return false;
        if (!on) return _shared.Remove((set, slot));
        if (_items.GetValueOrDefault((Worn, slot)) is not { } piece) return false;
        if (_items.ContainsKey((set, slot)) && !(Free(Pack) is > 0 and var free && Move(set, slot, Pack, free))) return false;
        _shared[(set, slot)] = piece.Uid;
        return true;
    }

    /// <summary>The pieces that belong to a set and lie in the bag or in another set go there. Those that are gone are forgotten.</summary>
    void Gather(int set)
    {
        foreach (var ((place, slot), uid) in _shared.Where(s => s.Key.Place == set).ToArray())
        {
            var at = _items.Where(i => i.Value.Uid == uid).Select(i => i.Key).FirstOrDefault();
            if (at == default) { _shared.Remove((place, slot)); continue; }
            if (at.Place != Pack && !IsSet(at.Place)) continue; // it is in the bank
            if (_items.ContainsKey((place, slot))) { _shared.Remove((place, slot)); continue; }
            if (!Move(at.Place, at.Slot, place, slot)) continue;
            _shared.Remove((place, slot));
            if (IsSet(at.Place)) _shared[at] = uid;
        }
    }

    public void WearSet(int place)
    {
        if (!IsSet(place) || place == Worn) return;
        Gather(place);
        Worn = place;
        WornChanged = true;
        _news.Add([SetSwitch, place]);
    }

    /// <summary>The number is the place in the list.</summary>
    public void NameSet(int number, string name, string brief)
    {
        if (number is < 1 or > Sets || name.Length is 0 or > 40 || brief.Length is 0 or > 8) return;
        _sets[_order[number - 1]] = (name, brief);
        SetsChanged = true;
    }

    /// <summary>A set changes places with the one above it or below it.</summary>
    public void OrderSets(int number, bool up)
    {
        int at = number - 1, to = up ? at - 1 : at + 1;
        if (at is < 0 or >= Sets || to is < 0 or >= Sets) return;
        (_order[at], _order[to]) = (_order[to], _order[at]);
        SetsChanged = true;
    }

    LuaTable SavedOrder() => new([.. _order.Select(s => (object?)(long)s)]);
    LuaTable SavedShares() => new([.. _shared.Select(s => (object?)new LuaTable((long)s.Key.Place, (long)s.Key.Slot, s.Value))]);
    void LoadSets(LuaTable t)
    {
        if ((t["order"] as LuaTable)?.Array is { Count: Sets } order && order.OfType<long>().Order().SequenceEqual(Enumerable.Range(0, Sets).Select(n => (long)n))) for (int i = 0; i < Sets; i++) _order[i] = (int)(long)order[i]!;
        foreach (var x in (t["shared"] as LuaTable)?.Array ?? [])
            if (x is LuaTable { Array: [long place, long slot, long uid] } && IsSet((int)place) && slot is >= 1 and <= WornSlots) _shared[((int)place, (int)slot)] = uid;
    }
}
