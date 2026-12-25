using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace CloudriseReborn;

/// <summary>Lua table: array part plus key/value part, order preserved.</summary>
sealed class LuaTable
{
    public readonly List<object?> Array = new();
    public readonly List<KeyValuePair<object, object?>> Hash = new();

    public LuaTable() { }
    public LuaTable(params object?[] items) => Array.AddRange(items);

    public LuaTable Set(object key, object? value)
    {
        Hash.Add(new(key, value));
        return this;
    }

    public object? this[object key] => Hash.FirstOrDefault(kv => kv.Key.Equals(key)).Value;
}

/// <summary>A text in the client's own notation, such as L("…"). The client shows it in its language.</summary>
sealed record LText(string Code);

/// <summary>
/// The client's "pickle" format. One byte with the value count (top bit set: three more bytes with
/// the number of shared tables), then the tagged values. A leading 0xFF marks an LZ4-packed message.
/// </summary>
static class Pickle
{
    static readonly UTF8Encoding Utf8 = new(false, false);
    const int MostPacked = 0x1000000; // a table may contain another one many times, so a small message can become huge

    public static byte[] Pack(params object?[] values) => PackUpTo(MostPacked, values);

    /// <summary>Stops as soon as it gets longer than this.</summary>
    public static byte[] PackUpTo(int most, params object?[] values)
    {
        if (values.Length > 0x7E) throw new ArgumentException("too many values");
        var ms = new MemoryStream();
        ms.WriteByte((byte)values.Length);
        foreach (var v in values) Write(ms, v, 0, most);
        return ms.Length <= most ? ms.ToArray() : throw new InvalidDataException("too much data");
    }

    static void Write(Stream s, object? v, int depth, int most)
    {
        if (depth > 0x20) throw new InvalidDataException("table too deep"); // same limit as the client
        if (s.Length > most) throw new InvalidDataException("too much data");
        Span<byte> b = stackalloc byte[9];
        switch (v)
        {
            case null: s.WriteByte(0); break;
            case true: s.WriteByte(1); break;
            case false: s.WriteByte(2); break;
            case int or long or uint or short or ushort or byte:
                long n = Convert.ToInt64(v, CultureInfo.InvariantCulture);
                if (n is >= -127 and <= 127) { s.WriteByte(3); s.WriteByte((byte)n); }
                else if (n is >= -32767 and <= 32767) { b[0] = 4; BinaryPrimitives.WriteInt16LittleEndian(b[1..], (short)n); s.Write(b[..3]); }
                else if (n is >= -int.MaxValue and <= int.MaxValue) { b[0] = 5; BinaryPrimitives.WriteInt32LittleEndian(b[1..], (int)n); s.Write(b[..5]); }
                else { b[0] = 6; BinaryPrimitives.WriteInt64LittleEndian(b[1..], n); s.Write(b); }
                break;
            case double d: b[0] = 7; BinaryPrimitives.WriteDoubleLittleEndian(b[1..], d); s.Write(b); break;
            case string str: WriteBytes(s, Utf8.GetBytes(str)); break;
            case byte[] raw: WriteBytes(s, raw); break;
            case LText l: s.WriteByte(13); WriteBytes(s, "LString"u8.ToArray()); WriteBytes(s, Utf8.GetBytes(l.Code)); break;
            case LuaTable t:
                b[0] = 11; BinaryPrimitives.WriteInt32LittleEndian(b[1..], t.Array.Count); s.Write(b[..5]);
                foreach (var item in t.Array) Write(s, item, depth + 1, most);
                foreach (var (k, val) in t.Hash)
                {
                    if (val is null) continue;
                    Write(s, k, depth + 1, most);
                    Write(s, val, depth + 1, most);
                }
                s.WriteByte(0);
                break;
            default: throw new NotSupportedException(v.GetType().Name);
        }
    }

    static void WriteBytes(Stream s, byte[] raw)
    {
        Span<byte> b = stackalloc byte[5];
        if (raw.Length <= 0xFF) { b[0] = 8; b[1] = (byte)raw.Length; s.Write(b[..2]); }
        else if (raw.Length <= 0xFFFF) { b[0] = 9; BinaryPrimitives.WriteUInt16LittleEndian(b[1..], (ushort)raw.Length); s.Write(b[..3]); }
        else { b[0] = 10; BinaryPrimitives.WriteInt32LittleEndian(b[1..], raw.Length); s.Write(b); }
        s.Write(raw);
    }

    public static object?[] Unpack(byte[] data)
    {
        if (data.Length == 0) return [];
        if (data[0] == 0xFF && data.Length < 4) throw new InvalidDataException("pickle: message too short");
        if (data[0] == 0xFF) data = Lz4Block(data.AsSpan(4), (data[1] << 16) | (data[2] << 8) | data[3]);
        var r = new Reader(data);
        int count = r.Byte();
        if ((count & 0x80) != 0) { count &= 0x7F; r.Take(3); } // number of shared tables, only a size hint
        var values = new object?[count];
        for (int i = 0; i < count; i++) values[i] = r.Value(0);
        if (!r.AtEnd) throw new InvalidDataException("pickle: trailing bytes");
        return values;
    }

    sealed class Reader(byte[] d)
    {
        int _p;
        readonly List<LuaTable> _tables = new();
        public bool AtEnd => _p == d.Length;
        public byte Byte() => Take(1)[0];

        public ReadOnlySpan<byte> Take(int n)
        {
            if (n < 0 || n > d.Length - _p) throw new InvalidDataException("pickle: message too short");
            var s = d.AsSpan(_p, n);
            _p += n;
            return s;
        }

        public object? Value(int depth)
        {
            if (depth > 0x20) throw new InvalidDataException("pickle: too deep"); // objects nest as well as tables
            byte tag = Byte();
            switch (tag)
            {
                case 0: case 12: return null; // 12 is the null pointer ks.NULL
                case 1: return true;
                case 2: return false;
                case 3: return (long)(sbyte)Byte();
                case 4: return (long)BinaryPrimitives.ReadInt16LittleEndian(Take(2));
                case 5: return (long)BinaryPrimitives.ReadInt32LittleEndian(Take(4));
                case 6: return BinaryPrimitives.ReadInt64LittleEndian(Take(8));
                case 7: return BinaryPrimitives.ReadDoubleLittleEndian(Take(8));
                case 8: return Str(Byte());
                case 9: return Str(BinaryPrimitives.ReadUInt16LittleEndian(Take(2)));
                case 10: return Str(BinaryPrimitives.ReadInt32LittleEndian(Take(4)));
                case 11:
                    if (depth >= 0x20) throw new InvalidDataException("pickle: table too deep");
                    int n = BinaryPrimitives.ReadInt32LittleEndian(Take(4));
                    if (n < 0 || n > d.Length - _p) throw new InvalidDataException("pickle: bad table size");
                    var t = new LuaTable();
                    _tables.Add(t);
                    for (int i = 0; i < n; i++) t.Array.Add(Value(depth + 1));
                    while (Value(depth + 1) is { } key) t.Set(key, Value(depth + 1));
                    return t;
                case 13: return Value(depth + 1) is "LString" && Value(depth + 1) is string code ? new LText(code) : throw new InvalidDataException("pickle: unknown object");
                case 14: return Ref(Byte());
                case 15: return Ref(BinaryPrimitives.ReadUInt16LittleEndian(Take(2)));
                case 16: return Ref(BinaryPrimitives.ReadInt32LittleEndian(Take(4)));
                default: throw new InvalidDataException($"pickle: unsupported tag {tag}");
            }
        }

        object Str(int n)
        {
            var raw = Take(n).ToArray();
            try { return new UTF8Encoding(false, true).GetString(raw); }
            catch (DecoderFallbackException) { return raw; }
        }

        LuaTable Ref(int i) => i >= 0 && i < _tables.Count ? _tables[i] : throw new InvalidDataException("pickle: bad table reference");
    }

    /// <summary>LZ4 block decoder with bounds checks.</summary>
    static byte[] Lz4Block(ReadOnlySpan<byte> s, int rawLen)
    {
        if (rawLen > 0x100000) throw new InvalidDataException("lz4: too large");
        var o = new byte[rawLen];
        int i = 0, p = 0;
        try
        {
            while (i < s.Length)
            {
                int token = s[i++], lit = token >> 4, b;
                if (lit == 15) do { b = s[i++]; lit += b; } while (b == 255);
                s.Slice(i, lit).CopyTo(o.AsSpan(p));
                i += lit; p += lit;
                if (i >= s.Length) break;
                int off = s[i] | (s[i + 1] << 8), len = (token & 15) + 4;
                i += 2;
                if (len == 19) do { b = s[i++]; len += b; } while (b == 255);
                if (off == 0) throw new InvalidDataException("lz4: bad offset");
                for (int k = 0; k < len; k++, p++) o[p] = o[p - off];
            }
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException) { throw new InvalidDataException("lz4: damaged data"); }
        return p == rawLen ? o : throw new InvalidDataException("lz4: wrong length");
    }

    const int MostShown = 4000;

    /// <summary>For the log: one line, and never more than that, however often the tables contain each other.</summary>
    public static string Dump(object? v)
    {
        var s = new StringBuilder();
        Dump(s, v, 0);
        return s.Length > MostShown ? s.ToString(0, MostShown) + "…" : s.ToString();
    }

    static void Dump(StringBuilder s, object? v, int depth)
    {
        if (s.Length > MostShown) return;
        switch (v)
        {
            case null: s.Append("nil"); break;
            case LText l: Dump(s, l.Code, depth); break;
            case byte[] b: s.Append($"<{b.Length} bytes {Convert.ToHexString(b.AsSpan(0, Math.Min(32, b.Length)))}>"); break;
            case string text:
                s.Append('"');
                foreach (char ch in text.AsSpan(0, Math.Min(200, text.Length))) if (char.IsControl(ch) || ch is '\u2028' or '\u2029') s.Append($"\\{(int)ch:x2}"); else s.Append(ch);
                s.Append(text.Length > 200 ? "…\"" : "\"");
                break;
            case LuaTable when depth > 4: s.Append("{…}"); break;
            case LuaTable t:
                s.Append('{');
                bool first = true;
                void Next() { if (!first) s.Append(", "); first = false; }
                foreach (var x in t.Array) { if (s.Length > MostShown) return; Next(); Dump(s, x, depth + 1); }
                foreach (var (k, x) in t.Hash) { if (s.Length > MostShown) return; Next(); s.Append('['); Dump(s, k, depth + 1); s.Append("]="); Dump(s, x, depth + 1); }
                s.Append('}');
                break;
            default: s.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); break;
        }
    }
}
