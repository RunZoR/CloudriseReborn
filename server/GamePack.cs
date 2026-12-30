using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace CloudriseReborn;

/// <summary>
/// One file with everything from the owner's game that <see cref="Content"/> may read, so that a server without the game, for example in a container on Linux, can make data/content itself.
/// It is made once on the Windows PC with the game (--make-pack), because only there the DLL of the game can unpack its archive. It contains data of the game and must never be published.
/// A ZIP: "about.txt" (form of the pack, length and time of the game's index), "names.txt" (a line for each file of the game: state, SHA-1, name), "files/SHA-1" packed with Brotli, among them the program of the game with the programs of its skills.
/// </summary>
sealed class GamePack : IDisposable
{
    public const string Variable = "CLOUDRISE_PACK";
    const string Form = "cloudrise-pack 1", Program = "bin64/gujianol.exe";
    /// <summary>In: it is in the pack. Left: the game can read it, but it is not in the pack. Closed: encrypted or only listed, nobody can read it.</summary>
    public enum State { In = '+', Left = '-', Closed = '!' }
    // Pictures, films, sound, models, movements and fonts: 98 of 103 GB, and nothing a server needs. Everything else goes in, so that later versions find what they need.
    static readonly HashSet<string> Large = new([".dds", ".bk2", ".bik", ".bank", ".model", ".mesh", ".hkt", ".hka", ".hkc", ".hks", ".ocm", ".ttf", ".pkfx", ".pkmm", ".gif", ".vtc", ".blast", ".spack$$"], StringComparer.OrdinalIgnoreCase);

    readonly ZipArchive _zip;
    readonly Dictionary<string, (State State, string Hash)> _files = new(StringComparer.OrdinalIgnoreCase);
    readonly SortedSet<string> _missing = new(StringComparer.Ordinal), _damaged = new(StringComparer.Ordinal);

    /// <summary>Length and time of the index of the game, as in the note of <see cref="Content"/>. The same game gives the same note with and without a pack.</summary>
    public string Index { get; }
    public IEnumerable<string> Files => _files.Keys.Where(n => n != Program);

    public GamePack(string file)
    {
        try
        {
            _zip = ZipFile.OpenRead(file);
            if (Text("about.txt").Split('\n') is not [Form, var index, ..]) throw new InvalidDataException("made by another version of the server");
            Index = index;
            foreach (var line in Text("names.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries))
                if (line.Split('\t') is [[var state], var hash, var name]) _files[name] = ((State)state, hash);
        }
        catch (InvalidDataException e)
        {
            _zip?.Dispose();
            throw new InvalidDataException($"The game pack {file} cannot be used: {e.Message}. Make it again on the PC with the game, or copy it again.", e);
        }
    }

    string Text(string entry) => Encoding.UTF8.GetString(Bytes(entry));

    byte[] Bytes(string entry)
    {
        var e = _zip.GetEntry(entry) ?? throw new InvalidDataException($"{entry} is not in it");
        using var s = e.Open();
        var all = new byte[e.Length];
        try { s.ReadExactly(all); } catch (EndOfStreamException x) { throw new InvalidDataException($"{entry} is damaged", x); }
        return all;
    }

    /// <summary>Whether the file is there. One that the game has and the pack does not is remembered, see <see cref="Fault"/>.</summary>
    public bool Has(string name)
    {
        if (!_files.TryGetValue(name, out var f)) return false;
        if (f.State == State.Left) lock (_zip) _missing.Add(name);
        return f.State == State.In;
    }

    public byte[] Read(string name)
    {
        if (!Has(name)) throw new InvalidDataException($"{name} is not in the game pack");
        lock (_zip)
        {
            try
            {
                string hash = _files[name].Hash;
                var all = Unpack(Bytes("files/" + hash));
                return Convert.ToHexString(SHA1.HashData(all)) == hash ? all : throw new InvalidDataException($"{name} is damaged");
            }
            catch (InvalidDataException) { _damaged.Add(name); throw; }
        }
    }

    static byte[] Unpack(byte[] packed)
    {
        using var all = new MemoryStream();
        using (var s = new BrotliStream(new MemoryStream(packed), CompressionMode.Decompress))
            try { s.CopyTo(all); } catch (InvalidOperationException e) { throw new InvalidDataException(e.Message, e); }
        return all.ToArray();
    }

    static byte[] Pack(byte[] all)
    {
        var packed = new byte[BrotliEncoder.GetMaxCompressedLength(all.Length)];
        return BrotliEncoder.TryCompress(all, packed, out int n, 5, 22) ? packed[..n] : throw new InvalidDataException("a file cannot be packed");
    }

    public byte[]? GameProgram() => Has(Program) ? Read(Program) : null;

    /// <summary>
    /// What went wrong while reading, null if nothing did. The export goes on without some files. With the game that is right, but with a pack it would
    /// quietly give less than the game has, so whoever reads asks here at the end.
    /// </summary>
    public string? Fault()
    {
        static string Some(SortedSet<string> all) => all.Min + (all.Count > 1 ? $" and {all.Count - 1} more" : "");
        lock (_zip)
            return _damaged.Count > 0 ? $"the game pack is damaged ({Some(_damaged)}). Copy it again."
                : _missing.Count > 0 ? $"this version needs more than the game pack has ({Some(_missing)}). Make it again on the PC with the game and copy it." : null;
    }

    public void Dispose() => _zip.Dispose();

    /// <summary>Reads everything once. For a pack that was copied to another computer.</summary>
    public static int Check(string file)
    {
        try
        {
            using var pack = new GamePack(file);
            int good = 0;
            foreach (var name in pack._files.Where(f => f.Value.State == State.In).DistinctBy(f => f.Value.Hash).Select(f => f.Key))
                try { pack.Read(name); good++; } catch (InvalidDataException) { }
            if (pack.Fault() is { } fault) { Console.Error.WriteLine(char.ToUpperInvariant(fault[0]) + fault[1..]); return 1; }
            Console.WriteLine($"The game pack is complete, {good} files");
            return 0;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); return 1; }
    }

    /// <summary>Makes the pack from the game. An old one is only replaced once the new one is complete.</summary>
    public static int Make(string client, string file)
    {
        try
        {
            file = Path.GetFullPath(file);
            Console.WriteLine($"Making the game pack from {client}. This takes some minutes and several GB ...");
            var archive = new ClientArchive(client);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var files = archive.Files.Select(n => (n, archive.Has(n) ? Large.Contains(Path.GetExtension(n)) ? State.Left : State.In : State.Closed)).ToArray();
            int all = files.Count(f => f.Item2 == State.In), done = 0; // counted on several threads
            Write(file, Content.IndexOf(client), files, name =>
            {
                if (Interlocked.Increment(ref done) is var now && now % 5000 == 0) Console.WriteLine($"  {now} of {all} files, {clock.Elapsed.TotalSeconds:0} seconds");
                return archive.Read(name);
            }, File.ReadAllBytes(Path.Combine(client, Program)));
            Console.WriteLine($"Ready: {file} ({new FileInfo(file).Length / 1e9:0.0} GB, {clock.Elapsed.TotalSeconds:0} seconds)");
            Console.WriteLine("It contains data of your game. Copy it only to your own server and never publish it.");
            return 0;
        }
        catch (Exception e) when ((e as AggregateException)?.InnerException is var inner && (inner ?? e) is InvalidDataException or IOException or UnauthorizedAccessException) { Console.Error.WriteLine("The game pack could not be made: " + (inner ?? e).Message); return 1; }
    }

    /// <param name="read">Is called on several threads at once.</param>
    public static void Write(string file, string index, IEnumerable<(string Name, State State)> files, Func<string, byte[]> read, byte[] program)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        var part = file + ".part";
        try
        {
            using (var zip = new ZipArchive(File.Create(part), ZipArchiveMode.Create))
            {
                var names = new StringBuilder();
                var known = new HashSet<string>();
                void Put(string entry, byte[] all) { using var s = zip.CreateEntry(entry, CompressionLevel.NoCompression).Open(); s.Write(all); }
                void Name(State state, string hash, string name) => names.Append((char)state).Append('\t').Append(hash).Append('\t').Append(name).Append('\n');
                var cores = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }; // the PC stays usable
                // Some at a time are read and packed side by side, then written in their order.
                foreach (var some in files.Append((Name: Program, State: State.In)).Chunk(512))
                {
                    var ready = new (string Hash, byte[]? Packed)[some.Length];
                    Parallel.For(0, some.Length, cores, i =>
                    {
                        if (some[i].State != State.In) { ready[i] = ("", null); return; }
                        var all = some[i].Name == Program ? program : read(some[i].Name);
                        var hash = Convert.ToHexString(SHA1.HashData(all));
                        bool fresh;
                        lock (known) fresh = known.Add(hash); // the game has many files twice
                        ready[i] = (hash, fresh ? Pack(all) : null);
                    });
                    for (int i = 0; i < some.Length; i++)
                    {
                        if (ready[i].Packed is { } packed) Put("files/" + ready[i].Hash, packed);
                        Name(some[i].State, ready[i].Hash, some[i].Name);
                    }
                }
                Put("names.txt", Encoding.UTF8.GetBytes(names.ToString()));
                Put("about.txt", Encoding.UTF8.GetBytes($"{Form}\n{index}\n"));
            }
            File.Move(part, file, true);
        }
        finally { if (File.Exists(part)) File.Delete(part); }
    }
}
