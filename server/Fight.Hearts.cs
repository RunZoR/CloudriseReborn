namespace CloudriseReborn;

/// <summary>
/// Blade Heart has two halves, and the panel of the group shows both. The gold one strengthens everybody. It is used up for eight minutes, which buff 1090045 says on each of them, across
/// attempts as well. The green ones raise the fallen while a boss fights. The group shares them, and every attempt begins with all of them.
/// </summary>
sealed partial class Fight
{
    internal sealed class Hearts(int players)
    {
        /// <summary>One for five to seven players, two from eight on, three from sixteen on (the Chinese wiki on dungeons). Fewer than five may use one as well, our own rule.</summary>
        public static int For(int players) => players < 8 ? 1 : players < 16 ? 2 : 3;
        public readonly int Most = For(players);
        public int Left { get; private set; } = For(players);
        public bool Spend(int points)
        {
            if (points <= 0 || Left < points) return false;
            Left -= points;
            return true;
        }
    }

    readonly Dictionary<int, Hearts> _hearts = []; // by the copy of the dungeon, as long as a boss fights there

    /// <summary>The green hearts of everybody on a copy. Called with the lock held.</summary>
    void ShowHearts(int scene)
    {
        var players = playersOn(scene);
        var (left, most) = _hearts.TryGetValue(scene, out var pool) ? (pool.Left, pool.Most) : (Hearts.For(players.Length), Hearts.For(players.Length));
        foreach (long pid in players) frameToPlayer(pid, World.SyncUpdate, World.BladeHearts(pid, left, most));
    }

    /// <summary>An attempt begins with all hearts, and afterwards they are full again. Called with the lock held.</summary>
    void RefillHearts(HashSet<int> battles)
    {
        foreach (int scene in _hearts.Keys.Where(s => !battles.Contains(s)).ToArray()) { _hearts.Remove(scene); ShowHearts(scene); }
        foreach (int scene in battles)
            if (!_hearts.ContainsKey(scene)) { _hearts[scene] = new(playersOn(scene).Length); ShowHearts(scene); }
    }

    /// <summary>The green hearts of a fight against a boss, null without one. Somebody can fall before the fight is a second old, so they are counted out as soon as anybody asks. Called with the lock held.</summary>
    Hearts? PoolOf(int scene)
    {
        if (!_hearts.TryGetValue(scene, out var pool) && BossesFighting(scene).Any()) _hearts[scene] = pool = new(playersOn(scene).Length);
        return pool;
    }

    /// <summary>How many green hearts a program sees on a map: those of the fight, or in a dungeon all of them before it. Called with the lock held.</summary>
    int HeartsOn(int scene) => _hearts.TryGetValue(scene, out var pool) ? pool.Left : _enemies.Values.Any(e => e.Scene == scene && e.Scene != e.Map && Dungeons.All.ContainsKey(e.Map)) ? Hearts.For(playersOn(scene).Length) : 0;

    /// <summary>A program has used up hearts: the tiger with which a Summoner guards somebody (buff 1050056). It says how many are left, once for each of the group. Called with the lock held.</summary>
    void LeaveHearts(int scene, int left)
    {
        if (PoolOf(scene) is not { } pool || left < 0 || left >= pool.Left) return;
        pool.Spend(pool.Left - left);
        ShowHearts(scene);
    }

    /// <summary>
    /// A skill that costs a heart begins. The price is due at once, even if it is broken off later, but not for nothing: only for somebody who lies there and whom nobody else raises.
    /// Outside of a fight against a boss raising is free, our own rule.
    /// </summary>
    /// <param name="rest">Starts the cooldown, or says why the skill is not ready.</param>
    public bool SpendHeart(long pid, World.Cast cast, Combat.HeartCost cost, Func<object?[]?> rest, out object?[]? refusal)
    {
        lock (_lock)
        {
            refusal = null;
            if (where(pid) is not { } at || _fallen.ContainsKey(pid)) return false;
            if (cost.Damage)
            {
                if (Buffs.Has(pid, Combat.HeartSpent)) return false;
                refusal = rest();
                return refusal is null;
            }
            var pool = PoolOf(at.Scene);
            bool ready = pool is null || pool.Left >= cost.Points && (Combat.RescueOf(cast.Skill) is null || _fallen.ContainsKey(cast.Target) && !Buffs.Has(cast.Target, Combat.Rescue)
                && where(cast.Target) is { } there && there.Scene == at.Scene && Math.Abs(there.X - at.X) <= HelpReach && Math.Abs(there.Y - at.Y) <= HelpReach);
            if (ready) refusal = rest();
            bool spent = ready && refusal is null;
            if (spent) pool?.Spend(cost.Points);
            if (at.Copy is not null && pool is not null) ShowHearts(at.Scene); // the client has counted one down by itself
            else frameToPlayer(pid, World.SyncUpdate, World.BladeHearts(pid, World.MostRescues, World.MostRescues));
            return spent;
        }
    }
}
