using System.Buffers.Binary;

namespace CloudriseReborn;

/// <summary>
/// XTEA as the client uses it (cipher slot 25): little-endian words, ECB blocks,
/// and a simple XOR for the bytes left over after the last full block.
/// </summary>
sealed class Xtea
{
    const uint Delta = 0x9E3779B9;
    const byte TailXor = 0x37;
    readonly uint[] _a = new uint[32], _b = new uint[32];

    public Xtea(ReadOnlySpan<byte> key16)
    {
        Span<uint> k = stackalloc uint[4];
        for (int i = 0; i < 4; i++) k[i] = BinaryPrimitives.ReadUInt32LittleEndian(key16[(i * 4)..]);
        uint sum = 0;
        for (int i = 0; i < 32; i++)
        {
            _a[i] = sum + k[(int)(sum & 3)];
            sum += Delta;
            _b[i] = sum + k[(int)((sum >> 11) & 3)];
        }
    }

    public void Encrypt(Span<byte> d)
    {
        int full = d.Length & ~7;
        for (int o = 0; o < full; o += 8)
        {
            uint y = BinaryPrimitives.ReadUInt32LittleEndian(d[o..]), z = BinaryPrimitives.ReadUInt32LittleEndian(d[(o + 4)..]);
            for (int r = 0; r < 32; r++)
            {
                y += (((z << 4) ^ (z >> 5)) + z) ^ _a[r];
                z += (((y << 4) ^ (y >> 5)) + y) ^ _b[r];
            }
            BinaryPrimitives.WriteUInt32LittleEndian(d[o..], y);
            BinaryPrimitives.WriteUInt32LittleEndian(d[(o + 4)..], z);
        }
        Tail(d[full..]);
    }

    public void Decrypt(Span<byte> d)
    {
        int full = d.Length & ~7;
        for (int o = 0; o < full; o += 8)
        {
            uint y = BinaryPrimitives.ReadUInt32LittleEndian(d[o..]), z = BinaryPrimitives.ReadUInt32LittleEndian(d[(o + 4)..]);
            for (int r = 31; r >= 0; r--)
            {
                z -= (((y << 4) ^ (y >> 5)) + y) ^ _b[r];
                y -= (((z << 4) ^ (z >> 5)) + z) ^ _a[r];
            }
            BinaryPrimitives.WriteUInt32LittleEndian(d[o..], y);
            BinaryPrimitives.WriteUInt32LittleEndian(d[(o + 4)..], z);
        }
        Tail(d[full..]);
    }

    static void Tail(Span<byte> t)
    {
        for (int i = 0; i < t.Length; i++) t[i] ^= (byte)((t.Length - i) ^ TailXor);
    }
}

/// <summary>The 64-byte greeting. The server speaks first and thereby picks both ciphers and the key.</summary>
static class Hello
{
    public const uint ProtocolMagic = 0xE62F7B30; // argument the client passes to net_client_create
    const int XteaSlot = 25, SlotCount = 27;

    public static byte[] Create()
    {
        var d = new uint[16];
        for (int i = 0; i < 16; i++) d[i] = (uint)Random.Shared.NextInt64(0, 1L << 32);
        d[0] = ToSlot(d[0]);
        d[1] = ToSlot(d[1]);
        d[d[1] % 14 + 2] = (ProtocolMagic | 0xC0000000) ^ d[1] ^ d[0];
        var b = new byte[64];
        for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(i * 4), d[i]);
        return b;
    }

    static uint ToSlot(uint v)
    {
        v &= 0x7FFFFFFF;
        return v - v % SlotCount + XteaSlot;
    }

    public static bool Check(ReadOnlySpan<byte> h)
    {
        uint d0 = BinaryPrimitives.ReadUInt32LittleEndian(h), d1 = BinaryPrimitives.ReadUInt32LittleEndian(h[4..]);
        uint c = BinaryPrimitives.ReadUInt32LittleEndian(h[(int)((d1 % 14 + 2) * 4)..]);
        return c == ((ProtocolMagic | 0xC0000000) ^ d1 ^ d0);
    }

    /// <summary>XOR-folds the greeting down to the key length.</summary>
    public static byte[] FoldKey(ReadOnlySpan<byte> h, int keyLen)
    {
        var k = new byte[keyLen];
        for (int i = 0; i < h.Length; i++) k[i % keyLen] ^= h[i];
        return k;
    }
}
