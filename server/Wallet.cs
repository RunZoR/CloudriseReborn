namespace CloudriseReborn;

/// <summary>
/// What an account has from the shop: coins, clothes, mounts and shared collections, for all its characters. What a character wears is its own (<see cref="Mall.State"/>, <see cref="Mounts.State"/>).
/// Several characters of an account can be in the game at once and share this object, so whoever does more than one thing with it holds <see cref="Gate"/>.
/// </summary>
sealed class Wallet
{
    public readonly Lock Gate = new();
    readonly SortedDictionary<int, (int Price, string At)> _clothes = [];
    readonly SortedDictionary<int, string> _mounts = [];
    readonly SortedSet<int> _portraits = [];
    readonly SortedDictionary<int, Collectibles.Owned> _collections = [];
    long _coins;

    public long Coins { get { lock (Gate) return _coins; } }
    /// <summary>The account has never been here since there is a shop, and has just got the starting coins.</summary>
    public bool IsNew { get; private init; }

    public void Pay(long amount) { lock (Gate) _coins = Math.Clamp(_coins + amount, 0, Mall.MostCoins); }

    public void Buy(int id, int price)
    {
        lock (Gate)
        {
            if (price < 0 || price > _coins || !_clothes.TryAdd(id, (price, Database.Now))) throw new InvalidOperationException("purchase without a check");
            _coins -= price;
        }
    }

    public bool Has(int exterior) { lock (Gate) return _clothes.ContainsKey(exterior); }
    public int[] Clothes { get { lock (Gate) return [.. _clothes.Keys]; } }

    public bool HasMount(int id) { lock (Gate) return _mounts.ContainsKey(id); }
    public bool AddMount(int id) { lock (Gate) return _mounts.TryAdd(id, Database.Now); }
    public int[] MountIds { get { lock (Gate) return [.. _mounts.Keys]; } }
    public string? MountSince(int id) { lock (Gate) return _mounts.GetValueOrDefault(id); }
    public bool HasPortrait(int id) { lock (Gate) return _portraits.Contains(id); }
    public bool AddPortrait(int id) { lock (Gate) return _portraits.Add(id); }
    public int[] PortraitIds { get { lock (Gate) return [.. _portraits]; } }
    public Collectibles.Owned? Collection(int id) { lock (Gate) return _collections.TryGetValue(id, out var o) ? o : null; }
    public void PutCollection(int id, Collectibles.Owned o) { lock (Gate) _collections[id] = o; }
    public int[] CollectionIds { get { lock (Gate) return [.. _collections.Keys]; } }

    public LuaTable Save()
    {
        lock (Gate)
            return new LuaTable().Set("coins", _coins)
                .Set("exteriors", new LuaTable([.. _clothes.Select(o => (object?)new LuaTable((long)o.Key, (long)o.Value.Price, o.Value.At))]))
                .Set("mounts", new LuaTable([.. _mounts.Select(m => (object?)new LuaTable((long)m.Key, m.Value))]))
                .Set("portraits", new LuaTable([.. _portraits.Select(id => (object?)new LuaTable((long)id))]))
                .Set("collections", new LuaTable([.. _collections.Select(o => (object?)new LuaTable(o.Value.Row(o.Key)))]));
    }

    public static Wallet From(LuaTable saved, int? startCoins = null)
    {
        var w = new Wallet { IsNew = saved["coins"] is null };
        w._coins = saved["coins"] is long c ? Math.Clamp(c, 0, Mall.MostCoins) : startCoins ?? Config.Now.Shop.StartCoins;
        foreach (var o in (saved["exteriors"] as LuaTable)?.Array.OfType<LuaTable>() ?? [])
            if (o.Array is [long id, long price, string at]) w._clothes[(int)id] = ((int)price, at);
        foreach (var o in (saved["mounts"] as LuaTable)?.Array.OfType<LuaTable>() ?? [])
            if (o.Array is [long id, string at]) w._mounts[(int)id] = at;
        foreach (var p in (saved["portraits"] as LuaTable)?.Array.OfType<LuaTable>() ?? [])
            if (p.Array is [long id and > 0 and <= ushort.MaxValue]) w._portraits.Add((int)id);
        foreach (var row in (saved["collections"] as LuaTable)?.Array ?? []) if (Collectibles.Owned.From(row) is var (collection, owned)) w._collections[collection] = owned;
        return w;
    }
}
