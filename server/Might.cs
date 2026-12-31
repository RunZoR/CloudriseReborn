namespace CloudriseReborn;

/// <summary>
/// What somebody can do at this moment: the equipment and everything that buffs and passives make of it. The names of the client's properties say how changes meet, each value has these layers:
/// ((own + add) * (1 + rat) + eadd) * (1 + erat) * (1 + sys). What a blow does with them is in the client's combat/compute_result_system, see docs/03-Systems/Combat.md.
/// </summary>
/// <param name="Focus">How surely a blow is not seen through, before what the target has against it (<see cref="Evasion"/>).</param>
/// <param name="Physical">Which share of a physical blow the armour takes, Magical of a magical one.</param>
/// <param name="Dealt">What everything he does is multiplied with in the end.</param>
/// <param name="Lifted">How much more those take who are in the air or on the ground, OnShell those behind a whole golden shell, OnBroken those behind a broken one.</param>
sealed record Might(double Main, double Attack, double OnPlayers, double Healing, double Critical, double CriticalBonus, double CriticalHealing, double Focus, double Evasion, double Mastery,
    double Physical, double Magical, double Dealt, double Lifted, double OnShell, double OnBroken)
{
    /// <summary>What a critical hit adds. The players of the original measured it, for healing the same is assumed.</summary>
    public const double UsualBonus = 0.6;
    /// <summary>What is missing from a blow that has been seen through. The character window of the client says so, and that nothing else of it takes effect either.</summary>
    public const double SeenThrough = 0.7;
    /// <summary>Every blow of somebody without any focus of his own finds its target this often.</summary>
    public const double UsualFocus = 0.8;

    /// <summary>What he does on average (prop_num_result_damage_total). The long rests of each class count with it: by their words mastery, haste and critical hits are in it, so they are neither critical nor
    /// seen through. Mastery is only for some skills, half of it is an estimate.</summary>
    public double Total(double haste) => Attack * (1 + Critical * CriticalBonus) * (1 + Mastery / 2) * (1 + haste);

    static readonly string[] Kinds = ["add", "rat", "eadd", "erat", "sys"];
    /// <summary>The numbers of the client for the five layers, 0 where it has none.</summary>
    static readonly (string Name, int[] Ids)[] Numbers =
    [
        ("pd", [1610, 1699, 1847, 2038, 2090]), ("md", [1611, 1700, 1848, 2039, 2091]), ("ad", [0, 0, 1835, 2027, 2080]), ("heal", [1644, 1735, 1883, 2072, 2123]), ("heal_value", [845, 0, 0, 0, 0]),
        ("heal_extra", [1677, 0, 1890, 0, 0]), ("main", [1601, 1690, 1838, 2030, 2081]), ("str", [1602, 1691, 1839, 2031, 2082]), ("agi", [1603, 1692, 1840, 2032, 2083]),
        ("tech", [1604, 1693, 1841, 2033, 2084]), ("spi", [1605, 1694, 1842, 2034, 2085]), ("vit", [1607, 1696, 1844, 2036, 2087]),
        ("pdef_minus", [1599, 1688, 1836, 2028, 0]), ("mdef_minus", [1600, 1689, 1837, 2029, 0]), ("pdef_minus_lv", [1615, 1703, 1851, 2042, 2094]), ("mdef_minus_lv", [1616, 1704, 1852, 2043, 2095]),
        ("cri", [1621, 1709, 1857, 2048, 2100]), ("pcri", [1627, 1714, 1863, 2053, 2105]), ("mcri", [1629, 1716, 1865, 2055, 2107]), ("cri_lv", [1620, 1708, 1856, 2047, 2099]),
        ("pcri_lv", [1626, 1713, 1862, 2052, 2104]), ("mcri_lv", [1628, 1715, 1864, 2054, 2106]), ("cri_mul", [1624, 1712, 1860, 2051, 2103]), ("cri_mul_heal", [1625, 0, 1861, 0, 0]),
        ("cri_res", [1623, 1711, 1859, 2050, 2102]), ("con", [1631, 1718, 1867, 2057, 2109]), ("con_lv", [1630, 1717, 1866, 2056, 2108]), ("con_res", [1633, 1720, 1869, 2059, 2111]),
        ("con_res_lv", [1632, 1719, 1868, 2058, 2110]), ("con_mul", [0, 1722, 1871, 2061, 2113]), ("skillful", [1645, 1736, 1884, 2073, 2124]), ("skillful_lv", [1646, 1737, 1885, 2074, 2125]),
        ("pdef", [1617, 1705, 1853, 2044, 2096]), ("mdef", [1618, 1706, 1854, 2045, 2097]), ("pdef_lv", [1612, 1701, 1849, 2040, 2092]), ("mdef_lv", [1613, 1702, 1850, 2041, 2093]),
        ("def", [1619, 1707, 1855, 2046, 2098]), ("be_heal", [1636, 1724, 1874, 2063, 2115]), ("hp_max", [1608, 1697, 1845, 2037, 2088]),
    ];
    /// <summary>What the programs change under a number, by its name.</summary>
    public static IEnumerable<(int Id, string Name)> Names => Numbers.SelectMany(n => n.Ids.Zip(Kinds, (id, kind) => (id, $"prop_num_{kind}_{n.Name}"))).Where(x => x.id != 0)
        .Concat([(318, "prop_num_compute_ad"), (319, "prop_num_compute_ad_extra"), (320, "prop_num_compute_heal"), (321, "prop_num_compute_heal_extra"), (1378, "prop_combat_threat_mul_rat"),
            (1456, "prop_num_combat_dmg_endure_f"), (1457, "prop_num_combat_dmg_endure"), (1465, "prop_num_result_levitate_mul"), (1468, "prop_num_result_aoe_def"), (1478, "prop_num_result_be_heal_reduce"),
            (1485, "prop_num_result_npc_reduce"), (1529, "prop_num_result_npc_def_reduce")]);

    /// <summary>What the row of an effect or a program changes of it for one blow (temp_prop1 and 2 with their percent and value). Number: a column of the row.</summary>
    public Might For(Func<string, double> number)
    {
        var m = this;
        for (int n = 1; n <= 2; n++)
        {
            double share = 1 + number("temp_prop_percent" + n), more = number("temp_prop_value" + n);
            m = (int)number("temp_prop" + n) switch
            {
                17 or 20 or 300 => m with { Attack = m.Attack * share + more, OnPlayers = m.OnPlayers * share + more }, 30 => m with { Critical = m.Critical * share + more },
                32 => m with { CriticalBonus = m.CriticalBonus * share + more }, 35 => m with { Focus = m.Focus * share + more }, 5 => m with { Lifted = m.Lifted * share + more }, _ => m,
            };
        }
        return m;
    }

    /// <summary>One value with all of its layers. Sum: all changes of a property together.</summary>
    public static double Layers(Func<string, double> sum, double own, string name) =>
        ((own + sum("prop_num_add_" + name)) * (1 + sum("prop_num_rat_" + name)) + sum("prop_num_eadd_" + name)) * (1 + sum("prop_num_erat_" + name)) * (1 + sum("prop_num_sys_" + name));
}
