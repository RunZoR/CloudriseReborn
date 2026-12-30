using System.IO.Compression;
using System.Text;

namespace CloudriseReborn;

/// <summary>The game pack a server without the game makes its data from.</summary>
static partial class SelfTest
{
    static void Packs(string dir)
    {
        var file = Path.Combine(dir, "try", "game.pack");
        var big = new byte[300_000];
        new Random(7).NextBytes(big);
        byte[] Of(string name) => name switch { "asset/maps/A1/x.xml" or "data/twice.tab" => "same"u8.ToArray(), "asset/hmaps/a/0_0.block" => big, _ => throw new InvalidDataException(name) };
        void Write() => GamePack.Write(file, "12 34", [("asset/maps/A1/x.xml", GamePack.State.In), ("data/twice.tab", GamePack.State.In), ("asset/hmaps/a/0_0.block", GamePack.State.In),
            ("asset/a.dds", GamePack.State.Left), ("asset/secret.xml", GamePack.State.Closed)], Of, "program"u8.ToArray());
        Write();
        Expect(!File.Exists(file + ".part") && Content.IndexOf(file) == "12 34", "game pack: complete, and it names the game it was made from");
        using (var archive = new ClientArchive(file))
        {
            Expect(archive.Files.Count() == 5 && archive.Maps().SetEquals(["a1"]) && Encoding.UTF8.GetString(archive.GameProgram()!) == "program", "game pack: lists every file of the game and has its program");
            Expect(archive.Read("ASSET/maps/a1/x.xml").AsSpan().SequenceEqual("same"u8) && archive.Read("data/twice.tab").AsSpan().SequenceEqual("same"u8) && archive.Read("asset/hmaps/a/0_0.block").AsSpan().SequenceEqual(big), "game pack: files come out as they went in");
            Expect(!archive.Has("asset/secret.xml") && !archive.Has("nothing") && archive.Fault is null, "game pack: what the game itself cannot read is no fault");
            Expect(!archive.Has("asset/a.dds") && archive.Fault!.Contains("asset/a.dds"), "game pack: a file that was left out is reported");
        }
        using (var zip = ZipFile.OpenRead(file)) Expect(zip.Entries.Count(e => e.FullName.StartsWith("files/", StringComparison.Ordinal)) == 3, "game pack: equal files are in it once");

        Expect(GamePack.Check(file) == 0, "game pack: the check accepts a good one");
        var bytes = File.ReadAllBytes(file);
        bytes[bytes.Length / 2] ^= 1; // in the middle of the large file
        File.WriteAllBytes(file, bytes);
        using (var archive = new ClientArchive(file))
        {
            bool read = true;
            try { archive.Read("asset/hmaps/a/0_0.block"); } catch (InvalidDataException) { read = false; }
            Expect(!read && archive.Fault!.Contains("damaged"), "game pack: a damaged file is reported");
        }
        Expect(GamePack.Check(file) == 1, "game pack: the check finds the damage");
        File.WriteAllBytes(file, bytes[..^100]);
        Expect(GamePack.Check(file) == 1, "game pack: the check refuses one that was not copied completely");
    }
}
