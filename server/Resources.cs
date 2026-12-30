namespace CloudriseReborn;

/// <summary>
/// Qi ("MP") and the points of a class ("KP") of a player. Costs, gains and the most points a class can have come from the client's tables,
/// who recovers when and how much from its script combat/recovery. The points come every 5 seconds, the usual pause of that script, which buffs shorten.
/// 5 % of the qi a second are assumed. Class 7 has a second kind of points ("KP2") for its spirit form, with the same maximum.
/// </summary>
sealed class Resources(int vocation, bool second)
{
    public const double MaxQi = 100, QiRate = 0.05;
    public const int PointEvery = 5000;

    public readonly double MaxPoints = Combat.PointsOf(vocation, second ? 1 : 0);
    public double Qi { get; private set; } = MaxQi;
    public double Points { get; private set; } = Recovers(vocation, second) ? Combat.PointsOf(vocation, second ? 1 : 0) : 0;
    /// <summary>The second kind of points, 0 for everybody who has none.</summary>
    public double Spirit { get; private set; } = vocation == 7 && !second ? Combat.PointsOf(vocation, 0) : 0;
    double _waited;

    // Class 1 only with its second way of fighting, class 2 and 7 always. The others get points from their skills.
    static bool Recovers(int vocation, bool second) => vocation is 2 or 7 || vocation == 1 && second;

    public void Pay(int skill) => Pay(Combat.CostsOf(skill));

    public void Pay(Combat.Cost[] costs)
    {
        foreach (var c in costs)
        {
            Set(c.Points, Left(c));
        }
    }

    // 1 an amount, 2 a share of the maximum, 3 a share of what is left, 5 a multiple of the base value
    double Left(Combat.Cost c) => ((c.Points ? Points : Qi), (c.Points ? MaxPoints : MaxQi)) switch
        { var (has, most) => c.Kind switch { 1 => has - c.Value, 2 => has - most * c.Value / 100, 3 => has * (100 - c.Value) / 100, 5 => has - MaxQi * c.Value, _ => has } };

    /// <summary>The client counts on its own between two updates, so a little less than the price is enough.</summary>
    public bool Affords(Combat.Cost[] costs) => costs.All(c => Left(c) >= (c.Points ? -1 : -MaxQi * 0.1));

    public void Fill() => (Qi, Points, Spirit) = (MaxQi, MaxPoints, HasSpirit ? MaxPoints : 0);

    public void Gain(bool points, double amount, double share) => Set(points, (points ? Points : Qi) + amount + share * (points ? MaxPoints : MaxQi));

    void Set(bool points, double value)
    {
        if (points) Points = Math.Clamp(value, 0, MaxPoints); else Qi = Math.Clamp(value, 0, MaxQi);
    }

    /// <summary>For the programs of the skills, which name the new value.</summary>
    public void Put(int property, double value)
    {
        if (property == SecondPoints) PutSpirit(value); else Set(property == FirstPoints, value);
    }
    void PutSpirit(double value) { if (HasSpirit) Spirit = Math.Clamp(value, 0, MaxPoints); }
    public double Of(int property) => property switch { FirstPoints => Points, SecondPoints => Spirit, _ => Qi };

    /// <summary>prop_num_cur_mp, prop_num_cur_kp, prop_num_cur_kp2.</summary>
    public const int CurrentQi = 301, FirstPoints = 768, SecondPoints = 769;
    public bool HasSpirit => vocation == 7 && !second;

    /// <summary>Time passes. True if something changed.</summary>
    /// <param name="pace">How long the pause between two points is, 1 is normal. Buffs and a skill choice shorten it.</param>
    /// <param name="spirit">Whether class 7 is in its spirit form. In a fight only the points of the form it is not in come back.</param>
    public bool Rest(double ms, bool fighting, double pace = 1, bool spirit = false)
    {
        var before = (Qi, Points, Spirit);
        if (!(vocation is 0 or 8 && fighting)) Gain(false, 0, QiRate * ms / 1000); // these two only recover outside of a fight
        if (Recovers(vocation, second))
        {
            double every = Math.Max(vocation == 1 ? 1500 : 100, PointEvery * pace);
            for (_waited += ms; _waited >= every; _waited -= every)
            {
                if (vocation != 7) { if (vocation == 1 || second || !fighting) Gain(true, 1, 0); continue; } // class 2 with its first way of fighting only outside of a fight
                if (second) { Gain(true, 0, fighting ? 0.1 : 0.2); continue; }
                if (!fighting || spirit) Gain(true, 0, 0.05);
                if (!fighting || !spirit) PutSpirit(Spirit + MaxPoints * 0.05);
            }
        }
        return before != (Qi, Points, Spirit);
    }

    public void Add(Props p)
    {
        p.Add(305, (long)MaxQi); p.Add(301, (long)Qi);          // prop_num_result_mp_max, prop_num_cur_mp
        p.Add(785, (long)MaxPoints); p.Add(768, (long)Points);  // prop_num_result_kp_max, prop_num_cur_kp
        if (vocation == 7) p.Add(769, (long)Spirit);            // prop_num_cur_kp2
    }
}
