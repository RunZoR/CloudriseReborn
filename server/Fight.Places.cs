namespace CloudriseReborn;

/// <summary>
/// Places of a dungeon that do something to whoever is in them. In the original the scripts of the map gave a buff there and took it away again, and nobody has those. But the buffs, what
/// their programs do and on which map they count are the client's.
/// </summary>
sealed partial class Fight
{
    /// <param name="Of">The boss with whom it is over, 0 if it never is.</param>
    /// <param name="Under">For water: only whoever has his feet below this height.</param>
    internal sealed record Haunt(int Map, int Buff, Arenas.Shape Where, int Of = 0, double Under = double.MaxValue);

    /// <summary>
    /// "A target which can be stoned": a red arrow and a red circle where the player stands, a second and a half later a stone. It takes a twentieth of the health of everybody within 3.3 m and
    /// throws them down. The first one comes after one to five seconds, then one every 30 seconds, for each player. The buff only counts on map 1028.
    /// </summary>
    internal const int Stoned = 4210116;

    /// <summary>
    /// "The water of the Yin Spring may not be entered": every second it takes a twentieth of the health, and twenty stacks of the Five Clouds of Evil (4210061) with it. Wu Yeyu gives those with
    /// every blow in her last fight, and at a hundred somebody loses his mind. Her page in the dungeon journal says that only this water weakens them.
    /// </summary>
    internal const int YinWater = 4210060;

    /// <summary>
    /// First the way from the palace gate to Mengdu in Yemo City (the owner, 30 December 2026: red areas you had to avoid all along the way, so that you ran into the enemies). It ends where his
    /// own place begins and with him, his soldiers throw the stones. Then the lake around the last place: its surface is 5732 high (maps/d55/elems.xml), the floor in the middle 5740.
    /// </summary>
    internal static readonly Haunt[] Haunts = [new(1028, Stoned, new(19400, -700, 0, 3900, 7900), 5665), new(1028, YinWater, new(-10400, -14700, 0, 15000, 12000), Under: 5727)];

    /// <summary>What comes from such a place. Nobody did it, so it hurts everybody alike and helps nobody.</summary>
    static bool IsOfPlace(int buff) => Haunts.Any(h => h.Buff == buff);

    /// <summary>Once a second for each player. Called with the lock held.</summary>
    void SeeHaunts(long pid)
    {
        if (where(pid) is not { } at) return;
        foreach (var haunt in Haunts)
        {
            bool inside = at.Map == haunt.Map && at.Scene != at.Map && at.Z < haunt.Under && !_fallen.ContainsKey(pid) && Environment.TickCount64 >= _spared.GetValueOrDefault(pid) && haunt.Where.Holds(at.X, at.Y)
                && (haunt.Of == 0 || _enemies.Values.Any(e => e.Scene == at.Scene && e.Npc.Tid == haunt.Of && !e.Dead));
            if (inside == Buffs.Has(pid, haunt.Buff)) continue;
            if (inside) Buffs.Give(pid, haunt.Buff, 1, 0, pid); else Buffs.Remove(pid, haunt.Buff);
        }
    }
}
