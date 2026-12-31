namespace CloudriseReborn;

using Wire = World;

/// <summary>
/// Fishing. A rod is a buff with a bar of its own, bait is a buff too, and the cast is skill 50: its program throws the float, waits for a bite, lets the client show a ring
/// that has to be stopped in time (message 714, FISHING.FishQteStart) and asks two scripts what was caught. Those scripts, the water and the gleaming spots were only on the
/// original server and are here. Nothing is taken or given before the end: the program only hears what will be caught, then <see cref="Landed"/> does all of it at once.
/// </summary>
sealed partial class Fight
{
    /// <summary>What somebody has caught. Spot: which gleaming one of the map is used up by it, -1 for none. Hooks: the buff of the bait.</summary>
    public sealed record Catch(int Map, int Item, int Bait, int Hooks, int Spot, long How);
    /// <summary>What a player brings along: how much of each bait, and whether the bag has a free place.</summary>
    public sealed record Tackle(IReadOnlyDictionary<int, int> Baits, bool Room);

    public Func<long, Tackle?> TackleOf = _ => null;
    /// <summary>The gleaming spots of the map a player still has, by their number.</summary>
    public Func<long, IReadOnlyList<(int Index, Fishing.Spot Spot)>> GleamingFor = _ => [];
    public Action<long, Catch>? Landed;

    const string FishingFile = "system_modules/system_utilities/fishing", FishQte = "FishSystem.FishQteInfo.";
    const int FloatThing = 5000014, Ringing = 5000173;
    // The answer of the client is on its way when the ring ends here, so the server waits a little longer and ends together with it.
    const int AnswerTakes = 400;
    // The client may count a moment more than has passed here, never much more.
    const int ClockSlack = 250;
    const int AnglersLevel = 1044; // 0 forbids fishing. The levels of the original and their talents are not built, everybody has the first one
    const double StaysAt = 150; // whoever goes farther has left the rod, the clients end the skill themselves then

    /// <summary>Takes a rod into the hand, or puts it away again. Null if it cannot be used.</summary>
    public bool? TakeRod(long pid, int buff)
    {
        lock (_lock)
        {
            if (_stage is not { ForPlayers: true } || Buffs.Has(pid, buff) is var had && !had && Buffs.KindOf(buff) is null) return null;
            foreach (int rod in Fishing.Rods.Values) Buffs.Remove(pid, rod);
            if (had) return false;
            return Buffs.Give(pid, buff, 1, 0, pid) is null ? null : true;
        }
    }

    /// <summary>Whether the program of a skill lets it begin. Asked before anybody hears of the skill, because the client has no answer of its own.</summary>
    public bool MayBegin(long pid, int skill) { lock (_lock) return _stage?.MayBegin(pid, skill) == true; }

    /// <summary>The client has stopped the ring. False if there is none, or if the times cannot be true.</summary>
    public bool Reel(long pid, double start, double finish) { lock (_lock) return _stage?.Reel(pid, start, finish) == true; }

    /// <summary>The bait on the hook shows how much is left of it in the bag.</summary>
    public void Baited(long pid, int hooks, int left) { lock (_lock) if (Buffs.Find(pid, hooks) is { } b) Buffs.Alter(pid, b.Uid, stack: left); }

    sealed partial class Stage
    {
        readonly Dictionary<long, Figure> _gleaming = []; // while the program looks at them, see Gleaming

        public bool MayBegin(long pid, int skill)
        {
            if (Closed || !Fishing.Rods.Values.Any(r => F.Buffs.Has(pid, r)) || Row(pid, "skill", skill) is not { } row) return false;
            var who = Player(pid);
            bool may = false;
            Safely($"skill {skill}", () => may = new SkillAct(this, who, skill, row.Copy(true), 0, null, new()) is var act && act.Says("OnSkillRequire", act.It, who)); // only a clear no counts, some end without a word
            return may;
        }

        public bool Reel(long pid, double start, double finish)
        {
            if (_figures.GetValueOrDefault(pid) is not { Using: { Tid: Fishing.Cast, Over: false } } who || !F.Buffs.Has(pid, Ringing)) return false;
            if (who.Note(FishQte + "qwQteStartTime") is not long began || who.Note(FishQte + "qwQteEndTime") is not long ends || ends != began) return false; // each ring has one answer
            double took = finish - start;
            if (!double.IsFinite(took) || took < 0 || took > Now - began + ClockSlack) return false;
            who.Remember(FishQte + "qwQteEndTime", began + Math.Max(1, (long)Math.Round(took)));
            return true;
        }

        static bool InWater(Figure f) => Fishing.WaterAt(f.Map, f.Spot.X, f.Spot.Y, f.Spot.Z + 345, 255) is not null; // up to the hips at least

        /// <summary>Where the float comes to rest: the surface at this place, not above the player.</summary>
        Spot? Afloat(Figure who, Spot at, double deep)
        {
            const double Above = 60;
            deep = Math.Clamp(deep, Above, 10_000);
            if (Fishing.WaterAt(who.Map, at.X, at.Y, at.Z + (Above - deep) / 2, (Above + deep) / 2) is { } z) return new(at.X, at.Y, z, at.W);
            // The program tells the player and stops here. The clients may see water where the server knows none, so they have to hear of it.
            Later(1, () => F.Say(who.Scene, who.Uid, [694L, who.Uid, 3L]));
            return null;
        }

        /// <summary>The spots of the player near the float, as figures for the program of the cast. They are only there for it.</summary>
        Lua.Table Gleaming(Figure floating, object?[] a)
        {
            var (at, reach) = (SpotOf(V(a, 2)) ?? floating.Spot, D(a, 3));
            _gleaming.Clear();
            foreach (var (index, s) in F.GleamingFor(floating.Real.Uid))
                if (new Spot(s.X, s.Y, s.Z) is var place && place.Way(at) <= reach && Math.Abs(place.Z - at.Z) <= 500)
                    _gleaming[Fishing.UidOf(index)] = new(this, Fishing.UidOf(index)) { Stands = place, Gleams = s.Tid };
            return Lua.Table.Of([.. _gleaming.Values.OrderByDescending(f => f.Spot.Way(at))]); // the program takes the last one
        }

        /// <summary>OnPlayerFinishFishingRod(player, whether something bites, spot): type and number of the catch, how many.</summary>
        object?[] Bites(object?[] a)
        {
            object?[] none = [0L, 0L, 0L, null, null];
            if (V(a, 0) is not Figure { IsPlayer: true } who || V(a, 1) is not true || who.Using is not { Tid: Fishing.Cast, Over: false } cast || cast.From.Way(who.Spot) > StaysAt) return none;
            var bait = Fishing.Baits.FirstOrDefault(b => F.Buffs.Has(who.Uid, b.Buff));
            if (bait.Item == 0) return none;
            var spot = V(a, 2) as Figure;
            long how = Lua.Number(who.Note(FishQte + "nResult")) is { } n ? (long)Lua.Real(n) : Fishing.Missed;
            int item = Fishing.Draw(who.Map, spot?.Gleams ?? 0, bait.Item, how, Dice);
            if (item == 0) return none;
            who.Taken = 0;
            int map = who.Map;
            // The program goes on to say whether the spot is used up, so the rest waits for it.
            Later(1, () => F.Landed?.Invoke(who.Uid, new(map, item, bait.Item, bait.Buff, spot is not null && who.Taken == spot.Uid ? Fishing.IndexOf(spot.Uid) : -1, how)));
            return [(long)(item >> 24), (long)(item & 0xFFFFFF), 1L, null, null];
        }

        sealed partial class Figure
        {
            /// <summary>Which kind of gleaming spot this is, and which one the player has just emptied.</summary>
            public int Gleams { get; init; }
            public long Taken;

            static Dictionary<string, Func<Figure, object?[], object?>> OfFishing => new()
            {
                ["IsInWater"] = (f, _) => InWater(f), ["IsPosStuck"] = (_, _) => false,
                // Energy of the original (福泽) limited how much one could catch in a week. This server does not have it, so nobody runs out of it.
                ["EnergyCheckRemove"] = (_, _) => true,
                ["GetEmptySlotOfLocation"] = (f, a) => N(a, 1) == Bag.Pack && f.S.F.TackleOf(f.Uid) is { Room: true } ? 1L : 0L,
                ["GetItemAmountInBag"] = (f, a) => T(a, 1).Split('_') is [var group, var number] && int.TryParse(group, out int g) && int.TryParse(number, out int n) ? (long)(f.S.F.TackleOf(f.Uid)?.Baits.GetValueOrDefault(g << 24 | n) ?? 0) : 0L,
                ["GetItemAmountByTID"] = (_, _) => 0L, ["GetQuestByTID"] = (_, _) => null,
                ["RemoveItemInBag"] = (_, _) => true, // see Landed
                ["TakeFish"] = (f, a) => { if (V(a, 1) is Figure { Gleams: not 0 } spot) f.Taken = spot.Uid; return null; },
                ["LogGetPlayerInfo"] = (_, _) => null, ["LogGetMapInfo"] = (_, _) => null,
            };
        }
    }
}
