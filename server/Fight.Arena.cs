namespace CloudriseReborn;

/// <summary>
/// The fight with a boss of a dungeon. Everybody near him takes part as soon as it begins, and stays in the fight until it is over, whatever he does meanwhile. Until then
/// nobody runs out of it, and whoever falls only gets up with the help of the others. Told by a player who knows the original. How large the place is says <see cref="Arenas"/>.
/// A wall of light stands around it as in the one fight of which the client has the program for it (combat/buff/3334324): eight pieces in a circle.
/// </summary>
sealed partial class Fight
{
    const double Storey = 1200, Together = 4000; // bosses who stand closer to each other than this share one place
    internal const string Wall = "misc/special_wall509";
    const string WallName = "fxwall";
    const int WallPieces = 8;
    const double PieceWide = 995; // of a piece that is not enlarged: eight of five times this size meet in a circle of 65 m

    /// <summary>The place of a fight: a circle around the boss who began it, or what somebody has walked off.</summary>
    readonly record struct Ring(Enemy Boss, Quests.Npc Home, double Far, Enemy[] All, Arenas.Shape? Own)
    {
        public bool Inside(Place at) => Own?.Holds(at.X, at.Y) ?? Way(Home, at.X, at.Y) <= Far;
        public bool Holds(Place at) => at.Scene == Boss.Scene && Inside(at) && Math.Abs(at.Z - Home.Z) < Storey;
    }

    readonly Dictionary<long, Place> _within = []; // the last place of a player inside
    readonly Dictionary<long, long> _fenced = [];
    readonly Dictionary<long, (int Scene, double Far, Arenas.Shape? Own, string Look, int Pieces, HashSet<long> Seen)> _walls = []; // by the boss in the middle
    long _gathered;

    /// <summary>The bosses who fight on this copy of a dungeon. Called with the lock held.</summary>
    IEnumerable<Enemy> BossesFighting(int scene) => _enemies.Values.Where(e => Fences(e) && e.Scene == scene);
    static bool Fences(Enemy e) => e.Npc.Boss && !e.Dead && e.Scene != e.Map && e.CalledBy == 0 && !e.Npc.Dummy && e.Attackers.Count > 0;

    /// <summary>What somebody has walked off for a boss. It counts for him in his own room, not where a dungeon of somebody's own has put him.</summary>
    static Arenas.Shape? ShapeFor(Enemy e) => Arenas.ShapeOf(e.Map, e.Npc.Tid) is { } own && own.Holds(e.Home.X, e.Home.Y) ? own : null;
    static double ArenaOf(Enemy e) => ShapeFor(e) is { } own ? own.Reach : e.Arena > 0 ? e.Arena : e.Arena = Arenas.Of(e.Npc.Tid, e.Map, e.Home.X, e.Home.Y, e.Home.Z);
    /// <summary>A boss goes as far as the place somebody has walked off for him.</summary>
    static double ShapeLeash(Enemy e) => ShapeFor(e) is { } own ? Way(e.Home, own.X, own.Y) + own.Reach + 500 : 0;

    /// <summary>Where bosses fight at the moment. Those who stand together share a place that has room for all of them. Called with the lock held.</summary>
    IEnumerable<Ring> Rings(IEnumerable<Enemy> fighting)
    {
        var left = fighting.OrderBy(e => e.Npc.Uid).ToList();
        while (left.Count > 0)
        {
            var first = left[0];
            var all = left.Where(e => e.Scene == first.Scene && Way(first.Home, e.Home.X, e.Home.Y) < Together).ToArray();
            left.RemoveAll(all.Contains);
            var own = all.Select(ShapeFor).FirstOrDefault(s => s is not null);
            yield return new(first, first.Home, own?.Reach ?? Math.Min(Arenas.Most, all.Max(e => Math.Max(ArenaOf(e), Way(first.Home, e.Home.X, e.Home.Y) + 1000))), all, own);
        }
    }

    /// <summary>Whether somebody still fights a boss there. Whoever has fallen has to wait for them.</summary>
    public bool IsBattle(int scene) { lock (_lock) return BossesFighting(scene).Any(e => Fighters(e).Length > 0); }

    /// <summary>Whether a boss fights around this place right now. Whoever is set down there is in the middle of it.</summary>
    public bool IsInBattle(Place at) { lock (_lock) return Rings(BossesFighting(at.Scene)).Any(r => r.Holds(at)); }

    /// <summary>How far the place of a boss reaches, in metres, and that it reaches so far from now on.</summary>
    public double ArenaOf(long uid) { lock (_lock) return _enemies.TryGetValue(uid, out var e) && e.Npc.Boss && e.Scene != e.Map ? ArenaOf(e) / 100 : 0; }
    public void SetArena(int tid, double metres) { lock (_lock) foreach (var e in _enemies.Values.Where(e => e.Npc.Tid == tid)) e.Arena = metres * 100; }

    /// <summary>Whether something is still after a player. As long as it is, he is in a fight.</summary>
    bool Pursued(long pid) => where(pid) is { } at && _enemies.Values.Any(e => !e.Dead && e.Scene == at.Scene && e.Aim != 0 && e.Attackers.Contains(pid) && Way(e.Home, at.X, at.Y) <= LeashOf(e));

    /// <summary>Once a second everybody who is near a boss that fights is drawn into it, and sees where it ends.</summary>
    void Gather(long now)
    {
        if (now - _gathered < 1000) return;
        _gathered = now;
        var rings = Rings(_enemies.Values.Where(Fences)).ToArray();
        foreach (var ring in rings)
            foreach (long pid in playersOn(ring.Boss.Scene))
            {
                if (_fallen.ContainsKey(pid) || now < _spared.GetValueOrDefault(pid) || where(pid) is not { } at || !ring.Holds(at)) continue;
                foreach (var boss in ring.All) if (!boss.Attackers.Contains(pid)) Engage(boss, pid);
            }
        ShowWalls(rings);
        foreach (var (scene, lines) in _lines) ShowLines(scene, lines);
        // What everybody carries in this fight, such as a button to struggle free, only reached whoever had struck first
        foreach (var e in _enemies.Values.Where(e => !e.Dead && e.Run is { Handed.Count: > 0 }).ToArray())
            foreach (int buff in e.Run!.Handed.ToArray())
                foreach (long pid in Fighters(e).ToArray())
                    if (Buffs.Find(pid, buff) is null) Hand(e, pid, buff, 0);
    }

    /// <summary>The walls come and go with the fights. Whoever arrives later sees them too.</summary>
    void ShowWalls(Ring[] rings)
    {
        foreach (var (boss, wall) in _walls.ToArray())
            if (!Config.Now.Bosses.Walls || wall.Look != Arenas.Look || !rings.Any(r => r.Boss.Npc.Uid == boss && r.Far == wall.Far && r.Own == wall.Own)) TakeWall(boss);
        if (!Config.Now.Bosses.Walls || Arenas.Look == "") return;
        foreach (var ring in rings)
        {
            long boss = ring.Boss.Npc.Uid;
            var pieces = WallOf(ring);
            var seen = (_walls.TryGetValue(boss, out var known) ? known : _walls[boss] = (ring.Boss.Scene, ring.Far, ring.Own, Arenas.Look, pieces.Length, [])).Seen;
            var here = playersOn(ring.Boss.Scene).ToHashSet();
            seen.IntersectWith(here);
            foreach (long pid in here)
            {
                if (where(pid) is not { } at || Way(ring.Home, at.X, at.Y) > ring.Far + 6000 || !seen.Add(pid)) continue;
                for (int n = 0; n < pieces.Length; n++) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(WallPiece(boss, ring.Home.Z, pieces[n], WallName + n)));
            }
        }
    }

    /// <summary>Where the pieces of a wall stand, which way they face and how much they are enlarged: eight in a circle, or side by side along the four sides of a box.</summary>
    static (double X, double Y, double Turn, double Size)[] WallOf(Ring ring)
    {
        var all = new List<(double X, double Y, double Turn, double Size)>();
        if (ring.Own is not { IsBox: true } box)
        {
            var (x, y) = ring.Own is { } round ? (round.X, round.Y) : (ring.Home.X, ring.Home.Y);
            for (int n = 0; n < WallPieces; n++)
            {
                double turn = -n * 360.0 / WallPieces;
                all.Add((x + Math.Cos(turn * Math.PI / 180) * ring.Far, y + Math.Sin(turn * Math.PI / 180) * ring.Far, turn, 5 * ring.Far / 6500));
            }
            return [.. all];
        }
        foreach (var (half, away, towards) in new[] { (box.Along, box.Across, 90), (box.Across, box.Along, 0), (box.Along, box.Across, 270), (box.Across, box.Along, 180) })
        {
            var (sin, cos) = Math.SinCos((box.Turn + towards) * Math.PI / 180);
            int count = Math.Clamp((int)Math.Round(2 * half / (3 * PieceWide)), 1, 6);
            for (int n = 0; n < count; n++)
            {
                double along = half * ((2 * n + 1.0) / count - 1);
                all.Add((box.X + cos * away - sin * along, box.Y + sin * away + cos * along, box.Turn + towards, 2 * half / count / PieceWide));
            }
        }
        return [.. all];
    }

    /// <summary>One piece of the wall. In the original it was drawn 65 m around the middle, five times its size and 20 m below the ground, a smaller circle takes less of each.</summary>
    static object?[] WallPiece(long owner, double ground, (double X, double Y, double Turn, double Size) at, string name) =>
        [469L, owner, Arenas.Look is { Length: > 0 } look ? look : Wall, 10L, at.X, 11L, at.Y, 12L, ground - 400 * at.Size, 13L, at.Turn, 17L, at.Size, 1L, name, 4L, 1000L];

    void TakeWall(long boss)
    {
        if (!_walls.Remove(boss, out var wall)) return;
        foreach (long pid in wall.Seen)
            for (int n = 0; n < wall.Pieces; n++) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(516L, boss, WallName + n));
    }

    /// <summary>Whoever runs out of the fight is set back to where he was inside. Called with the lock held.</summary>
    void Fence(long pid, Place at)
    {
        if (at.Scene == at.Map || _fallen.ContainsKey(pid)) { _within.Remove(pid); return; }
        var rings = Rings(BossesFighting(at.Scene)).Where(r => r.All.Any(e => e.Attackers.Contains(pid))).ToArray();
        if (rings.Length == 0) { _within.Remove(pid); return; }
        if (rings.Any(r => r.Inside(at))) { _within[pid] = at; return; }
        long now = Environment.TickCount64;
        if (!_within.TryGetValue(pid, out var back) || back.Scene != at.Scene || now < _fenced.GetValueOrDefault(pid)) return;
        _fenced[pid] = now + 500;
        Carry(pid, back.X, back.Y, back.Z, 2000);
    }
}
