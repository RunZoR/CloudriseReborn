namespace CloudriseReborn;

/// <summary>Gathering, pocket materials and recipes. The rules are in <see cref="Crafting"/>.</summary>
sealed partial class Game
{
    // From the client
    const int AskRecipes = 16, AskMaterials = 137, MakeRecipe = 38, StudyRecipe = 481, RefineMaterial = 469, ExtractFromSlot = 519, ExtractByItem = 329, CookIngredients = 525;
    const int CookRecipe = 88, CallOff = 255; // the client sends the second one as soon as the player moves, turns or presses escape while the figure works (property 1223)
    // To the client. 519 means something else in this direction.
    const int Recipes = 150, RecipeLearned = 447, RecipeMade = 565, CraftFailed = 290, OpenStudy = 159, OpenCraft = 468,
        MaterialList = 673, MaterialChanged = 554, CastStart = 519, CastStop = 544, OpenCooking = 400, DishCooked = 88, CookRecipeMade = 717;
    const int CookingCast = 7, FurnitureCast = 8;

    const double StationReach = 800, CastDrift = 100; // the client looks for the table within 5 metres. A metre is left for somebody who has just come to a stop
    /// <summary>The self-test does not want to wait for the cast bars.</summary>
    internal static double CastScale { get => OwnCastScale.Now; set => OwnCastScale.Now = value; }
    static readonly Setting<double> OwnCastScale = new(1);

    static long Seconds => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    static Crafting.State Craft(Connection c) => c.Craft ??= Crafting.State.From(c.Selected?[IStorage.CraftKey] as LuaTable);

    async Task<bool> CraftMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg == CallOff) { if (c.Casting is { } work) work.Broken = true; return true; }
        if (msg is not (AskRecipes or AskMaterials or MakeRecipe or StudyRecipe or RefineMaterial or ExtractFromSlot or ExtractByItem or CookIngredients or CookRecipe)) return false;
        if (c.Selected is null || c.Items is not { } bag || !Holds(c)) return true;
        var craft = Craft(c);
        switch (msg)
        {
            case AskRecipes:
                var all = new LuaTable();
                foreach (var (id, known) in craft.Learned) all.Set(id, new LuaTable().Set("count", known.Crafted).Set("next_sec", known.Next));
                await c.Send(stop, Recipes, all, new LuaTable()); // the second one: where to make them, for a mark on the map
                break;
            case AskMaterials:
                await c.Send(stop, MaterialList, new LuaTable([.. craft.Materials.Select(m => (object?)Pocket(m.Key, m.Value))]));
                break;
            case StudyRecipe when c.InWorld && At(a, 0) is { } id && a.ElementAtOrDefault(1) is long uid:
                if (Crafting.Of((int)id) is not { } wanted || !CanTalk(c, n => n.Uid == uid && wanted.Trainers.Contains(n.Tid))) { c.Log($"Recipe {id}: this trainer does not teach it"); break; }
                if (craft.CannotLearn((int)id, bag, c.Quests?.Standing) is { } why) { c.Log($"Recipe {id} cannot be learned: {why}"); break; }
                using (_store.Together())
                {
                    craft.Study((int)id, bag, c.Quests?.Standing);
                    Store(c, IStorage.CraftKey, craft.Save());
                    await ItemNews(c, stop);
                }
                await c.Send(stop, RecipeLearned, id);
                await LifeNews(c, craft, stop);
                break;
            case MakeRecipe or CookRecipe when c.InWorld && At(a, 0) is > 0 and <= int.MaxValue and var id:
                await ProduceRecipe(c, craft, bag, (int)id, msg == CookRecipe, stop);
                break;
            case RefineMaterial when c.InWorld && At(a, 0) is { } material && At(a, 1) is { } times:
            {
                if (craft.CannotRefine((int)material, (int)times, bag) is { } not) { c.Log($"Material {material} cannot be refined: {not}"); break; }
                var m = Crafting.MaterialOf((int)material)!;
                await Cast(c, m.Chant, "Refining", async () =>
                {
                    if (c.Items is not { } now || !Holds(c)) return false;
                    using (_store.Together())
                    {
                        if (!craft.Refine((int)material, (int)times, now)) return false;
                        Store(c, IStorage.CraftKey, craft.Save());
                        await ItemNews(c, CancellationToken.None);
                    }
                    await Materials(c, m.Materials.Select(n => n.Id).Append((int)material), CancellationToken.None);
                    return true;
                }, stop);
                break;
            }
            case ExtractFromSlot when c.InWorld && a.ElementAtOrDefault(0) is long uid && At(a, 1) is { } place && At(a, 2) is { } slot && At(a, 3) is { } count:
                if (bag.Is((int)place, (int)slot, uid) && bag.At((int)place, (int)slot)?.Tid is { } raw) await Extract(c, craft, raw, (int)count, ((int)place, (int)slot), stop);
                else await ItemNews(c, stop);
                break;
            case ExtractByItem when c.InWorld && At(a, 0) is { } tid && At(a, 1) is { } count:
                await Extract(c, craft, (int)tid, (int)count, null, stop);
                break;
            case CookIngredients when c.InWorld && a is [var ingredients]:
                await Cook(c, bag, ingredients, stop);
                break;
        }
        return true;
    }

    async Task ProduceRecipe(Connection c, Crafting.State craft, Bag bag, int id, bool cooking, CancellationToken stop)
    {
        if (Crafting.Of(id) is not { } recipe || recipe.Cooking != cooking)
        {
            await Failed(c, id, "there is no such recipe for this station", stop);
            return;
        }
        string stationError = cooking ? "no kitchen nearby" : "no crafting table nearby";
        bool AtRequiredStation() => cooking ? AtKitchen(c) : recipe.Station == 0 || AtStation(c, recipe.Station);
        string? refused = craft.CannotMake(id, bag, Seconds) ?? (AtRequiredStation() ? null : stationError);
        if (refused is not null) { await Failed(c, id, refused, stop); return; }

        await Cast(c, recipe.Chant, cooking ? "Cooking" : "Crafting", async () =>
        {
            if (!AtRequiredStation() || c.Items is not { } now || !Holds(c))
            {
                await Failed(c, id, stationError, CancellationToken.None);
                return false;
            }
            using (_store.Together())
            {
                if (!craft.Make(id, now, Seconds))
                {
                    await Failed(c, id, craft.CannotMake(id, now, Seconds) ?? "not possible", CancellationToken.None);
                    return false;
                }
                Store(c, IStorage.CraftKey, craft.Save());
                await ItemNews(c, CancellationToken.None);
            }
            await Materials(c, recipe.Materials.Select(m => m.Id), CancellationToken.None);
            var known = craft.Learned[id];
            await c.Send(CancellationToken.None, cooking ? CookRecipeMade : RecipeMade, id, known.Crafted, known.Next);
            await LifeNews(c, craft, CancellationToken.None);
            await Achieve(c, d => d.Count(Achievements.Made(id)), CancellationToken.None);
            await Achieve(c, d => d.Count(cooking ? Achievements.Cooked : Achievements.Making), CancellationToken.None);
            return true;
        }, stop, cooking ? (CookingCast, id) : default);
    }

    async Task Extract(Connection c, Crafting.State craft, int item, int count, (int, int)? stack, CancellationToken stop)
    {
        var bag = c.Items!;
        using (_store.Together())
        {
            if (craft.CannotExtract(item, count, bag) is { } why)
            {
                c.Log($"Item {item} cannot be extracted: {why}");
                if (stack is var (place, slot)) bag.Refuse(place, slot);
            }
            else
            {
                craft.Extract(item, count, bag, stack);
                Store(c, IStorage.CraftKey, craft.Save());
            }
            await ItemNews(c, stop);
        }
        await Materials(c, Crafting.OreOf(item)?.Select(g => g.Id) ?? [], stop);
    }

    /// <summary>The profession level and its experience, which the client shows in its window for professions, and the rewards of new levels.</summary>
    async Task LifeNews(Connection c, Crafting.State craft, CancellationToken stop)
    {
        long pid = Pid(c.Selected!);
        foreach (int level in craft.Reached)
            foreach (int scroll in Crafting.GiftsOf(level))
                _mail.FromServer(pid, Config.Now.ServerName, $"Profession level {level}", "A recipe for your new profession level.", 0, [Bag.Parcel.New(scroll, 1)]);
        craft.Reached.Clear();
        if (!c.InWorld) return;
        await c.SendFrame(World.SyncUpdate, World.Life(pid, craft.Level, craft.Exp), stop);
        foreach (bool cooking in new[] { false, true })
            await Achieve(c, d => d.Reach(cooking ? Achievements.Dishes : Achievements.Recipes, craft.Learned.Keys.Count(id => Crafting.Of(id)?.Cooking == cooking)), stop);
    }

    static LuaTable Pocket(int material, int count) => new LuaTable().Set("tid", material).Set("num", count).Set("waiting_num", 0).Set("capacity_add", 0);

    async Task Materials(Connection c, IEnumerable<int> changed, CancellationToken stop)
    {
        foreach (int id in changed.Distinct()) await c.Send(stop, MaterialChanged, Pocket(id, Craft(c).Has(id)));
    }

    async Task Failed(Connection c, long recipe, string why, CancellationToken stop)
    {
        c.Log($"Recipe {recipe} cannot be made: {why}");
        await c.Send(stop, CraftFailed, recipe, 0); // any other number makes the client print a text of its own
    }

    static bool AtStation(Connection c, int station) => Quests.On(c.Place.Map).Any(n => n.Tid == station && Distance(c.Place, n) <= StationReach);
    static double Distance(Place p, Quests.Npc n) => Math.Sqrt(Math.Pow(n.X - p.X, 2) + Math.Pow(n.Y - p.Y, 2) + Math.Pow(n.Z - p.Z, 2));

    static bool AtKitchen(Connection c) => Quests.On(c.Place.Map).Any(n => n.Tid == Cooking.Kitchen && Distance(c.Place, n) <= 500);

    async Task Cook(Connection c, Bag bag, object? request, CancellationToken stop)
    {
        if (!AtKitchen(c)) { await Tell(c, "Stand near a kitchen to cook.", stop); return; }
        if (!Cooking.Read(request, out var ingredients) || Cooking.Match(ingredients) is not { } dish)
        {
            await Tell(c, "These ingredients do not match a recipe.", stop);
            return;
        }
        if (Cooking.CannotCook(dish, ingredients, bag) is { } why) { await Tell(c, why, stop); return; }

        await Cast(c, dish.Chant, "Cooking", async () =>
        {
            if (!AtKitchen(c) || c.Items is not { } now || !Holds(c)) return false;
            if (Cooking.CannotCook(dish, ingredients, now) is { } refused) { await Tell(c, refused, CancellationToken.None); return false; }
            Cooking.Finish(dish, ingredients, now, Random.Shared.NextDouble() < _fight.Bonus(Pid(c.Selected!), SignIn.CookMore));
            await ItemNews(c, CancellationToken.None);
            await c.Send(CancellationToken.None, DishCooked, dish.Id);
            return true;
        }, stop);
    }

    // What a set for gatherers changes, 0 and the usual time without one
    internal static double MoreFinds(Bag bag) => bag.OfSuites().GetValueOrDefault("prop_num_rat_collect_num");
    internal static int GatherTimeOf(Bag bag) => (int)(Config.Now.Crafting.GatherSeconds * 1000 * (1 - bag.OfSuites().GetValueOrDefault("prop_num_rat_collect_time_reduce")));

    /// <summary>What a player is doing right now. Broken: they have called it off.</summary>
    internal sealed class Work { public volatile bool Broken; }

    /// <summary>
    /// Something that takes a while, with the cast bar of the client. One at a time. It is called off as soon as the player walks away,
    /// falls or leaves the map, then nothing is taken and nothing is given. The bar only goes when the end says true or false.
    /// </summary>
    async Task Cast(Connection c, int time, string text, Func<Task<bool>> then, CancellationToken stop, (int Type, int Recipe) progress = default)
    {
        if (c.Casting is not null) { c.Log("Something else is still being done"); return; }
        var work = c.Casting = new Work();
        var from = c.Place;
        var character = c.Selected;
        time = (int)(Math.Clamp(time, 0, 600_000) * CastScale);
        if (time > 0) await c.Send(stop, CastStart, progress.Type, progress.Recipe, time, text, false, false, false);
        bool Stays() => !work.Broken && c.Casting == work && c.InWorld && c.Selected == character && c.Place.Scene == from.Scene && _fight.DeathOf(Pid(character!)) is null
            && Math.Pow(c.Place.X - from.X, 2) + Math.Pow(c.Place.Y - from.Y, 2) <= CastDrift * CastDrift;
        async Task Finish()
        {
            // Whoever walks away or falls does not have to wait for the end.
            for (long until = Environment.TickCount64 + time; until - Environment.TickCount64 is > 0 and var left && Stays();) await Task.Delay((int)Math.Min(left, 100));
            await c.Gate.WaitAsync();
            try
            {
                if (c.Casting != work) return; // on another map, or back in the character list
                bool made = false, stayed = Stays();
                c.Casting = null;
                try
                {
                    if (stayed) made = await then();
                    else c.Log($"{text} was called off");
                }
                // The client only closes its bar for true (done) or false (interrupted), and only for the kind it was opened with.
                finally { if (time > 0 || progress.Type != 0) await c.Send(CancellationToken.None, CastStop, made, progress.Type, progress.Recipe, false); }
            }
            catch (Exception e) { c.Log($"{text} failed: {e.Message}"); }
            finally { c.Gate.Release(); }
        }
        _ = Finish(); // the player's next messages must not wait for the cast bar
    }

    readonly System.Collections.Concurrent.ConcurrentDictionary<(long Player, long Node), long> _used = []; // in ticks

    /// <summary>What a player has gathered is gone for them alone, until it has grown again.</summary>
    bool IsPicked(long pid, long node) => _used.TryGetValue((pid, node), out long again) && Environment.TickCount64 < again;

    void Regrow()
    {
        long now = Environment.TickCount64;
        foreach (var (key, again) in _used)
        {
            if (now < again || !_used.TryRemove(new(key, again))) continue;
            Connection? c;
            lock (_world) c = _online.GetValueOrDefault(key.Player);
            if (c is { InWorld: true } && Quests.On(c.Place.Map).FirstOrDefault(n => n.Uid == key.Node) is { } node) Present(c, node);
        }
    }

    /// <summary>The player clicks a node, a crafting table or a trainer. False if the NPC is none of them.</summary>
    async Task<bool> CraftTalk(Connection c, long uid, CancellationToken stop)
    {
        if (c.Selected is null || c.Items is not { } bag || Quests.On(c.Place.Map).FirstOrDefault(n => n.Uid == uid) is not { } npc) return false;
        int map = c.Place.Map;
        if (Crafting.IsTrainer(npc.Tid)) { await c.Send(stop, OpenStudy, uid, npc.Tid); return true; }
        if (Crafting.IsStation(npc.Tid)) { await c.Send(stop, OpenCraft, 0); return true; }
        if (npc.Tid == Cooking.Kitchen) { await c.Send(stop, OpenCooking, uid); return true; }
        if (!Crafting.IsNode(map, npc.Tid)) return false;
        var rule = Config.Now.Crafting;
        var key = (Pid(c.Selected), uid);
        if (IsPicked(key.Item1, uid)) { await Tell(c, "Nothing to gather here yet.", stop); return true; }
        int item = Crafting.Yield(map, npc.Tid, Random.Shared, rule.RarePercent);
        if (item == 0) return true;
        // An ability of the guild gives a tenth more: of single pieces one more each tenth time.
        double more = _guilds.Has(key.Item1, GuildRules.MoreGathering) ? rule.GatherAmount * GuildRules.Abilities[GuildRules.MoreGathering].Value : 0;
        // A set for gatherers has a chance of more, how much more is not in the client: one piece is our own choice.
        int amount = rule.GatherAmount + (int)more + (Random.Shared.NextDouble() < more % 1 ? 1 : 0) + (Random.Shared.NextDouble() < MoreFinds(bag) ? 1 : 0);
        if (!bag.CanHold([new(item, amount)])) { await Tell(c, "Your bag is full.", stop); return true; }
        await Cast(c, GatherTimeOf(bag), "Gathering", async () =>
        {
            if (c.Items is not { } now || !Holds(c)) return false;
            if (!now.CanHold([new(item, amount)])) { await Tell(c, "Your bag is full.", CancellationToken.None); return false; }
            _used[key] = Environment.TickCount64 + (long)(rule.RegrowSeconds * 1000);
            if (c.Hide(uid)) c.Post(World.SyncLeave, World.Leave([uid]));
            now.Give(item, amount);
            await ItemNews(c, CancellationToken.None);
            await Achieve(c, d => d.Count(Achievements.Gathering), CancellationToken.None);
            await Achieve(c, d => d.Count(Achievements.Gathered(npc.Called)), CancellationToken.None);
            if (Goods.NamesOf(item) is [var called, ..]) await Achieve(c, d => d.Count(Achievements.Harvest(called), amount), CancellationToken.None);
            return true;
        }, stop);
        return true;
    }

    /// <summary>A recipe scroll of the bag: learned and used up. False if the item is none.</summary>
    async Task<bool> Scroll(Connection c, int place, int slot, CancellationToken stop)
    {
        if (c.Items is not { } bag || bag.At(place, slot)?.Tid is not { } tid || Crafting.ScrollOf(tid) is var id && id == 0) return false;
        var craft = Craft(c);
        bool learned = false;
        using (_store.Together())
        {
            if (craft.Learned.ContainsKey(id) || Crafting.Of(id) is { Cooking: true } && craft.CannotLearn(id, bag, c.Quests?.Standing) is not null || !bag.Consume(place, slot, 1))
            {
                c.Log($"Recipe {id} is learned already or the scroll cannot be used");
                bag.Refuse(place, slot);
            }
            else
            {
                craft.Learned[id] = (0, 0);
                craft.Gain(Crafting.Of(id)!.LearnExp);
                learned = true;
                Store(c, IStorage.CraftKey, craft.Save());
            }
            await ItemNews(c, stop);
        }
        if (learned)
        {
            await c.Send(stop, RecipeLearned, id);
            await LifeNews(c, craft, stop);
        }
        return true;
    }

    /// <summary>Some recipes come with a quest, also with one that was finished before there were recipes.</summary>
    async Task LearnFromQuests(Connection c, CancellationToken stop)
    {
        if (c.Quests is not { } quests || c.Selected is null) return;
        var craft = Craft(c);
        int[] due = [.. Crafting.Recipes.Where(r => !craft.Learned.ContainsKey(r.Key) && r.Value.Quests.Any(quests.Done.Contains)).Select(r => r.Key)];
        if (due.Length == 0) return;
        foreach (int id in due) { craft.Learned[id] = (0, 0); craft.Gain(Crafting.Of(id)!.LearnExp); }
        Store(c, IStorage.CraftKey, craft.Save());
        foreach (int id in due) await c.Send(stop, RecipeLearned, id);
        await LifeNews(c, craft, stop);
    }
}
