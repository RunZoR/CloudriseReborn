namespace CloudriseReborn;

/// <summary>
/// The fight with a boss of a dungeon. Everybody near him takes part as soon as it begins, and stays in the fight until it is over, whatever he does meanwhile. Until then
/// nobody runs out of it, and whoever falls only gets up with the help of the others. Told by a player who knows the original. How large the place is says <see cref="Arenas"/>.
/// A wall of light stands around it as in the one fight of which the client has the program for it (combat/buff/3334324): eight pieces in a circle.
/// </summary>
sealed partial class Fight
{
    const double Storey = 1200, Together = 4000; // bosses who stand closer to each other than this share one place
    const string Wall = "misc/special_wall509", WallName = "fxwall";
    const int WallPieces = 8;

    /// <summary>The place of a fight: a circle around the boss who began it.</summary>
    readonly record struct Ring(Enemy Boss, Quests.Npc Home, double Far, Enemy[] All)
    {
        public bool Holds(Place at) => at.Scene == Boss.Scene && Way(Home, at.X, at.Y) <= Far && Math.Abs(at.Z - Home.Z) < Storey;
    }

    readonly Dictionary<long, Place> _within = []; // the last place of a player inside
    readonly Dictionary<long, long> _fenced = [];
    readonly Dictionary<long, (int Scene, double Far, HashSet<long> Seen)> _walls = []; // by the boss in the middle
    long _gathered;

    /// <summary>The bosses who fight on this copy of a dungeon. Called with the lock held.</summary>
    IEnumerable<Enemy> BossesFighting(int scene) => _enemies.Values.Where(e => Fences(e) && e.Scene == scene);
    static bool Fences(Enemy e) => e.Npc.Boss && !e.Dead && e.Scene != e.Map && e.CalledBy == 0 && !e.Npc.Dummy && e.Attackers.Count > 0;

    static double ArenaOf(Enemy e) => e.Arena > 0 ? e.Arena : e.Arena = Arenas.Of(e.Npc.Tid, e.Map, e.Home.X, e.Home.Y, e.Home.Z);

    /// <summary>Where bosses fight at the moment. Those who stand together share a place that has room for all of them. Called with the lock held.</summary>
    IEnumerable<Ring> Rings(IEnumerable<Enemy> fighting)
    {
        var left = fighting.OrderBy(e => e.Npc.Uid).ToList();
        while (left.Count > 0)
        {
            var first = left[0];
            var all = left.Where(e => e.Scene == first.Scene && Way(first.Home, e.Home.X, e.Home.Y) < Together).ToArray();
            left.RemoveAll(all.Contains);
            yield return new(first, first.Home, Math.Min(Arenas.Most, all.Max(e => Math.Max(ArenaOf(e), Way(first.Home, e.Home.X, e.Home.Y) + 1000))), all);
        }
    }

    /// <summary>Whether somebody still fights a boss there. Whoever has fallen has to wait for them.</summary>
    public bool IsBattle(int scene) { lock (_lock) return BossesFighting(scene).Any(e => Fighters(e).Length > 0); }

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
            if (!Config.Now.Bosses.Walls || !rings.Any(r => r.Boss.Npc.Uid == boss && r.Far == wall.Far)) TakeWall(boss);
        if (!Config.Now.Bosses.Walls) return;
        foreach (var ring in rings)
        {
            long boss = ring.Boss.Npc.Uid;
            var seen = (_walls.TryGetValue(boss, out var known) ? known : _walls[boss] = (ring.Boss.Scene, ring.Far, [])).Seen;
            var here = playersOn(ring.Boss.Scene).ToHashSet();
            seen.IntersectWith(here);
            foreach (long pid in here)
            {
                if (where(pid) is not { } at || Way(ring.Home, at.X, at.Y) > ring.Far + 6000 || !seen.Add(pid)) continue;
                for (int n = 0; n < WallPieces; n++) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(WallPiece(ring, n)));
            }
        }
    }

    /// <summary>One piece of the wall. In the original it was drawn 65 m around the middle, five times its size and 20 m below the ground, a smaller circle takes less of each.</summary>
    static object?[] WallPiece(Ring ring, int n)
    {
        double turn = -n * 360.0 / WallPieces, part = ring.Far / 6500;
        return [469L, ring.Boss.Npc.Uid, Wall, 10L, ring.Home.X + Math.Cos(turn * Math.PI / 180) * ring.Far, 11L, ring.Home.Y + Math.Sin(turn * Math.PI / 180) * ring.Far, 12L, ring.Home.Z - 2000 * part, 13L, turn, 17L, 5 * part, 1L, WallName + n, 4L, 1000L];
    }

    void TakeWall(long boss)
    {
        if (!_walls.Remove(boss, out var wall)) return;
        foreach (long pid in wall.Seen)
            for (int n = 0; n < WallPieces; n++) frameToPlayer(pid, World.ScriptFrame, Pickle.Pack(516L, boss, WallName + n));
    }

    /// <summary>Whoever runs out of the fight is set back to where he was inside. Called with the lock held.</summary>
    void Fence(long pid, Place at)
    {
        if (at.Scene == at.Map || _fallen.ContainsKey(pid)) { _within.Remove(pid); return; }
        var rings = Rings(BossesFighting(at.Scene)).Where(r => r.All.Any(e => e.Attackers.Contains(pid))).ToArray();
        if (rings.Length == 0) { _within.Remove(pid); return; }
        if (rings.Any(r => Way(r.Home, at.X, at.Y) <= r.Far)) { _within[pid] = at; return; }
        long now = Environment.TickCount64;
        if (!_within.TryGetValue(pid, out var back) || back.Scene != at.Scene || now < _fenced.GetValueOrDefault(pid)) return;
        _fenced[pid] = now + 500;
        Carry(pid, back.X, back.Y, back.Z, 2000);
    }
}
