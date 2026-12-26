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
            await Ask(115, 0, $"!item {Fish} 2");
            await Ask(115, 0, $"!item {Cooking.Fuel} 1");
            await Ask(525, stew);
            Expect((long)(await Get(88))[1]! == 1, "Eintopf am Herd gekocht");
            await Ask(525, stew);
            await ChatShows("missing ingredients or fuel");

            // Back to where Trading left the player, the steps after this one count from there
            await Go($"!npc {Shops.On(3).First(m => m.Shop == 3).Npc.Tid}");
            await c.Send(2, new byte[13]);
            while (true) if ((await c.Next()).Length == 12 && c.LastType == World.TimeSync) break;
        }
        finally { Game.CastScale = scale; }
    }

    static void Professions(string dir)
    {
        var (id, recipe) = Crafting.Recipes.First(r => r.Value is { Station: > 0, Money: > 0, Materials.Length: > 0, Items.Length: > 0, Reputation: false, After.Length: 0 });
        Expect(Crafting.Count > 300 && recipe.Materials.All(m => Crafting.MaterialOf(m.Id) is { Capacity: > 0 }) && recipe.Products.All(p => Items.Of(p.Id) is not null),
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
        s.Materials[material.Id] = Crafting.MaterialOf(material.Id)!.Capacity;
        Expect(!s.Extract(raw, 1, bag) && bag.Count(raw) == 1, "eine volle Materialtasche nimmt nichts");

        var (better, refined) = Enumerable.Range(1000, 4000).Select(i => (i, Crafting.MaterialOf(i))).First(m => m.Item2 is { Items.Length: 0, Materials.Length: > 0 });
        var t = new Crafting.State();
        foreach (var n in refined!.Materials) t.Materials[n.Id] = n.Count * 2;
        Expect(!t.Refine(better, 3, bag) && t.Refine(better, 2, bag) && t.Has(better) == 2 && refined.Materials.All(n => t.Has(n.Id) == 0), "Material veredeln");

        var full = Bag.From(null, 1);
        const int Potion = 17077317;
        full.Loot(Potion, Items.Of(Potion)!.Stack * 30);
        Expect(!full.CanHold([new(raw, 1)]) && full.CanHold([]), "volle Tasche wird erkannt");

        t.Learned[id] = (4, 99);
        var again = Crafting.State.From(t.Save());
        Expect(again.Learned[id] == (4, 99) && again.Has(better) == 2, "Stand der Berufe bleibt erhalten");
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
            Expect(read.Learned[id] == (4, 99) && read.Has(better) == 2, "Berufe in der Datenbank");
        }
    }
}
