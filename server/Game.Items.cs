namespace CloudriseReborn;

/// <summary>Bag, bank and equipment.</summary>
sealed partial class Game
{
    async Task<bool> ItemMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 258 or 198 when c.Items is { } bag: // move an item, or put two stacks together (198 also names the second item)
            {
                bag.AtBank = Shops.AtBank(c.Place);
                int second = msg == 198 ? 4 : 3;
                if (At(a, 0) is { } uid && At(a, 1) is { } from && At(a, 2) is { } slot && At(a, second) is { } to && At(a, second + 1) is { } toSlot && bag.Is((int)from, (int)slot, uid))
                    bag.Move((int)from, (int)slot, (int)to, (int)toSlot);
                await ItemNews(c, stop);
                break;
            }
            case 434 when c.Items is { } bag && At(a, 0) is { } from && At(a, 1) is { } slot && At(a, 2) is { } part: // put equipment on
                bag.Move((int)from, (int)slot, bag.Worn, (int)part);
                await ItemNews(c, stop);
                break;
            case 395 when c.Items is { } bag && At(a, 0) is { } part: // take equipment off
                bag.TakeOff((int)part, (int)(At(a, 1) ?? Bag.Pack), (int?)At(a, 2));
                await ItemNews(c, stop);
                break;
            case 127 when c.InWorld && c.Items is { } bag && At(a, 0) is { } set: // wear another set of equipment
                // The client's window refuses this to the fallen and in a fight as well
                if (_fight.IsFighting(Pid(c.Selected!)) || _fight.DeathOf(Pid(c.Selected!)) is not null) { await Tell(c, "Not possible during a fight or while fallen", stop); break; }
                bag.WearSet((int)set);
                await ItemNews(c, stop);
                break;
            case Bag.ShareSet when c.Items is { } bag && At(a, 0) is { } slot && At(a, 1) is { } set: // a worn piece belongs to another set as well
                // The third value is what the tick was before the click: false puts the piece into the set, true takes it out.
                if (c.Place is not null && !_fight.IsFighting(Pid(c.Selected!))) bag.Share((int)slot, (int)set, a.ElementAtOrDefault(2) is false);
                await ItemNews(c, stop);
                break;
            case Bag.OrderSet when c.Items is { } bag && At(a, 0) is { } set: // one place up or down in the list
                bag.OrderSets((int)set, a.ElementAtOrDefault(1) is true or 1L);
                await ItemNews(c, stop);
                break;
            case 298 when c.Items is { } bag && At(a, 0) is { } set && a.ElementAtOrDefault(1) is string name && a.ElementAtOrDefault(2) is string brief: // name it
                bag.NameSet((int)set, name, brief);
                await ItemNews(c, stop);
                break;
            case 222 when c.Items is { } bag && At(a, 0) is { } uid && At(a, 1) is { } place && At(a, 2) is { } slot && At(a, 3) is { } count: // split a stack
                bag.AtBank = Shops.AtBank(c.Place);
                if (bag.Is((int)place, (int)slot, uid)) bag.Split((int)place, (int)slot, (int)Math.Min(count, int.MaxValue), (int?)At(a, 4));
                await ItemNews(c, stop);
                break;
            case 456 or 344 when c.Items is { } bag && At(a, 0) is { } uid && At(a, 1) is { } place && At(a, 2) is { } slot: // put a lock on it, or take it off
                if (bag.Is((int)place, (int)slot, uid)) bag.Lock((int)place, (int)slot, msg == 456);
                await ItemNews(c, stop);
                break;
            case 140 when c.Items is { } bag && At(a, 0) is { } uid && At(a, 1) is { } place && At(a, 2) is { } slot: // throw away
                bag.AtBank = Shops.AtBank(c.Place);
                if (bag.Is((int)place, (int)slot, uid)) bag.Discard((int)place, (int)slot);
                await ItemNews(c, stop);
                break;
            case 502 when c.InWorld && c.Items is { } bag && At(a, 0) is { } uid && At(a, 1) is { } place && At(a, 2) is { } slot: // use
                var before = bag.Is((int)place, (int)slot, uid) ? bag.At((int)place, (int)slot) : null;
                var pause = before is { } it ? Items.PauseOf(it.Tid) : null;
                bool worked = false;
                if (pause is not null && _cooldowns.Rests(Pid(c.Selected!), before!.Value.Tid, pause)) { bag.Refuse((int)place, (int)slot); await ItemNews(c, stop); break; }
                if (bag.Is((int)place, (int)slot, uid) && !await RingBell(c, (int)place, (int)slot, stop) && !await UseRod(c, (int)place, (int)slot, stop) && !await Scroll(c, (int)place, (int)slot, stop) && !await UseForHome(c, (int)place, (int)slot, stop)
                    && !await Eat(c, (int)place, (int)slot, stop) && !await TreasureBox(c, (int)place, (int)slot, stop) && !await UseCollectionItem(c, (int)place, (int)slot, stop))
                {
                    int? used = bag.At((int)place, (int)slot)?.Tid;
                    int mount = used is { } tid && Items.UseOf(tid) is { } use ? use.Mount : 0;
                    if (mount != 0 && c.Mounts?.CanUnlock(mount) is not true) // nothing is used up
                    {
                        c.Log($"Mount {mount} is there already or does not fit the character");
                        bag.Refuse((int)place, (int)slot);
                        await ItemNews(c, stop);
                        break;
                    }
                    int pet = used is { } id && Items.UseOf(id) is { } what ? what.Pet : 0;
                    if (pet != 0 && HasLook(c, pet))
                    {
                        c.Log($"Look {pet} for the companion is there already");
                        bag.Refuse((int)place, (int)slot);
                        await ItemNews(c, stop);
                        break;
                    }
                    if (used is { } holds && Items.UseOf(holds) is { Gear: > 0 } && !bag.HasRoom) // nothing is used up
                    {
                        await Tell(c, "Your bag is full.", stop);
                        bag.Refuse((int)place, (int)slot);
                        await ItemNews(c, stop);
                        break;
                    }
                    int[][] charges = used is { } flask && Items.UseOf(flask)?.Elixirs is { } fills ? fills : [];
                    if (charges.Length > 0 && !FitsElixirs(c, charges)) // nothing is used up
                    {
                        await Tell(c, "This elixir is full.", stop);
                        bag.Refuse((int)place, (int)slot);
                        await ItemNews(c, stop);
                        break;
                    }
                    int clothes = used is { } worn && Items.UseOf(worn) is { } piece ? piece.Exterior : 0;
                    if (clothes != 0 && (c.Mall is not { } wardrobe || wardrobe.Has(clothes) || !wardrobe.Fits(clothes))) // nothing is used up
                    {
                        await Tell(c, "You already have this or your character cannot wear it.", stop);
                        bag.Refuse((int)place, (int)slot);
                        await ItemNews(c, stop);
                        break;
                    }
                    int title = used is { } deed && Items.UseOf(deed) is { } honour ? honour.Title : 0;
                    if (used is { } voucher && Items.UseOf(voucher)?.Portrait is > 0 and var portrait)
                    {
                        if (!UsePortraitItem(c, bag, portrait, (int)place, (int)slot))
                        {
                            bag.Refuse((int)place, (int)slot);
                            await Tell(c, "You already have this portrait or your character cannot use it.", stop);
                        }
                        await ItemNews(c, stop);
                        break;
                    }
                    if (title != 0 && !MayGetTitle(c, title)) // nothing is used up
                    {
                        await Tell(c, "You already have this or your character cannot wear it.", stop);
                        bag.Refuse((int)place, (int)slot);
                        await ItemNews(c, stop);
                        break;
                    }
                    int? heal = bag.UseItem((int)place, (int)slot, WayOf(c));
                    if (heal is not null && title != 0) await GiveTitle(c, title, stop); // saved together with the item that is gone
                    if (heal is not null && clothes != 0) await UnlockClothes(c, clothes, stop);
                    if (heal is not null && mount != 0) await UnlockMount(c, mount, stop);
                    if (heal is not null && pet != 0) await UnlockLook(c, pet, stop);
                    if (heal is not null && charges.Length > 0) await FillElixirs(c, charges, stop); // saved together with the item that is gone
                    worked = heal is not null;
                    if (heal is null) c.Log($"Item {used} has no effect yet");
                    else if (heal > 0) _fight.Heal(Pid(c.Selected!), heal.Value);
                }
                if (pause is not null && (worked || bag.At((int)place, (int)slot) != before)) // a meal or a recipe is gone or fewer
                    foreach (var m in _cooldowns.Used(Pid(c.Selected!), before!.Value.Tid, pause)) await c.Send(stop, (int)m[0]!, m[1..]);
                await ItemNews(c, stop);
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>Tells the client what happened to its items, shows new equipment to everybody and saves.</summary>
    async Task ItemNews(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is not { } actor) return;
        await MallNews(c, stop);
        var news = bag.News();
        bool pieces = bag.PiecesChanged();
        if (news.Length == 0 && !pieces && !bag.MoneyChanged && !bag.WornChanged && !bag.SetsChanged && !bag.ExpChanged) return;
        long pid = Pid(actor);
        foreach (var m in news) await c.Send(stop, (int)m[0]!, m[1..]);
        if (bag.MoneyChanged) c.Post(World.SyncUpdate, World.Purse(pid, bag.Money));
        if (bag.SetsChanged) c.Post(World.SyncUpdate, World.SetNames(pid, bag));
        if (pieces) c.Post(World.SyncUpdate, World.SetPieces(pid, bag));
        if (bag.WornChanged) { ShowOutfit(c, bag); await SuiteNews(c, stop); await TellGear(c, false, stop); }
        if (bag.ExpChanged) c.Post(World.SyncUpdate, World.Experience(pid, bag));
        bool grown = bag.LevelChanged;
        bag.MoneyChanged = bag.WornChanged = bag.SetsChanged = bag.ExpChanged = bag.LevelChanged = false;
        Store(c, ItemKey, bag.Save());
        if (!grown) return;
        c.Log($"Level {bag.Level} reached");
        await Achieve(c, d => d.Reach(Achievements.Level, bag.Level - Levels.First), stop);
        _friends.Grown(c);
        _guilds.Grown(c);
        await SkillNews(c, stop);
        await StarNews(c, stop);
        await SendActivities(c, stop);
        if (c.Quests is not { } quests) return;
        await Quests.Grown(c, quests, bag.Level, stop);
        await SaveQuests(c, stop);
    }
}
