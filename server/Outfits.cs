namespace CloudriseReborn;

/// <summary>
/// Complete outfits for testing: for each class and way of fighting the pieces of one level of equipment that belong together (!gear and the window of the game master).
/// Equipment that several classes share is made for one kind of fighter. For jewelry its first key says which, for the rest the classes that may wear it do.
/// </summary>
static class Outfits
{
    const int Hand = 11;
    static readonly int[] Shared = [1, 2, 3, 4, 5, 6, 7, 8, 9, 17, 21], Own = [Hand, 18, 19, 20];

    public static int Places => Shared.Length + Own.Length;

    // The kinds of fighters, as the classes that share their armour
    const int Melee = 577, Guard = 579, Blade = 38, Magic = 412, Healing = 184, MagicRing = 156;
    static readonly int[][] Kinds = [[Melee, Guard], [Blade, Guard], [Magic, Blade], [Magic, Healing], [Magic, Healing], [Blade, Healing], [Melee, Guard], [Magic, Healing], [Magic], [Melee, Guard]];
    static readonly Dictionary<string, int> OfJewel = new() { ["24"] = Guard, ["25"] = Melee, ["26"] = Blade, ["27"] = Magic, ["28"] = Healing };
    static readonly Dictionary<string, int> OfWeapon = new() { ["1"] = Guard, ["2"] = Melee, ["3"] = Blade, ["4"] = Magic, ["5"] = Healing };

    sealed record Piece(int Tid, Equips.Kind Is, int Kind);

    static readonly Lazy<Dictionary<int, Piece[]>> BySlot = new(() =>
    {
        var all = Equips.All.Order().Select(t => new Piece(t, Equips.Of(t)!, KindOf(Equips.Of(t)!))).Where(p => !p.Is.Pvp && Items.Of(p.Tid) is { } i && i.Level <= Levels.Last).ToArray();
        return Shared.Concat(Own).ToDictionary(s => s, s => all.Where(p => (Items.Of(p.Tid)!.Slots & 1 << s) != 0).ToArray());
    });

    static int KindOf(Equips.Kind k) => k.BasicKeys is [var key, ..] && OfJewel.TryGetValue(key, out int kind) ? kind : k.Vocations == MagicRing ? Magic : k.Vocations;

    /// <summary>The ways of fighting a class has equipment for, by the number of the mastery.</summary>
    public static int WaysOf(int vocation) => vocation >= 0 && vocation < Kinds.Length ? Kinds[vocation].Length : 0;

    /// <summary>The levels of equipment for which every class has a weapon, armour and jewelry.</summary>
    public static IReadOnlyList<int> Tiers => _tiers.Value;
    static readonly Lazy<int[]> _tiers = new(() => [.. BySlot.Value[Hand].Select(p => p.Is.Level).Distinct().Order()
        .Where(level => level >= 180 && Enumerable.Range(0, Kinds.Length).All(v => Of(v, 0, level).Count(p => Equips.Of(p.Value)!.Level == level) >= Shared.Length))]);

    static bool Beside(Piece a, int step, out Equips.Kind next) =>
        (next = Equips.Of(a.Tid + step)!) is { } n && n.Level == a.Is.Level && n.Class == a.Is.Class && n.Pvp == a.Is.Pvp;

    /// <summary>One of a row of pieces that differ only in the kind of fighter they are for.</summary>
    static bool InRow(Piece p) => new[] { 1, -1 }.Any(d => Beside(p, d, out var next) && KindOf(next) != p.Kind && (Beside(p, 2 * d, out _) || Beside(p, -d, out _)));

    /// <summary>Slot and item of the outfit of this level. Where the game has nothing of that level, the best below it.</summary>
    public static SortedDictionary<int, int> Of(int vocation, int way, int level)
    {
        var outfit = new SortedDictionary<int, int>();
        if (WaysOf(vocation) == 0) return outfit;
        int kind = Kinds[vocation][Math.Clamp(way, 0, Kinds[vocation].Length - 1)], place = 0;
        Piece[] Best(int slot, Func<Piece, bool> fits)
        {
            var all = BySlot.Value[slot].Where(p => p.Is.Level <= level && Items.For(p.Tid, vocation) && fits(p)).ToArray();
            return [.. all.Where(p => p.Is.Level == all.Max(o => o.Is.Level))];
        }
        foreach (int slot in Own)
        {
            var best = Best(slot, _ => true);
            if (best.Length == 0) continue;
            // Weapons and what belongs to them come in pairs, one for each way of fighting. What stands first for the weapon does for the others too.
            var pair = best.FirstOrDefault(p => Beside(p, 1, out var next) && best.Any(o => o.Tid == p.Tid + 1) && !next.BasicKeys.SequenceEqual(p.Is.BasicKeys));
            if (slot == Hand && pair is not null) place = OfWeapon.GetValueOrDefault(pair.Is.BasicKeys.FirstOrDefault("")) == kind ? 0 : 1;
            outfit[slot] = pair is null ? best[0].Tid : pair.Tid + place;
        }
        foreach (int slot in Shared)
        {
            // What is made for another kind of fighter would fit, but give the wrong values.
            var best = Best(slot, p => p.Kind == kind || !(p.Kind is Melee or Guard or Blade or Magic or Healing));
            if (best.Length > 0) outfit[slot] = (best.FirstOrDefault(p => p.Kind == kind && InRow(p)) ?? best.FirstOrDefault(p => p.Kind == kind) ?? best[0]).Tid;
        }
        return outfit;
    }
}
