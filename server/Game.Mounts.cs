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
                long pid = Pid(c.Selected!);
                if (!Allowed(c, c.Watch.Casts.Take(), "zu viele Fähigkeiten auf einmal")) break;
                // The mount key sends one of the favourites at random, also to get off.
                if (_fight.Dismount(pid)) break;
                if (id is < 1 or > int.MaxValue || !own.Has((int)id) || !own.Fits((int)id)) { c.Log($"Mount {id} gehört dem Charakter nicht"); break; }
                var mount = Mounts.All[(int)id];
                if (!Allowed(c, c.Items!.Level >= mount.Level, $"Mount {id} braucht eine höhere Stufe")) break;
                c.Log(_fight.Mount(pid, mount) ? $"Auf Mount {id} aufgestiegen{(mount.Flies && !Mounts.CanFlyOn(c.Place.Map) ? ", auf dieser Karte ohne Fliegen" : "")}" : $"Mount {id}: im Kampf oder tot geht das nicht");
                break;
            }
            case 96 when c.InWorld && At(a, 0) is { } uid: // ends a buff by hand, the mount key does it while the player moves
                if (!_fight.EndByHand(Pid(c.Selected!), uid)) c.Log($"Buff {uid} lässt sich nicht von Hand beenden");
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

    /// <summary>A mount for good.</summary>
    async Task UnlockMount(Connection c, int id, CancellationToken stop)
    {
        if (c.Mounts is not { } own || !own.Unlock(id)) return;
        SaveMounts(c);
        c.Log($"Mount {id} freigeschaltet");
        await TellMount(c, id, stop);
    }

    static async Task TellMount(Connection c, int id, CancellationToken stop)
    {
        await c.Send(stop, CollectionNew, id, c.Mounts!.Record(id), 0);
        await SendFavourites(c, stop);
    }

    static async Task SendMounts(Connection c, CancellationToken stop)
    {
        await c.Send(stop, CollectionClear);
        await c.Send(stop, CollectionAll, c.Mounts!.List());
        await c.Send(stop, CollectionReady);
    }

    static Task SendFavourites(Connection c, CancellationToken stop) => c.SendFrame(World.SyncUpdate, World.FavouriteMounts(Pid(c.Selected!), c.Mounts!), stop);

    void SaveMounts(Connection c) => Store(c, IStorage.MountKey, c.Mounts!.Save());

    static Mounts.State MountsOf(LuaTable actor) => Mounts.State.From(actor[IStorage.MountKey] as LuaTable, actor["prop_base_vocation"] is long v and >= 0 and < 31 ? (int)v : 0);
}
