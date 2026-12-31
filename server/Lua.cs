using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace CloudriseReborn;

/// <summary>
/// A small machine for compiled Lua 5.3 programs in the form the client has them. Values are null, bool, long, double, string, <see cref="Table"/>,
/// <see cref="Function"/>, <see cref="Native"/> or an object of the server (<see cref="IThing"/>). A program has no way out of it: it only reaches what it is given.
/// </summary>
static partial class Lua
{
    public delegate object?[] Native(object?[] a);
    /// <summary>A program cannot go on at the moment and will be asked again. Nothing is wrong with it.</summary>
    public sealed class Pause : Exception;
    public sealed class Error(string text) : Exception(text)
    {
        public string? Place; // file and line of the program
        public override string ToString() => Place is null ? Message : $"{Message}, {Place}";
    }

    /// <summary>An object of the server. Method is what `it:name()` calls, it gets the object as its first value and is never null.</summary>
    public interface IThing
    {
        object? this[object key] { get; set; }
        Native Method(string name);
        object?[] Call(object?[] a);
    }

    public static readonly object?[] None = [];

    /// <summary>A table keeps the order in which its keys came, so a run can be repeated.</summary>
    public sealed class Table
    {
        readonly List<object?> _list = []; // 1 to n without a gap
        readonly Dictionary<object, int> _at = [];
        readonly List<(object Key, object? Value)> _rest = [];
        int _empty;
        public Table? Meta;

        public int Length => _list.Count;

        static object? Plain(object? key) => key switch { double d when d == Math.Floor(d) && Math.Abs(d) < 9e15 => (long)d, int i => (long)i, _ => key };

        public object? this[object? key]
        {
            get => Plain(key) switch
            {
                null => null,
                long n when n >= 1 && n <= _list.Count => _list[(int)n - 1],
                { } k => _at.TryGetValue(k, out int at) ? _rest[at].Value : null,
            };
            set
            {
                if (value is int whole) value = (long)whole;
                switch (Plain(key))
                {
                    case null: throw new Error("index is nil");
                    case long n when n >= 1 && n <= _list.Count:
                        if (value is not null || n < _list.Count) { if (value is null) Split((int)n); else _list[(int)n - 1] = value; }
                        else { _list.RemoveAt((int)n - 1); while (_list.Count > 0 && _list[^1] is null) _list.RemoveAt(_list.Count - 1); }
                        break;
                    case long n when n == _list.Count + 1 && value is not null:
                        Forget(n);
                        _list.Add(value);
                        while (_at.TryGetValue((long)_list.Count + 1, out int next) && _rest[next].Value is { } more) { Forget((long)_list.Count + 1); _list.Add(more); }
                        break;
                    case { } k:
                        if (_at.TryGetValue(k, out int at))
                        {
                            if (_rest[at].Value is null != value is null) _empty += value is null ? 1 : -1;
                            _rest[at] = (k, value);
                        }
                        else if (value is not null)
                        {
                            if (_empty > 16 && _empty > _rest.Count / 2) Tidy();
                            _at[k] = _rest.Count;
                            _rest.Add((k, value));
                        }
                        break;
                }
            }
        }

        // A hole in the list: what is behind it goes on under its number.
        void Split(int n)
        {
            var behind = _list.GetRange(n, _list.Count - n);
            _list.RemoveRange(n - 1, _list.Count - n + 1);
            for (int i = 0; i < behind.Count; i++) if (behind[i] is { } v) this[(long)(n + 1 + i)] = v;
        }

        void Forget(object k) { if (_at.TryGetValue(k, out int at) && _rest[at].Value is not null) { _rest[at] = (k, null); _empty++; } }

        void Tidy()
        {
            var left = _rest.Where(r => r.Value is not null).ToArray();
            (_empty, _) = (0, 0);
            _rest.Clear();
            _at.Clear();
            foreach (var r in left) { _at[r.Key] = _rest.Count; _rest.Add(r); }
        }

        public Table With(object key, object? value) { this[key] = value; return this; }
        public static Table Of(params object?[] items) { var t = new Table(); foreach (var v in items) t.Add(v); return t; }
        public void Add(object? value) => this[(long)_list.Count + 1] = value;

        public void Insert(int at, object? value) { if (value is null || at < 1 || at > _list.Count + 1) throw new Error("wrong place to insert"); _list.Insert(at - 1, value); }
        public object? Remove(int at)
        {
            if (at < 1 || at > _list.Count) return null;
            var v = _list[at - 1];
            _list.RemoveAt(at - 1);
            return v;
        }
        public void Sort(Comparison<object?> how)
        {
            // Insertion into a new list: it is stable, and an order that contradicts itself cannot break it.
            var sorted = new List<object?>(_list.Count);
            foreach (var v in _list)
            {
                int at = sorted.Count;
                while (at > 0 && how(v, sorted[at - 1]) < 0) at--;
                sorted.Insert(at, v);
            }
            _list.Clear();
            _list.AddRange(sorted);
        }

        /// <summary>The pair behind this key, the first one for null. Null at the end.</summary>
        public (object Key, object? Value)? Next(object? key)
        {
            int from = 0;
            switch (Plain(key))
            {
                case null: break;
                case long n when n >= 1 && n <= _list.Count: from = (int)n; break;
                case { } k when _at.TryGetValue(k, out int at): from = _list.Count + at + 1; break;
                default: from = _list.Count; break; // it has moved from the list or into it
            }
            for (int i = from; i < _list.Count; i++) if (_list[i] is { } v) return ((long)i + 1, v);
            for (int i = Math.Max(0, from - _list.Count); i < _rest.Count; i++) if (_rest[i].Value is { } v) return (_rest[i].Key, v);
            return null;
        }

        public IEnumerable<(object Key, object Value)> Pairs()
        {
            for (int i = 0; i < _list.Count; i++) if (_list[i] is { } v) yield return ((long)i + 1, v);
            for (int i = 0; i < _rest.Count; i++) if (_rest[i].Value is { } v) yield return (_rest[i].Key, v);
        }

        public Table Copy(bool deep = false)
        {
            var t = new Table { Meta = Meta };
            foreach (var (k, v) in Pairs()) t[k] = deep && v is Table inner ? inner.Copy(true) : v;
            return t;
        }
    }

    // ---- Loading ----

    /// <summary>A compiled function.</summary>
    public sealed class Proto
    {
        public string Source = "";
        public int Line, Params, Stack;
        public bool More; // it takes any number of values
        public uint[] Code = [];
        public object?[] K = [];
        public (bool InStack, int Index)[] Ups = [];
        public Proto[] Protos = [];
        public int[] Lines = [];
        public Proto? Within; // the function it is written in
        internal bool[]? OnBothSides; // which of its steps a client takes as well, see Lua.Sides.cs
    }

    /// <summary>A variable that functions share. It lives in the registers of its function as long as that runs.</summary>
    sealed class Up(object?[] r, int i)
    {
        public object?[] R = r;
        public int I = i;
        public void Close() => (R, I) = ([R[I]], 0);
    }

    public sealed class Function
    {
        internal readonly Proto P;
        readonly Up[] _ups;
        Function(Proto p, Up[] ups) => (P, _ups) = (p, ups);
        internal static Function Make(Proto p, object ups) => new(p, (Up[])ups);
        internal object? Get(int i) => _ups[i].R[_ups[i].I];
        internal void Set(int i, object? v) => _ups[i].R[_ups[i].I] = v;
        internal object Shared(int i) => _ups[i];
        /// <summary>The whole program of a file. Everything it sets or asks for by name is in world.</summary>
        public static Function Whole(Proto p, Table world) => new(p, [.. Enumerable.Range(0, Math.Max(1, p.Ups.Length)).Select(i => new Up([i == 0 ? world : null], 0))]);
        public override string ToString() => $"{P.Source}:{P.Line}";
    }

    const int Head = 33, Deepest = 60;

    /// <summary>Reads a compiled file. It is checked while reading, so a broken one is refused here.</summary>
    public static Proto Load(ReadOnlySpan<byte> d)
    {
        if (d.Length < Head + 10 || d[0] != 0x1B || d[1] != 'L' || d[2] != 'u' || d[3] != 'a') throw new InvalidDataException("not a compiled Lua file");
        int at = Head;
        return Read(d, ref at, "", 0);
    }

    static Proto Read(ReadOnlySpan<byte> d, ref int at, string source, int depth)
    {
        if (depth > Deepest) throw new InvalidDataException("functions too deep");
        var p = new Proto { Source = Text(d, ref at) ?? source };
        p.Line = Int(d, ref at);
        Int(d, ref at);
        p.Params = d[at++];
        p.More = d[at++] != 0;
        p.Stack = d[at++];
        p.Code = new uint[Count(d, ref at, 4)];
        for (int i = 0; i < p.Code.Length; i++, at += 4) p.Code[i] = BinaryPrimitives.ReadUInt32LittleEndian(d[at..]);
        p.K = new object?[Count(d, ref at, 1)];
        for (int i = 0; i < p.K.Length; i++)
            switch (d[at++])
            {
                case 0: break;
                case 1: p.K[i] = d[at++] != 0; break;
                case 3: p.K[i] = BinaryPrimitives.ReadDoubleLittleEndian(d[at..]); at += 8; break;
                case 0x13: p.K[i] = BinaryPrimitives.ReadInt64LittleEndian(d[at..]); at += 8; break;
                case 4 or 0x14: p.K[i] = Text(d, ref at) ?? ""; break;
                case var other: throw new InvalidDataException($"unknown constant {other}");
            }
        p.Ups = new (bool, int)[Count(d, ref at, 2)];
        for (int i = 0; i < p.Ups.Length; i++, at += 2) p.Ups[i] = (d[at] != 0, d[at + 1]);
        p.Protos = new Proto[Count(d, ref at, 1)];
        for (int i = 0; i < p.Protos.Length; i++) (p.Protos[i] = Read(d, ref at, p.Source, depth + 1)).Within = p;
        p.Lines = new int[Count(d, ref at, 4)];
        for (int i = 0; i < p.Lines.Length; i++) p.Lines[i] = Int(d, ref at);
        for (int n = Count(d, ref at, 9); n > 0; n--) { Text(d, ref at); at += 8; }
        for (int n = Count(d, ref at, 1); n > 0; n--) Text(d, ref at);
        return p;
    }

    static int Int(ReadOnlySpan<byte> d, ref int at) { at += 4; return BinaryPrimitives.ReadInt32LittleEndian(d[(at - 4)..]); }

    static int Count(ReadOnlySpan<byte> d, ref int at, int each)
    {
        int n = Int(d, ref at);
        return n >= 0 && (long)n * each <= d.Length - at ? n : throw new InvalidDataException("the file is broken");
    }

    static string? Text(ReadOnlySpan<byte> d, ref int at)
    {
        long n = d[at++];
        if (n == 0) return null;
        if (n == 255) { n = BinaryPrimitives.ReadInt64LittleEndian(d[at..]); at += 8; }
        if (n < 1 || n - 1 > d.Length - at) throw new InvalidDataException("the file is broken");
        var s = Encoding.UTF8.GetString(d.Slice(at, (int)n - 1));
        at += (int)n - 1;
        return s;
    }

    // ---- Running ----

    /// <summary>How many steps the programs may still take until the server gets the word again. Set before each call from outside.</summary>
    [ThreadStatic] public static long Left;
    [ThreadStatic] static int _depth;
    /// <summary>Told the name when a program calls something that is not there. The call then gives nothing.</summary>
    [ThreadStatic] public static Action<string>? Missing;

    public static object?[] Call(object? f, params object?[] a)
    {
        switch (f)
        {
            case Native n: return n(a);
            case Function fn:
                if (++_depth > Deepest * 2) { _depth--; throw new Error("too deep"); }
                try { return Run(fn, a); } finally { _depth--; }
            case Table { Meta: { } meta } t when meta["__call"] is { } c: return Call(c, [t, .. a]);
            case IThing thing: return thing.Call(a);
            default: throw new Error($"attempt to call a {TypeOf(f)} value");
        }
    }

    public static object? First(object?[] r) => r.Length > 0 ? r[0] : null;
    public static bool True(object? v) => v is not (null or false);
    public static string TypeOf(object? v) => v switch { null => "nil", bool => "boolean", long or double or int => "number", string => "string", Table => "table", Function or Native => "function", _ => "userdata" };

    public static object? Index(object? o, object? key)
    {
        for (int i = 0; i < 20; i++)
            switch (o)
            {
                case Table t:
                    if (t[key] is { } v) return v;
                    if (t.Meta?["__index"] is not { } next) return null;
                    if (next is Function or Native) return First(Call(next, t, key));
                    o = next;
                    break;
                case IThing thing: return key is null ? null : thing[key is double d && d == Math.Floor(d) ? (long)d : key];
                case string: return key is string name ? StringLibrary[name] : null;
                default: throw new Error($"attempt to index a {TypeOf(o)} value (field '{Show(key)}')");
            }
        throw new Error("too many tables behind each other");
    }

    public static void SetIndex(object? o, object? key, object? value)
    {
        switch (o)
        {
            case Table t:
                if (t.Meta?["__newindex"] is { } how && t[key] is null)
                {
                    if (how is Function or Native) Call(how, t, key, value); else SetIndex(how, key, value);
                    return;
                }
                t[key] = value;
                break;
            case IThing thing when key is not null: thing[key] = value; break;
            default: throw new Error($"attempt to index a {TypeOf(o)} value (field '{Show(key)}')");
        }
    }

    static object?[] Run(Function f, object?[] a)
    {
        var p = f.P;
        var r = new object?[p.Stack + 4];
        Array.Copy(a, r, Math.Min(a.Length, p.Params));
        object?[] more = p.More && a.Length > p.Params ? a[p.Params..] : None;
        List<Up>? open = null;
        var code = p.Code;
        var k = p.K;
        int pc = 0, top = 0;

        void Room(int n)
        {
            if (n <= r.Length) return;
            var old = r;
            Array.Resize(ref r, n + 8);
            if (open is not null) foreach (var u in open) if (u.R == old) u.R = r;
        }
        object? RK(int x) => (x & 256) != 0 ? k[x & 255] : r[x];

        try
        {
            while (true)
            {
                if (--Left < 0) throw new Error("it takes too long");
                uint i = code[pc++];
                int A = (int)(i >> 6 & 255), C = (int)(i >> 14 & 511), B = (int)(i >> 23 & 511), Bx = (int)(i >> 14), sBx = Bx - 131071;
                switch (i & 63)
                {
                    case 0: r[A] = r[B]; break;
                    case 1: r[A] = k[Bx]; break;
                    case 2: r[A] = k[(int)(code[pc++] >> 6)]; break;
                    case 3: r[A] = B != 0; if (C != 0) pc++; break;
                    case 4: for (int n = 0; n <= B; n++) r[A + n] = null; break;
                    case 5: r[A] = f.Get(B); break;
                    case 6 or 49 or 50: r[A] = Index(f.Get(B), RK(C)); break;
                    case 7: r[A] = Index(r[B], RK(C)); break;
                    case 8: SetIndex(f.Get(A), RK(B), RK(C)); break;
                    case 9: f.Set(B, r[A]); break;
                    case 10: SetIndex(r[A], RK(B), RK(C)); break;
                    case 11: r[A] = new Table(); break;
                    case 12:
                    {
                        object? self = r[B], name = RK(C);
                        r[A + 1] = self;
                        r[A] = self is IThing thing && name is string method ? thing.Method(method) : Index(self, name);
                        break;
                    }
                    case >= 13 and <= 24: r[A] = Compute((int)(i & 63), RK(B), RK(C)); break;
                    case 25: r[A] = Number(r[B]) switch { long n => unchecked(-n), double d => -d, _ => Meta1(r[B], "__unm") }; break;
                    case 26: r[A] = ~Whole(r[B]); break;
                    case 27: r[A] = !True(r[B]); break;
                    case 28: r[A] = r[B] switch { string s => (long)Encoding.UTF8.GetByteCount(s), Table t => (long)t.Length, var o => throw new Error($"attempt to get length of a {TypeOf(o)} value") }; break;
                    case 29:
                    {
                        var s = new StringBuilder();
                        for (int n = B; n <= C; n++) s.Append(r[n] is string or long or double ? Show(r[n]) : throw new Error($"attempt to concatenate a {TypeOf(r[n])} value"));
                        r[A] = s.ToString();
                        break;
                    }
                    case 30: pc += sBx; if (A > 0) Close(A - 1); break;
                    case 31: if (Same(RK(B), RK(C)) != (A != 0)) pc++; break;
                    case 32: if (Less(RK(B), RK(C)) != (A != 0)) pc++; break;
                    case 33: if (LessOrSame(RK(B), RK(C)) != (A != 0)) pc++; break;
                    case 34: if (True(r[A]) != (C != 0)) pc++; break;
                    case 35: if (True(r[B]) == (C != 0)) r[A] = r[B]; else pc++; break;
                    case 36 or 37:
                    {
                        int count = B == 0 ? top - A - 1 : B - 1;
                        var values = count <= 0 ? None : r[(A + 1)..(A + 1 + count)];
                        object?[] back;
                        if (r[A] is null && Missing is { } missing) { missing(NameOf(p, pc - 1, A)); back = None; }
                        else
                        {
                            if (r[A] is not Function) _site = (p, pc - 1);
                            try { back = Call(r[A], values); }
                            catch (Error e) when (r[A] is not (Function or Native or IThing)) { throw new Error($"{e.Message} ({NameOf(p, pc - 1, A)})"); }
                        }
                        if ((i & 63) == 37) return back;
                        if (C == 0)
                        {
                            Room(A + back.Length);
                            Array.Copy(back, 0, r, A, back.Length);
                            top = A + back.Length;
                        }
                        else for (int n = 0; n < C - 1; n++) r[A + n] = n < back.Length ? back[n] : null;
                        break;
                    }
                    case 38:
                    {
                        int count = B == 0 ? top - A : B - 1;
                        return count <= 0 ? None : r[A..(A + count)];
                    }
                    case 39:
                        if (r[A] is long x && r[A + 2] is long step)
                        {
                            long next = unchecked(x + step), last = (long)r[A + 1]!;
                            if (step > 0 ? next <= last && next > x : next >= last && next < x) { pc += sBx; r[A] = r[A + 3] = next; }
                        }
                        else
                        {
                            double by = Real(r[A + 2]), next = Real(r[A]) + by, last = Real(r[A + 1]);
                            if (by > 0 ? next <= last : next >= last) { pc += sBx; r[A] = r[A + 3] = next; }
                        }
                        break;
                    case 40:
                    {
                        object? from = Number(r[A]) ?? throw new Error("'for' initial value must be a number"), to = Number(r[A + 1]) ?? throw new Error("'for' limit must be a number"), by = Number(r[A + 2]) ?? throw new Error("'for' step must be a number");
                        if (from is long start && by is long each)
                        {
                            r[A + 1] = to is double limit ? double.IsNaN(limit) ? each > 0 ? long.MinValue : long.MaxValue : limit >= 9.2e18 ? long.MaxValue : limit <= -9.2e18 ? long.MinValue : (long)(each > 0 ? Math.Floor(limit) : Math.Ceiling(limit)) : to;
                            (r[A], r[A + 2]) = (unchecked(start - each), by);
                        }
                        else (r[A], r[A + 1], r[A + 2]) = (Real(from) - Real(by), Real(to), Real(by));
                        pc += sBx;
                        break;
                    }
                    case 41:
                    {
                        var back = Call(r[A], r[A + 1], r[A + 2]);
                        Room(A + 3 + C);
                        for (int n = 0; n < C; n++) r[A + 3 + n] = n < back.Length ? back[n] : null;
                        break;
                    }
                    case 42: if (r[A + 1] is not null) { r[A] = r[A + 1]; pc += sBx; } break;
                    case 43:
                    {
                        int count = B == 0 ? top - A - 1 : B, page = C == 0 ? (int)(code[pc++] >> 6) : C;
                        var t = (Table)r[A]!;
                        for (int n = 1; n <= count; n++) t[(long)(page - 1) * 50 + n] = r[A + n];
                        break;
                    }
                    case 44:
                    {
                        var inner = p.Protos[Bx];
                        var ups = new Up[inner.Ups.Length];
                        for (int n = 0; n < ups.Length; n++)
                        {
                            var (here, index) = inner.Ups[n];
                            if (!here) { ups[n] = (Up)f.Shared(index); continue; }
                            var shared = open?.Find(u => u.I == index);
                            if (shared is null) (open ??= []).Add(shared = new(r, index));
                            ups[n] = shared;
                        }
                        r[A] = Function.Make(inner, ups);
                        break;
                    }
                    case 45:
                        if (B == 0)
                        {
                            Room(A + more.Length);
                            Array.Copy(more, 0, r, A, more.Length);
                            top = A + more.Length;
                        }
                        else for (int n = 0; n < B - 1; n++) r[A + n] = n < more.Length ? more[n] : null;
                        break;
                    case 53: break; // the client's own: a hint for the call that follows
                    case var other: throw new Error($"unknown instruction {other}");
                }
            }
        }
        catch (Exception e) when (e is Error or InvalidCastException or IndexOutOfRangeException or DivideByZeroException or OverflowException)
        {
            // The place is only noted once, where it happened.
            var error = e as Error ?? new Error(e.Message);
            error.Place ??= $"{p.Source}:{(pc - 1 < p.Lines.Length && pc > 0 ? p.Lines[pc - 1] : p.Line)}";
            if (error == e) throw;
            throw error;
        }
        finally { if (open is not null) foreach (var u in open) u.Close(); }

        void Close(int from)
        {
            if (open is null) return;
            foreach (var u in open) if (u.I >= from) u.Close();
            open.RemoveAll(u => u.R != r);
        }
    }

    // Where the value in a register came from, to give an error a name
    static string NameOf(Proto p, int pc, int register)
    {
        for (int at = pc - 1; at >= 0 && at > pc - 80; at--)
        {
            uint i = p.Code[at];
            if ((i >> 6 & 255) != register) continue;
            int C = (int)(i >> 14 & 511);
            object? name = (i & 63) switch { 6 or 49 or 50 or 7 or 12 => (C & 256) != 0 ? p.K[C & 255] : null, _ => "" };
            if (name is "") continue;
            return name is null ? "?" : ((i & 63) == 12 ? ":" : "") + Show(name);
        }
        return "?";
    }

    // ---- Numbers and texts ----

    /// <summary>A number as it is, a text that is a number as one, otherwise null.</summary>
    public static object? Number(object? v)
    {
        switch (v)
        {
            case long or double: return v;
            case int i: return (long)i;
            case string s:
                s = s.Trim();
                if (long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n)) return n;
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return long.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n) ? n : null;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : null;
            default: return null;
        }
    }

    public static double Real(object? v) => Number(v) switch { long n => n, double d => d, _ => throw new Error($"attempt to perform arithmetic on a {TypeOf(v)} value") };

    static long Whole(object? v) => Number(v) switch
    {
        long n => n,
        double d when d == Math.Floor(d) && Math.Abs(d) < 9.2e18 => (long)d,
        double => throw new Error("number has no integer representation"),
        _ => throw new Error($"attempt to perform bitwise operation on a {TypeOf(v)} value"),
    };

    static object? Meta1(object? v, string how) => (v as Table)?.Meta?[how] is { } f ? First(Call(f, v, v)) : throw new Error($"attempt to perform arithmetic on a {TypeOf(v)} value");
    static readonly string[] Names = ["__add", "__sub", "__mul", "__mod", "__pow", "__div", "__idiv", "__band", "__bor", "__bxor", "__shl", "__shr"];

    static object? Compute(int op, object? a, object? b)
    {
        if ((a as Table)?.Meta is not null || (b as Table)?.Meta is not null)
            if (((a as Table)?.Meta?[Names[op - 13]] ?? (b as Table)?.Meta?[Names[op - 13]]) is { } f) return First(Call(f, a, b));
        if (op >= 20)
        {
            long m = Whole(a), n = Whole(b);
            return op switch { 20 => m & n, 21 => m | n, 22 => m ^ n, 23 => Shift(m, n), _ => Shift(m, -n) };
        }
        if (op is not (17 or 18) && a is long x && b is long y) // a text always counts as a number with a fraction
            unchecked
            {
                switch (op)
                {
                    case 13: return x + y;
                    case 14: return x - y;
                    case 15: return x * y;
                    case 16:
                        if (y == 0) throw new Error("attempt to perform 'n%%0'");
                        if (y == -1) return 0L;
                        long m = x % y;
                        return m != 0 && (m ^ y) < 0 ? m + y : m;
                    default:
                        if (y == 0) throw new Error("attempt to perform 'n//0'");
                        if (y == -1) return -x;
                        long q = x / y;
                        return x % y != 0 && (x ^ y) < 0 ? q - 1 : q;
                }
            }
        double c = Real(a), d = Real(b);
        return op switch
        {
            13 => c + d, 14 => c - d, 15 => c * d, 17 => Math.Pow(c, d), 18 => c / d, 19 => Math.Floor(c / d),
            _ => c % d is var rest && rest != 0 && rest * d < 0 ? rest + d : c % d,
        };
    }

    static long Shift(long a, long by) => by <= -64 || by >= 64 ? 0 : by >= 0 ? a << (int)by : (long)((ulong)a >> (int)-by);

    public static bool Same(object? a, object? b) => (a, b) switch
    {
        (null, null) => true, (null, _) or (_, null) => false,
        (long x, double y) => x == y, (double x, long y) => x == y,
        (Table x, Table y) => ReferenceEquals(x, y),
        _ => a.Equals(b),
    };

    static bool Less(object? a, object? b) => (a, b) switch
    {
        (long x, long y) => x < y,
        (long or double, long or double) => Real(a) < Real(b),
        (string x, string y) => string.CompareOrdinal(x, y) < 0,
        _ => throw new Error($"attempt to compare {TypeOf(a)} with {TypeOf(b)}"),
    };

    static bool LessOrSame(object? a, object? b) => (a, b) switch
    {
        (long x, long y) => x <= y,
        (long or double, long or double) => Real(a) <= Real(b),
        (string x, string y) => string.CompareOrdinal(x, y) <= 0,
        _ => throw new Error($"attempt to compare {TypeOf(a)} with {TypeOf(b)}"),
    };

    public static string Show(object? v) => v switch
    {
        null => "nil", true => "true", false => "false", string s => s, long n => n.ToString(CultureInfo.InvariantCulture),
        double d => Show(d),
        Table => "table", Function f => "function " + f, _ => v.ToString() ?? "",
    };

    // Like %.14g in C, with .0 behind a whole number
    static string Show(double d)
    {
        if (double.IsNaN(d)) return "nan";
        if (double.IsInfinity(d)) return d > 0 ? "inf" : "-inf";
        if (d == Math.Floor(d) && Math.Abs(d) < 1e14) return d.ToString("0.0", CultureInfo.InvariantCulture) is var whole && d == 0 && double.IsNegative(d) ? "-0.0" : whole;
        string s = d.ToString("E13", CultureInfo.InvariantCulture); // d.ddddddddddddde+ddd
        int at = s.IndexOf('E'), exponent = int.Parse(s.AsSpan(at + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        if (exponent is < -4 or >= 14) return $"{s[..at].TrimEnd('0').TrimEnd('.')}e{(exponent < 0 ? '-' : '+')}{Math.Abs(exponent):00}";
        return d.ToString("F" + Math.Max(0, 13 - exponent), CultureInfo.InvariantCulture).TrimEnd('0').TrimEnd('.');
    }

    // ---- The part of the standard library the programs use ----

    static object?[] One(object? v) => [v];
    static object? At(object?[] a, int i) => i < a.Length ? a[i] : null;
    static Table TableAt(object?[] a, int i) => At(a, i) as Table ?? throw new Error($"table expected, got {TypeOf(At(a, i))}");
    static object Rounded(double d) => Math.Abs(d) < 9.2e18 ? (object)(long)d : d; // both sides as an object, otherwise the number gets a fraction again
    static readonly Native NextPair = a => TableAt(a, 0).Next(At(a, 1)) is { } p ? [p.Key, p.Value] : [null];
    static readonly Native NextItem = a => (long)a[1]! + 1 is var n && Index(a[0], n) is { } v ? [n, v] : [null];

    static readonly Table StringLibrary = Library(
        ("format", a => One(Format(Show(At(a, 0)), a))),
        ("find", a => LuaPatterns.Find(Show(At(a, 0)), Show(At(a, 1)), (long)Real(At(a, 2) ?? 1L), True(At(a, 3)))),
        ("match", a => LuaPatterns.Match(Show(At(a, 0)), Show(At(a, 1)), (long)Real(At(a, 2) ?? 1L))),
        ("gmatch", a => One(LuaPatterns.Each(Show(At(a, 0)), Show(At(a, 1))))),
        ("gsub", a => LuaPatterns.Replace(Show(At(a, 0)), Show(At(a, 1)), At(a, 2), (long)Real(At(a, 3) ?? 1e15), (does, with) => First(Call(does, with)))),
        ("sub", a => One(Sub(Show(At(a, 0)), (long)Real(At(a, 1) ?? 1L), (long)Real(At(a, 2) ?? -1L)))),
        ("len", a => One((long)Show(At(a, 0)).Length)),
        ("lower", a => One(Show(At(a, 0)).ToLowerInvariant())),
        ("upper", a => One(Show(At(a, 0)).ToUpperInvariant())),
        ("split", a => One(Table.Of([.. Show(At(a, 0)).Split(Show(At(a, 1) ?? ","))]))));

    /// <summary>The names every program may use. Each file gets a world of its own that falls back to this one.</summary>
    public static Table Basics(Random dice)
    {
        var t = new Table
        {
            ["type"] = (Native)(a => One(TypeOf(At(a, 0)))),
            ["tostring"] = (Native)(a => One(Show(At(a, 0)))),
            ["tonumber"] = (Native)(a => One(Number(At(a, 0)))),
            ["next"] = NextPair,
            ["pairs"] = (Native)(a => [NextPair, TableAt(a, 0), null]),
            ["ipairs"] = (Native)(a => [NextItem, TableAt(a, 0), 0L]),
            ["select"] = (Native)(a => At(a, 0) is "#" ? One((long)a.Length - 1) : (long)Real(At(a, 0)) is var n && n < 0 ? a[Math.Max(1, (int)(a.Length + n))..] : a[(int)Math.Min(a.Length, n)..]),
            ["rawget"] = (Native)(a => One(TableAt(a, 0)[At(a, 1)])),
            ["rawset"] = (Native)(a => { TableAt(a, 0)[At(a, 1)] = At(a, 2); return One(a[0]); }),
            ["setmetatable"] = (Native)(a => { TableAt(a, 0).Meta = At(a, 1) as Table; return One(a[0]); }),
            ["getmetatable"] = (Native)(a => One((At(a, 0) as Table)?.Meta)),
            ["error"] = (Native)(a => throw new Error(Show(At(a, 0)))),
            ["assert"] = (Native)(a => True(At(a, 0)) ? a : throw new Error(Show(At(a, 1) ?? "assertion failed!"))),
            ["print"] = (Native)(_ => None),
            ["pcall"] = (Native)(a => { try { return [true, .. Call(At(a, 0), a.Length > 1 ? a[1..] : None)]; } catch (Error e) when (Left > 0) { return [false, e.Message]; } }),
            ["string"] = StringLibrary,
            ["table"] = Library(
                ("insert", a => { if (a.Length > 2) TableAt(a, 0).Insert((int)Real(a[1]), a[2]); else TableAt(a, 0).Add(At(a, 1)); return None; }),
                ("remove", a => One(TableAt(a, 0).Remove(a.Length > 1 ? (int)Real(a[1]) : TableAt(a, 0).Length))),
                ("concat", a => One(string.Join(Show(At(a, 1) ?? ""), Enumerable.Range(1, TableAt(a, 0).Length).Select(i => Show(TableAt(a, 0)[(long)i]))))),
                ("unpack", a => [.. Enumerable.Range((int)Real(At(a, 1) ?? 1L), Math.Clamp((int)(Real(At(a, 2) ?? (long)TableAt(a, 0).Length) - Real(At(a, 1) ?? 1L)) + 1, 0, 1000)).Select(i => TableAt(a, 0)[(long)i])]),
                ("reset", a => { foreach (var (key, _) in TableAt(a, 0).Pairs().ToArray().Reverse()) TableAt(a, 0)[key] = null; return One(a[0]); }),
                ("sort", a => { TableAt(a, 0).Sort(At(a, 1) is { } how ? (x, y) => True(First(Call(how, x, y))) ? -1 : 0 : (x, y) => Less(x, y) ? -1 : 0); return None; })),
            ["math"] = Library(
                ("floor", a => One(Number(At(a, 0)) is long n ? n : Rounded(Math.Floor(Real(At(a, 0)))))),
                ("ceil", a => One(Number(At(a, 0)) is long n ? n : Rounded(Math.Ceiling(Real(At(a, 0)))))),
                ("round", a => One(Number(At(a, 0)) is long n ? n : Rounded(Math.Floor(Real(At(a, 0)) + 0.5)))),
                ("tointeger", a => One(Number(At(a, 0)) switch { long n => n, double d when d == Math.Floor(d) => Rounded(d), _ => null })),
                ("abs", a => One(Number(At(a, 0)) is long n ? (object)Math.Abs(n) : Math.Abs(Real(At(a, 0))))),
                ("max", a => One(a.Aggregate((x, y) => Real(y) > Real(x) ? y : x))),
                ("min", a => One(a.Aggregate((x, y) => Real(y) < Real(x) ? y : x))),
                ("clamp", a => One(Real(At(a, 0)) < Real(At(a, 1)) ? At(a, 1) : Real(At(a, 0)) > Real(At(a, 2)) ? At(a, 2) : At(a, 0))),
                ("sqrt", a => One(Math.Sqrt(Real(At(a, 0))))),
                ("sin", a => One(Math.Sin(Real(At(a, 0))))), ("cos", a => One(Math.Cos(Real(At(a, 0))))), ("tan", a => One(Math.Tan(Real(At(a, 0))))),
                ("asin", a => One(Math.Asin(Real(At(a, 0))))), ("acos", a => One(Math.Acos(Real(At(a, 0))))),
                ("atan", a => One(Math.Atan2(Real(At(a, 0)), Real(At(a, 1) ?? 1L)))),
                ("deg", a => One(Real(At(a, 0)) * 180 / Math.PI)), ("rad", a => One(Real(At(a, 0)) * Math.PI / 180)),
                ("fmod", a => One(At(a, 0) is long m && At(a, 1) is long n and not 0 ? (object)(m % n) : Real(At(a, 0)) % Real(At(a, 1)))),
                ("modf", a => [Math.Truncate(Real(At(a, 0))), Real(At(a, 0)) - Math.Truncate(Real(At(a, 0)))]),
                ("pow", a => One(Math.Pow(Real(At(a, 0)), Real(At(a, 1))))),
                ("exp", a => One(Math.Exp(Real(At(a, 0))))), ("log", a => One(a.Length > 1 ? Math.Log(Real(a[0]), Real(a[1])) : Math.Log(Real(At(a, 0))))),
                ("random", a =>
                {
                    if (a.Length == 0) return One(dice.NextDouble());
                    long from = a.Length > 1 ? (long)Real(a[0]) : 1, to = (long)Real(a[^1]);
                    return One(to < from ? from : dice.NextInt64(from, to + 1));
                }))
                .With("pi", Math.PI).With("huge", double.PositiveInfinity).With("maxinteger", long.MaxValue).With("mininteger", long.MinValue),
        };
        t["_G"] = t;
        return t;
    }

    static Table Library(params (string Name, Native Does)[] all)
    {
        var t = new Table();
        foreach (var (name, does) in all) t[name] = does;
        return t;
    }

    static string Sub(string s, long from, long to)
    {
        if (from < 0) from = Math.Max(1, s.Length + from + 1); else if (from == 0) from = 1;
        if (to < 0) to = s.Length + to + 1; else if (to > s.Length) to = s.Length;
        return from > to ? "" : s[(int)(from - 1)..(int)to];
    }

    // Only plain texts and numbers (%d+) are looked for, not the patterns of Lua.
    static string Format(string how, object?[] a)
    {
        var s = new StringBuilder();
        for (int i = 0, n = 1; i < how.Length; i++)
        {
            if (how[i] != '%' || i + 1 >= how.Length) { s.Append(how[i]); continue; }
            int end = i + 1;
            while (end < how.Length && !char.IsAsciiLetter(how[end]) && how[end] != '%') end++;
            if (end >= how.Length) break;
            string flags = how[(i + 1)..end];
            i = end;
            if (how[end] == '%') { s.Append('%'); continue; }
            var v = At(a, n++);
            int dot = flags.IndexOf('.'), digits = dot >= 0 && int.TryParse(flags.AsSpan(dot + 1), out int given) ? Math.Min(given, 15) : -1;
            string text = how[end] switch
            {
                'd' or 'i' => ((long)Real(v)).ToString(CultureInfo.InvariantCulture),
                'x' => ((long)Real(v)).ToString("x", CultureInfo.InvariantCulture), 'X' => ((long)Real(v)).ToString("X", CultureInfo.InvariantCulture),
                'f' => Real(v).ToString("F" + (digits < 0 ? 6 : digits), CultureInfo.InvariantCulture),
                'g' or 'e' => Real(v).ToString("G" + (digits < 0 ? 6 : digits), CultureInfo.InvariantCulture),
                _ => Show(v),
            };
            string wide = dot >= 0 ? flags[..dot] : flags;
            if (int.TryParse(wide.TrimStart('-', '+', ' ', '#'), out int width)) text = wide.StartsWith('-') ? text.PadRight(Math.Min(width, 200)) : text.PadLeft(Math.Min(width, 200), wide.TrimStart('+', ' ', '#').StartsWith('0') ? '0' : ' ');
            s.Append(text);
        }
        return s.ToString();
    }
}
