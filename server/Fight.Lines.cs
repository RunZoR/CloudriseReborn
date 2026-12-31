namespace CloudriseReborn;

/// <summary>
/// What dungeons of somebody's own ask of the fight (<see cref="OwnDungeons"/>): walls of light along a line, which nobody gets through while they stand, and enemies who wait until their
/// part begins.
/// </summary>
sealed partial class Fight
{
    sealed class Line(Place from, Place to, bool blocks)
    {
        public readonly Place From = from, To = to;
        public readonly bool Blocks = blocks; // whoever builds there walks through
        public readonly HashSet<long> Seen = [];
        public (double X, double Y, double Turn, double Size)[] Pieces = [];
    }

    readonly Dictionary<int, Dictionary<int, Line>> _lines = []; // by copy and number
    readonly Dictionary<long, Place> _came = []; // where a player on such a copy was before
    const double Leap = 1500; // farther than that between two messages is no walk but a portal or a button

    /// <summary>A wall stands between two places from now on.</summary>
    public void Raise(int scene, int id, Place from, Place to, bool blocks)
    {
        lock (_lock)
        {
            LowerLine(scene, id);
            if (!_lines.TryGetValue(scene, out var here)) _lines[scene] = here = [];
            here[id] = new(from, to, blocks) { Pieces = PiecesOf(from, to) };
            ShowLines(scene, here);
        }
    }

    public void Lower(int scene, int id) { lock (_lock) LowerLine(scene, id); }

    void LowerLine(int scene, int id)
    {
        if (_lines.GetValueOrDefault(scene) is not { } here || !here.Remove(id, out var line)) return;
        foreach (long pid in line.Seen) for (int n = 0; n < line.Pieces.Length; n++) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(516L, pid, LineName(id, n)));
        if (here.Count == 0) _lines.Remove(scene);
    }

    /// <summary>The client has loaded the map again, a portal inside a dungeon does that too: it has forgotten all walls.</summary>
    public void Blank(long pid)
    {
        lock (_lock)
        {
            foreach (var line in _lines.Values.SelectMany(l => l.Values)) line.Seen.Remove(pid);
            foreach (var wall in _walls.Values) wall.Seen.Remove(pid);
            _came.Remove(pid);
        }
    }

    static string LineName(int id, int piece) => $"ownwall{id}_{piece}";

    /// <summary>Side by side from one end to the other, as along the side of a box.</summary>
    static (double X, double Y, double Turn, double Size)[] PiecesOf(Place from, Place to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, length = Math.Max(100, Math.Sqrt(dx * dx + dy * dy)), turn = Math.Atan2(dy, dx) * 180 / Math.PI - 90;
        int count = Math.Clamp((int)Math.Round(length / (3 * PieceWide)), 1, 6);
        return [.. Enumerable.Range(0, count).Select(n => (n + 0.5) / count).Select(p => (from.X + dx * p, from.Y + dy * p, turn, length / count / PieceWide))];
    }

    /// <summary>Everybody on the copy sees its walls, also whoever comes later. They hang on the player's own figure, which his client always has.</summary>
    void ShowLines(int scene, Dictionary<int, Line> here)
    {
        var there = playersOn(scene).ToHashSet();
        foreach (var (id, line) in here)
        {
            line.Seen.IntersectWith(there);
            foreach (long pid in there)
                if (line.Seen.Add(pid)) foreach (var (n, piece) in line.Pieces.Index()) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(WallPiece(pid, Math.Min(line.From.Z, line.To.Z), piece, LineName(id, n))));
        }
    }

    /// <summary>Whoever walks into a wall is back where he was. Called with the lock held.</summary>
    void HoldBack(long pid, Place at)
    {
        if (_lines.Count == 0 || !_lines.TryGetValue(at.Scene, out var here)) { _came.Remove(pid); return; }
        if (_came.TryGetValue(pid, out var was) && was.Scene == at.Scene && !_fallen.ContainsKey(pid) && Math.Abs(at.X - was.X) + Math.Abs(at.Y - was.Y) < Leap && here.Values.Any(l => l.Blocks && Crosses(was, at, l.From, l.To)))
        {
            long now = Environment.TickCount64;
            if (now < _fenced.GetValueOrDefault(pid)) return;
            _fenced[pid] = now + 300;
            Carry(pid, was.X, was.Y, was.Z, 2000);
            return;
        }
        _came[pid] = at;
    }

    static bool Crosses(Place a, Place b, Place from, Place to)
    {
        static double Side(Place p, Place q, Place of) => (q.X - p.X) * (of.Y - p.Y) - (q.Y - p.Y) * (of.X - p.X);
        return Side(from, to, a) * Side(from, to, b) <= 0 && Side(a, b, from) * Side(a, b, to) < 0 && Math.Abs((a.Z + b.Z - from.Z - to.Z) / 2) < Storey;
    }

    /// <summary>These enemies wait: nobody can hit them, and they do not notice anybody. Or their part has begun.</summary>
    public void Hold(IEnumerable<long> uids, bool on) { lock (_lock) foreach (long uid in uids) if (_enemies.TryGetValue(uid, out var e)) e.Airy = on; }

    /// <summary>These are no longer there, for whoever builds.</summary>
    public void TakeOff(IEnumerable<long> uids)
    {
        lock (_lock) foreach (long uid in uids) if (_enemies.TryGetValue(uid, out var e)) { SendAway(e); _stage?.Leave(uid); Dismiss(e); }
    }
}
