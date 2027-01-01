using System.IO.Compression;
using System.Text;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>
/// The programs of the skills and the rows of the tables they work with, for <see cref="Fight"/>. scripts.bin has the programs of all skills, buffs,
/// effects, passives and what they call. rows.bin has only the rows the classes can reach, because the whole tables are far too large.
/// </summary>
static partial class Content
{
    public const string ScriptFile = "scripts.bin", RowFile = "rows.bin", BossRowFile = "rows-bosses.bin";
    /// <summary>The kinds of rows and where they come from. A program of the kind "skill" is called combat/skill/ID.</summary>
    static readonly (string Kind, string Table)[] ScriptTables = [("skill", "skill"), ("effect", "instant_effect"), ("buff", "buff"), ("passive", "passive_skill"), ("dummy", "dummy"), ("projectile", "projectile"), ("charge", "skill_combo"), ("bar", "skill_transform"), ("level", "instant_effect_level_info")];
    // What a program does with the number behind it
    static readonly Dictionary<string, string> Mentions = new()
    {
        ["AddBuff"] = "buff", ["RemoveBuffByTID"] = "buff", ["HasBuff"] = "buff", ["GetBuffByTID"] = "buff", ["GetBuffTempl"] = "buff", ["LaunchEffect"] = "effect", ["LaunchAimedEffect"] = "effect", ["GetEffectTempl"] = "effect",
        ["HasPassiveSkill"] = "passive", ["GetPassiveSkillTempl"] = "passive", ["AddPassiveSkill"] = "passive", ["GetPassiveSkill"] = "passive", ["CreateDummy"] = "dummy", ["GetDummyTempl"] = "dummy", ["CastSkillByTID"] = "skill",
        ["CreateNpc"] = "npc", ["GetSkillTempl"] = "skill", ["LaunchAimedProjectile"] = "projectile", ["DelayLaunchProjectile"] = "projectile", ["DelayLaunchProjectileWithTarget"] = "projectile", ["GetProjectileTempl"] = "projectile", ["LaunchProjectile"] = "projectile",
    };
    const int MostRows = 30000;

    /// <summary>Writes both files. Returns the buffs the programs of the classes know. The server also runs without them, so nothing here may stop it.</summary>
    static int[] ScriptContent(Source from, IEnumerable<int> skills, IReadOnlySet<int> groups, IEnumerable<int> passives, IEnumerable<int> ofEnemies)
    {
        foreach (var old in new[] { ScriptFile, RowFile, BossRowFile }) try { File.Delete(Path.Combine(_dir, old)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        try
        {
            if (from.Client == "" || from.Raw is null) return [];
            if (from.Archive.GameProgram() is not { } game) { Program.Log("The programs of the skills are not read: bin64/gujianol.exe is not there"); return []; }
            var programs = ClientScripts.Read(game, n => n.StartsWith("combat/", StringComparison.Ordinal) && (n.Split('/') is [_, "skill" or "effect" or "buff" or "passive" or "dummy" or "projectile" or "utils", _]
                || n is "combat/yf_ride.luac" or "combat/zf_ride.luac" or "combat/yf_pet_smsumpet.luac")); // these three ask a second player, see Fight.Together
            from.StarPassives = StarPassivesOf(programs);
            foreach (var program in programs.Values) MusicNames(program, from.Music);
            from.Helpers = [.. programs.Values.SelectMany(p => Called(Lua.Load(p)))];
            var tables = from.Raw.Rows([.. ScriptTables.Select(t => t.Table)]);
            var kinds = ScriptTables.ToDictionary(t => t.Kind, t => tables[t.Table]);
            var all = from.Tables["skill"].Values.OfType<Table>().Select(s => (Int(s, "ID"), Int(s, "group"))).ToArray();
            var rows = ScriptRows(programs, kinds, all, skills, groups, passives.Concat(from.StarPassives.Values.SelectMany(p => p)), Fight.MarksOfBeasts.Concat(Shouts.Programs).Concat(Fight.BuffsOfCreatures).Concat(Fight.OfShells).Concat(Fight.OfJourneys).Concat(Fishing.Programs).Concat(ElixirContent(from.Tables).Select(e => ("buff", e.Buff))).Concat(Allies.Programs).Concat(AllyContent(from.Tables).Kinds.SelectMany(k => k.Skills).Distinct().Select(s => ("skill", s))));
            File.WriteAllBytes(Path.Combine(_dir, ScriptFile), PackScripts(programs));
            File.WriteAllBytes(Path.Combine(_dir, RowFile), PackRows(rows));
            // Keep enemy rows separate from skills available to players.
            try
            {
                var theirs = ScriptRows(programs, kinds, all, ofEnemies, new HashSet<int>(), [], Choreography.Named().Concat(Fight.OfWaters));
                File.WriteAllBytes(Path.Combine(_dir, BossRowFile), PackRows(theirs));
                Program.Log($"The skills of the enemies know {string.Join(", ", theirs.Select(r => $"{r.Value.Count} {r.Key}"))} rows");
            }
            catch (Exception e) when (e is not OutOfMemoryException) { Program.Log("The rows for the skills of the enemies cannot be read: " + e.Message); }
            Program.Log($"{programs.Count} programs of skills, with {string.Join(", ", rows.Select(r => $"{r.Value.Count} {r.Key}"))} rows");
            return [.. rows["buff"].Keys];
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Program.Log("The programs of the skills cannot be read, the server goes on without them: " + e.Message); return []; }
    }

    /// <summary>Everything the classes can reach: from skill to effect to buff and so on, by the tables and by what the programs mention.</summary>
    public static SortedDictionary<string, SortedDictionary<int, Table>> ScriptRows(SortedDictionary<string, byte[]> programs, Dictionary<string, (IReadOnlyCollection<long> Keys, Func<long, Table?> Row)> tables,
        IEnumerable<(int Id, int Group)> all, IEnumerable<int> skills, IReadOnlySet<int> groups, IEnumerable<int> passives, IEnumerable<(string Kind, int Id)>? more = null)
    {
        var has = tables.ToDictionary(t => t.Key, t => t.Value.Keys.ToHashSet());
        var need = new SortedDictionary<string, SortedDictionary<int, Table>>(StringComparer.Ordinal);
        foreach (var kind in tables.Keys) need[kind] = [];
        var ofGroup = all.Where(s => s.Group != 0).ToLookup(s => s.Group, s => s.Id);
        var todo = new Queue<(string Kind, int Id)>();
        int found = 0;
        void Want(string kind, long id)
        {
            if (id is <= 0 or > int.MaxValue || !has.TryGetValue(kind, out var there) || !there.Contains(id) || need[kind].ContainsKey((int)id) || found >= MostRows || tables[kind].Row(id) is not { } row) return;
            need[kind][(int)id] = row;
            found++;
            todo.Enqueue((kind, (int)id));
        }
        foreach (int s in skills) Want("skill", s);
        foreach (int g in groups) { Want("charge", g); foreach (int s in ofGroup[g]) Want("skill", s); }
        foreach (int p in passives) Want("passive", p);
        foreach (var (kind, id) in more ?? []) Want(kind, id);
        while (todo.TryDequeue(out var next))
        {
            var row = need[next.Kind][next.Id];
            switch (next.Kind)
            {
                case "skill":
                    foreach (long e in Numbers(row.GetValueOrDefault("ie_id"))) Want("effect", e);
                    if (Int(row, "group") is > 0 and var group) { Want("charge", group); foreach (int s in ofGroup[group]) Want("skill", s); }
                    break;
                case "effect":
                    Want("level", next.Id); // what it does more with each level of its skill
                    for (int i = 1; i <= 4; i++) if (Int(row, "addition_result" + i) is 2 or 10 or 13) foreach (long b in Numbers(row.GetValueOrDefault("addition_params" + i)).Where(n => n >= 50)) Want("buff", b);
                    for (int i = 1; i <= 4; i++) if (Int(row, "addition_result" + i) == 6 && Sub(row, "addition_params" + i) is { } thing) Want("dummy", (int)Num(thing, 1L));
                    Want("buff", Int(row, "shield_buff_tid"));
                    break;
                case "buff":
                    foreach (long e in Numbers(row.GetValueOrDefault("duration_effect"))) Want("effect", e);
                    if (Sub(row, "action_bar_params") is { } bars) Want("bar", (long)Num(bars, 1L)); // another body has a bar of its own, see Fight.Forms.cs
                    break;
                case "bar": foreach (long s in (Sub(row, "skill_list") ?? []).Where(s => s.Key is long and >= 1 and <= 12).Select(s => s.Value).OfType<long>()) Want("skill", s); break;
                case "passive":
                    for (int i = 1; i <= 7; i++) if (Str(row, "imp_type" + i) is { Length: > 0 } type) Want(type == "ie" ? "effect" : need.ContainsKey(type) ? type : "skill", Int(row, "imp_id" + i));
                    foreach (long s in Numbers(row.GetValueOrDefault("modify_skill_id")).Concat(Numbers(row.GetValueOrDefault("interested_skills")))) Want("skill", s);
                    foreach (long b in Numbers(row.GetValueOrDefault("interested_buffs"))) Want("buff", b);
                    break;
                case "dummy" or "projectile":
                    foreach (long n in Numbers(row).Where(n => n > 10000)) { Want("effect", n); Want("skill", n); Want("buff", n); }
                    Want("skill", Int(row, "invoke_skill"));
                    break;
            }
            // The parameters of the programs name skills, effects and buffs too. Small numbers are times and shares.
            foreach (long n in Numbers(row.GetValueOrDefault("custom_params")).Where(n => n > 100_000)) foreach (var (kind, _) in tables) if (kind != "level") Want(kind, n);
            if (!programs.TryGetValue($"combat/{next.Kind}/{next.Id}.luac", out var program)) continue;
            var code = Lua.Load(program);
            foreach (var (kind, id) in Mentioned(code)) Want(kind, id);
            // Some stand in lists of the program. A number this large is always the number of something.
            foreach (long n in Constants(code).Where(n => n is > 100_000 and < 100_000_000)) foreach (var (kind, _) in tables) if (kind != "level") Want(kind, n);
        }
        if (found >= MostRows) Program.Log($"The programs of the skills know more than {MostRows} rows, the rest is left out");
        return need;
    }

    static IEnumerable<long> Numbers(object? v) => v switch
    {
        long n => [n],
        string s when long.TryParse(s, out long n) => [n],
        Table t => t.Values.SelectMany(Numbers),
        _ => [],
    };

    /// <summary>
    /// Whom a program calls. Many keep the number in a list or a variable of the whole file, the companion of the summoner for example, so there every number may be one.
    /// Those that are none are sorted out by the table later.
    /// </summary>
    public static IEnumerable<int> Called(Lua.Proto p)
    {
        static bool Calls(Lua.Proto p) => p.K.Any(k => k is "CreateNpc") || p.Protos.Any(Calls);
        return Mentioned(p).Where(m => m.Kind == "npc").Select(m => m.Id).Concat(Calls(p) ? Constants(p).Where(n => n is > 100 and <= int.MaxValue).Select(n => (int)n) : []);
    }

    static IEnumerable<long> Constants(Lua.Proto p) => p.K.OfType<long>().Concat(p.Protos.SelectMany(Constants));

    /// <summary>The numbers a program hands to calls that take a number of something.</summary>
    public static IEnumerable<(string Kind, int Id)> Mentioned(Lua.Proto p)
    {
        var held = new object?[256];
        foreach (uint i in p.Code)
        {
            int op = (int)(i & 63), a = (int)(i >> 6 & 255), c = (int)(i >> 14 & 511), b = (int)(i >> 23 & 511);
            object? Constant(int x) => (x & 256) != 0 && (x & 255) < p.K.Length ? p.K[x & 255] : null;
            if (op is 36 or 37)
            {
                // The first value behind the object it is called on, with a delay the second
                if (held[a] is string name && Mentions.TryGetValue(name.TrimStart(':'), out var kind) && a + (name[0] == ':' ? 2 : 1) + (name.Contains("Delay") ? 1 : 0) is < 256 and var at && (b == 0 || at < a + b) && held[at] is long and > 0 and <= int.MaxValue and var id)
                    yield return (kind, (int)id);
                // A button for an extra skill: SHORTCUTS, SetSpecialShortcuts, 1 for a skill, its number
                if (held[a] is ":RemoteInvokeToClient" && a + 5 < 256 && held[a + 3] is "SetSpecialShortcuts" && held[a + 4] is 1L && held[a + 5] is long and > 0 and <= int.MaxValue and var button) yield return ("skill", (int)button);
                for (int k = a; k < 256; k++) held[k] = null;
                continue;
            }
            held[a] = op switch
            {
                0 => held[b & 255],
                1 => (i >> 14) < p.K.Length ? p.K[i >> 14] : null,
                12 => Constant(c) is string method ? ":" + method : null,
                6 or 7 or 49 or 50 => Constant(c) as string,
                _ => null,
            };
            if (op == 12 && a < 255) held[a + 1] = null;
        }
        foreach (var inner in p.Protos) foreach (var m in Mentioned(inner)) yield return m;
    }

    // ---- The two files ----

    public static byte[] PackScripts(SortedDictionary<string, byte[]> programs) => Squeeze(w =>
    {
        w.Write(programs.Count);
        foreach (var (name, code) in programs) { w.Write(name); w.Write(code.Length); w.Write(code); }
    });

    public static Dictionary<string, byte[]> UnpackScripts(byte[] file)
    {
        using var r = Open(file);
        var all = new Dictionary<string, byte[]>();
        for (int n = r.ReadInt32(); n > 0; n--) { string name = r.ReadString(); all[name] = r.ReadBytes(r.ReadInt32()); }
        return all;
    }

    /// <summary>First the texts, each once. Then for each kind its rows: number, length, content.</summary>
    public static byte[] PackRows(SortedDictionary<string, SortedDictionary<int, Table>> rows)
    {
        var texts = new Dictionary<string, int>();
        var parts = new List<(string Kind, List<(int Id, byte[] Row)> Rows)>();
        foreach (var (kind, all) in rows)
        {
            var list = new List<(int, byte[])>();
            foreach (var (id, row) in all)
            {
                using var s = new MemoryStream();
                using (var w = new BinaryWriter(s, Encoding.UTF8, true)) WriteValue(w, row, texts);
                list.Add((id, s.ToArray()));
            }
            parts.Add((kind, list));
        }
        return Squeeze(w =>
        {
            w.Write(texts.Count);
            foreach (var text in texts.OrderBy(t => t.Value)) w.Write(text.Key);
            w.Write(parts.Count);
            foreach (var (kind, list) in parts)
            {
                w.Write(kind);
                w.Write(list.Count);
                foreach (var (id, row) in list) { w.Write(id); w.Write(row.Length); w.Write(row); }
            }
        });
    }

    static void WriteValue(BinaryWriter w, object? v, Dictionary<string, int> texts)
    {
        switch (v)
        {
            case true: w.Write((byte)1); break;
            case false: w.Write((byte)2); break;
            case long n: w.Write((byte)3); w.Write7BitEncodedInt64(n); break;
            case double d: w.Write((byte)4); w.Write(d); break;
            case string s:
                if (!texts.TryGetValue(s, out int at)) texts[s] = at = texts.Count;
                w.Write((byte)5);
                w.Write7BitEncodedInt(at);
                break;
            case Table t:
                var pairs = t.Where(p => p.Value is not null).ToArray();
                w.Write((byte)6);
                w.Write7BitEncodedInt(pairs.Length);
                foreach (var (key, value) in pairs) { WriteValue(w, key, texts); WriteValue(w, value, texts); }
                break;
            default: w.Write((byte)0); break;
        }
    }

    /// <summary>The rows by kind and number, each still packed. <see cref="UnpackRow"/> reads one.</summary>
    public static (string[] Texts, Dictionary<string, Dictionary<int, byte[]>> Rows) UnpackRows(byte[] file)
    {
        using var r = Open(file);
        var texts = new string[r.ReadInt32()];
        for (int i = 0; i < texts.Length; i++) texts[i] = r.ReadString();
        var all = new Dictionary<string, Dictionary<int, byte[]>>();
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var rows = all[r.ReadString()] = [];
            for (int k = r.ReadInt32(); k > 0; k--) { int id = r.ReadInt32(); rows[id] = r.ReadBytes(r.ReadInt32()); }
        }
        return (texts, all);
    }

    public static Lua.Table UnpackRow(string[] texts, byte[] row)
    {
        using var r = new BinaryReader(new MemoryStream(row), Encoding.UTF8);
        return ReadValue(r, texts, 0) as Lua.Table ?? new();
    }

    static object? ReadValue(BinaryReader r, string[] texts, int depth)
    {
        if (depth > 32) throw new InvalidDataException("table too deep");
        switch (r.ReadByte())
        {
            case 1: return true;
            case 2: return false;
            case 3: return r.Read7BitEncodedInt64();
            case 4: return r.ReadDouble();
            case 5: return texts[r.Read7BitEncodedInt()];
            case 6:
                var t = new Lua.Table();
                for (int n = r.Read7BitEncodedInt(); n > 0; n--) { var key = ReadValue(r, texts, depth + 1); var value = ReadValue(r, texts, depth + 1); if (key is not null) t[key] = value; }
                return t;
            default: return null;
        }
    }

    static byte[] Squeeze(Action<BinaryWriter> write)
    {
        using var s = new MemoryStream();
        using (var z = new DeflateStream(s, CompressionLevel.Optimal, true)) using (var w = new BinaryWriter(z, Encoding.UTF8)) write(w);
        return s.ToArray();
    }

    static BinaryReader Open(byte[] file)
    {
        using var z = new DeflateStream(new MemoryStream(file), CompressionMode.Decompress);
        var whole = new MemoryStream();
        z.CopyTo(whole);
        whole.Position = 0;
        return new(whole, Encoding.UTF8);
    }
}
