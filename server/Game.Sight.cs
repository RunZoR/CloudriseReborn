namespace CloudriseReborn;

/// <summary>Players in sight of one another. Cells and the last reported positions belong to _world.</summary>
sealed partial class Game
{
    /// <summary>What the others still have to hear about a player's movements and its target.</summary>
    public sealed class Motion
    {
        public bool Held;       // a skill was used whose end the client has not reported yet
        public bool Jumped;     // the last skill was a jump
        public long JumpedAt;
        /// <summary>Where the player has stood last with ground under the feet, and the height told before, see <see cref="OutOfTheWorld"/>.</summary>
        public Place? Firm;
        public double Told;
        public Place? Put;      // where a fall out of the world has ended, until the client is there
        public long FellAt = -1_000_000;
        public long SettleAt;   // when to tell the place after a jump once more, 0 for not at all
        public bool Landed;     // the client has reported the end of that jump
        public (double X, double Y, double Vx, double Vy, double Face, long At, int For)? Course; // the walk the others see at the moment
        public (double X, double Y, double Z, long At) Last; // the last place reported, and since when
        public long Aim, AimAt; // the target the others know, and since when. Aim belongs to _world
    }

    static readonly int[] Jumps = [1000011, 1000012, 1000018, 1000036]; // single, double, triple, from a mount that stands
    // While a jump runs, the client refuses "walk to a position" (its table of moves at 142EFBA90). It hears of the jump later than of nothing, so it may
    // still be in the air when the last position comes, and would leave the player there where the jump ended.
    const int SettleAfter = 500;
    const int AimInterval = 200; // changing the target quickly must not flood the others

    /// <summary>The player lets go of a skill. The client reports it after every jump as well. Without it the skill goes on for the others.</summary>
    void LetGoOfSkill(Connection c, long pid)
    {
        if (!c.Motion.Held) return; // once for each skill
        c.Motion.Held = false;
        if (c.Motion.Jumped) (c.Motion.Landed, c.Motion.SettleAt) = (true, Environment.TickCount64 + SettleAfter);
        var frame = World.ChargeEnd(pid, c.Place);
        lock (_world) foreach (var o in Viewers(pid)) if (o != c) o.Post(World.MoveChargeEnd, frame);
    }

    /// <summary>Tells the others whom the player has chosen. Only somebody it can see, whatever the client says.</summary>
    void ShareAim(Connection c)
    {
        long now = Environment.TickCount64, target = c.Target != 0 && c.Sees(c.Target) ? c.Target : 0;
        if (target == c.Motion.Aim || now - c.Motion.AimAt < AimInterval) return;
        long pid = Pid(c.Selected!);
        var frame = World.Aim(pid, target);
        lock (_world)
        {
            if (_online.GetValueOrDefault(pid) != c) return;
            (c.Motion.Aim, c.Motion.AimAt) = (target, now);
            foreach (var o in Viewers(pid)) if (o != c) o.Post(World.SyncUpdate, frame);
        }
    }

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
                    o.Post(World.SyncLeave, World.Leave([pid, .. _fight.BeastsOf(pid)]));
                    c.Post(World.SyncLeave, World.Leave([id, .. _fight.BeastsOf(id)]));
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
        to.Post(World.SyncEnter, World.Enter(id, player.Selected!, player.Shown, player.Outfit, team: player.Team, guild: player.Guild.Badge, titles: player.Titles));
        to.Post(World.SyncEnterFinish, World.EnterFinish(id));
        if (player.Motion.Aim != 0) to.Post(World.SyncUpdate, World.Aim(id, player.Motion.Aim));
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
