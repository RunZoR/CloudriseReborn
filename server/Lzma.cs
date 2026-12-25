namespace CloudriseReborn;

/// <summary>Unpacks LZMA data. The client packs most of its small files with it.</summary>
static class Lzma
{
    /// <summary>src: five bytes of properties, then the stream without its length.</summary>
    public static void Decompress(ReadOnlySpan<byte> src, Span<byte> dst) => new Decoder(src, dst).Run();

    ref struct Decoder(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        readonly ReadOnlySpan<byte> _src = src;
        readonly Span<byte> _dst = dst;
        int _in = 10; // after the properties and the five bytes the coder starts with
        uint _range = uint.MaxValue, _code = (uint)(src[6] << 24 | src[7] << 16 | src[8] << 8 | src[9]);

        static ushort[] New(int n) { var p = new ushort[n]; Array.Fill(p, (ushort)1024); return p; }

        void Refill()
        {
            if (_range >= 1 << 24) return;
            _range <<= 8;
            _code = _code << 8 | (_in < _src.Length ? _src[_in] : (byte)0);
            _in++;
        }

        int Bit(ushort[] p, int i)
        {
            uint bound = (_range >> 11) * p[i];
            int bit = _code < bound ? 0 : 1;
            if (bit == 0) { _range = bound; p[i] += (ushort)(2048 - p[i] >> 5); }
            else { _range -= bound; _code -= bound; p[i] -= (ushort)(p[i] >> 5); }
            Refill();
            return bit;
        }

        uint Direct(int n)
        {
            uint r = 0;
            while (n-- > 0)
            {
                _range >>= 1;
                uint bit = _code >= _range ? 1u : 0;
                if (bit == 1) _code -= _range;
                r = r << 1 | bit;
                Refill();
            }
            return r;
        }

        int Tree(ushort[] p, int at, int bits)
        {
            int m = 1;
            for (int i = 0; i < bits; i++) m = m << 1 | Bit(p, at + m);
            return m - (1 << bits);
        }

        uint Reverse(ushort[] p, int at, int bits)
        {
            int m = 1; uint r = 0;
            for (int i = 0; i < bits; i++) { int b = Bit(p, at + m); m = m << 1 | b; r |= (uint)b << i; }
            return r;
        }

        int Length(ushort[][] p, int pos) =>
            Bit(p[0], 0) == 0 ? Tree(p[1], pos * 8, 3) : Bit(p[0], 1) == 0 ? 8 + Tree(p[2], pos * 8, 3) : 16 + Tree(p[3], 0, 8);

        public void Run()
        {
            int lc = _src[0] % 9, lp = _src[0] / 9 % 5, pb = _src[0] / 45, state = 0, at = 0;
            uint r0 = 0, r1 = 0, r2 = 0, r3 = 0;
            ushort[] literal = New(0x300 << lc + lp), match = New(192), rep = New(12), rep0 = New(12), rep1 = New(12), rep2 = New(12), rep0Long = New(192),
                slots = New(256), special = New(256), align = New(16);
            ushort[][] matchLength = [New(2), New(128), New(128), New(256)], repLength = [New(2), New(128), New(128), New(256)];
            while (at < _dst.Length)
            {
                int pos = at & (1 << pb) - 1;
                if (Bit(match, state * 16 + pos) == 0)
                {
                    int o = 0x300 * (((at & (1 << lp) - 1) << lc) + ((at > 0 ? _dst[at - 1] : 0) >> 8 - lc)), s = 1;
                    if (state >= 7)
                        for (int m = _dst[at - (int)r0 - 1]; s < 256;)
                        {
                            int want = m >> 7 & 1; m <<= 1;
                            int bit = Bit(literal, o + (1 + want << 8) + s);
                            s = s << 1 | bit;
                            if (bit != want) break;
                        }
                    while (s < 256) s = s << 1 | Bit(literal, o + s);
                    _dst[at++] = (byte)s;
                    state = state < 4 ? 0 : state < 10 ? state - 3 : state - 6;
                    continue;
                }
                int length;
                if (Bit(rep, state) == 1)
                {
                    if (Bit(rep0, state) == 0)
                    {
                        if (Bit(rep0Long, state * 16 + pos) == 0)
                        {
                            _dst[at] = _dst[at - (int)r0 - 1];
                            at++;
                            state = state < 7 ? 9 : 11;
                            continue;
                        }
                    }
                    else
                    {
                        uint d;
                        if (Bit(rep1, state) == 0) d = r1;
                        else
                        {
                            if (Bit(rep2, state) == 0) d = r2; else { d = r3; r3 = r2; }
                            r2 = r1;
                        }
                        r1 = r0; r0 = d;
                    }
                    length = Length(repLength, pos);
                    state = state < 7 ? 8 : 11;
                }
                else
                {
                    r3 = r2; r2 = r1; r1 = r0;
                    length = Length(matchLength, pos);
                    state = state < 7 ? 7 : 10;
                    int slot = Tree(slots, Math.Min(length, 3) * 64, 6);
                    if (slot < 4) r0 = (uint)slot;
                    else
                    {
                        int bits = (slot >> 1) - 1;
                        r0 = (uint)(2 | slot & 1) << bits;
                        r0 += slot < 14 ? Reverse(special, (int)r0 - slot, bits) : (Direct(bits - 4) << 4) + Reverse(align, 0, 4);
                    }
                    if (r0 == uint.MaxValue) break;
                }
                if (r0 >= at) throw new InvalidDataException("Beschädigte LZMA-Daten");
                for (length += 2; length > 0 && at < _dst.Length; length--, at++) _dst[at] = _dst[at - (int)r0 - 1];
            }
        }
    }
}
