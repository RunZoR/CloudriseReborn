namespace CloudriseReborn;

/// <summary>Login, the characters of an account and what a new one begins with.</summary>
sealed partial class Game
{
    async Task<bool> CharacterMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 402: // client reports "connected": server lists
                // The client shows the name from the second list, the group. The first one is only used if that is missing.
                await c.Send(stop, 495, new LuaTable().Set(ServerId, Config.Now.ServerName), new LuaTable().Set(ServerId, Config.Now.RealmName),
                    new LuaTable().Set(ServerId, new LuaTable().Set("rid", ServerId).Set("sid", ServerId).Set("gid", ServerId)),
                    new LuaTable(1), ServerId, ServerId);
                break;
            case 292: // character list
                await SendActors(c, stop);
                break;
            case 304: // create character
                await Create(c, a.FirstOrDefault() as LuaTable, stop);
                break;
            case 166: // delete character
            {
                long gone = At(a, 0) ?? 0;
                var contacts = _store.Contacts(gone); // the database takes them away together with the character
                if (Load(c.Account).Any(x => Pid(x) == gone) && _auction.Trades(gone)) await c.Send(stop, Mail.Error, AuctionHouse.Unfinished);
                if (!Load(c.Account).Exists(x => Pid(x) == gone)) { c.Log("Character is not deleted: unknown"); await SendActors(c, stop); break; }
                bool deleted = _guilds.Forget(c, gone, () => _auction.Delete(gone, () => _mail.Forget(gone, () =>
                {
                    lock (_lock)
                    {
                        if (gone == 0 || _holders.ContainsKey(gone) || Load(c.Account).Find(x => Pid(x) == gone) is not { } actor) return false;
                        _store.Delete(gone);
                        if (actor["prop_base_name"] is string name) CountName(name, -1);
                        return true;
                    }
                })));
                if (deleted) { _teams.Forget(gone); _friends.Forget(gone, contacts); }
                else c.Log("Character is not deleted: unknown or in the game right now");
                await SendActors(c, stop);
                break;
            }
            case 10:
            {
                var actor = Load(c.Account).Find(x => Equals(x["pid"], a.FirstOrDefault()));
                if (actor is null) { c.Log("The chosen character is not saved"); break; }
                if (c.Selected is not null) LeaveWorld(c); // it did not say that it leaves the character before
                while (true)
                {
                    Connection? same;
                    lock (_lock) if ((same = _holders.GetValueOrDefault(Pid(actor))) is null) { _holders[Pid(actor)] = c; break; }
                    OnDisconnect(same); // saves and lets go
                    same.Kick("the character signed in a second time");
                }
                lock (_lock)
                {
                    // The other connection can no longer save. What it saved last is what counts.
                    actor = Load(c.Account).Find(x => Equals(x["pid"], a[0]));
                    if (actor is null) { _holders.Remove((long)a[0]!); break; }
                    c.Selected = actor;
                }
                await GoTo(c, StartingPlace(actor), stop);
                break;
            }
            default:
                return false;
        }
        return true;
    }

    /// <summary>Who logs in with this ticket. Null if nobody may.</summary>
    public (string Account, bool Admin)? Admit(string ticket, string account, System.Net.IPAddress from)
    {
        if (accounts is null) return System.Net.IPAddress.IsLoopback(from) ? (account.Length == 0 ? Accounts.OwnerName : account, true) : null; // never for another computer, whatever the settings say
        return accounts.Redeem(ticket, account, from) is { } e ? (e.Name, e.Admin) : null;
    }

    public Task OnLogin(Connection c, CancellationToken stop)
    {
        lock (_world)
        {
            // A revocation may have landed between ticket redemption and this connection becoming visible.
            if (c.Admin && accounts is not null && accounts.Find(c.Account) is not { Admin: true, Banned: false }) c.DropAdmin();
            _signedIn.Add(c);
        }
        // 414 = PROTOG2C_SET_NET_CONNECTED
        return c.Send(stop, 414, (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow).TotalSeconds,
            new LuaTable().Set("times_remain", 0).Set("coins_remain", 0).Set("bind_coins_remain", 0).Set("cards_endtime", 0), Uid);
    }

    Task SendActors(Connection c, CancellationToken stop)
    {
        var list = Load(c.Account);
        var wallet = Wallet.From(_store.LoadAccount(c.Account));
        foreach (var x in list)
        {
            var outfit = SavedOutfit(x, wallet);
            x.Hash.RemoveAll(kv => IStorage.Parts.Contains(kv.Key));
            outfit.Show(x);
        }
        return c.Send(stop, 228, list.LastOrDefault()?["pid"], new LuaTable(list.ToArray<object?>()), new LuaTable().Set("billing_gap", new LuaTable()));
    }

    /// <summary>What a character wears that is not in the game right now.</summary>
    static World.Outfit SavedOutfit(LuaTable actor, Wallet wallet)
    {
        var bag = Bag.From(actor[ItemKey] as LuaTable, actor["prop_base_vocation"] is long v ? (int)v : 0);
        bag.Way = (int)Combat.MasteryOf(actor[IStorage.PreferenceKey] as LuaTable);
        return World.Outfit.From(bag, MallOf(wallet, actor));
    }

    async Task Create(Connection c, LuaTable? wish, CancellationToken stop)
    {
        if (wish?["prop_base_name"] is not string { Length: > 0 and <= 40 } name || name.Any(ch => char.IsControl(ch) || ch is '<' or '>') || string.IsNullOrWhiteSpace(name) || wish["prop_base_vocation"] is not long way || !Combat.IsClass(way))
        {
            c.Log("Creation without a valid name or class refused");
            return;
        }
        var actor = new LuaTable();
        actor.Set("prop_base_name", name.Trim());
        foreach (var (k, v) in wish.Hash) if (k is string and not ("pid" or "slot" or "prop_base_name") && !IStorage.Parts.Contains(k)) actor.Set(k, v);
        try { Pickle.PackUpTo(MostActorData, actor); }
        catch (InvalidDataException) { c.Log("Creation with too much data refused"); return; }
        lock (_lock)
        {
            if (!_names.ContainsKey(NameKey(name)))
            {
                var list = Load(c.Account);
                if (list.Count >= MostActors) { c.Log("Creation refused: too many characters"); return; }
                actor.Set("pid", NextPid()).Set("slot", (long)list.Count + 1);
                var saved = new LuaTable();
                saved.Hash.AddRange(actor.Hash);
                _store.Add(c.Account, Complete(saved));
                SavedOutfit(saved, Wallet.From(_store.LoadAccount(c.Account))).Show(actor);
                CountName(name, 1);
            }
        }
        if (actor["pid"] is null) await c.Send(stop, 270, 5391046069930669593L); // ActorCreate/CreatePanel: name already taken
        else await c.Send(stop, 628, actor);
    }

    // Older saves can have several owners. Keep the name reserved until the last one is deleted.
    readonly Dictionary<string, int> _names = new(StringComparer.OrdinalIgnoreCase);
    static string NameKey(string name) => name.Trim().Normalize();
    void CountName(string name, int change)
    {
        var key = NameKey(name);
        int count = _names.GetValueOrDefault(key) + change;
        if (count > 0) _names[key] = count; else _names.Remove(key);
    }

    const int MostActors = 20, MostActorData = 0x10000;
    static long Pid(LuaTable actor) => actor["pid"] is long p ? p : 0;
    long _lastPid; // under _lock. The id of a character is also its id in the world
    long NextPid() => _lastPid = Math.Max(_lastPid, _store.LastId()) + 1; // somebody may have added one in the database

    /// <summary>
    /// Adds the parts a character does not have yet: new ones, and old ones from before there were items or levels.
    /// So everything stands in the database from the beginning.
    /// </summary>
    public static LuaTable Complete(LuaTable actor)
    {
        int vocation = actor["prop_base_vocation"] is long v ? (int)v : 0;
        if (actor[ItemKey] as LuaTable is not { } items || items["level"] is null)
        {
            var bag = Bag.From(actor[ItemKey] as LuaTable, vocation);
            bag.CatchUp(Quests.State.From(actor[QuestKey] as LuaTable, vocation).Done.Where(Quests.All.ContainsKey).Select(id => Quests.All[id].Level));
            actor.Hash.RemoveAll(kv => Equals(kv.Key, ItemKey));
            actor.Set(ItemKey, bag.Save());
        }
        if (actor[PlaceKey] is null) actor.Set(PlaceKey, Travel.BirthOf(vocation).Save());
        return actor;
    }

    /// <summary>The saved place. Newer classes used to be put on map 5, where nothing is for them: without any quest yet they go home.</summary>
    static Place StartingPlace(LuaTable actor)
    {
        var saved = Place.From(actor[PlaceKey] as LuaTable);
        if (Travel.IsPlayground(saved.Map)) return Secluded.WayOut(null, null); // saved by a version that let him stay there
        int vocation = actor["prop_base_vocation"] is long v ? (int)v : 0;
        var quests = Quests.State.From(actor[QuestKey] as LuaTable, vocation);
        return saved.Map == Place.Birth.Map && quests.Done.Count == 0 && quests.Active.Count == 0 ? Travel.BirthOf(vocation) is var home && home.Map != saved.Map ? home : saved : saved;
    }

    public bool HasCharacters(string account) => _store.HasCharacters(account);
    List<LuaTable> Load(string account) => [.. _store.Load(account).Select(Honors.Dressed)];
}
