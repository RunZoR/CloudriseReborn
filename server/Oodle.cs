using System.Runtime.InteropServices;

namespace CloudriseReborn;

/// <summary>
/// Stream compression for server-to-client data. Uses the oo2core_6_win64.dll that ships with the
/// installed client; the DLL is loaded from there and not copied into this project.
/// Without the DLL (on Linux, or where the game is not installed) packets go out as they are: Oodle itself leaves a packet alone when
/// packing gains nothing, as with every short one, and the client sees that from the equal lengths.
/// </summary>
static unsafe class Oodle
{
    const string Dll = "oo2core_6_win64.dll";
    const int HtBits = 19, DictSize = 0x100000;

    [DllImport(Dll)] static extern nint OodleNetwork1TCP_State_Size();
    [DllImport(Dll)] static extern nint OodleNetwork1_Shared_Size(int htbits);
    [DllImport(Dll)] static extern void OodleNetwork1_Shared_SetWindow(void* shared, int htbits, void* window, int size);
    [DllImport(Dll)] static extern void OodleNetwork1TCP_Train(void* state, void* shared, void** packets, int* sizes, int count);
    [DllImport(Dll)] static extern void OodleNetwork1TCP_State_InitAsCopy(void* state, void* from);
    [DllImport(Dll)] static extern nint OodleNetwork1TCP_Encode(void* state, void* shared, void* raw, nint rawLen, void* comp);
    [DllImport(Dll)] static extern int OodleNetwork1TCP_Decode(void* state, void* shared, void* comp, nint compLen, void* raw, nint rawLen);
    [DllImport(Dll)] static extern nint OodleNetwork1_CompressedBufferSizeNeeded(nint rawLen);
    [DllImport(Dll)] static extern int OodleNetwork1_SelectDictionaryFromPackets_Trials(void* dict, int dictSize, int htbits,
        void** train, int* trainSizes, int trainCount, void** test, int* testSizes, int testCount, int a, double pct, int trials);

    [DllImport(Dll)] static extern nint OodleLZ_Decompress(void* comp, nint compLen, void* raw, nint rawLen, int fuzzSafe, int checkCrc, int verbosity,
        void* decBuf, nint decBufSize, void* callback, void* userData, void* scratch, nint scratchSize, int threadPhase);

    /// <summary>One block of the client's data archive.</summary>
    public static void Decompress(ReadOnlySpan<byte> comp, Span<byte> raw)
    {
        nint n;
        fixed (byte* c = comp, r = raw) n = OodleLZ_Decompress(c, comp.Length, r, raw.Length, 1, 0, 0, null, 0, null, null, null, 0, 3);
        if (n != raw.Length) throw new InvalidDataException("oodle: archive block is damaged");
    }

    static void* _shared, _initial;
    static nint _stateSize;
    static bool Packs => _shared != null;

    /// <summary>
    /// gate_dictionary.bin is not part of this client installation. In that case the client builds a
    /// stand-in dictionary from a single zero byte; the same calls are repeated here.
    /// </summary>
    public static void Init(string binDir)
    {
        var path = Path.Combine(binDir, Dll);
        if (!File.Exists(path)) throw new FileNotFoundException($"{Dll} nicht gefunden: {path}");
        var lib = NativeLibrary.Load(path);
        NativeLibrary.SetDllImportResolver(typeof(Oodle).Assembly, (name, _, _) => name == Dll ? lib : 0);

        _stateSize = OodleNetwork1TCP_State_Size();
        var dict = NativeMemory.AllocZeroed(DictSize);
        _shared = NativeMemory.AlignedAlloc((nuint)OodleNetwork1_Shared_Size(HtBits), 64);
        _initial = NativeMemory.AlignedAlloc((nuint)_stateSize, 64);

        var zero = (byte*)NativeMemory.AllocZeroed(16);
        void* packet = zero;
        int size = 1;
        OodleNetwork1_SelectDictionaryFromPackets_Trials(dict, DictSize, HtBits, &packet, &size, 1, &packet, &size, 1, 1, 100.0, 1);
        OodleNetwork1_Shared_SetWindow(_shared, HtBits, dict, DictSize);
        packet = zero; size = 1;
        OodleNetwork1TCP_Train(_initial, _shared, &packet, &size, 1);
    }

    /// <summary>Compression state of one connection and one direction.</summary>
    public sealed class Stream : IDisposable
    {
        void* _state;
        public Stream()
        {
            if (!Packs) return;
            _state = NativeMemory.AlignedAlloc((nuint)_stateSize, 64);
            OodleNetwork1TCP_State_InitAsCopy(_state, _initial);
        }

        public byte[] Encode(ReadOnlySpan<byte> raw)
        {
            if (_state == null) return raw.ToArray();
            var o = new byte[OodleNetwork1_CompressedBufferSizeNeeded(raw.Length)];
            nint n;
            fixed (byte* r = raw, c = o) n = OodleNetwork1TCP_Encode(_state, _shared, r, raw.Length, c);
            return o.AsSpan(0, (int)n).ToArray();
        }

        public byte[] Decode(ReadOnlySpan<byte> comp, int rawLen)
        {
            if (_state == null) return comp.Length == rawLen ? comp.ToArray() : throw new InvalidDataException("oodle: packed data without the DLL");
            var o = new byte[rawLen];
            int ok;
            fixed (byte* c = comp, r = o) ok = OodleNetwork1TCP_Decode(_state, _shared, c, comp.Length, r, rawLen);
            return ok != 0 ? o : throw new InvalidDataException("oodle: decode failed");
        }

        public void Dispose()
        {
            if (_state != null) NativeMemory.AlignedFree(_state);
            _state = null;
        }
    }
}
