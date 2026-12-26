namespace CloudriseReborn;

/// <summary>
/// Mounts. Which there are, how fast they are and who may ride them comes from the client's tables. The client keeps them as "collections" and lists them under Skills, Mounts.
/// Riding itself is a buff on the player, see Fight.Mounts.cs.
/// </summary>
static class Mounts
{
    /// <summary>
    /// Bind is the model under the player, Action the set of moves for standing and running (monster_action), without it the animal is stiff. Ground and Air are added to the normal speed of 1. Flies: the model can. Perform, Dodge and Dash are moves in the air.
    /// Open: for every camp, players have none here. Listed: the client shows it also to those who do not have it.
    /// </summary>
    public sealed record Mount(string Name, string Icon, int Quality, int Classes, int Level, bool Open, bool Listed, int Buff, int Bind, int Action,
        double Ground, double Air, bool Flies, bool Perform, bool Dodge, bool Dash, bool Card = true)
    {
        public bool Fits(int vocation) => Open && (Classes >> vocation & 1) == 1;
    }

    /// <summary>NoFlying are the maps where the client forbids it.</summary>
    public sealed record File(Dictionary<int, Mount> Mounts, HashSet<int> NoFlying);

    static readonly Lazy<File> _data = new(() => Content.Load<File>("mounts.json"));
    public static Dictionary<int, Mount> All => _data.Value.Mounts;
    public static bool CanFlyOn(int map) => !_data.Value.NoFlying.Contains(map);

    /// <summary>What the client's table "collection" calls a mount.</summary>
    public const int Kind = 8;
    /// <summary>Buffs every rider has: it cannot dodge or jump twice, and with one that flies it can take off. Their scripts run in the client.</summary>
    public const int Riding = 10105, Flying = 1090064;
    /// <summary>The boost in the air. Its script in the client makes the flight three times as fast. The skills that begin it and end it (1000124 near the ground).</summary>
    public const int Boost = 1090056, BoostSkill = 1000115, BrakeSkill = 1000116, LandSkill = 1000124;
    /// <summary>Skills that belong to riding: mounting, taking off, moves in the air. All others end it.</summary>
    public static bool IsRidersSkill(int skill) => skill is 2004 or 10101 || skill / 10000 == 100;

    static readonly Lazy<Dictionary<int, Combat.Buff>> _buffs = new(() =>
    {
        var all = new Dictionary<int, Combat.Buff> { [Riding] = new(0, 1, 0, true, []), [Flying] = new(0, 1, 0, true, []), [Boost] = new(0, 1, 0, true, []) };
        foreach (var m in All.Values) all[m.Buff] = new(0, 1, 0, true, [new("prop_num_eadd_speed", m.Ground, [])]);
        return all;
    });
    public static Combat.Buff? BuffOf(int tid) => _buffs.Value.GetValueOrDefault(tid);

    /// <summary>The mounts of a character. Only its own connection changes them, under its gate.</summary>
    public sealed class State(int vocation)
    {
        sealed record Own(string At) { public bool Favourite; }
        readonly SortedDictionary<int, Own> _owned = [];

        public bool Has(int id) => _owned.ContainsKey(id);
        public bool Fits(int id) => All.TryGetValue(id, out var m) && m.Fits(vocation);
        public IEnumerable<int> Ids => _owned.Keys;

        public bool CanUnlock(int id) => Fits(id) && !Has(id);
        /// <summary>False if it is there already or not for this class. The first one becomes a favourite, without one the client's mount key does nothing.</summary>
        public bool Unlock(int id)
        {
            if (!CanUnlock(id)) return false;
            _owned[id] = new(Database.Now) { Favourite = !_owned.Values.Any(o => o.Favourite) };
            return true;
        }

        /// <summary>Favourite or not. The mount key takes one of them, so the last one stays.</summary>
        public bool Toggle(int id)
        {
            if (!_owned.TryGetValue(id, out var own) || own.Favourite && _owned.Values.Count(o => o.Favourite) == 1) return false;
            own.Favourite = !own.Favourite;
            return true;
        }

        // What the client's tables do not have (any more) would only confuse it.
        IEnumerable<KeyValuePair<int, Own>> Known => _owned.Where(o => All.ContainsKey(o.Key));
        public LuaTable Favourites() => new([.. Known.Where(o => o.Value.Favourite).Select(o => (object?)(long)o.Key)]);

        /// <summary>One mount as the client keeps it: level, experience, how many, since when.</summary>
        public LuaTable Record(int id) => new LuaTable().Set("clv", 1).Set("exp", 0).Set("count", 1)
            .Set("stamp", DateTime.TryParse(_owned[id].At, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var t) ? new DateTimeOffset(t).ToUnixTimeSeconds() : 0);
        public LuaTable List() => new([.. Known.Select(o => (object?)new LuaTable((long)o.Key, Record(o.Key)))]);

        public LuaTable Save() => new([.. _owned.Select(o => (object?)new LuaTable((long)o.Key, o.Value.At, o.Value.Favourite ? 1L : 0L))]);
        public static State From(LuaTable? saved, int vocation)
        {
            var s = new State(vocation);
            foreach (var o in saved?.Array.OfType<LuaTable>() ?? [])
                if (o.Array is [long id, string at, long favourite]) s._owned[(int)id] = new(at) { Favourite = favourite != 0 };
            return s;
        }
    }
}
