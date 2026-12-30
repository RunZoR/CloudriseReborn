using System.Buffers.Binary;
using System.Text;

namespace CloudriseReborn;

/// <summary>Reads files from the client's data archive, or from a <see cref="GamePack"/> made of it. It never writes there.</summary>
sealed class ClientArchive : IDisposable
{
    readonly Dictionary<string, string> _files = new(StringComparer.OrdinalIgnoreCase); // path to sha1
    readonly Dictionary<string, (string File, uint At, uint Size)> _where = [];

    readonly GamePack? _pack;
    readonly string _program = "";

    /// <param name="client">The folder of the game, or the file of a pack.</param>
    public ClientArchive(string client)
    {
        if (File.Exists(client)) { _pack = new(client); return; }
        _program = Path.Combine(client, "bin64", "gujianol.exe");
        var data = Path.Combine(client, "data");
        foreach (var l in Encoding.UTF8.GetString(Unpack(File.ReadAllBytes(Path.Combine(data, "_index")))).Split('\n'))
            if (l.TrimEnd('\r').Split('\t') is [var sha, var name]) _files[name] = sha.ToUpperInvariant();
        foreach (var f in Directory.GetFiles(data, "data*"))
        {
            // Head of each dataNNN: 12 bytes of its own, then per file: sha1, u32 offset, u32 packed size, u32 flags
            using var s = File.OpenRead(f);
            var head = new byte[Math.Min(s.Length, 1 << 20)];
            s.ReadExactly(head);
            for (int i = 12; i + 32 <= head.Length; i += 32)
            {
                uint at = BitConverter.ToUInt32(head, i + 20), size = BitConverter.ToUInt32(head, i + 24);
                if (at == 0 || size == 0 || at + (long)size > s.Length) break;
                if (head[i + 31] == 0xFF) continue; // encrypted by the maker, we leave those alone
                _where.TryAdd(Convert.ToHexString(head, i, 20), (f, at, size));
            }
        }
    }

    /// <summary>The maps the client has an environment for: the folders in asset/maps.</summary>
    public HashSet<string> Maps()
    {
        const string At = "asset/maps/";
        return new(Files.Where(n => n.StartsWith(At) && n.IndexOf('/', At.Length) > 0).Select(n => n[At.Length..n.IndexOf('/', At.Length)]), StringComparer.OrdinalIgnoreCase);
    }

    public IEnumerable<string> Files => _pack?.Files ?? _files.Keys;

    /// <summary>What was missing or damaged in the pack so far, null if nothing was and always with the game itself.</summary>
    public string? Fault => _pack?.Fault();

    /// <summary>The program of the game, which has the programs of the skills inside. Null if it is not there.</summary>
    public byte[]? GameProgram() => _pack is not null ? _pack.GameProgram() : File.Exists(_program) ? File.ReadAllBytes(_program) : null;

    public void Dispose() => _pack?.Dispose();

    /// <summary>False for files that are only listed, and for encrypted ones.</summary>
    public bool Has(string name) => _pack?.Has(name) ?? _files.TryGetValue(name, out var sha) && _where.ContainsKey(sha);

    public byte[] Read(string name)
    {
        if (_pack is not null) return _pack.Read(name);
        if (!_files.TryGetValue(name, out var sha)) throw new InvalidDataException($"{name} is not in the index of the client");
        if (!_where.TryGetValue(sha, out var w)) throw new InvalidDataException($"{name} is missing in the data archive of the client");
        using var s = File.OpenRead(w.File);
        var packed = new byte[w.Size];
        s.Position = w.At;
        s.ReadExactly(packed);
        return Unpack(packed);
    }

    /// <summary>
    /// Oodle: u32 raw size, from 0x20 one u32 per block with its packed size, then per block: u32 raw size, data.
    /// LZMA: u32 size without the first 32 bytes, at 0x20 u32 raw size, at 0x38 u32 block size, from 0x40 one u32 per block with its packed size, then the data.
    /// </summary>
    static byte[] Unpack(byte[] d)
    {
        int U32(int at) => BitConverter.ToInt32(d, at);
        byte[] r;
        int at = 0;
        if (U32(0) == d.Length - 32)
        {
            r = new byte[U32(0x20)];
            int block = U32(0x38), count = (r.Length + block - 1) / block, from = 0x40 + 4 * count;
            for (int i = 0; i < count; i++)
            {
                Lzma.Decompress(d.AsSpan(from, U32(0x40 + 4 * i)), r.AsSpan(at, Math.Min(block, r.Length - at)));
                at += block;
                from += U32(0x40 + 4 * i);
            }
            return r;
        }
        const int Block = 0x80000;
        r = new byte[U32(0)];
        int blocks = (r.Length + Block - 1) / Block, o = 0x20 + 4 * blocks;
        for (int i = 0; i < blocks; i++)
        {
            int size = U32(0x20 + 4 * i), want = U32(o);
            Oodle.Decompress(d.AsSpan(o + 4, size - 4), r.AsSpan(at, want));
            at += want;
            o += size;
        }
        return r;
    }
}

/// <summary>
/// The client's table file: one big pickle. Tables are shared by number, so the file is skimmed once for
/// the position of every table, then only the wanted ones are read.
/// </summary>
sealed class ClientTables
{
    readonly byte[] _d;
    readonly List<int> _tables = new(4_000_000);
    readonly int _root;
    readonly Dictionary<(int, int), object?> _shared = []; // many tables point to the same rows

    public ClientTables(byte[] d)
    {
        _d = d;
        _root = (d[0] & 0x80) != 0 ? 4 : 1;
        int p = _root;
        Skim(ref p);
    }

    /// <summary>Looks through the file as it is, for what may stand anywhere in it.</summary>
    public void Find(Action<ReadOnlySpan<byte>> look) => look(_d);

    /// <summary>The named top level tables. A table nested deeper than its depth is left out.</summary>
    public Dictionary<string, Dictionary<object, object?>> Load(Dictionary<string, int> depths, params string[] optional)
    {
        var r = new Dictionary<string, Dictionary<object, object?>>();
        int p = _root + 5;
        while (_d[p] != 0)
        {
            var key = Value(ref p, 1) as string;
            if (key is not null && depths.TryGetValue(key, out int depth)) r[key] = (Dictionary<object, object?>)Value(ref p, depth)!;
            else Value(ref p, 0);
        }
        foreach (var k in depths.Keys) if (!r.ContainsKey(k) && !optional.Contains(k)) throw new InvalidDataException($"Table {k} is missing in the client");
        return r;
    }

    /// <summary>The rows of some top level tables by their number. Each row is read only when it is asked for, with everything in it. A table that is not there has none.</summary>
    public Dictionary<string, (IReadOnlyCollection<long> Keys, Func<long, Dictionary<object, object?>?> Row)> Rows(params string[] tables)
    {
        const int Whole = 9;
        var found = tables.ToDictionary(t => t, _ => ((IReadOnlyCollection<long>)[], (Func<long, Dictionary<object, object?>?>)(_ => null)));
        int p = _root + 5;
        while (_d[p] != 0)
        {
            var name = Value(ref p, 1) as string;
            int value = p;
            Skip(ref p);
            if (name is null || !found.ContainsKey(name)) continue;
            int at = At(value);
            if (at < 0) continue;
            var where = new Dictionary<long, int>();
            int n = I32(at + 1);
            at += 5;
            for (long i = 1; i <= n; i++) { where[i] = at; Skip(ref at); }
            while (_d[at] != 0)
            {
                var key = Value(ref at, 1);
                if (key is long k) where[k] = at;
                Skip(ref at);
            }
            found[name] = (where.Keys, id => where.TryGetValue(id, out int from) ? Value(ref from, Whole) as Dictionary<object, object?> : null);
        }
        return found;
    }

    /// <summary>The names of all top level tables and how many rows each has.</summary>
    public SortedDictionary<string, int> Sizes()
    {
        var r = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int p = _root + 5;
        while (_d[p] != 0)
        {
            var name = Value(ref p, 1)?.ToString();
            int value = p;
            Skip(ref p);
            int at = At(value);
            if (name is null || at < 0) continue;
            int n = I32(at + 1);
            at += 5;
            for (int i = 0; i < n; i++) Skip(ref at);
            for (; _d[at] != 0; n++) { Skip(ref at); Skip(ref at); }
            r[name] = n;
        }
        return r;
    }

    /// <summary>Where a value that is a table begins. -1 for every other value.</summary>
    int At(int value) => _d[value] switch { 14 => _tables[_d[value + 1]], 15 => _tables[U16(value + 1)], 16 => _tables[I32(value + 1)], 11 => value, _ => -1 };

    /// <summary>Goes past a value without reading it. False at the end of a table.</summary>
    bool Skip(ref int p)
    {
        byte t = _d[p++];
        switch (t)
        {
            case 0: return false;
            case 1: case 2: case 12: return true;
            case 3: case 14: p += 1; return true;
            case 4: case 15: p += 2; return true;
            case 5: case 16: p += 4; return true;
            case 6: case 7: p += 8; return true;
            case 8: p += 1 + _d[p]; return true;
            case 9: p += 2 + U16(p); return true;
            case 10: p += 4 + I32(p); return true;
            case 11:
                int n = I32(p);
                p += 4;
                while (n-- > 0) Skip(ref p);
                while (Skip(ref p)) Skip(ref p);
                return true;
            case 13: Skip(ref p); Skip(ref p); return true;
            default: throw new InvalidDataException($"Unknown tag {t} in the tables");
        }
    }

    int U16(int p) => BinaryPrimitives.ReadUInt16LittleEndian(_d.AsSpan(p));
    int I32(int p) => BinaryPrimitives.ReadInt32LittleEndian(_d.AsSpan(p));

    bool Skim(ref int p)
    {
        byte t = _d[p++];
        switch (t)
        {
            case 0: return false;
            case 1: case 2: case 12: return true;
            case 3: case 14: p += 1; return true;
            case 4: case 15: p += 2; return true;
            case 5: case 16: p += 4; return true;
            case 6: case 7: p += 8; return true;
            case 8: p += 1 + _d[p]; return true;
            case 9: p += 2 + U16(p); return true;
            case 10: p += 4 + I32(p); return true;
            case 11:
                _tables.Add(p - 1);
                int n = I32(p);
                p += 4;
                while (n-- > 0) Skim(ref p);
                while (Skim(ref p)) Skim(ref p);
                return true;
            case 13: Skim(ref p); Skim(ref p); return true;
            default: throw new InvalidDataException($"Unknown tag {t} in the tables");
        }
    }

    object? Shared(int number, int depth)
    {
        if (depth <= 0) return null;
        if (_shared.TryGetValue((number, depth), out var known)) return known;
        int p = _tables[number];
        return _shared[(number, depth)] = Value(ref p, depth);
    }

    string Text(ref int p, int start, int length)
    {
        p = start + length;
        return Encoding.UTF8.GetString(_d, start, length);
    }

    object? Value(ref int p, int depth)
    {
        byte t = _d[p++];
        int at = p;
        switch (t)
        {
            case 0: case 12: return null;
            case 1: return true;
            case 2: return false;
            case 3: p += 1; return (long)(sbyte)_d[at];
            case 4: p += 2; return (long)BinaryPrimitives.ReadInt16LittleEndian(_d.AsSpan(at));
            case 5: p += 4; return (long)I32(at);
            case 6: p += 8; return BinaryPrimitives.ReadInt64LittleEndian(_d.AsSpan(at));
            case 7: p += 8; return BinaryPrimitives.ReadDoubleLittleEndian(_d.AsSpan(at));
            case 8: return Text(ref p, at + 1, _d[at]);
            case 9: return Text(ref p, at + 2, U16(at));
            case 10: return Text(ref p, at + 4, I32(at));
            case 13: Value(ref p, 1); return Value(ref p, 2); // class name "LString", then its code
            case 14: p += 1; return Shared(_d[at], depth - 1);
            case 15: p += 2; return Shared(U16(at), depth - 1);
            case 16: p += 4; return Shared(I32(at), depth - 1);
            case 11:
            {
                var r = depth > 0 ? new Dictionary<object, object?>() : null;
                int n = I32(p);
                p += 4;
                for (long i = 1; i <= n; i++) { var v = Value(ref p, depth - 1); if (v is not null) r?.Add(i, v); }
                while (_d[p] != 0)
                {
                    var k = Value(ref p, 2);
                    var v = Value(ref p, depth - 1);
                    if (k is not null && r is not null) r[k] = v;
                }
                p++;
                return r;
            }
            default: throw new InvalidDataException($"Unknown tag {t} in the tables");
        }
    }
}
