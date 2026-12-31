namespace CloudriseReborn;

/// <summary>
/// The programs of the client ran on both sides in the original, and they ask where they are (IsServer, IsClient). A step that only the server took has to be told to the clients, one that the
/// clients take as well must not be told a second time. So this follows a function as a client would: which of its steps does it get to when IsServer says no and IsClient says yes?
/// </summary>
static partial class Lua
{
    /// <summary>The step of a program that calls something of the server right now.</summary>
    [ThreadStatic] static (Proto? P, int Pc) _site;

    /// <summary>Whether the program that asks for something right now does so only on the server.</summary>
    public static bool OnlyHere => _site is ({ } p, var pc) && OnlyOnServer(p, pc);

    internal static bool OnlyOnServer(Proto p, int pc)
    {
        for (var inner = p; inner.Within is { } outer; inner = outer)
        {
            var steps = Shared(outer);
            // A function made in a part of the server belongs to the server, whatever it asks itself
            if (!outer.Code.Index().Any(c => (c.Item & 63) == 44 && outer.Protos[c.Item >> 14] == inner && steps[c.Index])) return true;
        }
        return !Shared(p)[pc];
    }

    static bool[] Shared(Proto p) => p.OnBothSides ??= Follow(p);

    const char Unknown = '?', Yes = '1', No = '0', AsksServer = 's', AsksClient = 'c';
    const int MostStates = 20_000; // the largest programs need a few hundred

    static bool[] Follow(Proto p)
    {
        var met = new bool[p.Code.Length];
        var seen = new HashSet<(int, string)>();
        var left = new Stack<(int Pc, string Known)>();
        void Go(int pc, char[] r) { if (pc >= 0 && pc < met.Length && seen.Add((pc, new(r)))) left.Push((pc, new(r))); }
        Go(0, [.. Enumerable.Repeat(Unknown, p.Stack + 4)]);
        while (left.TryPop(out var at))
        {
            if (seen.Count > MostStates) { Array.Fill(met, true); return met; }
            var (pc, r) = (at.Pc, at.Known.ToCharArray());
            met[pc] = true;
            uint i = p.Code[pc++];
            int A = (int)(i >> 6 & 255), C = (int)(i >> 14 & 511), B = (int)(i >> 23 & 511), sBx = (int)(i >> 14) - 131071;
            char Of(int x) => (x & 256) == 0 ? r[x] : p.K[x & 255] switch { true => Yes, false or null => No, _ => Unknown };
            void Forget(int from, int count) { for (int n = from; n < r.Length && n < from + count; n++) r[n] = Unknown; }
            // One way if it is known which, otherwise both
            void Fork(bool? stays) { if (stays != false) Go(pc, r); if (stays != true) Go(pc + 1, r); }
            switch (i & 63)
            {
                case 0: r[A] = r[B]; break;
                case 2: r[A] = Unknown; pc++; break;
                case 3: r[A] = B != 0 ? Yes : No; if (C != 0) pc++; break;
                case 4: for (int n = A; n <= A + B && n < r.Length; n++) r[n] = No; break;
                case 6 or 49 or 50: r[A] = (C & 256) != 0 && p.K[C & 255] is string name ? name switch { "IsServer" => AsksServer, "IsClient" => AsksClient, _ => Unknown } : Unknown; break;
                case 8 or 9 or 10 or 53: break;
                case 12: Forget(A, 2); break;
                case 27: r[A] = r[B] switch { Yes => No, No => Yes, _ => Unknown }; break;
                case 30: pc += sBx; break;
                case 31:
                {
                    bool Nothing(int x) => (x & 256) != 0 && p.K[x & 255] is null; // not the same as false
                    Fork(Of(B) is Yes or No && Of(C) is Yes or No && !Nothing(B) && !Nothing(C) ? Of(B) == Of(C) == (A != 0) : null);
                    continue;
                }
                case 32 or 33: Fork(null); continue;
                case 34: Fork(r[A] is Yes or No ? r[A] == Yes == (C != 0) : null); continue;
                case 35:
                {
                    char from = r[B];
                    if (from is Yes or No && from == Yes != (C != 0)) { Go(pc + 1, r); continue; }
                    if (from is not (Yes or No)) Go(pc + 1, r);
                    r[A] = from;
                    break;
                }
                case 36:
                {
                    char answer = r[A] switch { AsksServer => No, AsksClient => Yes, _ => Unknown };
                    Forget(A, C == 0 ? r.Length : Math.Max(1, C - 1));
                    if (C != 1) r[A] = answer;
                    break;
                }
                case 37 or 38: continue; // it ends here
                case 39 or 42: Forget(A, 4); Go(pc, r); Go(pc + sBx, r); continue;
                case 40: Forget(A, 4); pc += sBx; break;
                case 41: Forget(A + 3, C); break;
                case 43: if (C == 0) pc++; break;
                case 45: Forget(A, B == 0 ? r.Length : B - 1); break;
                default: r[A] = Unknown; break;
            }
            Go(pc, r);
        }
        return met;
    }
}
