namespace CloudriseReborn;

/// <summary>Players in sight of one another. Cells and the last reported positions belong to _world.</summary>
sealed partial class Game
{
    const double ShowAt = 10000, HideBeyond = 12000; // 100 and 120 metres, guessed
    readonly record struct Cell(int Scene, int X, int Y)
    {
        public static Cell At(Place p) => new(p.Scene, (int)Math.Floor(p.X / HideBeyond), (int)Math.Floor(p.Y / HideBeyond));
    }

    readonly Dictionary<Cell, HashSet<long>> _cells = [];

    void AddTo(Cell cell, long pid)
    {
        if (!_cells.TryGetValue(cell, out var ids)) _cells[cell] = ids = [];
        ids.Add(pid);
    }

    void RemoveFrom(Cell cell, long pid)
    {
        var ids = _cells[cell];
        ids.Remove(pid);
        if (ids.Count == 0) _cells.Remove(cell);
    }

    IEnumerable<long> Nearby(Cell cell)
    {
        for (int x = cell.X - 1; x <= cell.X + 1; x++)
            for (int y = cell.Y - 1; y <= cell.Y + 1; y++)
                if (_cells.TryGetValue(new(cell.Scene, x, y), out var ids))
                    foreach (long id in ids) yield return id;
    }

    // Includes the player. NPCs still belong to the whole map.
    IEnumerable<Connection> Viewers(long id, int? scene = null)
    {
        if (_online.TryGetValue(id, out var player))
        {
            if (scene.HasValue && player.Shown.Scene != scene) yield break;
            foreach (long other in Nearby(Cell.At(player.Shown)))
                if (_online[other].Sees(id)) yield return _online[other];
        }
        else if (scene.HasValue)
            foreach (var o in _online.Values)
                if (o.Place.Scene == scene && o.Sees(id)) yield return o;
    }

    // On a long step the old neighbours can be many cells away. They too must get the leave frame.
    List<long>? UpdateSight(Connection c, long pid, Cell? previous, byte[]? move)
    {
        var here = Cell.At(c.Shown);
        if (previous != here)
        {
            if (previous is { } old) RemoveFrom(old, pid);
            AddTo(here, pid);
        }
        var candidates = Nearby(here);
        if (previous is { } was && was != here) candidates = candidates.Union(Nearby(was));
        List<long>? met = null;
        foreach (long id in candidates)
        {
            if (id == pid) continue;
            var o = _online[id];
            double dx = o.Shown.X - c.Shown.X, dy = o.Shown.Y - c.Shown.Y, dz = o.Shown.Z - c.Shown.Z;
            double squared = dx * dx + dy * dy + dz * dz;
            if (o.Sees(pid))
            {
                if (squared > HideBeyond * HideBeyond)
                {
                    o.Hide(pid);
                    c.Hide(id);
                    o.Post(World.SyncLeave, World.Leave([pid]));
                    c.Post(World.SyncLeave, World.Leave([id]));
                }
                else if (move != null) o.Post(World.MoveToPosition, move);
            }
            else if (squared <= ShowAt * ShowAt)
            {
                Present(o, pid, c);
                Present(c, id, o);
                (met ??= []).Add(id);
            }
        }
        return met;
    }

    static void Present(Connection to, long id, Connection player)
    {
        to.Show(id);
        to.Post(World.SyncEnter, World.Enter(id, player.Selected!, player.Shown, player.Outfit, team: player.Team, guild: player.Guild.Badge));
        to.Post(World.SyncEnterFinish, World.EnterFinish(id));
    }

    // Fight can itself take _world, so never call it from inside that lock.
    void ShareEffects(long pid, List<long>? met)
    {
        if (met is null) return;
        foreach (long id in met)
        {
            _fight.Show(pid, id);
            _fight.Show(id, pid);
        }
    }
}
