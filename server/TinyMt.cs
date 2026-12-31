namespace CloudriseReborn;

/// <summary>
/// The random numbers of a skill: TinyMT64 with the parameters of the client (1400FB303), drawn as its "random" does (1400FADC0). The message that a skill begins carries
/// the seed, so the server and every client draw the same ones and know the same places without telling each other.
/// </summary>
sealed class TinyMt
{
    const uint Mat1 = 0x738B558A, Mat2 = 0x6B69D897;
    const ulong Temper = 0xA7CAD774, Mask = 0x7FFF_FFFF_FFFF_FFFF;
    ulong _a, _b;

    public TinyMt(ulong seed)
    {
        (_a, _b) = (seed ^ (ulong)Mat1 << 32, Mat2 ^ Temper);
        for (uint i = 1; i < 8; i++)
        {
            ulong from = i % 2 == 0 ? _b : _a, more = i + 6364136223846793005UL * (from ^ from >> 62);
            if (i % 2 == 0) _a ^= more; else _b ^= more;
        }
        if ((_a & Mask) == 0 && _b == 0) (_a, _b) = ('T', 'M');
    }

    public ulong Next()
    {
        _a &= Mask;
        ulong x = _a ^ _b;
        x ^= x << 12;
        x ^= x >> 32;
        x ^= x << 32;
        x ^= x << 11;
        (_a, _b) = (_b, x);
        if ((x & 1) != 0) { _a ^= Mat1; _b ^= (ulong)Mat2 << 32; }
        x = (_a + _b) ^ _a >> 8;
        return (x & 1) != 0 ? x ^ Temper : x;
    }

    /// <summary>Between two whole numbers, both included. The same number twice draws nothing.</summary>
    public long Between(long a, long b)
    {
        if (a == b) return a;
        if (a > b) (a, b) = (b, a);
        ulong many = (ulong)(b - a) + 1;
        return many == 0 ? (long)Next() : a + (long)(Next() % many);
    }

    public double Between(double a, double b)
    {
        if (a > b) (a, b) = (b, a);
        return a + (Next() >> 11) * Math.ScaleB(1, -53) * (b - a);
    }
}
