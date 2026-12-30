namespace CloudriseReborn;

/// <summary>
/// The programs of the client's skills and the rows of the tables they work with, see Content.Scripts.cs. The programs run in <see cref="Fight"/>.
/// Both files come from the player's own client. Without them everything works as it does without the programs.
/// </summary>
sealed class Library(Func<string, byte[]?> programOf, Func<string, int, Lua.Table?> rowOf)
{
    /// <summary>Null if the files are not there, for example because the exe of the game was not found. The rows for the skills of the enemies are in a file of their own.</summary>
    public static Library? Open()
    {
        if (Content.Bytes(Content.ScriptFile) is not { } code || Content.Bytes(Content.RowFile) is not { } packed) return null;
        var programs = Content.UnpackScripts(code);
        var files = new[] { packed, Content.Bytes(Content.BossRowFile) }.OfType<byte[]>().Select(Content.UnpackRows).ToArray();
        Lua.Table? RowOf(string kind, int id)
        {
            foreach (var (texts, rows) in files) if (rows.GetValueOrDefault(kind)?.GetValueOrDefault(id) is { } row) return Content.UnpackRow(texts, row);
            return null;
        }
        return new(name => programs.GetValueOrDefault(name + ".luac"), RowOf);
    }

    // The tables leave out what is 0, the programs calculate with it.
    static readonly Dictionary<string, string[]> Zeros = new()
    {
        ["skill"] = ["cast_time", "charging_time", "sing_time", "launch_time", "combo_time", "ending_time", "cd", "group"],
        ["effect"] = ["basic_value", "ratio1", "ratio2", "pvpratio1", "pvpratio2", "fly_speed", "range_param1", "range_param2", "effect_type", "resource", "IFF", "target_relation", "range_type"],
        ["buff"] = ["duration"], ["dummy"] = ["life_time", "speed", "delay"], ["projectile"] = ["speed", "radius", "gravity_scale", "life_span"],
    };
    readonly Dictionary<(string, int), Lua.Table?> _rows = [];

    public byte[]? Program(string name) => programOf(name);

    /// <summary>A buff only a program gives, so no table of a skill has led to it. What it does again and again stays the business of its own act.</summary>
    public Combat.Buff? Buff(int tid)
    {
        if (Row("buff", tid) is not { } row) return null;
        int Whole(string name) => Lua.Number(row[name]) is { } n ? (int)Lua.Real(n) : 0;
        var changes = new List<Combat.Change>();
        for (int i = 1; i <= 8; i++) // 11 changes a property: its name, by how much, and that for each step
            if (Buffs.EffectOf(Whole("duration_effects_type" + i)) is var (name, usual)) changes.Add(new(name, Lua.Number((row["duration_effects_params" + i] as Lua.Table)?[1L]) is { } level && name != Buffs.Guard ? Lua.Real(level) : usual, []));
            else if (Whole("duration_effects_type" + i) == 11 && row["duration_effects_params" + i] is Lua.Table p && p[1L] is string property)
                changes.Add(new(property, Lua.Number(p[2L]) is { } value ? Lua.Real(value) : 0, [.. (p[3L] as Lua.Table)?.Pairs().Select(s => Lua.Number(s.Value) is { } step ? Lua.Real(step) : 0) ?? []]));
        var only = row["mutex_group"] as Lua.Table;
        return new(Whole("duration"), Whole("max_stack"), Whole("crowd_controls"), Whole("sync_type") != 0, [.. changes], row["run_script_on_client"] is true, null, Whole("stack_type"), row["is_resetable"] is 0L,
            only?[1L] is string { Length: > 0 } group ? group : null, Lua.Number(only?[2L]) is long rank ? (int)rank : 0, only?[3L] is false, (row["buff_restrict_list_black"] as Lua.Table)?.Pairs().Select(p => p.Key).OfType<long>().Select(n => (int)n).ToArray(), Math.Max(1, Whole("crowd_control_level")), Whole("die_clean") != 1, Lua.Number(row["time_type"]) is long away ? (int)away : 2);
    }

    /// <summary>A row as it is in the table. Nobody may change it, <see cref="Lua.Table.Copy"/> it first.</summary>
    public Lua.Table? Row(string kind, int id)
    {
        lock (_rows)
        {
            if (_rows.TryGetValue((kind, id), out var known)) return known;
            var row = rowOf(kind, id);
            if (row is not null)
            {
                foreach (var name in Zeros.GetValueOrDefault(kind, [])) if (row[name] is null) row[name] = 0L;
                row["ID"] ??= (long)id;
                row["custom_params"] ??= new Lua.Table();
            }
            return _rows[(kind, id)] = row;
        }
    }
}
