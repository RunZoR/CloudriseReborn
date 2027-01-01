namespace CloudriseReborn;

/// <summary>
/// One copy of a map, for those it belongs to. Whoever is on it carries it in <see cref="Place.Copy"/>, everything that compares places
/// then keeps the copies apart. A copy exists only while the server runs, so a place on one is never saved.
/// </summary>
sealed class Instance(int uid, int map, int difficulty, string owner, Place entry)
{
    public readonly int Uid = uid, Map = map, Difficulty = difficulty;
    /// <summary>Whose copy it is: "group:5", "player:1001". Housing can use a word of its own.</summary>
    public string Owner = owner;
    /// <summary>Where one arrives.</summary>
    public readonly Place Entry = entry;
    public long UsedAt = Environment.TickCount64;
    public bool Closed;
    /// <summary>Put together by the group finder. Its loot is always personal.</summary>
    public bool Matched;
    /// <summary>What everybody the finder has brought here came for. Those who left stay in it, so that it is known what the group lacks.</summary>
    public readonly System.Collections.Concurrent.ConcurrentDictionary<long, Finder.Role> Seats = [];
    /// <summary>What has been done in a dungeon, null on other maps.</summary>
    public Progress? Progress;
    /// <summary>A dungeon somebody has put together himself, null for all others.</summary>
    public Site? Site;
    /// <summary>The dungeon of the original whose rules count here: that of the map, 0 for one of somebody's own.</summary>
    public int Book => Site is null ? Map : 0;

    readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _seen = [];
    /// <summary>The cutscenes that have played here, see Game.Scenes. See says whether this is the first time.</summary>
    public bool See(string scene) => _seen.TryAdd(scene, true);
    public bool HasSeen(string scene) => _seen.ContainsKey(scene);
    /// <summary>Since when the bosses before a cutscene have been defeated.</summary>
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> Ready = [];
}

/// <summary>All copies of maps. It knows nothing about dungeons: what stands on a copy and who may enter is up to the caller.</summary>
sealed class Instances
{
    /// <summary>Copies have numbers above those of all maps. The client only compares them.</summary>
    public const int FirstUid = 1_000_000;

    readonly Lock _lock = new();
    readonly Dictionary<int, Instance> _all = [];
    int _last = FirstUid;

    public int Count { get { lock (_lock) return _all.Count; } }

    /// <summary>The copy of a map that belongs to the first of these owners who has one.</summary>
    public Instance? Find(int map, params IEnumerable<string> owners)
    {
        lock (_lock)
        {
            foreach (var owner in owners)
                if (_all.Values.FirstOrDefault(i => i.Book == map && i.Owner == owner) is { } found) { found.UsedAt = Environment.TickCount64; return found; }
            return null;
        }
    }

    /// <summary>All copies of an owner.</summary>
    public Instance[] Of(string owner) { lock (_lock) return [.. _all.Values.Where(i => i.Owner == owner)]; }

    /// <summary>The copies of somebody's own dungeon that belong to this owner, or to anybody.</summary>
    public Instance[] Sites(string? plan, string? owner = null)
    {
        lock (_lock) return [.. _all.Values.Where(i => i.Site is { } site && (plan is null || site.Plan.Name.Equals(plan, StringComparison.OrdinalIgnoreCase)) && (owner is null || i.Owner == owner))];
    }

    /// <summary>
    /// The copy this owner has of the map, or a new one. `fill` puts there what belongs on it, before anybody else can get the copy.
    /// Null if there are too many copies.
    /// </summary>
    public Instance? Open(string owner, Place entry, int difficulty, int most, Action<Instance> fill, Site? site = null)
    {
        lock (_lock)
        {
            if (site is null && Find(entry.Map, owner) is { } mine) return mine;
            if (_all.Count >= most) return null;
            int uid = ++_last;
            var copy = new Instance(uid, entry.Map, difficulty, owner, entry) { Site = site };
            fill(copy);
            return _all[uid] = copy;
        }
    }

    /// <summary>The difficulty of the copy with this number, 0 for a map that is not a copy.</summary>
    public Instance? ByUid(int scene)
    {
        lock (_lock) return _all.GetValueOrDefault(scene);
    }

    public int DifficultyOf(int scene)
    {
        lock (_lock) return _all.GetValueOrDefault(scene)?.Difficulty ?? 0;
    }

    public bool Close(Instance copy)
    {
        lock (_lock) { copy.Closed = true; return _all.Remove(copy.Uid); }
    }

    /// <summary>Takes away the copies that nobody has been on for this time. `used` are the numbers of those with somebody on them.</summary>
    public List<Instance> Sweep(IReadOnlySet<int> used, long patience)
    {
        var gone = new List<Instance>();
        long now = Environment.TickCount64;
        lock (_lock)
            foreach (var copy in _all.Values.ToArray())
                if (used.Contains(copy.Uid)) copy.UsedAt = now;
                else if (now - copy.UsedAt >= patience) { Close(copy); gone.Add(copy); }
        return gone;
    }
}
