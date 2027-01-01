namespace CloudriseReborn;

/// <summary>Professions: the data from the client, the rules for gathering and making, and the database.</summary>
static partial class SelfTest
{
    /// <summary>The messages over the connection: gather, turn into material, learn, make.</summary>
    static async Task Working(Peer c)
    {
        async Task<object?[]> Get(long id) { while (true) if (await c.Next() is var p && c.LastType == 0 && Pickle.Unpack(p) is var m && Equals(m[0], id)) return m; }
        async Task ChatShows(string text) { while (!(await Get(World.ChatMessage)).OfType<string>().Any(s => s.Contains(text, StringComparison.Ordinal))) { } }
        Task Ask(params object?[] m) => c.Send(0xFF, Pickle.Pack(m));
        async Task Go(string where) { await Ask(115, 0, where); await Get(772); await c.Send(3, new byte[21]); }
        const int Map = 3006, Node = 12853, Table = 7999;
        const int Recipe = 6012;
        var recipe = Crafting.Of(Recipe)!;
        double scale = Game.CastScale;
        Game.CastScale = 0;
        try
        {
            await Go($"!map {Map}");
            await Ask(16);
            await Get(150);
            await Ask(137);
            await Get(673);
            var node = Quests.On(Map).First(n => n.Tid == Node);
            await Ask(11, node.Uid);
            var found = (LuaTable)((LuaTable)(await Get(12))[1]!).Array[0]!;
            var item = (LuaTable)found["crt"]!;
            int raw = (int)(long)item["tid"]!;
            Expect(Crafting.NodesOf(Map)[Node].Contains(raw), "Sammeln legt einen Fund des Sammelpunkts in die Tasche");
            if (Crafting.OreOf(raw) is null)
            {
                // A rare find can be something other than a raw material.
                raw = Crafting.NodesOf(Map)[Node].First(i => Crafting.OreOf(i) is not null);
                await Ask(115, 0, $"!item {raw} 1");
                found = (LuaTable)((LuaTable)(await Get(12))[1]!).Array[0]!;
                item = (LuaTable)found["crt"]!;
            }
            // With the bar of the client: only true and false end it, the resource is gone until it has grown again, and moving calls the work off
            var regrows = Config.Now.Crafting.RegrowSeconds;
            Rule(r => r with { Crafting = r.Crafting with { RegrowSeconds = 1 } });
            Game.CastScale = 0.1;
            var others = Quests.On(Map).Where(n => n.Tid == Node && n.Uid != node.Uid).ToArray();
            await Ask(11, others[0].Uid);
            await Get(519);
            bool gone = false;
            object?[]? end = null;
            while (end is null)
            {
                var p = await c.Next();
                if (c.LastType == World.SyncLeave) gone |= p.SequenceEqual(World.Leave([others[0].Uid]));
                else if (c.LastType == 0 && Pickle.Unpack(p) is [544L, ..] m) end = m;
            }
            Expect(gone && end is [544L, true, 0L, 0L, false], "Sammeln: der Fund verschwindet, und der Balken endet mit Erfolg");
            while (true) if (await c.Next() is var back && c.LastType == World.SyncEnter && back.SequenceEqual(World.EnterNpc(others[0]))) break; // it has grown again
            await Ask(11, others[1].Uid);
            await Get(519);
            await Ask(255);
            Expect(await Get(544) is [544L, false, 0L, 0L, false], "Sammeln: wer sich bewegt, bricht ab, und der Balken geht weg");
            Game.CastScale = 0;
            Rule(r => r with { Crafting = r.Crafting with { RegrowSeconds = regrows } });

            await Ask(519, item["uid"], 2, found["slot"], 1);
            var pocket = (LuaTable)(await Get(554))[1]!;
            Expect((long)pocket["num"]! > 0 && (long)pocket["tid"]! == Crafting.OreOf(raw)![0].Id, "der Rohstoff geht in die Materialtasche");

            await Ask(38, Recipe);
            Expect((long)(await Get(290))[1]! == Recipe, "ungelernt wird nichts hergestellt");
            await Ask(115, 0, $"!learn {Recipe}");
            Expect((long)(await Get(447))[1]! == Recipe, "Rezept gelernt");
            foreach (var n in recipe.Materials) await Ask(115, 0, $"!material {n.Id} {n.Count}");
            await Ask(115, 0, $"!money {recipe.Money}");
            foreach (var n in recipe.Items) await Ask(115, 0, $"!item {n.Id} {n.Count}");
            await Go($"!npc {Table}");
            await Ask(38, Recipe);
            var made = await Get(565);
            Expect((long)made[1]! == Recipe && (long)made[2]! == 1, "am Handwerkstisch hergestellt");
            await Ask(38, Recipe);
            Expect((long)(await Get(290))[1]! == Recipe, "ohne Material kein zweites Mal");
            await Ask(137);
            var left = ((LuaTable)(await Get(673))[1]!).Array.OfType<LuaTable>().Select(m => (long)m["tid"]!).ToArray();
            Expect(!recipe.Materials.Any(n => left.Contains(n.Id)), "das Material ist verbraucht");

            const int Fish = 16781930;
            static LuaTable Ingredient(int tid, int amount) => new LuaTable().Set("tid", (long)tid).Set("number", (long)amount);
            var stew = new LuaTable(Ingredient(Fish, 1), Ingredient(Cooking.Fuel, 1), Ingredient(Fish, 1));
            Expect(Cooking.Read(stew, out var ingredients) && ingredients[Fish] == 2 && Cooking.Match(ingredients) is { Id: 1 }, "Kochzutaten zusammenzählen und unabhängig von der Reihenfolge zuordnen");
            Expect(!Cooking.Read(new LuaTable(Ingredient(Fish, 2), Ingredient(Cooking.Fuel, 2)), out _)
                && !Cooking.Read(new LuaTable(Ingredient(Fish, -2), Ingredient(Cooking.Fuel, 1)), out _), "ungültige Kochzutaten ablehnen");
            await Ask(525, stew);
            await ChatShows("Stand near a kitchen");
            await Go($"!npc {Cooking.Kitchen}");
            var kitchen = Quests.On(Map).First(n => n.Tid == Cooking.Kitchen);
            await Ask(11, kitchen.Uid);
            Expect((long)(await Get(400))[1]! == kitchen.Uid, "Kochfenster öffnen");
            await Ask(525, stew);
            await ChatShows("missing ingredients or fuel");
            await Ask(115, 0, $"!item {Fish} 3");
            await Ask(115, 0, $"!item {Cooking.Fuel} 1");
            // Three of these were a pigment once. Refused, and the fuel and the fish for the stew are still there.
            await Ask(525, new LuaTable(Ingredient(Fish, 3), Ingredient(Cooking.Fuel, 1)));
            await ChatShows("do not match a recipe");
            await Ask(525, stew);
            Expect((long)(await Get(88))[1]! == 1, "Eintopf am Herd gekocht");
            await Ask(525, stew);
            await ChatShows("missing ingredients or fuel");

            const int LearnedDish = 10030, CookingScroll = 16843247;
            var dish = Crafting.Of(LearnedDish)!;
            Expect(dish.Cooking && Crafting.ScrollOf(CookingScroll) == LearnedDish, "Kochrezept und Rezeptrolle stammen aus den Tabellen");
            await Ask(88, LearnedDish);
            Expect((long)(await Get(290))[1]! == LearnedDish, "Kochrezept muss zuerst gelernt werden");
            await Ask(115, 0, "!level 40");
            await Ask(115, 0, $"!item {CookingScroll} 1");
            var scroll = (LuaTable)((LuaTable)(await Get(12))[1]!).Array[0]!;
            await Ask(502, ((LuaTable)scroll["crt"]!)["uid"], 2, scroll["slot"]);
            Expect((long)(await Get(447))[1]! == LearnedDish, "Kochrezept aus der Rolle gelernt");
            foreach (var n in dish.Items) await Ask(115, 0, $"!item {n.Id} {n.Count}");
            await Ask(38, LearnedDish);
            await Get(290);
            await Go($"!npc {Table}");
            await Ask(88, LearnedDish);
            Expect((long)(await Get(290))[1]! == LearnedDish, "Kochrezept braucht den Herd");
            await Go($"!npc {Cooking.Kitchen}");
            await Ask(88, LearnedDish);
            Expect(await Get(717) is [717L, (long)LearnedDish, 1L, 0L]
                && await Get(544) is [544L, true, 7L, (long)LearnedDish, false], "Kochrezept hergestellt und Fortschritt gemeldet");
            await Ask(88, LearnedDish);
            await Get(290);

            // A dish is eaten: its buff begins and its properties count.
            const int Stew = 16837316;
            var meal = Cooking.MealOf(Stew)!;
            await Ask(115, 0, $"!item {Stew} 1");
            var pot = (LuaTable)((LuaTable)(await Get(12))[1]!).Array[0]!;
            await Ask(502, ((LuaTable)pot["crt"]!)["uid"], 2, pot["slot"]);
            var buff = await Get(Buffs.Begin);
            Expect((long)buff[10]! == meal.Buff && (long)buff[4]! == meal.Time, "gegessen: der Buff des Gerichts beginnt");
            await Ask(96, (long)buff[11]!);
            Expect((long)(await Get(Buffs.End))[2]! == (long)buff[11]!, "der Buff lässt sich von Hand beenden");

            // Back to where Trading left the player, the steps after this one count from there
            await Go($"!npc {Shops.On(3).First(m => m.Shop == 3).Npc.Tid}");
            await c.Send(2, new byte[13]);
            while (true) if ((await c.Next()).Length == 12 && c.LastType == World.TimeSync) break;
        }
        finally { Game.CastScale = scale; }
    }

    static void Professions(string dir)
    {
        var (id, recipe) = Crafting.Recipes.First(r => r.Value is { Station: > 0, Money: > 0, Materials.Length: > 0, Items.Length: > 0, Reputation.Length: 0, After.Length: 0 });
        Expect(Crafting.Count > 300 && recipe.Materials.All(m => Crafting.MaterialOf(m.Id) is { Capacities.Length: > 0 }) && recipe.Products.All(p => Items.Of(p.Id) is not null),
            "Rezepte und Materialien aus dem Client");
        Expect(Crafting.Recipes.Where(r => r.Value.Station > 0).All(r => Quests.On(5).Any(n => n.Tid == r.Value.Station))
            && Crafting.Recipes.Where(r => r.Value.Trainers.Length > 0).All(r => r.Value.Trainers.Any(t => Quests.On(5).Any(n => n.Tid == t))),
            "Handwerkstisch und Lehrer stehen auf der Karte");
        const int Map = 3006, Node = 12853;
        Expect(Crafting.IsNode(Map, Node) && Quests.On(Map).Count(n => n.Tid == Node) == Config.Now.Crafting.NodesPerKind
            && Quests.On(Map).All(n => n.Uid < Crafting.FirstUid || n.From == "guess"), "Sammelpunkte im Startgebiet");
        var found = Enumerable.Range(0, 200).Select(_ => Crafting.Yield(Map, Node, Random.Shared, 0)).Distinct().ToArray();
        Expect(found.Length > 0 && found.All(i => Items.Of(i) is not null) && Crafting.Yield(Map, 1, Random.Shared, 0) == 0, "ein Sammelpunkt gibt Gegenstände seiner Liste");

        var bag = Bag.From(null, 1);
        bag.SetLevel(Levels.Last);
        var s = new Crafting.State();
        Expect(!s.Make(id, bag, 0) && s.CannotMake(id, bag, 0) is not null, "ohne Lernen kein Herstellen");
        bag.Pay(recipe.StudyMoney);
        foreach (var n in recipe.StudyItems) bag.Give(n.Id, n.Count);
        Expect(s.Study(id, bag) && bag.Money == 0 && recipe.StudyItems.All(n => bag.Count(n.Id) == 0) && !s.Study(id, bag), "lernen kostet einmal");
        foreach (var n in recipe.Items) bag.Give(n.Id, n.Count);
        foreach (var n in recipe.Materials) s.Materials[n.Id] = n.Count;
        Expect(!s.Make(id, bag, 0) && recipe.Items.All(n => bag.Count(n.Id) == n.Count), "ohne Geld bleibt alles liegen");
        bag.Pay(recipe.Money);
        Expect(s.Make(id, bag, 0) && bag.Money == 0 && s.Materials.Count == 0 && recipe.Items.All(n => bag.Count(n.Id) == 0) && recipe.Products.All(p => bag.Count(p.Id) >= p.Count),
            "herstellen nimmt Material und Geld und gibt das Ergebnis");
        Expect(!s.Make(id, bag, 0), "nichts entsteht zweimal");

        var (raw, gives) = found.Select(i => (i, Crafting.OreOf(i))).First(o => o.Item2 is not null);
        var material = gives![0];
        bag.Give(raw, 3);
        Expect(s.Extract(raw, 2, bag) && bag.Count(raw) == 1 && s.Has(material.Id) == 2 * material.Count && !s.Extract(raw, 2, bag), "Rohstoff wird Material");
        s.Materials[material.Id] = Crafting.MaterialOf(material.Id)!.CapacityAt(s.Level);
        Expect(!s.Extract(raw, 1, bag) && bag.Count(raw) == 1, "eine volle Materialtasche nimmt nichts");

        var (better, refined) = Enumerable.Range(1000, 4000).Select(i => (i, Crafting.MaterialOf(i))).First(m => m.Item2 is { Items.Length: 0, Materials.Length: > 0 });
        var t = new Crafting.State();
        foreach (var n in refined!.Materials) t.Materials[n.Id] = n.Count * 2;
        Expect(!t.Refine(better, 3, bag) && t.Refine(better, 2, bag) && t.Has(better) == 2 && refined.Materials.All(n => t.Has(n.Id) == 0), "Material veredeln");

        var full = Bag.From(null, 1);
        const int Potion = 17077317;
        full.Loot(Potion, Items.Of(Potion)!.Stack * 30);
        Expect(!full.CanHold([new(raw, 1)]) && full.CanHold([]), "volle Tasche wird erkannt");

        // The profession level: thresholds of the client, the rest carries over, and there is an end.
        var grow = new Crafting.State();
        Expect(Crafting.TopLevel == 12 && Crafting.Needed(1) == 1000 && Crafting.Needed(12) == 0, "Berufsstufen aus dem Client");
        Expect(grow.Gain(999) && grow.Level == 1 && grow.Gain(6001 + 5) && grow.Level == 3 && grow.Exp == 5, "Erfahrung steigt über mehrere Stufen");
        Expect(Crafting.MaterialOf(material.Id)!.CapacityAt(1) < Crafting.MaterialOf(material.Id)!.CapacityAt(12), "die Materialtasche wächst mit der Stufe");
        grow.Gain(int.MaxValue); grow.Gain(int.MaxValue);
        Expect(grow.Level == 12 && grow.Exp == 0 && !grow.Gain(1), "nach der höchsten Stufe kommt nichts mehr");
        var (worthy, teaches) = Crafting.Recipes.First(r => r.Value is { CraftExp: > 0, FirstExp: > 0, LearnExp: > 0, Cooking: false });
        var maker = new Crafting.State { Level = 1 };
        maker.Learned[worthy] = (0, 0);
        var stock = Bag.From(null, 1);
        foreach (var n in teaches.Items) stock.Give(n.Id, n.Count * 2);
        foreach (var n in teaches.Materials) maker.Materials[n.Id] = n.Count * 2;
        stock.Pay(teaches.Money * 2);
        Expect(maker.Make(worthy, stock, 0) && maker.Exp == teaches.CraftExp + teaches.FirstExp, "das erste Stück bringt mehr Erfahrung");

        // Dishes: a buff and properties of the client, so many at random and each in its range.
        var (dishItem, eaten) = Cooking.Meals.First(m => m.Value.Bonuses.Any(b => b.Prop == "prop_num_add_hp_max") && m.Value.Bonuses.Length > m.Value.Count);
        var rolled = Cooking.Roll(eaten, new Random(1));
        Expect(Cooking.Meals.Count >= 3 && eaten.Time > 0 && Cooking.BuffOf(eaten.Buff) is { Shown: true } && rolled.Count <= eaten.Count && rolled.Count > 0
            && rolled.All(r => eaten.Bonuses.Any(b => b.Prop == r.Key && r.Value >= b.Min && r.Value <= b.Max * eaten.Count)), "Gerichte haben Buff und Werte aus dem Client");
        var hungry = Bag.From(null, 1);
        double before = hungry.Stats().Health;
        hungry.Meal = new Dictionary<string, double> { ["prop_num_add_hp_max"] = 500 };
        Expect(hungry.Stats().Health == before + 500, "die Werte des Essens zählen");

        // Pigments stand in the same table, but their numbers are pigment colours, not kinds of food: the kitchen makes none of them.
        int Food(int kind) => Cooking.Categories.ContainsKey(kind) ? kind : Cooking.Categories.First(c => c.Value.Contains(kind)).Key;
        Dictionary<int, int> Put(params int[] kinds) => kinds.GroupBy(Food).ToDictionary(g => g.Key, g => g.Count());
        int[] colours = [.. Enumerable.Range(1, 6)];
        var mixes = colours.Select(a => Put(a))
            .Concat(colours.SelectMany(a => colours.Select(b => Put(a, b))))
            .Concat(colours.SelectMany(a => colours.SelectMany(b => colours.Select(d => Put(a, b, d))))).Select(Cooking.Match).ToArray();
        Expect(mixes.Any(m => m is null) && !mixes.Any(m => m?.Products.Any(p => p.Id is >= 16779297 and <= 16779302) == true), "Mischungen der Farbstoffe ergeben am Herd keinen Farbstoff");
        Expect(Cooking.Dishes.Count() >= 12 && Cooking.Dishes.All(d => Cooking.Match(Put(d.Ingredients)) is not null), "die Gerichte lassen sich weiter kochen");

        // Scrolls of the reputation shops are sold for silver unless the owner says otherwise.
        var scrolls = Shops.ReputationScrolls;
        bool sold = Config.Now.Crafting.ReputationRecipes;
        Expect(scrolls.Length > 20 && scrolls.All(i => Crafting.ScrollOf(i) != 0) && scrolls.All(Shops.GoodsOf(57).Contains), "Rufrezepte beim Lebensmittelhändler");
        try
        {
            Rule(r => r with { Crafting = r.Crafting with { ReputationRecipes = false } });
            Expect(!scrolls.Any(Shops.GoodsOf(57).Contains) && Shops.GoodsOf(57).Length > 0, "abschaltbar");
        }
        finally { Rule(r => r with { Crafting = r.Crafting with { ReputationRecipes = sold } }); }

        // Some scrolls come with a level of the profession.
        var climber = new Crafting.State();
        climber.SetLevel(Crafting.TopLevel);
        Expect(Crafting.GiftLevels.Order().SequenceEqual([4, 7, 10]) && climber.Reached.Count == Crafting.TopLevel - 1
            && Crafting.GiftLevels.SelectMany(Crafting.GiftsOf).All(i => Crafting.ScrollOf(i) != 0 && Items.Of(i) is not null), "Rezepte als Belohnung der Stufen");

        t.SetLevel(5);
        t.Learned[id] = (4, 99);
        var again = Crafting.State.From(t.Save());
        Expect(again.Learned[id] == (4, 99) && again.Has(better) == 2 && again.Level == 5, "Stand der Berufe bleibt erhalten");
        var folder = Path.Combine(dir, "professions");
        Directory.CreateDirectory(folder);
        using (var db = new Database(folder))
        {
            db.Add("local", new LuaTable().Set("prop_base_name", "Koch").Set("prop_base_vocation", 1L).Set("pid", 7L));
            db.Save(7, IStorage.CraftKey, t.Save());
        }
        using (var db = new Database(folder))
        {
            var read = Crafting.State.From((LuaTable)db.Load("local").Single()[IStorage.CraftKey]!);
            Expect(read.Learned[id] == (4, 99) && read.Has(better) == 2 && read.Level == 5, "Berufe in der Datenbank");
        }
    }
}
