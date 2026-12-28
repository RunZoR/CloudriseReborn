using System.Text;

namespace CloudriseReborn;

/// <summary>
/// The patterns of Lua's text functions: classes such as %d and %a, sets in brackets, the repetitions * + - ?, captures, ^ and $. The programs take the number out of a nickname
/// with them or put names into a line. Everything counts letters and not bytes, no program cares about that.
/// </summary>
static class LuaPatterns
{
    const int Deepest = 200, Longest = 200_000; // a pattern of a program is short, so more than this is a mistake

    sealed class Search(string text, string pattern)
    {
        public readonly (int From, int Length)[] Parts = new (int, int)[32]; // -1: still open, -2: only the place
        public int Level;
        int _steps, _depth;

        /// <summary>Where it ends if the rest of the pattern fits from here, otherwise -1.</summary>
        public int Match(int s, int p)
        {
            if (++_depth > Deepest) throw new Lua.Error("pattern too complex");
            try
            {
                while (p < pattern.Length)
                {
                    if (++_steps > Longest) throw new Lua.Error("pattern too complex");
                    char c = pattern[p];
                    if (c == '(')
                    {
                        bool place = p + 1 < pattern.Length && pattern[p + 1] == ')';
                        if (Level >= Parts.Length) throw new Lua.Error("too many captures");
                        Parts[Level++] = (s, place ? -2 : -1);
                        int end = Match(s, p + (place ? 2 : 1));
                        if (end < 0) Level--;
                        return end;
                    }
                    if (c == ')')
                    {
                        int open = Level - 1;
                        while (open >= 0 && Parts[open].Length != -1) open--;
                        if (open < 0) throw new Lua.Error("invalid pattern capture");
                        Parts[open].Length = s - Parts[open].From;
                        int end = Match(s, p + 1);
                        if (end < 0) Parts[open].Length = -1;
                        return end;
                    }
                    if (c == '$' && p + 1 == pattern.Length) return s == text.Length ? s : -1;
                    if (c == '%' && p + 1 < pattern.Length && char.IsAsciiDigit(pattern[p + 1]))
                    {
                        int n = pattern[p + 1] - '1';
                        if (n < 0 || n >= Level || Parts[n].Length < 0) throw new Lua.Error("invalid capture index");
                        var again = text.AsSpan(Parts[n].From, Parts[n].Length);
                        if (!text.AsSpan(s).StartsWith(again)) return -1;
                        (s, p) = (s + again.Length, p + 2);
                        continue;
                    }
                    int next = EndOfClass(p);
                    char how = next < pattern.Length ? pattern[next] : '\0';
                    if (how == '?')
                    {
                        if (s < text.Length && One(text[s], p, next) && Match(s + 1, next + 1) is >= 0 and var end) return end;
                        p = next + 1;
                    }
                    else if (how is '*' or '+')
                    {
                        int most = 0;
                        while (s + most < text.Length && One(text[s + most], p, next)) most++;
                        for (int least = how == '+' ? 1 : 0; most >= least; most--) if (Match(s + most, next + 1) is >= 0 and var end) return end;
                        return -1;
                    }
                    else if (how == '-')
                    {
                        while (true)
                        {
                            if (Match(s, next + 1) is >= 0 and var end) return end;
                            if (s >= text.Length || !One(text[s], p, next)) return -1;
                            s++;
                        }
                    }
                    else
                    {
                        if (s >= text.Length || !One(text[s], p, next)) return -1;
                        (s, p) = (s + 1, next);
                    }
                }
                return s;
            }
            finally { _depth--; }
        }

        int EndOfClass(int p)
        {
            char c = pattern[p++];
            if (c == '%') return p < pattern.Length ? p + 1 : throw new Lua.Error("malformed pattern (ends with '%')");
            if (c != '[') return p;
            if (p < pattern.Length && pattern[p] == '^') p++;
            do
            {
                if (p >= pattern.Length) throw new Lua.Error("malformed pattern (missing ']')");
                if (pattern[p++] == '%') p++;
            } while (p >= pattern.Length || pattern[p] != ']');
            return p + 1;
        }

        bool One(char c, int p, int end) => pattern[p] switch
        {
            '.' => true,
            '%' => Class(c, pattern[p + 1]),
            '[' => InSet(c, p, end - 1),
            var own => own == c,
        };

        bool InSet(char c, int p, int last)
        {
            bool found = true;
            if (pattern[p + 1] == '^') { found = false; p++; }
            while (++p < last)
            {
                if (pattern[p] == '%') { if (Class(c, pattern[++p])) return found; }
                else if (p + 2 < last && pattern[p + 1] == '-') { if (pattern[p] <= c && c <= pattern[p + 2]) return found; p += 2; }
                else if (pattern[p] == c) return found;
            }
            return !found;
        }

        static bool Class(char c, char kind)
        {
            bool? r = char.ToLowerInvariant(kind) switch
            {
                'a' => char.IsAsciiLetter(c), 'd' => char.IsAsciiDigit(c), 'l' => char.IsAsciiLetterLower(c), 'u' => char.IsAsciiLetterUpper(c), 'w' => char.IsAsciiLetterOrDigit(c), 'x' => char.IsAsciiHexDigit(c),
                's' => c is ' ' or >= '\t' and <= '\r', 'p' => char.IsAscii(c) && !char.IsControl(c) && c != ' ' && !char.IsAsciiLetterOrDigit(c), 'c' => c < ' ' || c == 127, _ => null,
            };
            return r is not { } fits ? kind == c : char.IsAsciiLetterUpper(kind) ? !fits : fits;
        }

        /// <summary>A capture as a value. Without any it is all that was found.</summary>
        public object? Part(int n, int start, int end) => n >= Level ? n == 0 ? text[start..end] : throw new Lua.Error("invalid capture index")
            : Parts[n].Length switch { -2 => (long)Parts[n].From + 1, -1 => throw new Lua.Error("unfinished capture"), var length => text.Substring(Parts[n].From, length) };
        public string Whole(int start, int end) => text[start..end];
        public object?[] All(int start, int end, bool whole) => [.. Enumerable.Range(0, Level == 0 && whole ? 1 : Level).Select(n => Part(n, start, end))];
    }

    static (Search Found, int Start, int End)? First(string text, string pattern, int from)
    {
        bool fixedStart = pattern.StartsWith('^');
        for (int s = from; s <= text.Length; s++)
        {
            var search = new Search(text, pattern);
            if (search.Match(s, fixedStart ? 1 : 0) is >= 0 and var end) return (search, s, end);
            if (fixedStart) break;
        }
        return null;
    }

    static int From(string text, long init) => (int)Math.Clamp(init < 0 ? text.Length + init : init - 1, 0, text.Length + 1L);

    public static object?[] Find(string text, string pattern, long init = 1, bool plain = false)
    {
        int from = From(text, init);
        if (from > text.Length) return [null];
        if (plain) return text.IndexOf(pattern, from, StringComparison.Ordinal) is >= 0 and var at ? [(long)at + 1, (long)(at + pattern.Length)] : [null];
        return First(text, pattern, from) is var (found, start, end) ? [(long)start + 1, (long)end, .. found.All(start, end, false)] : [null];
    }

    public static object?[] Match(string text, string pattern, long init = 1) =>
        From(text, init) is var from && from <= text.Length && First(text, pattern, from) is var (found, start, end) ? found.All(start, end, true) : [null];

    /// <summary>One after the other, for a loop.</summary>
    public static Lua.Native Each(string text, string pattern)
    {
        int at = 0;
        return _ =>
        {
            if (at > text.Length || First(text, pattern, at) is not var (found, start, end)) { at = text.Length + 1; return [null]; }
            at = end > start ? end : end + 1;
            return found.All(start, end, true);
        };
    }

    /// <summary>Puts something else in its place: a text with %1 for the captures, what a table has for it, or what a function answers.</summary>
    public static object?[] Replace(string text, string pattern, object? with, long most, Func<object?, object?[], object?> call)
    {
        var all = new StringBuilder();
        int at = 0;
        long count = 0;
        bool fixedStart = pattern.StartsWith('^');
        while (count < most)
        {
            var search = new Search(text, pattern);
            int end = search.Match(at, fixedStart ? 1 : 0);
            if (end >= 0)
            {
                count++;
                object? value = with switch
                {
                    string s => Filled(s, search, at, end),
                    Lua.Table t => t[search.Part(0, at, end)],
                    _ => call(with, search.All(at, end, true)),
                };
                all.Append(Lua.True(value) ? Lua.Show(value) : text[at..end]);
            }
            if (end > at) at = end;
            else if (at < text.Length) all.Append(text[at++]);
            else break;
            if (fixedStart) break;
        }
        if (at < text.Length) all.Append(text, at, text.Length - at);
        return [all.ToString(), count];
    }

    static string Filled(string with, Search found, int start, int end)
    {
        var s = new StringBuilder();
        for (int i = 0; i < with.Length; i++)
            if (with[i] != '%' || i + 1 >= with.Length) s.Append(with[i]);
            else if (with[++i] is '0') s.Append(found.Whole(start, end));
            else if (char.IsAsciiDigit(with[i])) s.Append(Lua.Show(found.Part(with[i] - '1', start, end)));
            else s.Append(with[i]);
        return s.ToString();
    }
}
