namespace CloudriseReborn;

/// <summary>
/// Loot that a group still has to decide about: a roll (need or greed) or the choice of the leader. It only keeps who may
/// answer and what has been answered. A drop leaves the list in the same step that decides it, so nothing is given twice.
/// </summary>
sealed class Drops
{
    public const int Pass = 0, Need = 1, Greed = 2; // as the client's drop window sends them

    public sealed class Drop
    {
        public required long Uid { get; init; }
        public required int Tid { get; init; }
        public required int Count { get; init; }
        /// <summary>Whoever gets it cannot pass it on.</summary>
        public bool Bound { get; init; }
        /// <summary>Who took part in the defeat.</summary>
        public required long[] Looters { get; init; }
        /// <summary>Those of them whose class can use the item. Only they can roll "need" or get it by chance.</summary>
        public required HashSet<long> Usable { get; init; }
        /// <summary>Who assigns it, 0 for a roll.</summary>
        public required long Leader { get; init; }
        public required long Until { get; init; }
        public Dictionary<long, (int Choice, int Points)> Answers { get; } = [];
        /// <summary>Whom the leader has chosen, 0 if nobody did.</summary>
        public long Chosen { get; set; }
    }

    readonly Lock _lock = new();
    readonly Dictionary<long, Drop> _open = [];
    long _last;

    public int Count { get { lock (_lock) return _open.Count; } }

    public long NextUid() { lock (_lock) return ++_last; }

    public void Add(Drop drop) { lock (_lock) _open[drop.Uid] = drop; }

    /// <summary>One answer to a roll. Null if it does not count. `Done` when everybody has answered, the drop is then gone.</summary>
    public (Drop Drop, int Points, bool Done)? Answer(long pid, long uid, int choice)
    {
        lock (_lock)
        {
            if (choice is < Pass or > Greed || !_open.TryGetValue(uid, out var d) || d.Leader != 0 || !d.Looters.Contains(pid)
                || d.Answers.ContainsKey(pid) || choice == Need && !d.Usable.Contains(pid)) return null;
            int points = choice == Pass ? 0 : Random.Shared.Next(1, 101);
            d.Answers[pid] = (choice, points);
            bool done = d.Answers.Count == d.Looters.Length;
            if (done) _open.Remove(uid);
            return (d, points, done);
        }
    }

    /// <summary>The leader gives the item to one of those who took part. Null if that does not count.</summary>
    public Drop? Assign(long leader, long uid, long target)
    {
        lock (_lock)
        {
            if (!_open.TryGetValue(uid, out var d) || d.Leader == 0 || d.Leader != leader || !d.Looters.Contains(target)) return null;
            d.Chosen = target;
            _open.Remove(uid);
            return d;
        }
    }

    /// <summary>Takes out what has waited long enough.</summary>
    public List<Drop> Due(long now)
    {
        lock (_lock)
        {
            var due = _open.Values.Where(d => now >= d.Until).ToList();
            foreach (var d in due) _open.Remove(d.Uid);
            return due;
        }
    }

    /// <summary>
    /// Who gets a decided drop, out of those who can receive it now. The choice of the leader counts, else the highest "need",
    /// else the highest "greed". If nobody has answered at all, or the leader has not chosen, one who can use it gets it by chance.
    /// 0 if all have passed or nobody is there.
    /// </summary>
    public static long Winner(Drop d, IReadOnlySet<long> here)
    {
        if (d.Chosen != 0 && here.Contains(d.Chosen)) return d.Chosen;
        foreach (int choice in new[] { Need, Greed })
        {
            var rolls = d.Answers.Where(a => a.Value.Choice == choice && here.Contains(a.Key)).ToList();
            if (rolls.Count == 0) continue;
            int best = rolls.Max(a => a.Value.Points);
            var top = rolls.Where(a => a.Value.Points == best).ToList();
            return top[Random.Shared.Next(top.Count)].Key;
        }
        if (d.Answers.Count > 0) return 0;
        var can = d.Looters.Where(p => here.Contains(p) && d.Usable.Contains(p)).ToList();
        return can.Count == 0 ? 0 : can[Random.Shared.Next(can.Count)];
    }
}
