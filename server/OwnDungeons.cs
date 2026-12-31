using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudriseReborn;

/// <summary>
/// Dungeons somebody has put together himself in the window of the game master: on any map, with bosses, enemies, walls, portals and chests of the original in places of his own.
/// Each is one file in data/dungeons, so it can be given to somebody else. What happens in them is in Game.Builder.cs. The original had nothing like it, and they count for nothing it had:
/// no daily task, no achievement, no progress.
/// </summary>
static class OwnDungeons
{
    /// <summary>The kinds of pieces. Boss and pack fight, a chest has the loot of a boss, start is where one arrives in a part, a switch has to be pulled, words appear when somebody comes close.</summary>
    public const string Boss = "boss", Pack = "pack", Wall = "wall", Portal = "portal", Chest = "chest", Start = "start", Switch = "switch", Words = "words";
    static readonly string[] Kinds = [Boss, Pack, Wall, Portal, Chest, Start, Switch, Words];
    public const int MostPieces = 300, MostParts = 12, MostOfPack = 10, MostWords = 200, MostName = 40;

    /// <param name="Part">The part of the dungeon it belongs to, from 1. A part is over when all of its enemies have fallen and all of its switches are pulled. Then its walls open, its portal and its chests appear.</param>
    /// <param name="At">Where it is: x, y, z and a direction.</param>
    public sealed record Piece(string Kind, int Part, float[] At)
    {
        public int Id { get; init; }
        /// <summary>The boss or enemy, and the dungeon and difficulty it is from. For a chest the boss whose loot it has.</summary>
        public int Tid { get; init; }
        public int From { get; init; }
        public int Mode { get; init; }
        /// <summary>How many stand together.</summary>
        public int Count { get; init; }
        /// <summary>So many times the health it has there, 0 as usual.</summary>
        public double Health { get; init; }
        /// <summary>The other end of a wall, or of the way a group of enemies walks.</summary>
        public float[]? To { get; init; }
        /// <summary>These enemies are not there before their part begins.</summary>
        public bool Later { get; init; }
        public string? Text { get; init; }
    }

    /// <summary>Where its entrance stands in the open world, for everybody.</summary>
    public sealed record Gateway(int Map, float[] At);

    public sealed record Plan(string Name, int Map, float[] Enter, Piece[] Pieces)
    {
        public Gateway? Door { get; init; }
        [JsonIgnore] public int Parts => Pieces.Length == 0 ? 1 : Pieces.Max(p => p.Part);
        /// <summary>Where one arrives in a part. Null if one simply walks on.</summary>
        public float[]? StartOf(int part) => part == 1 ? Enter : Pieces.FirstOrDefault(p => p.Kind == Start && p.Part == part)?.At;
        /// <summary>Whether something keeps the next part apart from this one.</summary>
        public bool Closes(int part) => Pieces.Any(p => p.Part == part && p.Kind is Wall or Portal);
    }

    static readonly JsonSerializerOptions Lines = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    static readonly Lock Gate = new();
    static string? _folder;
    static Dictionary<string, Plan> _all = new(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<Plan> All { get { lock (Gate) return [.. _all.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)]; } }
    public static Plan? Of(string name) { lock (Gate) return _all.GetValueOrDefault(Clean(name)); }

    /// <summary>A name a file can have on every system. Empty if nothing is left of it.</summary>
    public static string Clean(string name)
    {
        string kept = string.Join(' ', new string([.. name.Where(ch => char.IsLetterOrDigit(ch) || ch is ' ' or '-' or '_')]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (kept.Length > MostName) kept = kept[..MostName].TrimEnd();
        return kept.ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL" || kept.Length == 4 && kept.ToUpperInvariant() is ['C', 'O', 'M', _] or ['L', 'P', 'T', _] ? kept + "_" : kept;
    }

    public static void Open(string dataDir)
    {
        lock (Gate)
        {
            foreach (var plan in _all.Values) Doors(plan, false);
            (_folder, _all) = (Path.Combine(dataDir, "dungeons"), new(StringComparer.OrdinalIgnoreCase));
            if (!Directory.Exists(_folder)) return;
            foreach (string file in Directory.GetFiles(_folder, "*.json").Order())
                try
                {
                    string name = Clean(Path.GetFileNameWithoutExtension(file));
                    if (JsonSerializer.Deserialize<Plan>(File.ReadAllBytes(file), Lines) is { } plan && name.Length > 0 && Sound(plan with { Name = name }) is { } sound) _all[name] = sound;
                    else Program.Log($"dungeons/{Path.GetFileName(file)} is not used: it has no map or no place to arrive at");
                }
                catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { Program.Log($"dungeons/{Path.GetFileName(file)} is not used: {e.Message}"); }
            foreach (var plan in _all.Values) Doors(plan, true);
            if (_all.Count > 0) Program.Log($"Own dungeons: {_all.Count}");
        }
    }

    static bool Fits(float[]? at) => at is { Length: 4 } && at.All(v => float.IsFinite(v) && Math.Abs(v) < 1e7);

    /// <summary>The plan without what cannot be there, such as an enemy this version of the client does not have. Null if nothing can be done with it.</summary>
    static Plan? Sound(Plan plan)
    {
        if (plan.Map <= 0 || !Fits(plan.Enter)) return null;
        if (plan.Door is { } door && (door.Map <= 0 || !Fits(door.At))) plan = plan with { Door = null };
        int id = 0;
        var pieces = (plan.Pieces ?? []).Where(p => p is not null && Kinds.Contains(p.Kind) && Fits(p.At) && p.Part is >= 1 and <= MostParts && double.IsFinite(p.Health) && (p.Kind == Wall ? Fits(p.To) : p.To is null || Fits(p.To)) && (p.Kind != Switch || Barriers.Lever is not null)
            && (p.Kind is not (Boss or Chest) || Dungeons.BossOf(p.From, p.Mode, p.Tid) is not null) && (p.Kind != Pack || Dungeons.IsCommon(p.From, p.Mode, p.Tid)))
            .Select(p => p with { Count = p.Kind == Pack ? Math.Clamp(p.Count, 1, MostOfPack) : 0, Health = p.Health > 0 ? Math.Clamp(p.Health, 0.01, 100) : 0, Text = p.Text is { Length: > MostWords } long_ ? long_[..MostWords] : p.Text })
            .Take(MostPieces).ToArray();
        bool numbered = pieces.All(p => p.Id > 0) && pieces.DistinctBy(p => p.Id).Count() == pieces.Length;
        return plan with { Pieces = numbered ? pieces : [.. pieces.Select(p => p with { Id = ++id })] };
    }

    /// <summary>From now on, and after the next start as well.</summary>
    public static Plan? Put(Plan plan)
    {
        lock (Gate)
        {
            if (Sound(plan with { Name = Clean(plan.Name) }) is not { Name.Length: > 0 } sound) return null;
            if (_all.GetValueOrDefault(sound.Name) is { } before) Doors(before, false);
            _all = new(_all, StringComparer.OrdinalIgnoreCase) { [sound.Name] = sound };
            Doors(sound, true);
            if (_folder is null) return sound;
            try
            {
                Directory.CreateDirectory(_folder);
                SafeFile.Write(Path.Combine(_folder, sound.Name + ".json"), JsonSerializer.SerializeToUtf8Bytes(sound, Lines));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Program.Log($"dungeons/{sound.Name}.json is not saved: {e.Message}"); }
            return sound;
        }
    }

    /// <summary>It is no longer there. The file stays beside the others under another name, for whoever clicks too fast.</summary>
    public static bool Remove(string name)
    {
        lock (Gate)
        {
            if (!_all.TryGetValue(Clean(name), out var plan)) return false;
            name = plan.Name; // as its file is written
            Doors(plan, false);
            _all = new(_all.Where(p => !p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase);
            try { if (_folder is not null && File.Exists(Path.Combine(_folder, name + ".json"))) File.Move(Path.Combine(_folder, name + ".json"), Path.Combine(_folder, name + ".removed"), true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Program.Log($"dungeons/{name}.json is not removed: {e.Message}"); }
            return true;
        }
    }

    // ---- entrances ----

    const long FirstDoor = 4_095_000; // behind the guides, see Dungeons.FirstGuide
    static readonly Dictionary<string, long> Numbers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The portal at the entrance, with the name of the dungeon. Null if it has none.</summary>
    public static Quests.Npc? DoorOf(Plan plan)
    {
        if (plan.Door is not { } door) return null;
        lock (Gate)
        {
            if (!Numbers.TryGetValue(plan.Name, out long uid)) Numbers[plan.Name] = uid = FirstDoor + Numbers.Count;
            return Dungeons.PortalAt(uid, door.At, false, plan.Name);
        }
    }
    static void Doors(Plan plan, bool stands) { if (DoorOf(plan) is { } npc) if (stands) Quests.Put(plan.Door!.Map, npc); else Quests.Take(plan.Door!.Map, npc.Uid); }
    /// <summary>The dungeon behind an entrance, null if it is none.</summary>
    public static Plan? Behind(long uid) { lock (Gate) return _all.Values.FirstOrDefault(p => p.Door is not null && Numbers.GetValueOrDefault(p.Name) == uid); }

    // ---- names ----

    sealed record Book(Dictionary<int, string[]> Npcs);
    static readonly Lazy<Dictionary<int, string[]>> NpcNames = new(() =>
    {
        try { return Content.Load<Book>("choreography.json").Npcs ?? []; }
        catch (Exception e) when (e is not OutOfMemoryException) { return []; } // without it the lists show numbers
    });
    /// <summary>What the client calls an enemy, in Chinese, English and German.</summary>
    public static string[] NamesOf(int tid) => NpcNames.Value.TryGetValue(tid, out var names) ? names : [$"NPC {tid}", $"NPC {tid}", $"NPC {tid}"];
}
