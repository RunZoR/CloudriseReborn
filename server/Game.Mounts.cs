namespace CloudriseReborn;

/// <summary>Mounts: unlocking, the list under Skills, favourites, getting on and off. Read from modules/item/collection, modules/traffic/ride and addons/SkillBook/Ride.</summary>
sealed partial class Game
{
    const int CollectionClear = 713, CollectionAll = 587, CollectionReady = 471, CollectionNew = 277;

    async Task<bool> MountMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 85 when c.InWorld && c.Mounts is { } own && At(a, 0) is { } id: // use a collection, by the window or the mount key
            {
                if (await UseElixir(c, a[0], stop)) break;
                long pid = Pid(c.Selected!);
                if (id == Spirits.Lantern) { await UseLantern(c, stop); break; }
                if (id == Treasures.Compass) { await UseCompass(c, stop); break; }
                if (id == WorldBosses.Seal) { await Tell(c, "The bosses with a bounty stand in the open here. The seal shows them on the map.", stop); break; }
                if (!Allowed(c, c.Watch.Casts.Take(), "too many skills at once")) break;
                if (id == Collectibles.Pearl && c.Collected?.Has(Collectibles.Pearl) == true) { await Tell(c, "This collection works by itself.", stop); break; }
                if (id <= int.MaxValue && c.Collected?.Has((int)id) == true) { await Tell(c, "This collection has no effect on this server yet.", stop); break; } // the client opens books itself
                // The mount key sends one of the favourites at random, also to get off.
                if (_fight.Dismount(pid)) break;
                if (id is < 1 or > int.MaxValue || !own.Has((int)id) || !own.Fits((int)id)) { c.Log($"Mount {id} does not belong to the character"); break; }
                var mount = Mounts.All[(int)id];
                if (!Allowed(c, c.Items!.Level >= mount.Level, $"Mount {id} needs a higher level")) break;
                c.Log(_fight.Mount(pid, mount) ? $"Mounted mount {id}{(_fight.HasWings(pid) ? ", can take off" : !mount.Flies ? ", cannot fly" : !Mounts.CanFlyOn(c.Place.Map) ? ", no flying on this map" : ", flying not learned")}" : $"Mount {id}: not possible in combat or when dead");
                break;
            }
            case 96 when c.InWorld && At(a, 0) is { } uid: // ends a buff by hand, the mount key does it while the player moves
                if (!_fight.EndByHand(Pid(c.Selected!), uid)) c.Log($"Buff {uid} cannot be ended by hand");
                break;
            case 167 when c.InWorld && c.Mounts is { } own && At(a, 0) is { } id: // favourite or not
                if (!own.Toggle((int)Math.Clamp(id, 0, int.MaxValue))) break;
                SaveMounts(c);
                await SendFavourites(c, stop);
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>Flying comes with a quest, see Mounts.Lessons, also for those who did it long ago. True if something has changed.</summary>
    bool LearnToFly(Connection c)
    {
        if (c.Mounts is not { } own || c.Quests is not { } quests) return false;
        bool may = own.Gift || Mounts.Lessons.Overlaps(quests.Done), news = may != own.MayFly;
        own.MayFly = may;
        _fight.LetFly(Pid(c.Selected!), may);
        if (news) c.Log(may ? "May fly" : "May not fly");
        return news;
    }

    /// <summary>A mount for good.</summary>
    async Task UnlockMount(Connection c, int id, CancellationToken stop)
    {
        if (c.Mounts is not { } own || !own.Unlock(id)) return;
        SaveWallet(c);
        SaveMounts(c);
        c.Log($"Mount {id} unlocked");
        await Achieve(c, d => d.Reach(Achievements.Mounts, own.Ids.Count()), stop);
        await TellMount(c, id, stop);
        TellSiblings(c, [], [id]);
    }

    static async Task TellMount(Connection c, int id, CancellationToken stop)
    {
        await c.Send(stop, CollectionNew, id, c.Mounts!.Record(id), 0);
        await SendFavourites(c, stop);
    }

    static async Task SendMounts(Connection c, CancellationToken stop)
    {
        await c.Send(stop, CollectionClear);
        c.LanternTold = HasLantern(c);
        await c.Send(stop, CollectionAll, new LuaTable([.. c.Mounts!.List().Array, .. Gestures.List(), SealOf(c.Items!), CompassOf(c.Items!), .. c.LanternTold ? (object?[])[LanternOf(c.Items!)] : [], .. c.Collected?.List() ?? []]));
        await c.Send(stop, CollectionReady);
    }

    static Task SendFavourites(Connection c, CancellationToken stop) => c.SendFrame(World.SyncUpdate, World.FavouriteMounts(Pid(c.Selected!), c.Mounts!), stop);

    void SaveMounts(Connection c) => Store(c, IStorage.MountKey, c.Mounts!.Save());

    static Mounts.State MountsOf(Wallet wallet, LuaTable actor) => Mounts.State.From(wallet, actor[IStorage.MountKey] as LuaTable, actor["prop_base_vocation"] is long v and >= 0 and < 31 ? (int)v : 0);
}
