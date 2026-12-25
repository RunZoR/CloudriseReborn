namespace CloudriseReborn;

/// <summary>
/// Qi ("MP") and the points of a class ("KP") of a player. Costs, gains and the most points a class can have come from the client's tables,
/// who recovers when from its script combat/recovery. How fast is not in there: 5 % of the qi a second and one point in 5 seconds are assumed.
/// </summary>
sealed class Resources(int vocation, bool second)
{
    public const double MaxQi = 100, QiRate = 0.05;
    public const int PointEvery = 5000;

    public readonly double MaxPoints = Combat.PointsOf(vocation, second ? 1 : 0);
    public double Qi { get; private set; } = MaxQi;
    public double Points { get; private set; } = Recovers(vocation, second) ? Combat.PointsOf(vocation, second ? 1 : 0) : 0;
    double _waited;

    // Class 1 only with its second way of fighting, class 2 and 7 always. The others get points from their skills.
    static bool Recovers(int vocation, bool second) => vocation is 2 or 7 || vocation == 1 && second;

    public void Pay(int skill)
    {
        foreach (var c in Combat.CostsOf(skill))
        {
            double has = c.Points ? Points : Qi, most = c.Points ? MaxPoints : MaxQi;
            // 1 an amount, 2 a share of the maximum, 3 a share of what is left, 5 a multiple of the base value
            double left = c.Kind switch { 1 => has - c.Value, 2 => has - most * c.Value / 100, 3 => has * (100 - c.Value) / 100, 5 => has - MaxQi * c.Value, _ => has };
            Set(c.Points, left);
        }
    }

    public void Fill() => (Qi, Points) = (MaxQi, MaxPoints);

    public void Gain(bool points, double amount, double share) => Set(points, (points ? Points : Qi) + amount + share * (points ? MaxPoints : MaxQi));

    void Set(bool points, double value)
    {
        if (points) Points = Math.Clamp(value, 0, MaxPoints); else Qi = Math.Clamp(value, 0, MaxQi);
    }

    /// <summary>Time passes. True if something changed.</summary>
    public bool Rest(double ms, bool fighting)
    {
        var before = (Qi, Points);
        if (!(vocation is 0 or 8 && fighting)) Gain(false, 0, QiRate * ms / 1000); // these two only recover outside of a fight
        if (Recovers(vocation, second) && !(vocation == 2 && !second && fighting))
        {
            double each = vocation == 7 ? MaxPoints * (second && !fighting ? 0.1 : 0.05) : 1;
            for (_waited += ms; _waited >= PointEvery; _waited -= PointEvery) Gain(true, each, 0);
        }
        return before != (Qi, Points);
    }

    public void Add(Props p)
    {
        p.Add(305, (long)MaxQi); p.Add(301, (long)Qi);          // prop_num_result_mp_max, prop_num_cur_mp
        p.Add(785, (long)MaxPoints); p.Add(768, (long)Points);  // prop_num_result_kp_max, prop_num_cur_kp
    }
}
