namespace CloudriseReborn;

/// <summary>
/// Qi ("MP") and the points of a class ("KP") of a player. Costs, gains and the most points a class can have come from the client's tables, who recovers when and how often from its
/// script combat/recovery. How much qi comes at a time is in the passives of the way of fighting (<see cref="Groundwork"/>, prop_num_add_mp_reg): 5 % for most, 10 for the first way of class 5.
/// Not in the client are the share of those without such a passive (1 % is assumed, as much as they get on top outside of a fight) and how often a point comes (5 seconds are assumed).
/// </summary>
sealed class Resources(int vocation, bool second)
{
    /// <summary>For the Bard, the Summoner and the healers of class 5. What the second way of class 2 has is in the script itself.</summary>
    const double Least = 0.01, OfRovers = 0.05;
    public const int PointEvery = 5000;
    /// <summary>
    /// How much qi there can be. Only the original server had the numbers. Most costs fit to 100. Those of the Bard go up to 150 and his gains up to 200, and the client shows ten times a percent
    /// for him (modules/combat/skill_tips). The healers of the Bard, the Summoner and class 5 pay in units of their own (kind 5) from a mana of thousands.
    /// </summary>
    public double MaxQi => _most + Room;
    readonly double _most = (vocation, second) switch { (3, false) => 1000, (3 or 4 or 5, true) => 10_000, _ => 100 };
    /// <summary>How much more there can be because of a passive or a buff (prop_num_eadd_mp_max). An Archer has 150 in all.</summary>
    public double Room { get; set; }
    /// <summary>What a cost of 1 of kind 5 is (prop_num_result_mp_base). A percent is assumed.</summary>
    public double Unit => _most / 100;
    /// <summary>What can be paid with, by the number of its property. The Fox Mage has two kinds of points, the Bard three.</summary>
    public const int OfHealth = 1458, OfQi = 301, OfPoints = 768, OfPoints2 = 769, OfPoints3 = 770;
    public static readonly int[] Kinds = [OfQi, OfPoints, OfPoints2, OfPoints3];
    /// <summary>The names in the costs of a skill, and the numbers in what an effect gives.</summary>
    public static int Named(string? cost) => cost switch { "HP" => OfHealth, "MP" => OfQi, "KP" => OfPoints, "KP2" => OfPoints2, "KP3" => OfPoints3, _ => 0 };
    public static int Given(int resource) => resource switch { 4 => OfQi, 5 => OfPoints, 6 => OfPoints2, 8 => OfPoints3, _ => 0 };

    public readonly double MaxPoints = Combat.PointsOf(vocation, second ? 1 : 0);
    double? _qi; // full until something is taken
    public double Qi { get => _qi ?? MaxQi; private set => _qi = value; }
    readonly double[] _points = Combat.PointsOf(vocation, second ? 1 : 0) is var most && Recovers(vocation, second) ? [most, vocation == 7 ? most : 0, 0] : [0, 0, 0];
    public double Points => _points[0];
    double _waited, _waitedForQi;

    // Class 1 only with its second way of fighting, class 2 and 7 always. The others get points from their skills.
    static bool Recovers(int vocation, bool second) => vocation is 2 or 7 || vocation == 1 && second;

    /// <summary>How much there is of one of these, and how much there can be.</summary>
    public double Has(int which) => which == OfQi ? Qi : which is >= OfPoints and <= OfPoints3 ? _points[which - OfPoints] : 0;
    public double Most(int which) => which == OfQi ? MaxQi : MaxPoints;

    public void Pay(int skill) => Pay(Combat.CostsOf(skill));

    /// <summary>Takes it. Health is not kept here, see <see cref="Fight"/>.</summary>
    public void Pay(Combat.Cost[] costs) { foreach (var c in costs) Put(c.Of, Left(c)); }

    // 1 an amount, 2 a share of the maximum, 3 a share of what is left, 5 a multiple of the base value
    double Left(Combat.Cost c) => (Has(c.Of), Most(c.Of)) switch
        { var (has, most) => c.Kind switch { 1 => has - c.Value, 2 => has - most * c.Value / 100, 3 => has * (100 - c.Value) / 100, 5 => has - Unit * c.Value, _ => has } };

    /// <summary>The client counts on its own between two updates, so a little less than the price is enough.</summary>
    public bool Affords(Combat.Cost[] costs) => costs.All(c => c.Of == OfHealth || Left(c) >= (c.Of == OfQi ? -MaxQi * 0.1 : -1));

    public void Fill() { Qi = MaxQi; Array.Fill(_points, MaxPoints); }

    public void Gain(int which, double amount, double share) => Put(which, Has(which) + amount + share * Most(which));
    /// <summary>Which share of the most an effect gives that names one of these values (property1): 13, 14 and 1011 the most itself, 305 the unit.</summary>
    public static double ShareOf(int property, double ratio) => property switch { 13 or 14 or 1011 => ratio, 305 => ratio / 100, _ => 0 };

    /// <summary>For the programs of the skills, which name the new value.</summary>
    public void Put(int which, double value)
    {
        if (which == OfQi) Qi = Math.Clamp(value, 0, MaxQi); else if (which is >= OfPoints and <= OfPoints3) _points[which - OfPoints] = Math.Clamp(value, 0, MaxPoints);
    }

    /// <summary>
    /// What counts for how somebody recovers. Wait: what his haste leaves of a second. Share: how much of his qi comes at a time by his passives and buffs. Slow: how long the wait for a point is,
    /// 1 as usual. The rest asks for his buffs, passives and choices.
    /// </summary>
    public readonly record struct State(bool Fights, double Wait = 1, double Share = 0, Func<int, bool>? Buff = null, Func<int, bool>? Passive = null, Func<int, int>? Picked = null, double Slow = 1);

    const int KeepsQi = 1010031, NoPoints = 3500017, LittleFox = 1080003, SwordsSooner = 354, Glowing = 1111026;

    /// <summary>How qi comes back by itself: every so many milliseconds this share of all. Haste shortens the wait of some. The others get theirs from their attacks.</summary>
    (double Every, double Share) Rhythm(State s)
    {
        double rest = Least + (s.Fights ? 0 : 0.01) + s.Share, usual = s.Share, quick = 1000 * s.Wait;
        return vocation switch
        {
            0 => s.Fights && s.Passive?.Invoke(KeepsQi) != true ? default : (1000, usual),
            8 => s.Fights ? default : (1000, usual),
            1 => (quick, usual),
            2 => second ? (1000, OfRovers) : (quick, usual),
            3 => (s.Fights && !second ? quick : 1000, rest),
            4 => (1000, rest),
            5 => second ? (1000, rest) : (quick, usual),
            7 => (quick * (second ? 3 : s.Fights ? 5 : 1), usual),
            9 => (quick * (s.Buff?.Invoke(Glowing) == true ? 3 : 6), usual),
            _ => default, // 6 gets all of it from its attacks
        };
    }

    /// <summary>Time passes. True if something changed.</summary>
    public bool Rest(double ms, State s)
    {
        var before = (Qi, _points[0], _points[1]);
        if (Rhythm(s) is { Every: > 0 } rhythm) for (_waitedForQi += ms; _waitedForQi >= rhythm.Every; _waitedForQi -= rhythm.Every) Gain(OfQi, 0, rhythm.Share);
        else _waitedForQi = 0;
        if (Recovers(vocation, second) && !(vocation == 2 && !second && s.Fights))
        {
            double every = Math.Max(100, PointEvery * Math.Max(0.1, s.Slow) * (vocation == 2 && second && s.Picked?.Invoke(SwordsSooner) == 1 ? 0.75 : 1) * (vocation == 7 && second ? s.Wait : 1));
            for (_waited += ms; _waited >= every; _waited -= every)
            {
                if (s.Buff?.Invoke(NoPoints) == true) continue;
                if (vocation != 7) Gain(OfPoints, 1, 0);
                else if (second) Gain(OfPoints, 0, s.Fights ? 0.1 : 0.2);
                else
                {
                    // In a fight only one of the two: each of her bodies saves up for the other
                    bool fox = s.Buff?.Invoke(LittleFox) == true;
                    if (!s.Fights || fox) Gain(OfPoints, 0, 0.05);
                    if (!s.Fights || !fox) Gain(OfPoints2, 0, 0.05);
                }
            }
        }
        return before != (Qi, _points[0], _points[1]);
    }

    public void Add(Props p)
    {
        p.Add(305, (long)MaxQi); p.Add(OfQi, (long)Qi); p.Add(837, (long)Unit); // prop_num_result_mp_max, prop_num_cur_mp, prop_num_result_mp_base
        p.Add(785, (long)MaxPoints);                                    // prop_num_result_kp_max
        for (int i = 0; i < 3; i++) p.Add(OfPoints + i, (long)_points[i]); // prop_num_cur_kp, _kp2, _kp3
    }
}
