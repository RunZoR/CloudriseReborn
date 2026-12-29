namespace CloudriseReborn;

/// <summary>
/// The programs of the client's skills and the rows of the tables they work with, see Content.Scripts.cs. The programs run in <see cref="Fight"/>.
/// The files come from the player's own client. Without them everything works as it does without the programs.
/// </summary>
sealed class Library(Func<string, byte[]?> programOf, Func<string, int, Lua.Table?> rowOf)
{
    /// <summary>Null if the files are not there, for example because the exe of the game was not found.</summary>
    public static Library? Open()
    {
        if (Content.Bytes(Content.ScriptFile) is not { } code || Content.Bytes(Content.RowFile) is not { } packed) return null;
        var programs = Content.UnpackScripts(code);
        Library Rows(byte[] file)
        {
            var (texts, rows) = Content.UnpackRows(file);
            return new(name => programs.GetValueOrDefault(name + ".luac"), (kind, id) => rows.GetValueOrDefault(kind)?.GetValueOrDefault(id) is { } row ? Content.UnpackRow(texts, row) : null);
        }
        var players = Rows(packed);
        players._bosses = new(() =>
        {
            try { return Content.Bytes(Content.BossRowFile) is { } file ? Rows(file) : null; }
            catch (Exception e) when (e is not OutOfMemoryException) { CloudriseReborn.Program.Log("Boss programs unavailable: " + e.Message); return null; }
        });
        return players;
    }

    Lazy<Library?>? _bosses;
    public Library? Bosses => _bosses?.Value;

    // The tables leave out what is 0, the programs calculate with it.
    static readonly Dictionary<string, string[]> Zeros = new()
    {
        ["skill"] = ["cast_time", "charging_time", "sing_time", "launch_time", "combo_time", "ending_time", "cd", "group"],
        ["effect"] = ["basic_value", "ratio1", "ratio2", "pvpratio1", "pvpratio2", "fly_speed", "range_param1", "range_param2", "effect_type", "resource", "IFF", "target_relation", "range_type"],
        ["buff"] = ["duration"], ["dummy"] = ["life_time", "speed", "delay"],
    };
    readonly Dictionary<(string, int), Lua.Table?> _rows = [];

    public byte[]? Program(string name) => programOf(name);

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
