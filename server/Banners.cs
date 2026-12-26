using System.Buffers.Binary;
using System.Security.Cryptography;

namespace CloudriseReborn;

/// <summary>
/// The two advertising areas on the first page of the shop. The pictures are data/banners/top.png and bottom.png of the owner of the server,
/// a good with "banner": 1 (top) or 2 (bottom) in shop.json is tried on by a click. The client asks for a picture it does not know in pieces.
/// </summary>
sealed class Banners(string dataDir)
{
    public const string Folder = "banners";
    public const int Piece = 24576, MostBytes = 2_000_000; // a multiple of 3, so the pieces in base64 join to the base64 of the whole
    public static readonly string[] Places = ["top", "bottom"];
    public static (int Width, int Height) Size(int place) => (462, place == 1 ? 230 : 140);

    /// <summary>A whole PNG of exactly the size of the area. Only the frame of the file is looked at, not the picture in it.</summary>
    public static bool Fits(ReadOnlySpan<byte> png, int place) => png.Length is >= 57 and <= MostBytes
        && png[..16].SequenceEqual((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52])
        && BinaryPrimitives.ReadInt32BigEndian(png[16..]) == Size(place).Width && BinaryPrimitives.ReadInt32BigEndian(png[20..]) == Size(place).Height
        && png[^12..].SequenceEqual((ReadOnlySpan<byte>)[0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82]);

    public byte[]? Read(int place)
    {
        var file = new FileInfo(Path.Combine(dataDir, Folder, Places[place - 1] + ".png"));
        try { return file is { Exists: true, Length: > 0 and <= MostBytes } ? File.ReadAllBytes(file.FullName) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    // The client keeps a picture by its name until it is started again, so another content needs another name.
    static string Name(int place, byte[] picture) => $"cr_front{place}_{Convert.ToHexStringLower(SHA256.HashData(picture).AsSpan(0, 6))}";

    /// <summary>The list of message 140 for a body. Without a picture the area stays as it is, without a good nothing happens on a click.</summary>
    public LuaTable List(Mall mall, int body, DateTime now, ShopSettings? settings = null)
    {
        var list = new LuaTable();
        for (int place = 1; place <= Places.Length; place++)
        {
            if ((settings ?? new()).Off(place) || Read(place) is not { } picture) continue;
            var entry = new LuaTable().Set("position", place).Set("image", Name(place, picture));
            // A piece made for this body goes before one that fits everybody.
            var good = mall.Goods.Where(g => g.Banner == place && g.IsOnSale(now) && (Bodies(g) >> body & 1) == 1).OrderBy(g => int.PopCount(Bodies(g))).FirstOrDefault();
            // "link" is the tab, "show_goods" one good for each of the three bodies.
            if (good is not null) entry.Set("link", Mall.TabOf(good)).Set("show_goods", $"{good.Id}#{good.Id}#{good.Id}");
            list.Array.Add(entry);
        }
        return list;
    }

    static int Bodies(Mall.Good g) => g.Mount != 0 ? 14 : Mall.All[g.Exterior].Bodies;

    /// <summary>One piece of a picture, counted from 0, and whether it is the last. Null if there is no picture of this name.
    /// The client joins the pieces and reads them as base64.</summary>
    public (string Data, bool Last)? Part(string name, long index)
    {
        for (int place = 1; place <= Places.Length; place++)
            if (Read(place) is { } picture && Name(place, picture) == name && index >= 0 && index <= (picture.Length - 1) / Piece)
            {
                int from = (int)index * Piece, length = Math.Min(Piece, picture.Length - from);
                return (Convert.ToBase64String(picture, from, length), from + length == picture.Length);
            }
        return null;
    }
}
