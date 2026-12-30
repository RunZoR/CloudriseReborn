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
    public static bool CanFlyOn(int map) => !_data.Value.NoFlying.Contains(map) && Spirits.BodyOf(map) == 0; // no flying in the spirit realm, players wrote

    /// <summary>What the client's table "collection" calls a mount.</summary>
    public const int Kind = 8;
    /// <summary>Buffs every rider has: it cannot dodge or jump twice, and with one that flies it can take off. Their scripts run in the client.</summary>
    public const int Riding = 10105, Flying = 1090064;
    /// <summary>The boost in the air. Its script in the client makes the flight three times as fast. The skills that begin it and end it (1000124 near the ground).</summary>
    public const int Navigation = 10201, Following = 2015; // the buffs of somebody who walks to a travel point or after another player by himself, see Game.Traffic.cs
    public const int Boost = 1090056, BoostSkill = 1000115, BrakeSkill = 1000116, LandSkill = 1000124, TouchSkill = 1000040;
    /// <summary>Skills that belong to riding: mounting, taking off, moves in the air. All others end it.</summary>
    public static bool IsRidersSkill(int skill) => skill is 2004 or 10101 || skill / 10000 == 100;

    /// <summary>
    /// Whoever has done one of these may fly. The client names them as the source of the flying sword, one or two for each class, and has a switch for flying
    /// (collection 1331, property 984). That the quest turns the switch on is concluded from both.
    /// </summary>
    public const int FlyingSword = 16777886;
    static readonly Lazy<HashSet<int>> _lessons = new(() => [.. Items.QuestsWith(FlyingSword)]);
    public static HashSet<int> Lessons => _lessons.Value;

    static readonly Lazy<Dictionary<int, Combat.Buff>> _buffs = new(() =>
    {
        var all = new Dictionary<int, Combat.Buff> { [Riding] = new(0, 1, 0, true, [], true), [Flying] = new(0, 1, 0, true, [], true), [Boost] = new(0, 1, 0, true, [], true) };
        foreach (var m in All.Values) all[m.Buff] = new(0, 1, 0, true, [new("prop_num_eadd_speed", m.Ground, [])], true);
        return all;
    });
    public static Combat.Buff? BuffOf(int tid) => _buffs.Value.GetValueOrDefault(tid);

    /// <summary>The mounts of the account as one character has them, with its own favourites. Only its own connection changes it, under its gate.</summary>
    public sealed class State(Wallet wallet, int vocation)
    {
        readonly SortedSet<int> _favourites = [];

        /// <summary>An administrator allowed flying without the quest.</summary>
        public bool Gift;
        /// <summary>Whether the character may fly, see Game.LearnToFly.</summary>
        public bool MayFly;

        public bool Has(int id) => wallet.HasMount(id);
        public bool Fits(int id) => All.TryGetValue(id, out var m) && m.Fits(vocation);
        /// <summary>Those the character can use. The account can have others, for another class.</summary>
        public IEnumerable<int> Ids => wallet.MountIds.Where(Fits);

        public bool CanUnlock(int id) => Fits(id) && !Has(id);
        /// <summary>False if it is there already or not for this class.</summary>
        public bool Unlock(int id)
        {
            var before = Favourite();
            if (!Fits(id) || !wallet.AddMount(id)) return false;
            _favourites.UnionWith(before.Length > 0 ? before : [id]);
            return true;
        }

        /// <summary>Never empty as long as there is a mount: without a favourite the client's mount key does nothing.</summary>
        int[] Favourite()
        {
            int[] own = [.. Ids];
            int[] chosen = [.. own.Where(_favourites.Contains)];
            return chosen.Length > 0 ? chosen : own[..Math.Min(1, own.Length)];
        }

        /// <summary>Favourite or not. The mount key takes one of them, so the last one stays.</summary>
        public bool Toggle(int id)
        {
            var now = Favourite();
            if (!Has(id) || !Fits(id) || now is [var last] && last == id) return false;
            _favourites.UnionWith(now);
            if (!now.Contains(id)) _favourites.Add(id); else _favourites.Remove(id);
            return true;
        }

        public LuaTable Favourites() => new([.. Favourite().Select(id => (object?)(long)id)]);

        /// <summary>One mount as the client keeps it: level, experience, how many, since when.</summary>
        public LuaTable Record(int id) => new LuaTable().Set("clv", 1).Set("exp", 0).Set("count", 1)
            .Set("stamp", DateTime.TryParse(wallet.MountSince(id), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var t) ? new DateTimeOffset(t).ToUnixTimeSeconds() : 0);
        public LuaTable List() => new([.. Ids.Select(id => (object?)new LuaTable((long)id, Record(id)))]);

        public LuaTable Save() => new LuaTable([.. _favourites.Select(id => (object?)(long)id)]).Set("flying", Gift ? 1L : 0L);
        public static State From(Wallet wallet, LuaTable? saved, int vocation)
        {
            var s = new State(wallet, vocation);
            s.Gift = saved?["flying"] is 1L;
            foreach (var id in saved?.Array.OfType<long>() ?? []) s._favourites.Add((int)id);
            return s;
        }
    }
}
