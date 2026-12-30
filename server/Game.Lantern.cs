namespace CloudriseReborn;

/// <summary>
/// The Underworld Lantern: used on an open map it leads into the spirit realm, used there back to where the body stands. The map of the client marks the spirits
/// for whoever has the lantern (modules/map, MapQingDengBoss) and reads how many rewards are left from values of the character.
/// </summary>
sealed partial class Game
{
    static bool HasLantern(Connection c) => c.Items?.LanternGift == true || c.Quests?.Done.Contains(Spirits.Lesson) == true;

    static LuaTable LanternOf(Bag bag) => new((long)Spirits.Lantern,
        new LuaTable().Set("clv", Spirits.LanternLevel(bag.LanternExperience)).Set("exp", bag.LanternExperience).Set("count", 1).Set("stamp", 0));

    static LuaTable SpiritValues(LuaTable t, Bag bag, int map, int tid, long week)
    {
        string name = "\0\0JambuSystem.tRewardRecord." + tid;
        return t.Set(name + ".nCoreCount", (long)bag.SpiritsOf(map, tid, true, week)).Set(name + ".nRepeatCount", (long)bag.SpiritsOf(map, tid, false, week));
    }

    /// <summary>The client keeps one count for each kind, so the one that stands on every map has map 0.</summary>
    static int CountedOn(Spirits.Spirit s) => s.Kind == 4 ? 0 : s.Map;

    static async Task SendSpirits(Connection c, CancellationToken stop)
    {
        if (c.Items is not { } bag) return;
        long week = Loot.Period(3, DateTime.Now);
        var values = new LuaTable();
        foreach (var s in Spirits.All) SpiritValues(values, bag, CountedOn(s), s.Tid, week);
        await c.Send(stop, CustomValues, Pid(c.Selected!), values, false, new LuaTable());
    }

    /// <summary>The quest gives the lantern while the character plays, then the client has to hear of it.</summary>
    static async Task LightLantern(Connection c, CancellationToken stop)
    {
        if (c.LanternTold || !HasLantern(c)) return;
        c.LanternTold = true;
        await c.Send(stop, CollectionNew, Spirits.Lantern, LanternOf(c.Items!).Array[1], 0);
        await Tell(c, "You have the Underworld Lantern. Use it on an open map to enter the spirit realm, and there to return.", stop);
    }

    async Task UseLantern(Connection c, CancellationToken stop)
    {
        long pid = Pid(c.Selected!);
        if (!Allowed(c, c.Watch.Casts.Take(), "too many skills at once")) return;
        if (!HasLantern(c)) { await Tell(c, "You do not have the lantern yet. The villagers of Huaixiu need help with their well.", stop); return; }
        if (!_fight.IsCalm(pid) || c.Place.Copy is not null || c.Lifting is not null || c.Watching is not null) { await Tell(c, "The lantern cannot be used now.", stop); return; }
        if (Spirits.BodyOf(c.Place.Map) is > 0 and var body)
        {
            // Without a known place of the body the same spot of the open map: both have the same floor.
            var back = c.Body is { } known && known.Map == body ? known : c.Place with { Map = body };
            await GoTo(c, back, stop);
        }
        else if (Spirits.RealmOf(c.Place.Map) is > 0 and var realm && Spirits.All.Any(s => s.Map == realm))
        {
            _fight.Dismount(pid);
            c.Body = c.Place;
            await GoTo(c, c.Place with { Map = realm }, stop);
        }
        else { await Tell(c, "There is no spirit realm here.", stop); return; }
        SavePlace(c);
    }

    /// <summary>Whoever falls in the spirit realm stands up at the travel point of the open map, but still there. Null anywhere else.</summary>
    static Place? RealmStart(int map) => Spirits.BodyOf(map) is > 0 and var body && Travel.Command($"!map {body}", 0) is { } start ? start with { Map = map } : null;

    /// <summary>What a spirit gives. Runs under the character gate, counts and inventory are saved as one.</summary>
    async Task SpiritReward(Connection c, Spirits.Spirit s, int difficulty, CancellationToken stop)
    {
        if (c.Items is not { } bag || !Holds(c)) return;
        if (!HasLantern(c)) return; // brought here by a quest, only the lantern leads spirits away
        var now = DateTime.Now;
        long week = Loot.Period(3, now), half = Spirits.HalfWeek(now);
        int on = CountedOn(s), full = bag.SpiritsOf(on, s.Tid, true, week), again = bag.SpiritsOf(on, s.Tid, false, week), reputation = 0;
        List<Spirits.Gift> finds = [];
        bool rewarded = false, mission = false;
        if (Spirits.RewardOf(s, difficulty, Spirits.LanternLevel(bag.LanternExperience), full, again) is var (reward, core))
        {
            int before = core ? full : again;
            finds.AddRange(Spirits.Step(reward.Items, before) ?? []);
            bag.LanternExperience += Spirits.Step(reward.Lantern, before);
            bag.Gain((long)Math.Ceiling(Spirits.Step(reward.Experience, before) * Config.Now.Rates.Experience));
            reputation = Spirits.Step(reward.Reputation, before);
            bag.CountSpirit(on, s.Tid, core, week);
            rewarded = true;
        }
        if (bag.Level >= Spirits.MissionLevel && bag.LedAway(half) < Spirits.Wanted && bag.LeadAway(half) == Spirits.Wanted)
        {
            finds.AddRange(Spirits.MissionGifts);
            bag.Pay(Config.Now.Money(Spirits.MissionMoney));
            mission = true;
        }
        if (Config.Now.Rates.Drops > 0)
            foreach (var (item, count) in finds) if (Items.Of(item) is not null && Fitting(bag, item, count) is > 0 and var fits) bag.Give(item, fits);
        using (_store.Together())
        {
            Store(c, ItemKey, bag.Save());
            await GainReputation(c, Spirits.Faction, reputation, 0, stop);
        }
        await c.Send(stop, CollectionGrown, Spirits.Lantern, Spirits.LanternLevel(bag.LanternExperience), bag.LanternExperience);
        await c.Send(stop, CustomValues, Pid(c.Selected!), SpiritValues(new(), bag, on, s.Tid, week), false, new LuaTable());
        if (!rewarded) await Tell(c, "This spirit has nothing left for you this week. It resets on Sunday.", stop);
        if (mission) await Tell(c, "Mission of the lantern complete: three spirits led away. The next one begins on Thursday or Sunday.", stop);
        else if (bag.Level >= Spirits.MissionLevel && bag.LedAway(half) < Spirits.Wanted) await Tell(c, $"Mission of the lantern: {bag.LedAway(half)} of {Spirits.Wanted} spirits led away.", stop);
        if (bag.Waiting > 0) await Tell(c, "Your bag is full. The loot waits until there is room.", stop);
        await ItemNews(c, stop);
    }
}
