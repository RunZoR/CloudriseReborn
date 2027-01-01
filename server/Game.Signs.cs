namespace CloudriseReborn;

/// <summary>
/// The signs above the NPCs, for new, running and finished quests. The client has room for 36 of them (addons/ActorHeadMarks), and whoever comes first gets one, also at the far end
/// of the map: on the busiest map there were 41, so some NPCs close by had none. That is why only the nearest ones get theirs, and why they change while the player walks.
/// Merchants and others with a mark of their own need part of that room too.
/// </summary>
sealed partial class Game
{
    internal static int MostSigns = 16;
    internal static int SignsEvery { get => OwnSignsEvery.Now; set => OwnSignsEvery.Now = value; } // milliseconds
    static readonly Setting<int> OwnSignsEvery = new(2000);
    const double SignsAfter = 1500; // 15 metres

    /// <summary>What a client has been told. All: there are so few on the map that nothing changes by walking.</summary>
    public sealed record SignsTold(Place From, long At, IReadOnlyDictionary<long, int> Signs, bool All);

    SignsTold LookForSigns(Connection c, Quests.State q)
    {
        // A map full of NPCs asks for each of them within a moment.
        if (c.SignsTold is { } known && known.From == c.Place && Environment.TickCount64 - known.At < 300) return known;
        return NewSigns(c, q);
    }

    SignsTold NewSigns(Connection c, Quests.State q)
    {
        var at = c.Place;
        double Way(Quests.Npc n) => (n.X - at.X) * (n.X - at.X) + (n.Y - at.Y) * (n.Y - at.Y) + (n.Z - at.Z) * (n.Z - at.Z);
        var all = Quests.Signed(q, at.Map);
        return c.SignsTold = new(at, Environment.TickCount64, all.OrderBy(n => Way(n.Npc)).Take(MostSigns).ToDictionary(n => n.Npc.Uid, n => n.Sign), all.Count <= MostSigns);
    }

    /// <summary>The player has walked: others are the nearest now.</summary>
    void WalkOnSigns(Connection c)
    {
        if (c.SignsTold is not { All: false } told || c.Quests is not { } q || !c.InWorld || Environment.TickCount64 - told.At < SignsEvery) return;
        if (told.From.Map == c.Place.Map && Math.Abs(told.From.X - c.Place.X) + Math.Abs(told.From.Y - c.Place.Y) + Math.Abs(told.From.Z - c.Place.Z) < SignsAfter) return;
        var now = NewSigns(c, q).Signs;
        if (told.From.Map != c.Place.Map) return; // the client asks for those of a new map itself
        var news = new LuaTable();
        foreach (long uid in told.Signs.Keys) if (!now.ContainsKey(uid)) news.Set(uid, 0L);
        foreach (var (uid, sign) in now) if (told.Signs.GetValueOrDefault(uid) != sign) news.Set(uid, (long)sign);
        if (news.Hash.Count > 0) c.Post(World.ScriptFrame, Pickle.Pack(Quests.Signs, news));
    }
}
