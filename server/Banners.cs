using System.Security.Cryptography;

namespace CloudriseReborn;

/// <summary>
/// The two advertising areas on the first page of the shop. The pictures are data/banners/top.png and bottom.png of the owner of the server,
/// a good with "banner": 1 (top) or 2 (bottom) in shop.json is tried on by a click. The client asks for a picture it does not know in pieces.
/// </summary>
sealed class Banners(string dataDir)
{
    public const string Folder = "banners";
    public const int Piece = 32768, MostBytes = 2_000_000;
    static readonly string[] Places = ["top", "bottom"];

    byte[]? Read(int place)
    {
        var file = new FileInfo(Path.Combine(dataDir, Folder, Places[place - 1] + ".png"));
        try { return file is { Exists: true, Length: > 0 and <= MostBytes } ? File.ReadAllBytes(file.FullName) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    // The client keeps a picture by its name until it is started again, so another content needs another name.
    static string Name(int place, byte[] picture) => $"cr_front{place}_{Convert.ToHexStringLower(SHA256.HashData(picture).AsSpan(0, 6))}";

    /// <summary>The list of message 140 for a body. Without a picture the area stays as it is, without a good nothing happens on a click.</summary>
    public LuaTable List(Mall mall, int body, DateTime now)
    {
        var list = new LuaTable();
        for (int place = 1; place <= Places.Length; place++)
        {
            if (Read(place) is not { } picture) continue;
            var entry = new LuaTable().Set("position", place).Set("image", Name(place, picture));
            var good = mall.Goods.FirstOrDefault(g => g.Banner == place && g.IsOnSale(now) && (g.Mount != 0 || (Mall.All[g.Exterior].Bodies >> body & 1) == 1));
            // "link" is the tab, "show_goods" one good for each of the three bodies.
            if (good is not null) entry.Set("link", Mall.TabOf(good)).Set("show_goods", $"{good.Id}#{good.Id}#{good.Id}");
            list.Array.Add(entry);
        }
        return list;
    }

    /// <summary>One piece of a picture, counted from 0, and whether it is the last. Null if there is no picture of this name.</summary>
    public (byte[] Data, bool Last)? Part(string name, long index)
    {
        for (int place = 1; place <= Places.Length; place++)
            if (Read(place) is { } picture && Name(place, picture) == name && index >= 0 && index <= (picture.Length - 1) / Piece)
            {
                int from = (int)index * Piece, length = Math.Min(Piece, picture.Length - from);
                return (picture.AsSpan(from, length).ToArray(), from + length == picture.Length);
            }
        return null;
    }
}
