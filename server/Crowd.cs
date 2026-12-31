namespace CloudriseReborn;

/// <summary>
/// Room for those whose place the client does not name. They are put next to somebody they belong to, and often that is the same spot for a whole crowd: nobody could click on
/// the one he is looking for. So each of them gets a spot of his own nearby, and enemies stand outside, away from the people.
/// </summary>
static class Crowd
{
    const double Room = 260, Arrival = 350, Farthest = 6400; // between two of them, and around the place where players arrive
    const double Tight = 150; // closer than this two people with a known place stand in one another
    const double Outside = 3000, EnemyRoom = 500;
    public const double FarOutside = 12_000;

    /// <summary>Everybody in reach of their first spot, those with the smallest number first. The ones with a known place stay where they are, unless a cutscene
    /// has put several on the same spot: then only the first keeps it, and the others step aside.</summary>
    /// <param name="order">Among those with a known place: 0 never moves, then the smallest number first. One with a service gives way only to those the client itself places.</param>
    /// <param name="person">Who it is, if the same person has several numbers. Those are not in each other's way, a player sees one of them.</param>
    public static Quests.Npc[] Spread(Quests.Npc[] all, Place? arrival, Func<Quests.Npc, int> rank, Func<double, double, double, double, IEnumerable<(int X, int Y, int Z)>> around,
        Func<Quests.Npc, int>? order = null, Func<Quests.Npc, string?>? person = null)
    {
        var taken = new Dictionary<(int, int), List<(double X, double Y, double Z, string? Who)>>();
        static (int, int) In(double x, double y) => ((int)Math.Floor(x / Room), (int)Math.Floor(y / Room));
        void Take(double x, double y, double z, string? who) => (taken.TryGetValue(In(x, y), out var here) ? here : taken[In(x, y)] = []).Add((x, y, z, who));
        bool Free(double x, double y, string? who) => (arrival is not { } a || Away(a.X - x, a.Y - y) >= Arrival) && Clear(x, y, null, who, Room);
        bool Clear(double x, double y, double? z, string? who, double room) // with a height only those on the same floor count
        {
            var (cx, cy) = In(x, y);
            for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (taken.TryGetValue((cx + i, cy + k), out var here) && here.Any(p => (who is null || p.Who != who) && Away(p.X - x, p.Y - y) < room && (z is null || Math.Abs(p.Z - z.Value) < Tight))) return false;
            return true;
        }
        var moved = new Dictionary<long, Quests.Npc>();
        void Settle(Quests.Npc n, bool stays, double farthest)
        {
            var at = n;
            Quests.Npc To((int X, int Y, int Z) spot) => n with { X = spot.X, Y = spot.Y, Z = spot.Z, Face = n.From == "guess" ? (float)(Math.Atan2(n.Y - spot.Y, n.X - spot.X) * 180 / Math.PI) : n.Face };
            if (!stays)
            {
                for (double far = 800; far <= farthest; far *= 2)
                    if (around(n.X, n.Y, n.Z, far).Where(s => Free(s.X, s.Y, person?.Invoke(n))).Cast<(int X, int Y, int Z)?>().FirstOrDefault() is { } spot)
                    {
                        at = To(spot);
                        break;
                    }
                // No height is known around here, or there is no room on the known ones: a few steps to the side at the same height.
                if (ReferenceEquals(at, n) && Enumerable.Range(1, 3).SelectMany(ring => Enumerable.Range(0, 6 * ring).Select(i => (Far: ring * (Room + 5), Turn: Math.PI * i / (3 * ring))))
                    .Select(s => (X: (int)(n.X + s.Far * Math.Cos(s.Turn)), Y: (int)(n.Y + s.Far * Math.Sin(s.Turn)), Z: (int)n.Z)).Where(s => Free(s.X, s.Y, person?.Invoke(n))).Cast<(int X, int Y, int Z)?>().FirstOrDefault() is { } aside) at = To(aside);
            }
            Take(at.X, at.Y, at.Z, person?.Invoke(n));
            moved[n.Uid] = at;
        }
        foreach (var n in all.Where(n => n.From != "guess").OrderBy(n => order?.Invoke(n) ?? 0).ThenBy(n => n.Tid)) Settle(n, (order?.Invoke(n) ?? 0) == 0 || Clear(n.X, n.Y, n.Z, person?.Invoke(n), Tight), 1600);
        foreach (var n in all.Where(n => n.From == "guess").OrderBy(rank).ThenBy(n => n.Tid)) Settle(n, Free(n.X, n.Y, person?.Invoke(n)), Farthest);
        return [.. all.Select(n => moved.GetValueOrDefault(n.Uid, n))];
    }

    static double Away(double x, double y) => Math.Sqrt(x * x + y * y);

    /// <summary>Whether somebody peaceful stands so close that an enemy there should leave players alone.</summary>
    public static bool IsNear(IEnumerable<Quests.Npc> people, Quests.Npc enemy) => people.Any(p => Away(p.X - enemy.X, p.Y - enemy.Y) < Outside / 2 && Math.Abs(p.Z - enemy.Z) < 1000);

    /// <summary>
    /// Where an enemy can stand that belongs to a place: the closest spot one can walk to that is outside. In a town that does not end, the one that is farthest from everybody.
    /// </summary>
    /// <param name="reachable">Spots and how far the way there is, the closest first.</param>
    public static float[]? Outdoors(IEnumerable<(float[] At, double Far)> reachable, IReadOnlyCollection<float[]> people, IReadOnlyCollection<float[]> enemies)
    {
        float[]? best = null;
        double most = 0;
        foreach (var (at, far) in reachable)
        {
            if (far > FarOutside) break;
            double Next(IReadOnlyCollection<float[]> all) => all.Count == 0 ? double.MaxValue : all.Min(p => Away(p[0] - at[0], p[1] - at[1]));
            if (far < 800 || Next(enemies) < EnemyRoom) continue;
            double off = Next(people);
            if (off >= Outside) return at;
            if (off > most) (best, most) = (at, off);
        }
        return best;
    }
}
