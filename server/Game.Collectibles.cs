namespace CloudriseReborn;

/// <summary>Collections in the game: from items, quests and hidden places. Read from modules/item/collection and addons/Collection/Treasure.</summary>
sealed partial class Game
{
    const int CollectionExperience = 261, RaiseCollection = 53;
    const int OpensBook = 7; // the reason in 277 with which the client opens a new book right away

    /// <summary>Whether a character has a collection, also one of those with a file of their own.</summary>
    internal static bool HasCollection(Connection c, int id) => id is Treasures.Compass or WorldBosses.Seal || (id == Spirits.Lantern ? HasLantern(c) : c.Collected?.Has(id) == true);

    static Collectibles.State CollectionsOf(Wallet wallet, LuaTable actor) => Collectibles.State.From(wallet, actor[IStorage.CollectionKey] as LuaTable, actor["prop_base_vocation"] is long v and >= 0 and < 31 ? (int)v : 0);

    /// <summary>In one go with the item that is gone, so neither is there twice after a crash.</summary>
    void SaveCollections(Connection c)
    {
        using (_store.Together())
        {
            Store(c, IStorage.CollectionKey, c.Collected!.Save());
            SaveWallet(c);
            if (c.Items is { } bag) Store(c, ItemKey, bag.Save());
        }
    }

    async Task<bool> CollectionMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg != RaiseCollection) return false;
        if (!c.InWorld || c.Collected is not { } own || At(a, 0) is not (> 0 and <= int.MaxValue and var id)) return true;
        if (!own.Raise((int)id)) { c.Log($"Collection {id} cannot be raised"); return true; }
        SaveCollections(c);
        await TellGrown(c, (int)id, stop);
        return true;
    }

    /// <summary>What the character should have by now. Listed: the client gets the whole list later. Back: also what earlier quests would have given.</summary>
    async Task GrantCollections(Connection c, CancellationToken stop, bool listed = false, bool back = false)
    {
        if (c.Collected is not { } own || c.Items is not { } bag || c.Quests is not { } s) return;
        int[] news = [.. Collectibles.Earned(s, bag, back).Distinct().Where(own.Add)];
        if (news.Length == 0) return;
        SaveCollections(c);
        c.Log($"Collections by quests and level: {string.Join(", ", news)}");
        foreach (int id in news) await TellCollected(c, id, 0, stop, listed);
        if (!back) await Biographies.Refresh(c, s, stop);
    }

    /// <summary>Listed: the whole list follows, so only the others of the account hear of it.</summary>
    async Task TellCollected(Connection c, int id, int reason, CancellationToken stop, bool listed = false)
    {
        if (!listed) await c.Send(stop, CollectionNew, id, c.Collected!.Record(id), reason);
        HideThing(c, id);
        if (id == Collectibles.Pearl && !listed) await Relearn(c, stop); // on arrival that comes later
        foreach (var o in Sharing(c, id))
        {
            o.Post(World.ScriptFrame, Pickle.Pack(CollectionNew, id, o.Collected!.Record(id), 0));
            HideThing(o, id);
        }
    }

    async Task TellGrown(Connection c, int id, CancellationToken stop)
    {
        var now = c.Collected!.Get(id)!.Value;
        await c.Send(stop, CollectionGrown, id, now.Level, now.Experience);
        // This one also tells the player that the next level can be taken
        if (!Collectibles.All[id].Grows) await c.Send(stop, CollectionExperience, id, now.Experience);
        foreach (var o in Sharing(c, id)) o.Post(World.ScriptFrame, Pickle.Pack(CollectionGrown, id, now.Level, now.Experience));
    }

    /// <summary>Other characters of the account in the game, if it is one they share.</summary>
    IEnumerable<Connection> Sharing(Connection c, int id) => !Collectibles.All[id].Shared || c.Mall is not { Wallet: var wallet } ? []
        : SignedIn().Where(o => o != c && o.InWorld && o.Mall?.Wallet == wallet && o.Collected?.Fits(id) == true);

    /// <summary>An item that holds a collection. False if it is none.</summary>
    async Task<bool> UseCollectionItem(Connection c, int place, int slot, CancellationToken stop)
    {
        var bag = c.Items!;
        if (bag.At(place, slot) is not { } item || Items.UseOf(item.Tid) is not { Collection: > 0 } use) return false;
        if (c.Collected is not { } own || !own.Takes(use)) // nothing is used up
        {
            bag.Refuse(place, slot);
            await Tell(c, c.Collected?.Has(use.Collection) == true || HasCollection(c, use.Collection) ? "You already have this collection." : "Your character cannot use this for a collection yet.", stop);
        }
        else if (bag.UseItem(place, slot) is not null)
        {
            bool isNew = own.Take(use);
            SaveCollections(c);
            c.Log($"Collection {use.Collection} {(isNew ? "is new" : "has grown")}");
            if (isNew) await TellCollected(c, use.Collection, Collectibles.All[use.Collection].Kind == Collectibles.Book ? OpensBook : 0, stop);
            else await TellGrown(c, use.Collection, stop);
            if (isNew && c.Quests is { } s) await Biographies.Refresh(c, s, stop);
        }
        await ItemNews(c, stop);
        return true;
    }

    // ---- hidden in the world ----

    /// <summary>What lies hidden on this map and is not collected yet. The compass points at it once the player switches it on, so nobody gets its buff unasked.</summary>
    void PresentThings(Connection c)
    {
        if (c.Place.Copy is not null || c.Collected is not { } own) return;
        foreach (var (id, at) in Collectibles.Hidden)
            if (at.Map == c.Place.Map && own.Fits(id) && !own.Has(id)) Present(c, Collectibles.ThingOf(id));
    }

    static void HideThing(Connection c, int id)
    {
        if (Collectibles.Hidden.ContainsKey(id) && Collectibles.ThingOf(id).Uid is var uid && c.Hide(uid)) c.Post(World.SyncLeave, World.Leave([uid]));
    }

    /// <summary>The player clicks something hidden. False if it is nothing of that kind.</summary>
    async Task<bool> HiddenTalk(Connection c, long uid, CancellationToken stop)
    {
        if (Collectibles.HiddenOf(uid) is not (> 0 and var id)) return false;
        var at = Collectibles.Hidden[id];
        bool Open() => Holds(c) && c.Place.Copy is null && c.Place.Map == at.Map && c.Collected is { } own && own.Fits(id) && !own.Has(id);
        bool Close() => Math.Pow(at.Place[0] - c.Place.X, 2) + Math.Pow(at.Place[1] - c.Place.Y, 2) < DigReach * DigReach && Math.Abs(at.Place[2] - c.Place.Z) < 300;
        if (!Open() || !Allowed(c, Close(), "hidden thing too far away")) return true;
        await Cast(c, DigTime, "Searching", async () =>
        {
            if (!Open() || !Allowed(c, Close(), "hidden thing too far away") || !c.Collected!.Add(id)) return false;
            SaveCollections(c);
            await TellCollected(c, id, Collectibles.All[id].Kind == Collectibles.Book ? OpensBook : 0, CancellationToken.None);
            c.Log($"Found collection {id} on map {at.Map}");
            if (c.Quests is { } s) await Biographies.Refresh(c, s, CancellationToken.None);
            return true;
        }, stop);
        return true;
    }
}
