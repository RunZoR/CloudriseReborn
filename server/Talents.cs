namespace CloudriseReborn;

/// <summary>
/// The passives of a character: those of the class, the chosen ones of the skill book and those of its glyphs, see <see cref="Combat.PassivesOf"/>.
/// What they change comes from the client's tables. What passives do in programs only counts while those run, see Fight.Stage.cs.
/// </summary>
static class Talents
{
    /// <summary>Client: look at the choices of another player. Server: these, passive added, removed, all of them.</summary>
    public const int Look = 436, Theirs = 526, Add = 448, Remove = 72, All = 310;
    public const int SkillRisen = 537, PassiveRisen = 284; // id and new level, before the list of levels changes

    /// <summary>Message 310 for the own player: all of its passives.</summary>
    public static LuaTable List(int[] passives) => new([.. passives.Select(id => (object?)new LuaTable().Set("passive_skill_id", id).Set("lv", 1))]);
}

/// <summary>What the passives of a character change in its skills.</summary>
sealed class Perks(int[] passives, Combat.Change[]? stars = null)
{
    readonly Combat.Mod[] _mods = [.. passives.SelectMany(p => Combat.PassiveOf(p)?.Mods ?? [])];
    public readonly Combat.Change[] Changes = [.. passives.SelectMany(p => Combat.PassiveOf(p)?.Changes ?? []), .. stars ?? []];
    public static readonly Perks None = new([]);
    public int[] Passives => passives;
    /// <summary>While the programs of the skills run: the rows with everything that changes them at the moment.</summary>
    public Func<string, int, Lua.Table?>? Rows;
    /// <summary>What haste leaves of a second. Most cooldowns do not go by it, the tables say which do.</summary>
    public Func<double>? Wait;
    public static bool Hastens(Lua.Table row) => row["permit_cd_accelerate"] is not (null or false or 0L);
    int Quick(Lua.Table row, double ms) => (int)(Hastens(row) ? Math.Floor(ms * (Wait?.Invoke() ?? 1)) : ms);

    double Of(bool effect, int id, string prop, double value)
    {
        foreach (var m in _mods)
            if (m.Effect == effect && m.Id == id && m.Prop == prop) value = m.How switch { "abs" => value + m.Value, "per" => value * (1 + m.Value), "overwrite" => m.Value, _ => value };
        return Math.Max(0, value);
    }

    static double Number(Lua.Table row, string name) => Lua.Number(row[name]) switch { long n => n, double d => d, _ => 0 };
    /// <summary>Whether a bar fills before the skill starts. Only known with the programs, without them nobody can break it off.</summary>
    public bool HasBar(int skill) => Rows?.Invoke("skill", skill) is { } row && Number(row, "cast_time") > 0;
    public int Cooldown(int skill) => Rows?.Invoke("skill", skill) is { } row ? Math.Max(0, Quick(row, Number(row, "cd"))) : (int)Of(false, skill, "cd", Combat.CooldownOf(skill));
    public Combat.Charge? Charge(int skill)
    {
        if (Combat.ChargeOf(skill) is not { } c || !c.Returns && Rows is null) return null; // only the programs give those back
        return Rows?.Invoke("charge", c.Group) is { } row ? c with { Most = Math.Max(1, (int)Number(row, "max_layer_num")), Time = Number(row, "layer_charge_time") < 0 ? -1 : Math.Max(500, Quick(row, Number(row, "layer_charge_time"))) }
            : c with { Time = Math.Max(1000, (int)Of(false, skill, "charging_time", c.Time)) };
    }
    public Combat.Cost[] Costs(int skill) => _mods.Length == 0 ? Combat.CostsOf(skill) : [.. Combat.CostsOf(skill).Select(c => c with { Value = Of(false, skill, "cost_point_value", c.Value) })];
    public Combat.Hit Hit(int skill, Combat.Hit h) => _mods.Length == 0 ? h : h with
    {
        Ratio = Of(true, h.Id, "ratio1", h.Ratio) * Of(false, skill, "damage_ratio", 1), Amount = Of(true, h.Id, "basic_value", h.Amount) * Of(false, skill, "damage_ratio", 1),
        A = Of(true, h.Id, "range_param1", h.A), Max = (int)Of(true, h.Id, "max_effected", h.Max),
    };
    public Combat.Gain Gain(Combat.Gain g) => _mods.Length == 0 ? g : g with { Ratio = Of(true, g.Id, "ratio1", g.Ratio), Amount = Of(true, g.Id, "basic_value", g.Amount), Max = (int)Of(true, g.Id, "max_effected", g.Max) };
}
