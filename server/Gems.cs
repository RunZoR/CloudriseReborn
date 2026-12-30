namespace CloudriseReborn;

/// <summary>
/// Sockets and the gems in them. Which piece of equipment has which sockets, what a gem gives and how high it may be come from the client's tables.
/// The sockets follow from the kind of item alone, so nothing has to be stored for them: also a piece from before has them.
/// The senior gems of the client (a collection with effects that ran on the original server) are missing: their sockets are shown, but nothing fits.
/// </summary>
static class Gems
{
    public const int Insert = 239, InsertSenior = 547; // from the client
    public const int Inserted = 351;                   // to the client

    /// <summary>Amounts by gem level, beginning with 1. Slots and Vocations are bit masks.</summary>
    public sealed record Effect(string Prop, double[] Amounts, int Slots, int Vocations);
    /// <summary>What one level of a gem asks for: the level of the player and of the equipment, and the highest level of the player at which it still works.</summary>
    public sealed record Rule(int FromLevel, int EquipLevel, int LastLevel, int Vocations);
    /// <summary>Type is the bit in the mask of a socket.</summary>
    public sealed record Gem(int Type, Rule[] Levels, Effect[] Effects);

    /// <summary>
    /// Items: item to gem and level. Sockets: piece of equipment to the number of a list of masks. Most: the highest gem level of a piece, without an entry any level goes in.
    /// </summary>
    public sealed record File(Dictionary<int, Gem> Gems, Dictionary<int, int[]> Items, long[][] SocketLists, Dictionary<int, int> Sockets, Dictionary<int, int> Most);

    static readonly File Data = Content.Load<File>("gems.json");
    /// <summary>Every item that is a gem.</summary>
    public static IReadOnlyCollection<int> All => Data.Items.Keys;
    /// <summary>Every piece of equipment with a socket.</summary>
    public static IReadOnlyCollection<int> Pieces => Data.Sockets.Keys;

    /// <summary>The masks of the sockets of a piece of equipment, none for most.</summary>
    public static long[] SocketsOf(int tid) => Data.Sockets.TryGetValue(tid, out int list) ? Data.SocketLists[list] : [];
    public static int MostOf(int tid) => Data.Most.GetValueOrDefault(tid);
    public static (int Id, int Level, Gem Gem)? Of(int item) => Data.Items.GetValueOrDefault(item) is [var id, var level] && Data.Gems.GetValueOrDefault(id) is { } g && level >= 1 && level <= g.Levels.Length ? (id, level, g) : null;

    /// <summary>What comes out of a socket when the piece is taken apart: above level 3 the client promises a gem one level lower.</summary>
    public static int Recovered(int item) => Of(item) is not { } g ? 0 : g.Level <= 3 ? item : Data.Items.Where(i => i.Value[0] == g.Id && i.Value[1] == g.Level - 1).Select(i => i.Key).DefaultIfEmpty(0).Min();

    /// <summary>Whether the gem goes into this socket (from 0) of the piece, by the rules of the client's CanSocketJuniorGem.</summary>
    public static bool Fits(int gem, int tid, int socket) => Of(gem) is { } g && socket >= 0 && SocketsOf(tid) is var all && socket < all.Length
        && (all[socket] & 1L << g.Gem.Type) != 0 && (MostOf(tid) is var most && most <= 0 || g.Level <= most);

    /// <summary>What a gem gives in this piece, for a character of this class and level. Nothing if it does not work for it.</summary>
    public static IEnumerable<Equips.Value> ValuesOf(int gem, int tid, int vocation, int ownLevel)
    {
        if (Of(gem) is not { } g || Items.Of(tid) is not { } t || Equips.Of(tid) is not { } k) yield break;
        var rule = g.Gem.Levels[g.Level - 1];
        if (ownLevel < rule.FromLevel || ownLevel > rule.LastLevel || k.Level < rule.EquipLevel || (rule.Vocations & 1 << vocation) == 0) yield break;
        int slot = t.Slots & -t.Slots; // the client goes by the first slot of the piece
        foreach (var e in g.Gem.Effects)
            if ((e.Slots & slot) != 0 && (e.Vocations & 1 << vocation) != 0 && g.Level <= e.Amounts.Length && e.Amounts[g.Level - 1] is > 0 and var amount)
                yield return new(e.Prop, amount, 1, "", "", "", 0, 0);
    }

    /// <summary>The gems as they are stored with a piece: the item in each socket, "67110865,0". Unknown ones become empty sockets.</summary>
    public static int[] Parse(string text) => [.. text.Split(',').Take(8).Select(x => int.TryParse(x, out int item) && Of(item) is not null ? item : 0)];
    public static string Text(IEnumerable<int> items) => string.Join(",", items).TrimEnd('0', ',') is "" ? "" : string.Join(",", items);
}
