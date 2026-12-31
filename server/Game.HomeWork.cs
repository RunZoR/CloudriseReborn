using System.Collections.Immutable;

namespace CloudriseReborn;

/// <summary>What makes a home grow: its level, workshops, fields and veins, learning recipes and making furniture.</summary>
sealed partial class Game
{
    // From the client
    const int RaiseHome = 106, RaiseLand = 259, RaiseFacility = 432, PlantSeed = 414, HarvestSoil = 86, ClearSoil = 417, WaterSoil = 99, MakeFurniture = 220, LearnFurniture = 423;
    // To the client
    const int FurnitureLearned = 337, ObjectsGained = 164, EssenceGained = 144, EssenceLost = 324, SeedPlanted = 179, SoilHarvested = 376, SoilCleared = 655, SoilWatered = 298, OwnSoilWatered = 103, IslandSoil = 246, FurnitureFailed = 600;

    static bool IsHomeWork(int msg) => msg is RaiseHome or RaiseLand or RaiseFacility or PlantSeed or HarvestSoil or ClearSoil or WaterSoil or MakeFurniture or LearnFurniture;

    /// <summary>What watering gave each account today. Only in memory: after a restart the day begins anew.</summary>
    readonly Dictionary<string, (DateTime Day, int Count)> _waterings = new(StringComparer.OrdinalIgnoreCase); // under itself

    async Task HomeWork(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg == WaterSoil)
        {
            if (a is [long soil, long planet, long island]) await Water(c, planet, island, soil, stop);
            return;
        }
        if (_homes.Of(c.Account) is not { Stands: true } mine)
        {
            if (msg == MakeFurniture) await c.Send(stop, FurnitureFailed, At(a, 0) ?? 0, 0);
            await Tell(c, "You do not have a home", stop);
            return;
        }
        switch (msg)
        {
            case RaiseHome:
            {
                string? why = null;
                var after = _homes.Change(mine.Id, h =>
                {
                    if (!HomeRules.Data.Levels.TryGetValue(h.Level + 1, out var next)) { why = "Your home has the highest level"; return null; }
                    if (Enumerable.Range(1, HomeRules.Facilities).Count(f => h.Facility(f) >= next.NeedLevel) < next.NeedCount) why = $"{next.NeedCount} workshops, fields or stores need level {next.NeedLevel} first";
                    else if (h.Points < next.NeedPoints) why = $"What stands in your home needs to be worth {next.NeedPoints} points, it is {h.Points}";
                    else if (h.Recipes.Count < next.NeedRecipes) why = $"You need to know {next.NeedRecipes} recipes for furniture, you know {h.Recipes.Count}";
                    return why is null ? h.Spend(next.Cost) is { } paid ? paid with { Level = h.Level + 1 } : Missing(out why) : null;
                });
                if (after is null) { await Tell(c, why ?? "Not possible", stop); return; }
                TellOwner(after, HomeLevel, after.Level, MostResources(after));
                Show(after, IslandLevel, after.Level);
                TellResources(after);
                TellOwner(after, HomeLog, new LuaTable(2, Milliseconds, after.Level));
                HomeGrown(after);
                break;
            }
            case RaiseLand:
            {
                string? why = null;
                var after = _homes.Change(mine.Id, h => !HomeRules.Data.Lands.TryGetValue(h.Land + 1, out var next) ? null : h.Spend(next.Cost) is { } paid ? paid with { Land = h.Land + 1 } : Missing(out why));
                if (after is null) { await Tell(c, why ?? "The building ground cannot get larger", stop); return; }
                TellOwner(after, LandLevel, after.Land);
                Show(after, IslandLand, after.Land);
                TellResources(after);
                break;
            }
            case RaiseFacility when At(a, 0) is >= 1 and <= HomeRules.Facilities and var id:
            {
                string? why = null;
                var after = _homes.Change(mine.Id, h =>
                {
                    int level = h.Facility((int)id) + 1;
                    if (!HomeRules.Data.Facilities[(int)id].TryGetValue(level, out var next)) { why = "This has the highest level"; return null; }
                    if (h.Level < next.NeedHome) { why = $"Your home needs level {next.NeedHome} first"; return null; }
                    return h.Spend(next.Cost) is { } paid ? paid with { Facilities = h.Facilities.SetItem((int)id, level) } : Missing(out why);
                });
                if (after is null) { await Tell(c, why ?? "Not possible", stop); return; }
                TellOwner(after, FacilityLevel, id, after.Facility((int)id), MostResources(after));
                Show(after, IslandFacility, id, after.Facility((int)id));
                TellResources(after);
                break;
            }
            case PlantSeed or HarvestSoil or ClearSoil when At(a, 0) is >= 1 and <= HomeRules.Soils and var soil:
                await Garden(c, mine, msg, (int)soil, a, stop);
                break;
            case MakeFurniture when At(a, 0) is { } id:
                await Make(c, id, stop);
                break;
            case LearnFurniture when At(a, 0) is >= 1 and <= int.MaxValue and var id && HomeRules.Data.Lessons.GetValueOrDefault((int)id) is { } lesson:
                await Learn(c, mine, lesson, stop);
                break;
            default:
                c.Log($"Home message {msg}: unexpected values");
                break;
        }
    }

    static Home? Missing(out string why) { why = "Your home does not have enough resources"; return null; }
    void TellResources(Home h) => TellOwner(h, HomeResources, Twelve(i => h.Has(i)));

    // ---- fields and veins

    async Task Garden(Connection c, Home mine, int msg, int soil, object?[] a, CancellationToken stop)
    {
        // The field has to be the own one, one stands next to it.
        if (HomeHere(c)?.Id != mine.Id || !CanTalk(c, n => HomeRules.Of(n.Uid) is var (s, _) && s.Island == mine.Island && s.Tid == (HomeRules.KindOf(soil) == 1 ? HomeRules.Soil : HomeRules.Lode))) return;
        string? why = null;
        long seedId = At(a, 1) ?? 0, essenceId = At(a, 2) ?? 0;
        if (msg == PlantSeed && (seedId is < 1 or > int.MaxValue || essenceId > int.MaxValue)) return;
        int seed = (int)seedId, essence = (int)Math.Max(0, essenceId);
        Home? after;
        bool progress;
        using (_store.Together())
        {
            after = _homes.Change(mine.Id, h =>
            {
                var planted = h.Soils.GetValueOrDefault(soil);
                if (msg == ClearSoil) return planted is null ? null : h with { Soils = h.Soils.Remove(soil) };
                if (msg == HarvestSoil) return planted is null ? null : (h with { Soils = h.Soils.Remove(soil) }).Earn(HomeRules.Harvest(h, planted, Milliseconds));
                if (planted is not null) { why = "Something grows here already"; return null; }
                if (!HomeRules.Data.Seeds.TryGetValue(seed, out var s) || s.Kind != HomeRules.KindOf(soil)) return null;
                if (h.Facility(s.Kind == 1 ? HomeRules.Farm : HomeRules.Vein) < s.Unlock) { why = $"This needs level {s.Unlock}"; return null; }
                if (essence != 0)
                {
                    // The others would bring extra finds. What those were stood on the original server.
                    if (HomeRules.Data.Essences.GetValueOrDefault(essence) is not ({ Faster: > 0 } or { More: > 0 })) { why = "This essence has no effect on this server yet"; return null; }
                    if (h.Essences.GetValueOrDefault(essence) < 1) { why = "You do not have this essence"; return null; }
                    h = h with { Essences = h.Essences.SetItem(essence, h.Essences[essence] - 1) };
                }
                return h with { Soils = h.Soils.SetItem(soil, new(seed, essence, Milliseconds, 0, 0)) };
            });
            progress = after is not null && msg is PlantSeed or HarvestSoil && ResidenceProgress(c, msg == PlantSeed ? 1 : 10, 1);
        }
        if (after is null) { if (why is not null) await Tell(c, why, stop); return; }
        TellOwner(after, msg == PlantSeed ? SeedPlanted : msg == HarvestSoil ? SoilHarvested : SoilCleared, soil, SoilView(after, soil));
        if (msg == PlantSeed && essence != 0) TellOwner(after, EssenceLost, essence, 1);
        if (msg == HarvestSoil) TellResources(after);
        Show(after, IslandSoil, soil, SoilView(after, soil));
        if (progress) await HomeIntro(c, stop);
    }

    /// <summary>Watering helps the plant, also the one of somebody else, and gives the helper some of it a few times a day.</summary>
    async Task Water(Connection c, long planet, long island, long soil, CancellationToken stop)
    {
        if (soil is < 1 or > HomeRules.Soils || HomeHere(c) is not { } home) return;
        if (home.Planet != planet || home.Island != island) return;
        if (!CanTalk(c, n => HomeRules.Of(n.Uid) is var (s, _) && s.Island == home.Island && s.Tid == (HomeRules.KindOf((int)soil) == 1 ? HomeRules.Soil : HomeRules.Lode))) return;
        long now = Milliseconds;
        var after = _homes.Change(home.Id, h => h.Soils.GetValueOrDefault((int)soil) is { } s && now - Math.Max(s.WateredAt, s.Planted) >= HomeRules.WaterRest && s.Watered < HomeRules.WaterCounts
            ? h with { Soils = h.Soils.SetItem((int)soil, s with { Watered = s.Watered + 1, WateredAt = now }) } : null);
        if (after is null) { await Tell(c, "This does not need water right now", stop); return; }
        var plant = after.Soils[(int)soil];
        TellOwner(after, OwnSoilWatered, soil, plant.Watered, plant.WateredAt);
        Show(after, IslandSoil, soil, SoilView(after, (int)soil));
        await c.Send(stop, SoilWatered, soil);
        if (_homes.Of(c.Account) is not { Stands: true } mine) return;
        lock (_waterings)
        {
            var (day, count) = _waterings.GetValueOrDefault(c.Account);
            if (day != DateTime.UtcNow.Date) count = 0;
            if (count >= HomeRules.WaterRewards) return;
            _waterings[c.Account] = (DateTime.UtcNow.Date, count + 1);
        }
        var seed = HomeRules.Data.Seeds[plant.Seed];
        if (_homes.Change(mine.Id, h => h.Earn([.. seed.Yield.Select(n => (int)(n * HomeRules.Ratio(h, seed) * 0.1 + 1e-6))])) is { } richer) TellResources(richer);
    }

    // ---- recipes

    async Task Learn(Connection c, Home mine, HomeRules.Lesson lesson, CancellationToken stop)
    {
        var bag = c.Items!;
        int[] news = [.. lesson.Recipes.Where(r => HomeRules.Data.Recipes.ContainsKey(r) && !mine.Recipes.Contains(r))];
        string? why = lesson.Kind != 1 ? "This recipe is learned from an item" : news.Length == 0 ? "You know this already" : mine.Level < lesson.Home ? $"Your home needs level {lesson.Home} first"
            : bag.Money < lesson.Money ? "Not enough silver" : lesson.Items.Any(i => bag.Count(i[0]) < i[1]) ? "You do not have the items for this" : null;
        if (why is not null) { await Tell(c, why, stop); return; }
        Home? after;
        using (_store.Together())
        {
            after = _homes.Change(mine.Id, h => h with { Recipes = h.Recipes.Union(news) });
            if (after is null) return;
            bag.Pay(-lesson.Money);
            foreach (var i in lesson.Items) bag.Remove(i[0], i[1]);
            Keep(c);
        }
        await ItemNews(c, stop);
        foreach (int id in news) TellOwner(after, FurnitureLearned, id);
    }

    string? CannotMake(Home h, HomeRules.Recipe? r, Connection c)
    {
        if (r is null || c.Items is not { } bag) return "There is no such recipe";
        if (r.Count < 1 || r.Activity > 0 || !HomeRules.Data.Objects.TryGetValue(r.Object, out var o)) return "Furniture as an item is not possible on this server yet";
        for (int i = 0; i < 4; i++) if (h.Facility(HomeRules.FirstWorkshop + i) < r.Need[i]) return "Your workshops need a higher level for this";
        if (o.Most > 0 && h.Objects.GetValueOrDefault(r.Object) + r.Count > o.Most) return "You cannot own more of this";
        if (bag.Money < r.Money) return "Not enough silver";
        if (h.Spend(r.Resources) is null) return "Your home does not have enough resources";
        if (r.Items.Any(i => bag.Count(i[0]) < i[1])) return "You do not have the items for this";
        return r.Materials.Any(m => Craft(c).Has(m[0]) < m[1]) ? "You do not have the materials for this" : null;
    }

    async Task Make(Connection c, long id, CancellationToken stop)
    {
        if (id is < 1 or > int.MaxValue) { await c.Send(stop, FurnitureFailed, id, 0); return; }
        var recipe = HomeRules.Data.Recipes.GetValueOrDefault((int)id);
        async Task<bool> Refused(CancellationToken stop)
        {
            var why = _homes.Of(c.Account) is not { Stands: true } h ? "You do not have a home" : !h.Recipes.Contains((int)id) ? "You have not learned this recipe" : CannotMake(h, recipe, c);
            if (why is null) return false;
            await c.Send(stop, FurnitureFailed, id, 0);
            await Tell(c, why, stop);
            return true;
        }
        if (await Refused(stop)) return;
        if (c.Casting is not null) { await c.Send(stop, FurnitureFailed, id, 0); return; }
        await Cast(c, recipe!.Chant, "Crafting", async () =>
        {
            if (c.Items is not { } bag || !Holds(c) || await Refused(CancellationToken.None)) return false;
            var craft = Craft(c);
            Home? after;
            bool progress;
            using (_store.Together())
            {
                after = _homes.Change(_homes.Of(c.Account)!.Id, h => h.Spend(recipe.Resources) is { } paid ? paid with { Objects = paid.Objects.SetItem(recipe.Object, paid.Objects.GetValueOrDefault(recipe.Object) + recipe.Count) } : null);
                if (after is null) return false;
                bag.Pay(-recipe.Money);
                foreach (var i in recipe.Items) bag.Remove(i[0], i[1]);
                foreach (var m in recipe.Materials) if (craft.Has(m[0]) - m[1] is > 0 and var left) craft.Materials[m[0]] = left; else craft.Materials.Remove(m[0]);
                if (recipe.Materials.Length > 0) Store(c, IStorage.CraftKey, craft.Save());
                Keep(c);
                progress = ResidenceProgress(c, 13, recipe.Count);
            }
            await ItemNews(c, CancellationToken.None);
            await Materials(c, recipe.Materials.Select(m => m[0]), CancellationToken.None);
            TellResources(after);
            TellObjects(after, recipe.Object, recipe.Count);
            if (progress) await HomeIntro(c, CancellationToken.None);
            return true;
        }, stop, (FurnitureCast, (int)id));
    }

    void TellObjects(Home h, int id, int gained)
    {
        TellOwner(h, ObjectsGained, id, gained);
        Show(h, IslandStock, id, h.Objects.GetValueOrDefault(id));
    }

    static readonly Lazy<ILookup<int, int>> FurnitureItems = new(() => HomeRules.Data.Objects.Where(o => o.Value.Item != 0).ToLookup(o => o.Value.Item, o => o.Key));

    /// <summary>Furniture, essences and recipes that lie in the bag as items go to the home when they are used. False if the item is none of these.</summary>
    async Task<bool> UseForHome(Connection c, int place, int slot, CancellationToken stop)
    {
        if (c.Items is not { } bag || bag.At(place, slot)?.Tid is not { } tid) return false;
        int essence = HomeRules.Data.Essences.FirstOrDefault(e => e.Value.Item == tid).Key, thing = FurnitureItems.Value[tid].FirstOrDefault();
        var lesson = HomeRules.Data.Lessons.Values.FirstOrDefault(l => l.Kind != 1 && l.Item == tid);
        if (essence == 0 && thing == 0 && lesson is null) return false;
        Home? after = null;
        if (_homes.Of(c.Account) is not { Stands: true } mine) await Tell(c, "You need a home for this", stop);
        else
            using (_store.Together())
            {
                after = _homes.Change(mine.Id, h =>
                {
                    if (lesson is not null && lesson.Recipes.All(h.Recipes.Contains)) return null;
                    if (lesson is null && thing != 0 && HomeRules.Data.Objects[thing].Most is > 0 and var most && h.Objects.GetValueOrDefault(thing) >= most) return null;
                    if (!bag.Consume(place, slot, 1)) return null;
                    return lesson is not null ? h with { Recipes = h.Recipes.Union(lesson.Recipes) } : essence != 0 ? h with { Essences = h.Essences.SetItem(essence, h.Essences.GetValueOrDefault(essence) + 1) }
                        : h with { Objects = h.Objects.SetItem(thing, h.Objects.GetValueOrDefault(thing) + 1) };
                });
                if (after is not null) Keep(c);
                else await Tell(c, "Your home cannot take more of this", stop);
            }
        if (after is null) bag.Refuse(place, slot);
        else if (lesson is not null) foreach (int id in lesson.Recipes) TellOwner(after, FurnitureLearned, id);
        else if (essence != 0) TellOwner(after, EssenceGained, essence, 1);
        else TellObjects(after, thing, 1);
        return true;
    }
}
