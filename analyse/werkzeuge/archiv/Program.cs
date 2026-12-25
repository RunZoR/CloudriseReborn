// Reads the client's data archive. It only reads; no client file is changed.
//   archiv index <out>          list of all files: "sha1 TAB path"
//   archiv get <path> <out>     unpacks one file, e.g. data/caches/all_tables.new_cache
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

const string Dll = "oo2core_6_win64.dll";
var client = Environment.GetEnvironmentVariable("CLOUDRISE_CLIENT") ?? Remembered() ?? throw new Exception("Spielordner unbekannt: einmal den Server starten oder CLOUDRISE_CLIENT setzen");
static string? Remembered()
{
    for (var d = new DirectoryInfo(Environment.CurrentDirectory); d is not null; d = d.Parent)
        if (Path.Combine(d.FullName, "data", "client-path.txt") is var f && File.Exists(f)) return File.ReadAllText(f).Trim();
    return null;
}
var data = Path.Combine(client, "data");
NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (n, _, _) => n == Dll ? NativeLibrary.Load(Path.Combine(client, "bin64", Dll)) : 0);

if (args is ["index", var o1]) { File.WriteAllBytes(o1, Unpack(File.ReadAllBytes(Path.Combine(data, "_index")))); return 0; }
if (args is ["get", var name, var o2])
{
    var line = Encoding.UTF8.GetString(Unpack(File.ReadAllBytes(Path.Combine(data, "_index")))).Split('\n').FirstOrDefault(l => l.TrimEnd('\r').EndsWith("\t" + name));
    if (line is null) { Console.Error.WriteLine("Nicht im Index: " + name); return 1; }
    var sha = Convert.FromHexString(line.Split('\t')[0]);
    foreach (var f in Directory.GetFiles(data, "data*"))
    {
        // Head of each dataNNN: "ZFS\0", size, ..., then 32 bytes per file: sha1, u32 offset, u32 packed size, u32 other
        using var s = File.OpenRead(f);
        var head = new byte[Math.Min(s.Length, 1 << 20)];
        s.ReadExactly(head);
        int i = head.AsSpan().IndexOf(sha);
        if (i < 0) continue;
        var packed = new byte[BitConverter.ToUInt32(head, i + 24)];
        s.Position = BitConverter.ToUInt32(head, i + 20);
        s.ReadExactly(packed);
        var raw = Unpack(packed);
        File.WriteAllBytes(o2, raw);
        Console.WriteLine($"{name}: {Path.GetFileName(f)}, {raw.Length} Bytes");
        return 0;
    }
    Console.Error.WriteLine("In keinem Archivteil gefunden");
    return 1;
}
Console.Error.WriteLine("archiv index <Ziel> | archiv get <Pfad im Archiv> <Ziel>");
return 1;

// u32 raw size, ... , from 0x20 one u32 per block with its packed size, then per block: u32 raw size, Oodle data
static byte[] Unpack(byte[] d)
{
    int raw = BitConverter.ToInt32(d, 0), blocks = (raw + 524287) / 524288, o = 0x20 + 4 * blocks;
    using var r = new MemoryStream(raw);
    for (int i = 0; i < blocks; i++)
    {
        int size = BitConverter.ToInt32(d, 0x20 + 4 * i), want = BitConverter.ToInt32(d, o);
        var block = d[(o + 4)..(o + size)];
        var b = new byte[want];
        if (OodleLZ_Decompress(block, block.Length, b, want, 1, 0, 0, 0, 0, 0, 0, 0, 0, 3) != want) throw new InvalidDataException("Block " + i);
        r.Write(b);
        o += size;
    }
    return r.ToArray();
}

[DllImport(Dll)]
static extern long OodleLZ_Decompress(byte[] c, long cl, byte[] r, long rl, int fuzz, int crc, int verbose, nint a, long b, nint cb, nint cc, nint d, long ds, int phase);
