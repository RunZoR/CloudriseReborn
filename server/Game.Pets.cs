namespace CloudriseReborn;

/// <summary>Companions: the window, another look, and new looks from items. Read from modules/pet and addons/Pet.</summary>
sealed partial class Game
{
    async Task<bool> PetMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (Pets.Open or Pets.Create or Pets.Change or Pets.Look or Pets.Feed or Pets.FeedGear or Pets.Raise or Pets.Apply)) return false;
        if (!c.InWorld || c.Selected is not { } actor || !Holds(c)) return true;
        var saved = actor[IStorage.PreferenceKey] as LuaTable;
        switch (msg)
        {
            case Pets.Open:
                await c.Send(stop, Pets.Whole, Pets.Everything(saved));
                break;
            case Pets.Create:
                await c.Send(stop, Pets.Created, Pets.Companion(saved));
                break;
            case Pets.Change when a is [LuaTable wanted, ..]:
                if (Pets.Checked(wanted, saved) is not { } looks) { c.Log("The companion cannot look like that"); break; }
                await WearLook(c, looks, stop);
                break;
            case Pets.Look when At(a, 0) is { } whom:
            {
                LuaTable? theirs;
                lock (_world) theirs = _online.GetValueOrDefault(whom) is { InWorld: true } o ? o.Selected : null;
                if (theirs is not null) await c.Send(stop, Pets.Theirs, whom, Pets.Companion(theirs[IStorage.PreferenceKey] as LuaTable));
                break;
            }
            case Pets.FeedGear when At(a, 0) is { } piece:
                await TakeApart(c, piece, stop);
                break;
            case Pets.Feed when At(a, 0) is > 0 and <= int.MaxValue and var food && At(a, 1) is > 0 and <= 100_000 and var count:
                await Feed(c, (int)food, (int)count, a.ElementAtOrDefault(2) is true, stop);
                break;
            case Pets.Raise or Pets.Apply:
                await Tell(c, "Companions have no skills in this version of the game. The pearl from the quest about companions gives what they gave. No energy was used", stop);
                break;
        }
        return true;
    }

    /// <summary>One piece of equipment, from the button of the bag or the window of the companion. The client has asked the player before.</summary>
    async Task TakeApart(Connection c, long uid, CancellationToken stop)
    {
        if (c.Items is not { } bag || bag.Spare(uid) is not { } at) { c.Log("There is nothing to dismantle"); return; } // worn, offered, or gone after a second click
        if (Pets.IsClothing(at.Tid)) { await Tell(c, "Clothes and mounts would give Stardust, which this server does not have. Nothing was used up", stop); return; }
        if (!Pets.ComesApart(at.Tid)) { await Tell(c, "This cannot be dismantled", stop); return; }
        if (bag.TakeApart(uid) is not { } back) { await Tell(c, "Your bag has no room for the materials. Nothing was dismantled", stop); return; }
        await Fed(c, Pets.EnergyOf(at.Tid), stop);
        c.Log($"Item {at.Tid} dismantled{(back.Count == 0 ? "" : ", back: " + string.Join(", ", back.Select(b => $"{b.Value} x {b.Key}")))}");
    }

    /// <summary>Ordinary food. More than fits is only eaten if the player agreed.</summary>
    async Task Feed(Connection c, int tid, int count, bool agreed, CancellationToken stop)
    {
        if (c.Items is not { } bag || Items.IsEquip(tid) || Pets.EnergyOf(tid) is not (> 0 and var each)) { c.Log($"The companion does not eat {tid}"); return; }
        if (!agreed && Pets.EnergyIn(c.Selected![IStorage.PreferenceKey] as LuaTable) + (long)each * count > Pets.MostEnergy) { await Tell(c, "Your companion has no room for that much energy", stop); return; }
        if (!bag.Remove(tid, count)) { c.Log($"Not enough of {tid} for the companion"); return; }
        await Fed(c, (long)each * count, stop);
    }

    /// <summary>The energy and what is left in the bag are saved in one step.</summary>
    async Task Fed(Connection c, long energy, CancellationToken stop)
    {
        var saved = c.Selected![IStorage.PreferenceKey] as LuaTable;
        int before = Pets.EnergyIn(saved);
        using (_store.Together())
        {
            Store(c, ItemKey, c.Items!.Save());
            if (Math.Min(before + energy, Pets.MostEnergy) != before) saved = Keep(c, Pets.Key, Pets.WithEnergy(saved, before + energy));
        }
        await ItemNews(c, stop);
        if (Pets.EnergyIn(saved) is var now && now != before) c.Post(World.SyncUpdate, World.PetEnergy(Pid(c.Selected!), now));
        await c.Send(stop, Pets.Fed, Pets.Done);
    }

    /// <summary>Another look for everybody who sees the player.</summary>
    async Task WearLook(Connection c, int[] looks, CancellationToken stop)
    {
        var saved = Keep(c, Pets.Key, Pets.Wearing(c.Selected![IStorage.PreferenceKey] as LuaTable, looks));
        await c.Send(stop, Pets.Changed, Pets.Done);
        await c.Send(stop, Pets.News, Pets.Companion(saved), "shows");
        long pid = Pid(c.Selected!);
        var frame = World.PetLook(pid, looks);
        lock (_world) foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, frame);
        c.Log($"Companion looks like {string.Join(", ", looks.Where(l => l != 0))}");
    }

    static bool HasLook(Connection c, int look) => Pets.Of(c.Selected?[IStorage.PreferenceKey] as LuaTable).Contains(look);

    /// <summary>A look for good. False if there is no such look or it is there already.</summary>
    async Task<bool> UnlockLook(Connection c, int look, CancellationToken stop)
    {
        if (!Pets.All.ContainsKey(look) || HasLook(c, look)) return false;
        Keep(c, Pets.Key, Pets.With(c.Selected![IStorage.PreferenceKey] as LuaTable, look));
        await c.Send(stop, Pets.Got, look, true);
        c.Log($"Look {look} for the companion unlocked");
        return true;
    }

    /// <summary>One entry of the settings the server keeps for itself. Returns all of them as they are now.</summary>
    LuaTable Keep(Connection c, long key, object? value)
    {
        var next = PlayerPreferences.With(c.Selected![IStorage.PreferenceKey] as LuaTable, key, value);
        c.Selected = PlayerPreferences.With(c.Selected, IStorage.PreferenceKey, next); // a new table: other threads read the character at any time
        Store(c, IStorage.PreferenceKey, next);
        return next;
    }

    /// <summary>!pet: all looks, one of them, or a list.</summary>
    async Task PetCommand(Connection c, Connection t, string word, CancellationToken stop)
    {
        var saved = t.Selected![IStorage.PreferenceKey] as LuaTable;
        if (word == "all")
        {
            int[] missing = [.. Pets.All.Keys.Except(Pets.Of(saved))];
            foreach (int look in missing) saved = Keep(t, Pets.Key, Pets.With(saved, look));
            await t.Send(stop, Pets.Whole, Pets.Everything(saved)); // once instead of one message for each
            await Tell(c, $"{NameOf(t)} has {missing.Length} new looks for the companion, {Pets.All.Count} in all", stop);
        }
        else if (word == "off") await WearLook(t, new int[4], stop);
        else if (int.TryParse(word, out int id))
        {
            if (Pets.All.GetValueOrDefault(id) is not { } kind) { await Tell(c, "There is no look with this number. !pet lists them", stop); return; }
            await UnlockLook(t, id, stop);
            if (kind.Slot == 1) await WearLook(t, [id, 0, 0, 0], stop);
            await Tell(c, $"{NameOf(t)} has look {id}", stop);
        }
        else
        {
            var own = Pets.Of(saved);
            await Tell(c, Pets.All.Count == 0 ? "The game data has no companions, server.log says why" : $"{own.Count} of {Pets.All.Count} looks. Bodies: {string.Join(", ", Pets.All.Where(l => l.Value.Slot == 1).Select(l => l.Key).Take(60))}", stop);
        }
    }
}
