using System.Text.Encodings.Web;
using System.Text.Json;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>
/// Game data the server needs: quests, NPCs, maps, travel points. It is read from the user's own client
/// on the first start and kept in the data folder. The project itself contains no game texts.
/// </summary>
static class Content
{
    public const int Version = 50; // raise it when the exported files change, then they are created again
    static readonly int[] StartQuests = [2932, 2933, 2934, 2935, 2936];
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static string _dir = "";
    // One name for each version, so a new one never has to remove the file of the version before. Windows has refused that on one PC.
    static readonly string StampFile = $"source-{Version}.json";

    public static T Load<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllBytes(Path.Combine(_dir, file)), Json)!;

    /// <summary>Whether data/content is complete and made by this version. Then the server runs without the game, for example on Linux.</summary>
    public static bool IsReady(string dataDir)
    {
        _dir = Path.Combine(dataDir, "content");
        var stamp = Path.Combine(_dir, StampFile);
        return File.Exists(stamp) && File.ReadAllText(stamp).StartsWith($"{Version} ", StringComparison.Ordinal);
    }

    public static void Prepare(string client, string dataDir)
    {
        _dir = Path.Combine(dataDir, "content");
        var index = new FileInfo(Path.Combine(client, "data", "_index"));
        var source = $"{Version} {index.Length} {index.LastWriteTimeUtc.Ticks}";
        var stamp = Path.Combine(_dir, StampFile);
        var last = File.Exists(stamp) ? File.ReadAllText(stamp) : Directory.Exists(_dir) && Directory.GetFiles(_dir, "source*").Length > 0 ? "older" : "";
        if (last == source) return;

        Program.Log($"Reading the game data from the client, {WhyRead(last)}. This takes a few seconds and is not repeated on the next start …");
        Directory.CreateDirectory(_dir);
        try { File.Delete(stamp); }
        catch (UnauthorizedAccessException) { File.WriteAllText(stamp, ""); } // empty counts as "not complete" just as well
        // The tables are nested deeply, so this needs more stack than the main thread has.
        Exception? error = null;
        var t = new Thread(() => { try { Export(client); } catch (Exception e) { error = e; } }, 256 << 20);
        t.Start();
        t.Join();
        if (error is not null) throw new InvalidDataException("The game data could not be read: " + error.Message, error);
        File.WriteAllText(stamp, source); // last, so an interrupted export is repeated
        Program.Log("Game data is ready");
    }

    /// <summary>What the message at the start says. No stamp means that there is no complete export.</summary>
    public static string WhyRead(string last) =>
        last == "" ? "because it is not there yet or was not read completely"
        : last.StartsWith($"{Version} ", StringComparison.Ordinal) ? "because the files of the game have changed"
        : "because this server version needs it in a new form";

    static readonly JsonSerializerOptions Dense = new(Json) { WriteIndented = false };
    static void Write(string file, object value, bool dense = false) => File.WriteAllBytes(Path.Combine(_dir, file), JsonSerializer.SerializeToUtf8Bytes(value, dense ? Dense : Json));

    // How deep each table is read. A new topic adds its own line, a table may be named by several.
    static readonly Dictionary<string, int> Depths = new()
    {
        ["scene"] = 3, ["traffic"] = 6,
        ["quest_name"] = 5, ["quest"] = 6, ["quest_target"] = 5, ["new_npcs"] = 5, ["quest_camera"] = 10, ["quest_level"] = 3,
        ["skill_book_by_vocation"] = 4, ["skill_choice"] = 4, ["skill_upgrade"] = 5, ["remnant_page"] = 3, ["skill"] = 4, ["instant_effect"] = 3, ["buff"] = 4, ["skill_combo"] = 3, ["vocation_initequip_templ"] = 5, ["vocation_templ"] = 3, ["fight_npc_prop"] = 2, ["mastery_templ"] = 3,
        ["items"] = 5, ["item_source"] = 3, ["recipe"] = 5, ["material"] = 6, ["cook_recipe"] = 5,
        ["equip_pool"] = 8, ["equip_rand_mother"] = 6,
        ["shops"] = 3, ["npcs"] = 3,
        ["strengthen_cost"] = 7, ["strengthen_bonus"] = 3, ["enchant_prop_table"] = 5, ["gem_enchant_lv_max"] = 6,
        ["player_course_lv"] = 3,
        ["exteriors"] = 4,
        ["collection"] = 4, ["emotion_act"] = 3, ["model_binds_client"] = 2, ["model_binds_action_client"] = 2, ["monster_action"] = 4,
        ["guild_lv"] = 3, ["guild_ability"] = 5, ["guild_quest"] = 4, ["guild_quest_progress"] = 4,
        ["submaps"] = 3, ["areas"] = 3,
        ["dungeons"] = 3, ["catalog_boss_list"] = 3,
    };

    /// <summary>What the files are made from. Each file has its own method below, a new one also gets a line in <see cref="Export"/>.</summary>
    sealed class Source(ClientArchive archive, Dictionary<string, Table> tables)
    {
        public ClientArchive Archive => archive;
        public readonly Dictionary<string, Table> Tables = tables;
        public SortedDictionary<int, Travel.Station> Stations = [];
        public SortedDictionary<int, Travel.MapInfo> Maps = [];
        public readonly SortedDictionary<int, SortedDictionary<int, int>> Merchants = []; // by map, known once the quests are written
        readonly Dictionary<int, Ground?> _grounds = [];

        public Ground? GroundOf(int map)
        {
            if (_grounds.TryGetValue(map, out var g)) return g;
            string at = $"asset/hmaps/{Str(Sub(Tables["scene"], (long)map), "map")}/";
            return _grounds[map] = archive.Has(at + "waypoints.graph") && archive.Has(at + "info.block") ? new(archive.Read(at + "info.block"), archive.Read(at + "waypoints.graph")) : null;
        }

        public float[]? StationOf(int map) => Maps.TryGetValue(map, out var m) && Stations.TryGetValue(m.Station, out var s) ? [(float)s.X, (float)s.Y, (float)s.Z, (float)s.Face] : null;
    }

    static void Export(string client)
    {
        var archive = new ClientArchive(client);
        var t = new ClientTables(archive.Read("data/caches/all_tables.new_cache")).Load(Depths);
        // Some maps are only left in the table (map "test" or a folder that is gone). The client shows nothing but sky there.
        var present = archive.Maps();
        foreach (var k in t["scene"].Where(s => s.Value is not Table m || !present.Contains(Str(m, "map").Split('#')[0])).Select(s => s.Key).ToArray()) t["scene"].Remove(k);
        var from = new Source(archive, t);
        WriteTravel(from); // first: the others need the travel points
        WriteCombat(from);
        WriteItems(from);
        WriteEquips(from);
        WriteQuests(from);
        WriteLevels(from);
        WriteExteriors(from);
        WriteShops(from); // after the quests, which place the merchants
        WriteAreas(from);
        WriteMounts(from);
        WriteGestures(from);
        WriteCrafting(from);
        WriteCooking(from);
        WriteDungeons(from);
        WriteAuction(from);
        WriteForge(from);
        WriteGuilds(from);
    }

    static void WriteGuilds(Source from)
    {
        var t = from.Tables;
        static SortedDictionary<int, T> Each<T>(Table all, Func<Table, T> make) => new(all.Values.OfType<Table>().ToDictionary(x => Int(x, "ID"), make));
        var abilities = Each(t["guild_ability"], a => new GuildRules.Ability(a.GetValueOrDefault("is_vitality") is true, Int(a, "vitality_price"), Int(Sub(a, "targets"), "guild_lv"), Int(Sub(a, "targets"), "buy_ability"),
            Int(Sub(a, "guild_rewards"), "bank_page"), Int(Sub(a, "guild_rewards"), "member_capacity"), Str(Sub(a, "member_rewards"), "reward_prop1"), Num(Sub(a, "member_rewards"), "reward_prop_value1")));
        var tasks = Each(t["guild_quest"], q => new GuildRules.Task(Int(q, "target_total"), Int(q, "target_guild_exp"), Int(q, "target_guild_vitality"), Int(q, "pve_quest_progress"), Int(q, "pvp_quest_progress"),
            Int(q, "member_vitality_pve"), Int(q, "member_vitality_pvp")));
        GuildRules.Milestone[] stones = [.. t["guild_quest_progress"].Values.OfType<Table>().Select(m => new GuildRules.Milestone(Int(m, "quest_progress"), Int(m, "guild_exp"), Int(m, "guild_vitality"))).OrderBy(m => m.At)];
        var levels = new SortedDictionary<int, long>(t["guild_lv"].Where(l => l.Key is long && l.Value is long).ToDictionary(l => (int)(long)l.Key, l => (long)l.Value!));
        Program.Log($"{levels.Count + 1} guild levels, {abilities.Count} abilities, {tasks.Count} tasks");
        Write("guilds.json", new GuildRules.File(levels, abilities, tasks, stones), true);
    }

    static void WriteCrafting(Source from) => Write("crafting.json", CraftingContent(from), true);

    static void WriteCooking(Source from)
    {
        var templates = from.Tables["items"].Values.OfType<Table>();
        var categories = templates.Where(i => Sub(i, "cook_material_category") is { Count: > 0 })
            .ToDictionary(i => Int(i, "tid"), i => Ints(Sub(i, "cook_material_category")));
        // Some ingredients are named by item number instead of category.
        int[] Ingredients(Table row) => [.. Enumerable.Range(1, Cooking.MaxIngredients).Select(i => Int(row, $"element_{i}")).Where(i => i > 0)];
        Crafting.Need[] Products(Table row) => [.. (Sub(row, "products")?.Values ?? Enumerable.Empty<object?>()).OfType<Table>()
            .Select(p => new Crafting.Need(Int(p, "tid"), Int(p, "count"), p.GetValueOrDefault("force_bind") is true))
            .Where(p => p.Id > 0 && p.Count > 0)];
        var dishes = from.Tables["cook_recipe"].Values.OfType<Table>()
            .Where(r => r.GetValueOrDefault("shown") is true && Int(r, "recipe_id") == 0 && Int(r, "cd") == 0)
            .Select(r => new Cooking.Dish(Int(r, "id"), Ingredients(r), Int(r, "money"), Int(r, "chant_time"), Int(r, "level_restriction"), Products(r)))
            .Where(d => d.Id > 0 && d.Ingredients.Length > 0 && d.Products.Length > 0)
            .OrderByDescending(d => d.Ingredients.Count(categories.ContainsKey)).ThenBy(d => d.Id).ToArray();
        Program.Log($"{dishes.Length} cooking recipes, {categories.Count} cooking ingredients");
        Write("cooking.json", new Cooking.File(categories, dishes), true);
    }

    /// <summary>
    /// Recipes, materials, what raw items turn into and what the gathering nodes of a map give: all from the client's tables. Where the
    /// nodes, crafting tables and trainers stood is not in them: they stand around the travel point of each map, which is our own choice.
    /// </summary>
    static object CraftingContent(Source from)
    {
        var t = from.Tables;
        static Crafting.Need[] Needs(Table? list, string id, string count) => list is null ? [] :
            [.. list.OrderBy(e => e.Key.ToString()).Select(e => e.Value).OfType<Table>().Select(n => new Crafting.Need(Int(n, id), Int(n, count))).Where(n => n.Id > 0 && n.Count > 0)];

        var recipes = new SortedDictionary<int, Crafting.Recipe>();
        foreach (var r in t["recipe"].Values.OfType<Table>())
        {
            var products = Needs(Sub(r, "products"), "tid", "count");
            if (r.GetValueOrDefault("shown") is not true || products.Length == 0) continue;
            var source = Sub(r, "source");
            // A recipe that asks for a reputation cannot be learned: the server has none yet.
            recipes[Int(r, "id")] = new(Int(r, "money"), Int(r, "chant_time"), Int(r, "cd"), Int(r, "npc_restriction"),
                Needs(Sub(r, "elements"), "tid", "count"), Needs(Sub(r, "materials"), "mid", "count"), products,
                Ints(Sub(source, "npc")), Ints(Sub(source, "quest")), Int(r, "study_cost_money"), Needs(Sub(r, "study_cost_item"), "tid", "count"),
                Int(r, "study_level_restriction"), Ints(Sub(r, "study_recipe_restriction")), Sub(r, "study_repute_restriction") is { Count: > 0 });
        }

        var materials = new SortedDictionary<int, Crafting.Material>();
        foreach (var m in t["material"].Values.OfType<Table>())
        {
            var demand = Sub(m, "item_demand");
            materials[Int(m, "ID")] = new((int)Num(Sub(m, "capacity"), 0L), (int)Num(Sub(m, "chant_time"), 0L),
                Needs(Sub(demand, "items"), "tid", "num"), Needs(Sub(demand, "materials"), "tid", "num"));
        }

        var ores = new SortedDictionary<int, Crafting.Need[]>();
        var scrolls = new SortedDictionary<int, int>();
        var known = new HashSet<int>();
        foreach (var i in t["items"].Values.OfType<Table>())
        {
            int tid = Int(i, "tid");
            known.Add(tid);
            if (Needs(Sub(i, "pocket_material"), "tid", "num") is { Length: > 0 } gives && gives.All(g => materials.ContainsKey(g.Id))) ores[tid] = gives;
            if (int.TryParse(Str(Sub(i, "effects"), "Effect_master_recipe"), out int recipe) && recipes.ContainsKey(recipe)) scrolls[tid] = recipe;
        }

        // "6:npc_id={8235,7507}": map, nodes
        var yields = new SortedDictionary<int, SortedDictionary<int, SortedSet<int>>>();
        foreach (var s in t["item_source"].Values.OfType<Table>())
        {
            if (!known.Contains(Int(s, "ID"))) continue;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "collect_source"), @"(\d+):npc_id=\{([\d,]+)\}"))
                foreach (var part in m.Groups[2].Value.Split(','))
                {
                    if (!int.TryParse(part, out int node)) continue;
                    int map = int.Parse(m.Groups[1].Value);
                    if (!yields.TryGetValue(map, out var nodes)) yields[map] = nodes = [];
                    if (!nodes.TryGetValue(node, out var items)) nodes[node] = items = [];
                    items.Add(Int(s, "ID"));
                }
        }

        // Every map with a travel point gets the crafting table and one trainer, and a few nodes of each kind the client lists for it.
        var stations = recipes.Values.Select(r => r.Station).Where(n => n > 0).Distinct().Order().ToArray();
        // As few trainers as teach everything that a trainer teaches at all
        var trainers = new List<int>();
        for (var open = recipes.Values.Where(r => r.Trainers.Length > 0).ToArray(); open.Length > 0; open = [.. open.Where(r => !r.Trainers.Any(trainers.Contains))])
            trainers.Add(open.SelectMany(r => r.Trainers).GroupBy(n => n).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key);
        var stands = new SortedDictionary<int, List<object>>();
        foreach (var (map, _) in from.Maps)
        {
            // The first map of the first six classes has no travel point, its birth place stands in.
            var birth = CloudriseReborn.Place.Birth;
            if ((from.StationOf(map) ?? (map == birth.Map ? [(float)birth.X, (float)birth.Y, (float)birth.Z, (float)birth.Face] : null)) is not { } at) continue;
            var ground = from.GroundOf(map);
            var taken = new List<float[]>();
            var here = new List<object>();
            void Put(int tid, double distance, double degrees)
            {
                if (Sub(t["new_npcs"], (long)tid) is not { } all) return;
                float[]? spot = null;
                for (int turn = 0; turn < 12 && spot is null; turn++)
                    if (ground?.Near(at, distance, (degrees + 30 * turn) * Math.PI / 180) is { } p && taken.All(o => Math.Pow(o[0] - p[0], 2) + Math.Pow(o[1] - p[1], 2) > 200 * 200)) spot = p;
                spot ??= [at[0] + (float)(distance * Math.Cos(degrees * Math.PI / 180)), at[1] + (float)(distance * Math.Sin(degrees * Math.PI / 180)), at[2]];
                taken.Add(spot);
                float face = (float)((Math.Atan2(at[1] - spot[1], at[0] - spot[0]) * 180 / Math.PI + 360) % 360);
                here.Add(new { tid, place = new[] { spot[0], spot[1], spot[2], face }, template = NpcFields.Where(all.ContainsKey).ToDictionary(f => f, f => all[f]) });
            }
            foreach (var (i, tid) in stations.Concat(trainers).Index()) Put(tid, 700, 10 + 40 * i);
            Put(Cooking.Kitchen, 650, 200);
            if (yields.TryGetValue(map, out var nodes))
                foreach (var (i, node) in nodes.Keys.Index())
                    for (int n = 0; n < Crafting.MostNodes; n++) Put(node, 1500 + 500 * n, 360.0 * i / nodes.Count + 25 * n);
            if (here.Count > 0) stands[map] = here;
        }
        Program.Log($"{recipes.Count} recipes, {materials.Count} materials, gathering nodes on {yields.Keys.Count(stands.ContainsKey)} maps");
        return new { recipes, materials, ores, scrolls, yields, stands };
    }

    static void WriteDungeons(Source from) => Write("dungeons.json", DungeonContent(from), true);

    /// <summary>
    /// Levels, group sizes and which difficulties were open come from `dungeons`, the entrances and the places of the bosses from the client's
    /// book of bosses, `catalog_boss_list`. A boss without a place there (most hidden last ones) is left out. Where players arrived is not in the client:
    /// they do some 15 meters from each boss, which is our own choice.
    /// </summary>
    static Dungeons.File DungeonContent(Source from)
    {
        const int Entrance = 89, Passage = 148, Exit = 156; // new_npcs: a dungeon's entrance, a portal circle, a portal
        var npcs = from.Tables["new_npcs"];
        var byModel = npcs.Values.OfType<Table>().GroupBy(n => Str(n, "prop_base_model_id")).ToDictionary(g => g.Key, g => Int(g.First(), "ID"));
        Dictionary<string, JsonElement> Template(long tid, string? name = null)
        {
            var t = Sub(npcs, tid)!;
            var fields = NpcFields.Where(t.ContainsKey).ToDictionary(f => f, f => JsonSerializer.SerializeToElement(t[f]));
            fields["tid"] = JsonSerializer.SerializeToElement(tid);
            if (name is not null) fields["prop_base_name"] = JsonSerializer.SerializeToElement(name);
            return fields;
        }
        static float[]? At(Table row) => Sub(row, "Position") is { Count: >= 3 } p ? [(float)Num(p, 1L), (float)Num(p, 2L), (float)Num(p, 3L), (float)((Num(p, 4L) + 720) % 360)] : null;
        static bool IsOpen(string when) => when == "1" || DateTime.TryParseExact(when, "yyyy-MM-dd-HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) && day < DateTime.UtcNow;

        var rows = from.Tables["catalog_boss_list"].Values.OfType<Table>().OrderBy(r => Int(r, "ID")).ToArray();
        var all = new SortedDictionary<int, Dungeons.Dungeon>();
        foreach (var d in from.Tables["dungeons"].Values.OfType<Table>())
        {
            int id = Int(d, "ID");
            if (Sub(from.Tables["scene"], (long)id) is not { } scene || Int(scene, "type") != 1) continue;
            var modes = new SortedDictionary<int, Dungeons.Mode>();
            foreach (var (i, difficulty) in Sub(d, "difficulty") ?? [])
                if (IsOpen(Str(Sub(d, "open_time"), i)) && Str(Sub(d, "array"), i).Split('-') is [var least, var most] && int.TryParse(least, out int min) && int.TryParse(most, out int max))
                    modes[(int)(long)difficulty!] = new((int)Num(Sub(d, "level"), i), min, max);
            if (modes.Count == 0) continue;

            var ground = from.GroundOf(id);
            // Without a waypoint net nearby a few steps to the side have to do.
            float[] Beside(float[] at, double distance, double toward = 0)
            {
                for (int turn = 0; turn < 12; turn++)
                    if (ground?.Near(at, distance, (at[3] + toward + 30 * (turn % 2 == 0 ? turn / 2 : -(turn + 1) / 2)) * Math.PI / 180) is { } p)
                        return [p[0], p[1], p[2], (float)((Math.Atan2(at[1] - p[1], at[0] - p[0]) * 180 / Math.PI + 360) % 360)];
                double way = (at[3] + toward) * Math.PI / 180;
                return [at[0] + (float)(400 * Math.Cos(way)), at[1] + (float)(400 * Math.Sin(way)), at[2], (float)((at[3] + toward + 180) % 360)];
            }
            var stops = new List<Dungeons.Stop>();
            foreach (var r in rows.Where(r => Int(r, "sceneID") == id && r.GetValueOrDefault("isBoss") is not true && (int)Num(Sub(r, "MapID"), 1L) == id))
            {
                if (At(r) is not { } at) continue;
                int[] when = [.. Ints(Sub(r, "difficulty")).Where(modes.ContainsKey)];
                var tids = Ints(Sub(r, "npcID")).Where(n => Sub(npcs, (long)n) is not null).ToArray();
                if (when.Length == 0 || tids.Length == 0) continue;
                // The book lists some bosses once for each difficulty.
                if (stops.FindIndex(s => s.Bosses[0].Tid == tids[0] && s.Bosses[0].Place.AsSpan().SequenceEqual(at)) is >= 0 and var same)
                {
                    stops[same] = stops[same] with { Bosses = [.. stops[same].Bosses.Select(b => b with { Difficulties = [.. b.Difficulties.Union(when)] })] };
                    continue;
                }
                var arrive = Beside(at, 1500);
                stops.Add(new(arrive, Beside(arrive, 400, 90), [.. tids.Select((n, i) => new Dungeons.Boss(n, i == 0 ? at : [.. Beside(at, 250 + 150 * i)[..3], at[3]], when, Template(n)))]));
            }
            // The most difficult ones of some have no bosses in the book. There would be nothing to do.
            foreach (int empty in modes.Keys.Where(m => !stops.Any(s => s.Bosses.Any(b => b.Difficulties.Contains(m)))).ToArray()) modes.Remove(empty);
            if (stops.Count == 0) continue;

            Dungeons.Stand? door = null;
            foreach (var r in rows.Where(r => Int(r, "sceneID") == id && r.GetValueOrDefault("isBoss") is true))
                if (At(r) is { } at && (int)Num(Sub(r, "MapID"), 1L) is var map && from.Maps.ContainsKey(map))
                    door ??= new(map, at, Template(byModel.GetValueOrDefault("portal_dungeons_" + Str(scene, "map"), Entrance), Str(d, "name")));
            all[id] = new(Str(d, "name"), modes, door, Beside(stops[0].Arrive, 400, 180), [.. stops]);
        }
        Program.Log($"{all.Count} dungeons, {all.Values.Count(d => d.Door is not null)} of them with an entrance, {all.Values.Sum(d => d.Stops.Sum(s => s.Bosses.Length))} bosses");
        return new(all, Template(Passage), Template(Exit));
    }

    /// <summary>What the search of the auction house needs: kind, quality and the names of every item.</summary>
    static void WriteAuction(Source from)
    {
        var items = new SortedDictionary<int, int[]>();
        var origins = new Dictionary<int, string>();
        foreach (var i in from.Tables["items"].Values.OfType<Table>())
        {
            int tid = Int(i, "tid");
            items[tid] = [Int(i, "klass"), Int(i, "quality")];
            if (Str(i, "name") is { } name && name.StartsWith("L(\"", StringComparison.Ordinal)) origins[tid] = name[3..^2];
        }
        // Lines of "number, original, translation"
        var translated = origins.Values.Distinct().ToDictionary(n => n, n => new[] { n, "", "" });
        foreach (var (language, at) in new[] { ("en", 1), ("de", 2) })
            foreach (var line in System.Text.Encoding.UTF8.GetString(from.Archive.Read($"data/tables/locale/{language}.tab")).Split('\n'))
                if (line.Split('\t') is [_, var origin, var translation, ..] && translated.TryGetValue(origin, out var t)) t[at] = translation.Trim();
        var codes = items.Select(i => i.Key >> 24 << 8 | i.Value[0]).Distinct().Order().ToArray();
        Write("auction.json", new Goods.File(codes, new(items), origins.ToDictionary(o => o.Key, o => translated[o.Value])), true);
    }

    /// <summary>
    /// Strengthening and enchanting. The tables repeat the same few price lists for thousands of keys, so each list is written once.
    /// </summary>
    static void WriteForge(Source from)
    {
        static Dictionary<int, Table> ByNumber(Table? t) => (t ?? []).Where(e => e.Value is Table && int.TryParse(e.Key.ToString(), out _)).ToDictionary(e => int.Parse(e.Key.ToString()!), e => (Table)e.Value!);
        static int Listed<T>(T list, List<T> all, Dictionary<string, int> known)
        {
            string text = JsonSerializer.Serialize(list);
            if (!known.TryGetValue(text, out int n)) { known[text] = n = all.Count; all.Add(list); }
            return n;
        }
        var equips = from.Tables["items"].Values.OfType<Table>().Where(i => Items.IsEquip(Int(i, "tid"))).ToArray();
        var levels = equips.Select(i => Int(i, "templ_lv")).ToHashSet();

        var prices = new SortedDictionary<int, int[]>();
        var limits = new SortedDictionary<int, int>();
        var (priceLists, knownPrices) = (new List<Dictionary<int, int[]>>(), new Dictionary<string, int>());
        var (limitLists, knownLimits) = (new List<Dictionary<int, int>>(), new Dictionary<string, int>());
        foreach (var (key, row) in ByNumber(from.Tables["strengthen_cost"]))
        {
            int For(string mode)
            {
                var list = new Dictionary<int, int[]>();
                foreach (var (level, cost) in ByNumber(Sub(row, mode)).OrderBy(l => l.Key))
                    if (levels.Contains(level) && Sub(cost, "mats") is { Count: 1 } mats && Sub(mats, 1L) is { } mat && Num(mat, 1L) is > 0 and var material && Num(mat, 2L) is > 0 and var count)
                        list[level] = [Int(cost, "money"), (int)material, (int)count];
                return list.Count == 0 ? -1 : Listed(list, priceLists, knownPrices);
            }
            prices[key] = [For("pve"), For("pvp")];
            if (Sub(row, "str_max_lvs") is { } most) limits[key] = Listed(levels.Order().Where(l => Num(most, (long)l) > 0).ToDictionary(l => l, l => (int)Num(most, (long)l)), limitLists, knownLimits);
        }

        // Three values of old treasures have 999 as a placeholder.
        var bonus = new SortedDictionary<string, double[]>(StringComparer.Ordinal);
        foreach (var (prop, v) in from.Tables["strengthen_bonus"])
            if (v is Table b && Enumerable.Range(1, b.Count).Select(n => Num(b, (long)n)).ToArray() is var all && all.All(x => x is > 0 and < 1)) bonus[prop.ToString()!] = all;

        var charms = new SortedDictionary<int, Forge.Charm>();
        foreach (var i in from.Tables["items"].Values.OfType<Table>())
            if (Sub(i, "enchant") is { } own && Sub(from.Tables["enchant_prop_table"], (long)Int(own, "enchant_id")) is { } e && Sub(Sub(e, "props"), 1L) is { } prop)
            {
                int level = Int(i, "enchant_lv");
                double amount = Num(Sub(e, "numeric"), (long)level);
                if (amount > 0) charms[Int(i, "tid")] = new(Int(own, "enchant_id"), level, Str(prop, 1L), amount, Int(e, "part_mask"), Int(e, "vocation_restriction"), Int(e, "level_restriction"), Int(e, "target_restriction"),
                    int.TryParse(Sub(i, "extra_values") is { } extra ? extra.GetValueOrDefault(1L)?.ToString() ?? extra.GetValueOrDefault("1")?.ToString() : "", out int highest) ? highest : 0);
            }
        var charmLimits = new SortedDictionary<string, SortedDictionary<int, int>>(StringComparer.Ordinal);
        foreach (string mode in new[] { "pve", "pvp" })
            foreach (var (level, kinds) in ByNumber(Sub(from.Tables["gem_enchant_lv_max"], mode)))
                foreach (var (kind, classes) in ByNumber(kinds))
                    foreach (var (klass, limit) in ByNumber(classes))
                        if (limit.ContainsKey("enchant_max_lv"))
                        {
                            string key = $"{mode}_{kind}_{klass}";
                            if (!charmLimits.TryGetValue(key, out var list)) charmLimits[key] = list = [];
                            list[level] = Int(limit, "enchant_max_lv");
                        }
        Dictionary<int, int> Own(string field) => equips.Where(i => i.GetValueOrDefault(field) is long).ToDictionary(i => Int(i, "tid"), i => Int(i, field));
        var lasting = equips.Where(i => Int(i, "tid") >> 24 is 5 or 6 && Int(i, "max_durability") <= 0).Select(i => Int(i, "tid")).ToHashSet();
        Program.Log($"{prices.Count} prices for strengthening in {priceLists.Count} lists, {charms.Count} charms");
        Write("forge.json", new Forge.File(new(prices), [.. priceLists], new(limits), [.. limitLists], Own("strengthen_level_max"), new(bonus), new(charms), new(charmLimits), Own("enchant_level_max"), lasting), true);
    }

    static void WriteAreas(Source from) => Write("areas.json", AreaContent(from.Tables["areas"], from.Tables["submaps"]));

    /// <summary>
    /// The parts of a map that have their own picture on the minimap: the area number the client knows them by and the rectangle
    /// of the picture. The picture's name carries it: "g10_left_top_width_height", top is the largest y.
    /// </summary>
    static SortedDictionary<int, Areas.Part[]> AreaContent(Table areas, Table submaps)
    {
        var numbers = new Dictionary<(int, int), int>(); // (map, submap) to area
        foreach (var (k, v) in areas.OrderBy(a => a.Key is long n ? n : 0))
            if (k is long key && v is Table a) numbers.TryAdd((Int(a, "map_id"), Int(a, "submap_id")), (int)(key & 0xFFF));
        var parts = new Dictionary<int, List<Areas.Part>>();
        foreach (var s in submaps.Values.OfType<Table>())
        {
            int map = Int(s, "map_id"), sub = Int(s, "submap_id");
            var name = Str(s, "mapResoure").Split('_');
            if (sub == 0 || s.GetValueOrDefault("isShow") is not true || name.Length != 5 || !numbers.TryGetValue((map, sub), out int area)) continue;
            var at = name[1..].Select(n => double.TryParse(n, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : double.NaN).ToArray();
            if (at.Any(double.IsNaN)) continue;
            if (!parts.TryGetValue(map, out var list)) parts[map] = list = [];
            list.Add(new(area, at[0], at[1], at[2], at[3]));
        }
        Program.Log($"{parts.Values.Sum(p => p.Count)} map sections on {parts.Count} maps");
        return new(parts.ToDictionary(p => p.Key, p => p.Value.OrderBy(x => x.Width * x.Height).ToArray()));
    }

    static void WriteTravel(Source from)
    {
        (from.Stations, from.Maps) = TravelContent(from.Tables["scene"], from.Tables["traffic"]);
        // Where each class begins. A class whose own map the client no longer has begins with the first ones.
        var births = Vocations(from.Tables).Where(v => Sub(from.Tables["scene"], (long)Int(v.Value, "BornScendTID")) is not null)
            .ToDictionary(v => v.Key, v => new Place(Int(v.Value, "BornScendTID"), Num(v.Value, "Bornfx"), Num(v.Value, "Bornfy"), Num(v.Value, "Bornfz"), (Num(v.Value, "BornFaceDegree") + 360) % 360));
        Write("travel.json", new { stations = from.Stations, maps = from.Maps, births });
    }

    static void WriteCombat(Source from) => Write("combat.json", CombatContent(from.Tables));

    static void WriteItems(Source from) => Write("items.json", ItemContent(from.Tables), true);

    static void WriteEquips(Source from) => Write("equips.json", EquipContent(from.Tables), true);

    static void WriteQuests(Source from) => Write("quests.json", QuestContent(from.Tables, from.GroundOf, from.StationOf, put =>
    {
        foreach (var (map, m) in from.Maps)
            if (from.StationOf(map) is { } at) from.Merchants[map] = PlaceMerchants(from.Tables["npcs"], m.Name, at, from.GroundOf(map), (tid, place) => put(map, tid, place));
    }));

    static void WriteLevels(Source from) =>
        Write("levels.json", (Sub(from.Tables["player_course_lv"], "ups") ?? []).Where(l => l.Key is long and >= Levels.First and <= Levels.Last && l.Value is long).ToDictionary(l => (int)(long)l.Key, l => l.Value));

    /// <summary>The names of the client's large pictures. The cards of the shop window show only these, everything else becomes "???".</summary>
    static HashSet<string> LargePictures(ClientArchive archive)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var list in archive.Files.Where(f => f.StartsWith("asset/interface/Resource/image/bigicon_", StringComparison.Ordinal) && f.EndsWith(".xml", StringComparison.Ordinal) && archive.Has(f)))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.UTF8.GetString(archive.Read(list)), "<sprite n=\"([^\"]+)\""))
                names.Add(Path.GetFileNameWithoutExtension(m.Groups[1].Value));
        return names;
    }

    /// <summary>Clothes for the wardrobe. Sold: what the client itself lists for its shop (exterior_class 0) and shows.</summary>
    static void WriteExteriors(Source from)
    {
        var large = LargePictures(from.Archive);
        Write("exteriors.json", new SortedDictionary<int, Mall.Exterior>(from.Tables["exteriors"].Values.OfType<Table>()
        .Where(x => Int(x, "klass") is >= 1 and <= 11 && Int(x, "tid") > 0 && Str(x, "name").StartsWith("L(\"", StringComparison.Ordinal)).ToDictionary(x => Int(x, "tid"), x =>
        {
            string? Icon(string field) => Str(x, field) is { Length: > 0 } s ? s : null;
            var piece = new Mall.Exterior(Int(x, "klass"), Int(x, "quality"), Int(x, "gender_restriction"), Int(x, "vocation_restriction"), Str(x, "name"),
                Str(x, "icon_id"), Icon("icon_male"), Icon("icon_female"), Icon("icon_luoli"), (int)Num(Sub(x, "suite_ids"), 1L),
                x.GetValueOrDefault("exterior_class") is 0L && x.GetValueOrDefault("ui_show") is true);
            return piece with { Cards = [Card(1), Card(2), Card(3)] };

            // What the card asks for: clothes drop "_body" from the name, weapons are known there without "wpn_". Empty: there is none.
            string Card(int body)
            {
                var name = piece.IconFor(body);
                if (large.Contains(piece.Tab == 1 ? name.Replace("_body", "") : name)) return name;
                return name.StartsWith("wpn_", StringComparison.Ordinal) && large.Contains(name[4..]) ? name[4..] : "";
            }
        })), true);
    }

    /// <summary>Those whose model is missing are left out. What ride_params means is read from OnRideBuffStart in combat/default/buff_default.</summary>
    static void WriteMounts(Source from)
    {
        var mounts = new SortedDictionary<int, Mounts.Mount>();
        var large = LargePictures(from.Archive);
        // The sets for riding: what the player does standing, walking, running and turning. The client looks up the animal's own move by the same name,
        // so the set that fits is the one whose names the animal knows best. The first of several is the original's usual one (149).
        string[] Moves(Table set) => [Str(Sub(set, "idle"), 1L), Str(set, "walk_f"), Str(set, "run_f"), Str(set, "walk_b"), Str(set, "run_l"), Str(Sub(Sub(set, "habit"), 1L), 1L)];
        var sets = from.Tables["monster_action"].Values.OfType<Table>().Select(s => (Id: Int(s, "ID"), Moves: Moves(s)))
            .Where(s => s.Moves[0].StartsWith("ride_y09") && s.Moves[1].StartsWith("ride_y01") && s.Moves[2].StartsWith("ride_y02") && s.Moves[4].StartsWith("ride_y06")).OrderBy(s => s.Id).ToArray();
        int SetFor(int animal) => Sub(from.Tables["model_binds_action_client"], (long)animal) is { } own ? sets.MaxBy(s => s.Moves.Count(own.ContainsKey)).Id : 0;
        foreach (var x in from.Tables["collection"].Values.OfType<Table>().Where(x => Int(x, "klass") == Mounts.Kind))
        {
            var ride = Sub(Sub(from.Tables["buff"], (long)Int(x, "ride_buff")), "ride_params");
            int bind = (int)Num(ride, 1L);
            if (bind == 0 || Sub(from.Tables["model_binds_client"], (long)bind) is not { } model) continue;
            double Or(long n, double other) => ride!.GetValueOrDefault(n) is long or double ? Num(ride, n) : other;
            var first = Sub(Sub(x, "hierarchy"), 1L);
            mounts[Int(x, "ID")] = new(Str(first, "name"), Str(first, "icon_id"), Int(first, "quality"), Int(x, "vocation_restriction"), Int(x, "level_restriction"),
                Ints(Sub(x, "camp_restriction")).Contains(0), x.GetValueOrDefault("ui_show") is true, Int(x, "ride_buff"), bind, SetFor(Int(model, "action_id")),
                Or(2, 0.8), Or(3, 0), Int(model, "can_fly") > 0, Or(4, 1) > 0, Or(5, 0) > 0, Or(6, 1) > 0, large.Contains(Str(first, "icon_id")));
        }
        Program.Log($"{mounts.Count} mounts, {mounts.Values.Count(m => m.Flies)} of them fly");
        Write("mounts.json", new { mounts, noFlying = from.Tables["scene"].Where(s => s.Key is long && s.Value is Table m && Int(m, "is_ban_fly") != 0).Select(s => (long)s.Key).Order() }, true);
    }

    /// <summary>The gestures everybody has: shown in the window without unlocking, and run by the two scripts that are known.</summary>
    static void WriteGestures(Source from)
    {
        var acts = from.Tables["emotion_act"];
        Gestures.Gesture? Act(int id) => Sub(acts, (long)id) is { } a ? new(id, Math.Max(0, Int(a, "duration")), Int(a, "stop_when_move") == 1) : null;
        var own = new SortedDictionary<int, Gestures.Gesture>();
        foreach (var x in from.Tables["collection"].Values.OfType<Table>())
            if (Int(x, "klass") == Gestures.Kind && Int(x, "subklass") == Gestures.Group && x.GetValueOrDefault("ui_show") is true && Int(x, "unactive_hide") == 0
                && (Str(x, "script_file").EndsWith("/emotion_act.lua") || Int(x, "ID") == Gestures.GuessId) && Act(Int(x, "emotionact_id")) is { } act)
                own[Int(x, "ID")] = act;
        Program.Log($"{own.Count} gestures");
        Write("gestures.json", new Gestures.File(new(own), Gestures.GuessActs.ToDictionary(id => id, id => Act(id) ?? throw new InvalidDataException($"gesture {id} is missing"))));
    }

    static void WriteShops(Source from) => Write("shops.json", new { shops = ShopContent(from.Tables), merchants = from.Merchants });

    // Some tables use "2932" as a key, others 2932.
    static Table? Sub(Table? t, object key) => (t?.GetValueOrDefault(key) ?? (key is long n ? t?.GetValueOrDefault(n.ToString()) : null)) as Table;
    static string Str(Table? t, object key) => t?.GetValueOrDefault(key) as string ?? "";
    static double Num(Table? t, object key) => t?.GetValueOrDefault(key) switch { long n => n, double d => d, _ => 0 };
    static int Int(Table? t, string key) => (int)Num(t, key);
    static int[] Ints(Table? t) => t is null ? [] : [.. t.OrderBy(kv => kv.Key is long n ? n : 0).Select(kv => kv.Value).OfType<long>().Select(n => (int)n)];

    static Dictionary<int, Table> Vocations(Dictionary<string, Table> t) => t["vocation_templ"].Where(v => int.TryParse(v.Key.ToString(), out _) && v.Value is Table)
        .ToDictionary(v => int.Parse(v.Key.ToString()!), v => (Table)v.Value!);

    static (SortedDictionary<int, Travel.Station> Stations, SortedDictionary<int, Travel.MapInfo> Maps) TravelContent(Table scenes, Table traffic)
    {
        var stations = new SortedDictionary<int, Travel.Station>();
        foreach (var s in traffic.Values.OfType<Table>().SelectMany(g => g.Values).OfType<Table>())
        {
            var at = (X: Num(s, "fX"), Y: Num(s, "fY"), Z: Num(s, "fZ"));
            if (at == default || Sub(scenes, (long)Int(s, "map_id")) is null) continue;
            stations[Int(s, "ID")] = new(Int(s, "map_id"), Str(s, "name"), at.X, at.Y, at.Z, Num(s, "fYaw"), s.GetValueOrDefault("is_show") is true);
        }
        var maps = new SortedDictionary<int, Travel.MapInfo>();
        foreach (var (k, v) in scenes)
        {
            if (k is not long id || v is not Table m) continue;
            // Arrival point: the first one the client shows on its map, otherwise the first one at all
            var here = stations.Where(s => s.Value.Map == id).ToArray();
            maps[(int)id] = new(Str(m, "name"), Int(m, "type"), here.FirstOrDefault(s => s.Value.Shown, here.FirstOrDefault()).Key);
        }
        return (stations, maps);
    }

    /// <summary>All items with the rules for where they go, what using them does, and where the client says they come from: quests and enemies.</summary>
    static object ItemContent(Dictionary<string, Table> t)
    {
        static int[] Numbers(string s) => [.. s.Split(',').Select(x => int.TryParse(x, out int n) ? n : 0).Where(n => n != 0)];
        var items = new SortedDictionary<int, int[]>();
        var uses = new SortedDictionary<int, Items.Use>();
        foreach (var i in t["items"].Values.OfType<Table>())
        {
            int tid = Int(i, "tid");
            items[tid] = new Items.Template(Int(i, "part_restriction"), Int(i, "storage"), Int(i, "max_stack"), Int(i, "sell_price"),
                Int(i, "vocation_restriction"), Int(i, "level_restriction"), i.GetValueOrDefault("discard") is true, Int(i, "capacity"), Int(i, "buy_price")).Save();
            var effects = Sub(i, "effects");
            long money = long.TryParse(Str(effects, "Effect_money"), out long m) ? m : 0;
            // "10000", or three numbers of which the last one is the amount
            int heal = int.TryParse(Str(effects, "Effect_recovery").Split('#')[^1], out int h) ? h : 0;
            // "1_816;10#2_101;1": kind_number;count, sometimes followed by how it is bound
            var gives = Str(effects, "Effect_additem").Split('#').Select(g => g.Split(';', '_')).Where(g => g.Length >= 3 && g.Take(3).All(x => int.TryParse(x, out _)))
                .Select(g => new[] { int.Parse(g[0]) << 24 | int.Parse(g[1]), int.Parse(g[2]) }).ToArray();
            int mount = Sub(t["collection"], (long)(int.TryParse(Str(effects, "Effect_mount"), out int c) ? c : 0)) is { } x && Int(x, "klass") == Mounts.Kind ? c : 0;
            if (money != 0 || heal != 0 || gives.Length > 0 || mount != 0) uses[tid] = new(Int(i, "consume_count"), money, heal, gives, mount);
        }
        var rewards = new SortedDictionary<int, SortedSet<int>>();
        // The client lists the loot of an enemy for every difficulty of its map. The server knows no difficulties yet: it takes the lowest one.
        var listed = new SortedDictionary<(int Map, int Npc), SortedDictionary<int, SortedSet<int>>>();
        var common = new SortedSet<int>();
        foreach (var s in t["item_source"].Values.OfType<Table>())
        {
            int tid = Int(s, "ID");
            if (!items.ContainsKey(tid)) continue;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "quest_source"), @"quest:\{([\d,]+)\}"))
                foreach (int quest in Numbers(m.Groups[1].Value)) { if (!rewards.TryGetValue(quest, out var list)) rewards[quest] = list = []; list.Add(tid); }
            // "1009*4:npc_id={1390,2677}": map, difficulty, enemies
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "scene_source"), @"(\d+)\*(\d+):npc_id=\{([\d,]+)\}"))
                foreach (int npc in Numbers(m.Groups[3].Value))
                {
                    var key = (int.Parse(m.Groups[1].Value), npc);
                    if (!listed.TryGetValue(key, out var difficulties)) listed[key] = difficulties = [];
                    int difficulty = int.Parse(m.Groups[2].Value);
                    if (!difficulties.TryGetValue(difficulty, out var list)) difficulties[difficulty] = list = [];
                    list.Add(tid);
                }
        }
        // Our own rule for enemies the client lists nothing for: the ordinary healing potions (class 3, up to quality 3).
        foreach (var i in t["items"].Values.OfType<Table>())
            if (Int(i, "tid") is var potion && uses.GetValueOrDefault(potion) is { Heal: > 0 } && Int(i, "klass") == 3 && Int(i, "quality") <= 3) common.Add(potion);
        var drops = listed.GroupBy(l => l.Key.Map).ToDictionary(m => m.Key, m => m.ToDictionary(l => l.Key.Npc, l => l.Value.First().Value));
        Program.Log($"{items.Count} items, {rewards.Count} quests with rewards, drops for {listed.Count} enemies, {common.Count} common items");
        return new { items, uses, rewards, drops, common };
    }

    // Merchants by the word in their title, the shops of all their levels, and one from the city of Jiangdu for maps without an own one
    static readonly (string[] Titles, int[] Shops, int Anyone)[] Trades =
        [(["武器商"], [1, 53, 52], 5534), (["防具商"], [2, 55, 54], 5527), (["食材商", "食品商"], [57], 5535), (["杂货商", "道具商"], [3, 4], 5536), (["仓库"], [CloudriseReborn.Shops.Bank], 5531), (["信使"], [CloudriseReborn.Shops.Post], 5532),
            (["龙星商会"], [CloudriseReborn.Shops.Auction], 5523), (["盟会管理员", "盟会管事"], [CloudriseReborn.Shops.Guild], 5522), ([], [CloudriseReborn.Shops.GuildBank], 7753)];

    /// <summary>
    /// The goods of the common shops. The client lists with every item where to buy it. Shops for reputation, events and arenas
    /// are left out: they took other currencies, and the client does not know which.
    /// </summary>
    static object ShopContent(Dictionary<string, Table> t)
    {
        var goods = new Dictionary<int, SortedSet<(int Level, int Tid)>>();
        foreach (var s in t["item_source"].Values.OfType<Table>())
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "shop_source"), @"shop:\{([\d,]+)\}"))
                foreach (var part in m.Groups[1].Value.Split(','))
                    if (int.TryParse(part, out int shop) && Sub(t["items"], (long)Int(s, "ID")) is { } item)
                    {
                        if (!goods.TryGetValue(shop, out var list)) goods[shop] = list = [];
                        list.Add((Int(item, "level_restriction"), Int(s, "ID")));
                    }
        return Trades.Where(k => k.Shops[0] > 0).ToDictionary(k => k.Shops[0], k => new Shops.Shop(Str(Sub(t["shops"], (long)k.Shops[0]), "name"), Int(Sub(t["shops"], (long)k.Shops[0]), "type"),
            [.. k.Shops.SelectMany(s => goods.GetValueOrDefault(s, [])).Distinct().OrderBy(g => g.Level).ThenBy(g => g.Tid).Select(g => g.Tid)], Num(Sub(t["shops"], (long)k.Shops[0]), "repair_coef")));
    }

    /// <summary>One merchant of each kind around the travel point. Taken are those the client files under a place of the same name.</summary>
    static SortedDictionary<int, int> PlaceMerchants(Table npcs, string mapName, float[] station, Ground? ground, Action<int, float[]> put)
    {
        static string Plain(string s) => s.StartsWith("L(\"") ? s[3..^2] : s;
        string name = Plain(mapName);
        var here = npcs.Values.OfType<Table>().Where(n => name.Length >= 3 && Str(n, "category").Split('\\').Skip(1).FirstOrDefault()?.StartsWith(name[..3]) == true).OrderBy(n => Int(n, "ID")).ToArray();
        var result = new SortedDictionary<int, int>();
        var taken = new List<float[]>();
        foreach (var (i, trade) in Trades.Index())
        {
            int tid = here.FirstOrDefault(n => trade.Titles.Any(w => Plain(Str(n, "npc_title")).StartsWith(w))) is { } own ? Int(own, "ID") : trade.Anyone;
            float[]? spot = null;
            for (int turn = 0; turn < 12 && spot is null; turn++)
                if (ground?.Near(station, 500, (45 + 72 * i + 30 * turn) * Math.PI / 180) is { } p && taken.All(o => Math.Pow(o[0] - p[0], 2) + Math.Pow(o[1] - p[1], 2) > 150 * 150)) spot = p;
            double side = (45 + 72 * i + (i > 4 ? 36 : 0)) * Math.PI / 180;
            spot ??= [station[0] + 350 * (float)Math.Cos(side), station[1] + 350 * (float)Math.Sin(side), station[2]];
            taken.Add(spot);
            put(tid, [spot[0], spot[1], spot[2], (float)((Math.Atan2(station[1] - spot[1], station[0] - spot[0]) * 180 / Math.PI + 360) % 360)]);
            result[tid] = trade.Shops[0];
        }
        return result;
    }

    /// <summary>What the client's script needs to draw the values of equipment, see <see cref="Equips"/>.</summary>
    static object EquipContent(Dictionary<string, Table> t)
    {
        static string[] Keys(Table? k) => [.. (k ?? []).Where(e => e.Value is true).Select(e => e.Key.ToString()!)];
        var kinds = new SortedDictionary<int, Equips.Kind>();
        foreach (var i in t["items"].Values.OfType<Table>())
            if (Int(i, "tid") is var tid && Items.IsEquip(tid))
                kinds[tid] = new(Int(i, "klass"), Int(i, "quality"), i.GetValueOrDefault("is_pvp") is true, Int(i, "templ_lv"), Int(i, "vocation_restriction"), Keys(Sub(i, "key_basic")), Keys(Sub(i, "key_hyper")));
        var levels = kinds.Values.Select(k => k.Level).ToHashSet();

        // The pool is the same for every level.
        static string? First(Table? byLevel) => byLevel?.Values.OfType<Table>().SelectMany(p => p.Values).OfType<string>().FirstOrDefault();
        var mothers = new SortedDictionary<string, Equips.Mother>();
        foreach (var (mode, all) in t["equip_rand_mother"])
            foreach (var (key, v) in (Table)all!)
                if (v is Table m) mothers[$"{mode}_{key}"] = new(Int(m, "basic_depth"), First(Sub(m, "prop_pool_basic")), Int(m, "rand_depth"), First(Sub(m, "prop_pool_rand")));

        var used = mothers.Values.SelectMany(m => new[] { m.Basic, m.Random }).ToHashSet();
        var curves = new List<SortedDictionary<int, double[]>>();
        var known = new Dictionary<string, int>();
        int Curve(Table? numeric)
        {
            var curve = new SortedDictionary<int, double[]>();
            foreach (int level in levels)
                if (Sub(numeric, (long)level) is { } r && Num(r, 2L) is var most and > 0) curve[level] = [Math.Round(Num(r, 1L), 3), Math.Round(most, 3)];
            string text = JsonSerializer.Serialize(curve);
            if (!known.TryGetValue(text, out int n)) { known[text] = n = curves.Count; curves.Add(curve); }
            return n;
        }
        var pools = new SortedDictionary<string, Equips.Pool>();
        var seen = new Dictionary<Table, int>(ReferenceEqualityComparer.Instance);
        foreach (var (name, v) in t["equip_pool"])
        {
            if (name is not string pool || !used.Contains(pool) || v is not Table p) continue;
            var groups = new Dictionary<string, Equips.Group>();
            foreach (var (id, g) in Sub(p, "groups") ?? [])
                if (g is Table all)
                    groups[id.ToString()!] = new(Int(all, "mode") == 0, Int(all, "gweight"), Int(all, "choose_times"), all.GetValueOrDefault("distinct") is true,
                        [.. all.Values.OfType<Table>().Select(e => new Equips.Entry(Str(e, "magic_prop"), Int(e, "eweight"), Int(e, "random_weight"), Int(e, "vocation_filter"), Int(e, "quality_filter"),
                            Str(e, "key_filter"), Sub(e, "numeric") is not { } n ? Curve(null) : seen.TryGetValue(n, out int c) ? c : seen[n] = Curve(n)))]);
            pools[pool] = new(Int(p, "mode_priority") == 0, groups);
        }
        Program.Log($"{kinds.Count} pieces of equipment with stats from {pools.Count} lists and {curves.Count} curves");
        return new { kinds, mothers, pools, curves };
    }

    /// <summary>The skills in the skill book of each class, and the monsters quests ask for.</summary>
    static object CombatContent(Dictionary<string, Table> t)
    {
        var skills = new SortedDictionary<int, Combat.Skill[]>();
        var choices = new SortedDictionary<int, Combat.Choice[]>();
        Combat.Skill SkillOf(int id, bool passive, bool extra)
        {
            var s = passive ? null : Sub(t["skill"], (long)id);
            return new(id, passive, Int(s, "group"), Int(s, "mastery"), Int(s, "cd"), extra);
        }
        // Skills that come along with the first level of another one. The rows are numbered like combat/combat_skill_upgrade does it: the type in front of the number.
        Combat.Skill[] Along(int id, bool passive) => [.. Ints(Sub(Sub(Sub(t["skill_upgrade"], long.Parse($"{(passive ? 2 : 1)}{id}")), 1L), "UnlockSkillID"))
            .Where(n => n > 0 && Sub(t["skill"], (long)n) is not null).Distinct().Select(n => SkillOf(n, false, true))];
        foreach (var (voc, pages) in t["skill_book_by_vocation"])
        {
            if (!int.TryParse(voc.ToString(), out int v) || pages is not Table b) continue;
            var book = b.Values.OfType<Table>().OrderBy(e => Int(e, "ID")).ToArray();
            // Type 3 is no skill but a choice: the player learns one of up to three
            Combat.Skill[] fixedOnes = [.. book.Where(e => Int(e, "Type") != 3).Select(e => SkillOf(Int(e, "SubID"), Int(e, "Type") == 2, false))];
            skills[v] = [.. fixedOnes, .. fixedOnes.SelectMany(s => Along(s.Id, s.Passive)).Where(s => fixedOnes.All(f => f.Id != s.Id)).DistinctBy(s => s.Id)];
            choices[v] = [.. book.Where(e => Int(e, "Type") == 3).Select(e => new Combat.Choice(Int(e, "SubID"),
                [.. Enumerable.Range(1, 3).Select(i => Sub(Sub(t["skill_choice"], (long)Int(e, "SubID")), (long)i)).TakeWhile(o => Int(o, "ID") > 0)
                    .Select(o => new Combat.Option(SkillOf(Int(o, "ID"), Int(o, "Type") == 2, true), Int(o, "NeedPlayerLv"), Along(Int(o, "ID"), Int(o, "Type") == 2)))]))];
        }
        // The glyphs of the skill book. The key of a class in "vocation" is there if it may use the page.
        var glyphs = t["remnant_page"].Values.OfType<Table>().Where(r => Int(r, "ID") > 0).Select(r => new Combat.Glyph(Int(r, "ID"), Int(r, "mastery"), Int(r, "cost"),
            [.. (Sub(r, "vocation") ?? []).Where(v => v.Value is not (null or false)).Select(v => v.Key).OfType<long>().Select(v => (int)v)])).OrderBy(g => g.Id).ToArray();
        var monsters = new SortedDictionary<int, Table>();
        foreach (var target in t["quest_target"].Values.OfType<Table>())
            for (int i = 1; i <= 3; i++)
                foreach (int tid in Ints(Sub(target, "TargetMonsterIDs" + i)))
                    if (tid != 0 && Sub(t["new_npcs"], (long)tid) is { } all) monsters[tid] = all;
        Program.Log($"{skills.Values.Sum(s => s.Length)} skills, {choices.Values.Sum(c => c.Length)} skill choices, {glyphs.Length} glyphs and {monsters.Count} enemies");
        // What a new character wears, by equipment slot. There are three sets, the first one is taken.
        var equips = new SortedDictionary<int, Dictionary<string, object?>>();
        foreach (var (voc, sets) in Sub(t["vocation_initequip_templ"], "CteateEquips") ?? [])
            if (int.TryParse(voc.ToString(), out int v) && Sub(sets as Table, 1L) is { } set) equips[v] = set.ToDictionary(e => e.Key.ToString()!, e => e.Value);
        var weapons = equips.Keys.ToDictionary(v => v, v => Int(Sub(t["vocation_templ"], (long)v), "WeaponEnum"));
        // What the skills hit. A skill in the book stands for its whole group, the later steps of a combo are not in it.
        var known = skills.Values.SelectMany(s => s).Concat(choices.Values.SelectMany(c => c).SelectMany(c => c.Options).SelectMany(o => o.Adds.Prepend(o.Skill))).Where(s => !s.Passive).ToArray();
        var ids = known.Select(s => s.Id).ToHashSet();
        var groups = known.Select(s => s.Group).Where(g => g != 0).ToHashSet();
        var hits = new SortedDictionary<int, Combat.SkillHits>();
        var cooldowns = new SortedDictionary<int, int>();
        var charges = new SortedDictionary<int, Combat.Charge>();
        var costs = new SortedDictionary<int, Combat.Cost[]>();
        var gains = new SortedDictionary<int, Combat.Gain[]>();
        var gives = new SortedDictionary<int, Combat.Give[]>();
        var buffs = new SortedDictionary<int, Combat.Buff>();
        // In the parameters numbers are sometimes written as text.
        static int Whole(Table? p, long n) => p?.GetValueOrDefault(n) switch { string s => int.TryParse(s, out int i) ? i : 0, _ => (int)Num(p, n) };
        // Condition 6: only those who do not have the buff yet. The others are not evaluated.
        static int Unless(Table e) => Int(e, "condition_type1") == 6 ? Whole(Sub(e, "condition_params1"), 1) : 0;
        // Effect 11 changes a property, by its name
        static Combat.Buff Kept(Table b, bool shown) => new(Int(b, "duration"), Int(b, "max_stack"), Int(b, "crowd_controls"), shown,
            [.. Enumerable.Range(1, 8).Where(k => Int(b, "duration_effects_type" + k) == 11).Select(k => Sub(b, "duration_effects_params" + k)).OfType<Table>()
                .Where(p => p.GetValueOrDefault(1L) is string).Select(p => new Combat.Change((string)p[1L]!, Num(p, 2L), [.. (Sub(p, 3L) ?? []).OrderBy(x => x.Key is long at ? at : 0).Select(x => Num(Sub(p, 3L), x.Key))]))], b.GetValueOrDefault("run_script_on_client") is true);
        // Sprinting: a script gives this buff, no skill table does. The client has to know it for the slow fall.
        if (Sub(t["buff"], (long)Combat.SprintBuff) is { } sprint) buffs[Combat.SprintBuff] = Kept(sprint, true);
        foreach (var s in t["skill"].Values.OfType<Table>())
        {
            int id = Int(s, "ID");
            if (!ids.Contains(id) && !groups.Contains(Int(s, "group"))) continue;
            // Skills with charges come back by the rule of their group. Below 0 only other skills give the charges back, that is not built.
            if (Int(s, "charge_cost") > 0 && Sub(t["skill_combo"], (long)Int(s, "group")) is { } combo && Int(combo, "max_layer_num") > 0 && Int(combo, "layer_charge_time") > 0)
                charges[id] = new(Int(s, "group"), Int(combo, "max_layer_num"), Int(combo, "layer_charge_time"), Int(s, "charge_cost"));
            if (Int(s, "cd") > 0 && Int(s, "charge_cost") == 0) cooldowns[id] = Int(s, "cd");
            var times = Sub(s, "ie_time");
            var cost = (Sub(s, "cost_property") ?? []).Where(c => c.Value is "MP" or "KP")
                .Select(c => new Combat.Cost(c.Value is "KP", (int)Num(Sub(s, "cost_point_type"), c.Key), Num(Sub(s, "cost_point_value"), c.Key))).Where(c => c.Value > 0).ToArray();
            if (cost.Length > 0) costs[id] = cost;
            // What helps: healing (5) and getting qi or points (9). Resource 1 is health, 4 qi, 5 points.
            var gain = new List<Combat.Gain>();
            foreach (var (n, v) in Sub(s, "ie_id") ?? [])
                if (v is long good && Sub(t["instant_effect"], good) is { } h && Int(h, "effect_type") is 5 or 9 && Int(h, "IFF") == 2 && Int(h, "resource") is 1 or 4 or 5)
                    gain.Add(new((int)good, Num(times, n) is var when and > 0 ? (int)when : 200, Int(h, "resource"), Int(h, "target_relation") == 5, Int(h, "range_type"), Num(h, "range_param1"),
                        Num(h, "basic_value"), Int(h, "property1"), Num(h, "ratio1"), Int(h, "max_effected")));
            if (gain.Count > 0) gains[id] = [.. gain];
            var give = new List<Combat.Give>();
            foreach (var (n, v) in Sub(s, "ie_id") ?? [])
                if (v is long effect && Sub(t["instant_effect"], effect) is { } e && Int(e, "condition_type1") is 0 or 6)
                {
                    var given = new List<Combat.Given>();
                    for (int i = 1; i <= 4; i++)
                        if (Int(e, "addition_result" + i) == 2 && Sub(e, "addition_params" + i) is { } add && Whole(add, 1) is var tid && Sub(t["buff"], (long)tid) is { } b) // 2 gives a buff
                        {
                            given.Add(new(tid, Whole(add, 2), Whole(add, 3)));
                            buffs[tid] = Kept(b, Int(b, "sync_type") != 0);
                        }
                    if (given.Count > 0)
                        give.Add(new((int)effect, Num(times, n) is var when and > 0 ? (int)when : 200, Int(e, "IFF") != 2, Int(e, "target_relation") == 5, Int(e, "range_type"), Num(e, "range_param1"), Num(e, "range_param2"),
                            Int(e, "max_effected"), Unless(e), [.. given]));
                }
            if (give.Count > 0) gives[id] = [.. give];
            var list = new List<Combat.Hit>();
            foreach (var (n, v) in Sub(s, "ie_id") ?? [])
                if (v is long effect && Sub(t["instant_effect"], effect) is { } e && Int(e, "effect_type") is >= 1 and <= 4 && Int(e, "IFF") == 1 && Num(e, "ratio1") > 0)
                    list.Add(new((int)effect, Num(times, n) is var at and > 0 ? (int)at : 200, Int(e, "range_type"), Num(e, "range_param1"), Num(e, "range_param2"), Num(e, "ratio1"), Int(e, "max_effected"), Num(e, "basic_value"), Int(e, "effect_type") == 4, Unless(e)));
            // Projectiles and scripts are not evaluated yet: such a skill hits its target once.
            if (list.Count == 0 && Int(s, "cast_target_relation") == 1 && Ints(Sub(s, "ie_id")) is { Length: > 0 } any) list.Add(new(any[0], 300, 1, 0, 0, 1, 1));
            if (list.Count > 0) hits[id] = new(Int(s, "cast_distance"), [.. list]);
        }
        Program.Log($"{hits.Count} skills with hits, {gives.Count} with {buffs.Count} buffs");
        // Health and damage by level: damage and health of a simple fighter, health of a tough one
        var fighters = new SortedDictionary<int, double[]>();
        foreach (var (level, v) in t["fight_npc_prop"])
            if (int.TryParse(level.ToString(), out int l) && v is Table f) fighters[l] = [Num(f, "prop_num_fight_npc_damage_0"), Num(f, "prop_num_fight_npc_hp_max_0"), Num(f, "prop_num_fight_npc_hp_max_1"), Num(f, "prop_num_fight_npc_def_0")];
        // The main attribute of each class, for its first way of fighting
        var mains = new SortedDictionary<int, string>();
        var points = new SortedDictionary<int, int[]>();
        foreach (var (voc, v) in t["mastery_templ"])
            if (int.TryParse(voc.ToString(), out int m) && Sub(v as Table, 0L) is { } first) { mains[m] = Str(first, "MainProps"); points[m] = [Int(first, "KpExchange"), Int(Sub(v as Table, 1L), "KpExchange")]; }
        return new { fighters, mains, skills, choices, glyphs, hits, cooldowns, charges, costs, gains, points, gives, buffs, equips, weapons, monsters = monsters.ToDictionary(m => m.Key, m => NpcFields.Where(m.Value.ContainsKey).ToDictionary(f => f, f => m.Value[f])) };
    }

    /// <summary>
    /// The first quests, and every quest between NPCs whose place is known that needs no items to use. Of the quests that had a script of their own
    /// on the server, those where the client says whom or which place each step leads to.
    /// NPCs stand where the cutscenes of the quests show them; actor template 1 is the player.
    /// </summary>
    static object QuestContent(Dictionary<string, Table> t, Func<int, Ground?> groundOf, Func<int, float[]?> stationOf, Action<Action<int, int, float[]>> merchants)
    {
        var names = t["quest_name"].Values.OfType<Table>().ToDictionary(q => Int(q, "ID"));
        // Where a place comes from if not from an actor of a cutscene, see PlaceTheRest
        var from = new Dictionary<(int Map, int Tid), string>();
        string From(int map, int tid) => from.GetValueOrDefault((map, tid), "scene");
        var actors = new Dictionary<(int Map, int Tid), SortedDictionary<int, float[]>>();
        foreach (var (id, q) in names)
            foreach (var scene in new[] { "Accept", "Submit" })
                foreach (var actor in Sub(Sub(Sub(t["quest_camera"], (long)id), scene), "tNpcs")?.Values.OfType<Table>() ?? [])
                {
                    var move = Sub(actor, "tMove")?.Values.OfType<Table>().Select(m => Sub(m, 1L)).FirstOrDefault(m => Sub(m, "tPos") is not null);
                    int tid = Int(Sub(actor, "tBase"), "dwTID");
                    if (move is null || tid == 0) continue;
                    var pos = Sub(move, "tPos");
                    float face = (float)((Num(Sub(move, "tOri"), 1L) + 360) % 360);
                    var key = (Map(q, scene == "Accept" ? "scene_id" : "submit_scene_id"), tid);
                    if (!actors.TryGetValue(key, out var places)) actors[key] = places = [];
                    places.TryAdd(id, [(float)Num(pos, 1L), (float)Num(pos, 2L), (float)Num(pos, 3L), face]);
                }

        PlaceTheRest(t, names, actors, from, groundOf);
        var givers = names.Values.SelectMany(q => new[] { Int(q, "accept_npc_id"), Int(q, "submit_npc_id") }).ToHashSet(); // nobody fights those
        // Some quests ask for level 143 or 999, which the character levels of the client do not reach. They stay for the last level.
        int LevelOf(int id) => Math.Min(Int(Sub(t["quest_level"], (long)id), "LimitLvMin"), Levels.Last);
        var quests = new SortedDictionary<int, Quests.Quest>();
        // Classes whose own first map is gone (the bow) take part in everything that all the first six classes can do.
        const int FirstClasses = 63;
        int homeless = Vocations(t).Where(v => Sub(t["scene"], (long)Int(v.Value, "BornScendTID")) is null).Sum(v => 1 << v.Key);
        int Classes(int mask) => (mask & FirstClasses) == FirstClasses ? mask | homeless : mask;
        var replaced = new SortedSet<int>(); // quests with a goal that was left out
        foreach (var (id, q) in names)
        {
            bool start = StartQuests.Contains(id);
            int accept = Int(q, "accept_npc_id"), submit = Int(q, "submit_npc_id"), map = Map(q, "scene_id"), submitMap = Map(q, "submit_scene_id");
            if (!start)
            {
                bool Known(int tid, int m) => tid == 0 || actors.ContainsKey((m, tid)) && Sub(t["new_npcs"], (long)tid) is not null && Sub(t["scene"], (long)m) is not null;
                // Without any NPC a quest needs something to do: it begins after the quest before it and ends on its own.
                if (accept == 0 && submit == 0 && Goals(Sub(t["quest_target"], (long)id), map, true, givers).Length == 0 || !Known(accept, map) || !Known(submit, submitMap)) continue;
                if (Str(q, "name").Contains("废弃")) continue; // "deprecated"
                // Where the server cannot check a goal (an item to use, a step that names only a map), the quest is just handed in.
                bool lacking = NeedsMore(Sub(t["quest_target"], (long)id));
                if (lacking && submit == 0 || Sub(q, "camp") is { Count: > 0 } || Num(q, "open_time") != 0) continue;
                if (lacking) replaced.Add(id);
            }
            var d = Sub(t["quest"], (long)id);
            var goals = Goals(Sub(t["quest_target"], (long)id), map, !start, givers);
            if (goals.Any(g => g.Tids.Any(tid => Sub(t["new_npcs"], (long)tid) is null) || Sub(t["scene"], (long)g.Map) is null)) continue;
            // Handing it in would be all that is left of a fight or a dungeon run. Such a quest waits until the server can check that.
            if (goals.Length == 0 && replaced.Contains(id) && Fighting.IsMatch(Str(q, "name") + Str(q, "description") + Str(q, "finish_hint"))) continue;
            quests[id] = new(Str(q, "name"), Str(q, "description"), Str(q, "finish_hint"), accept, submit, map, submitMap, Classes(Int(q, "vocation")),
                [], Int(q, "pre_op") == 1, Ints(Sub(q, "mutex_ids")), goals,
                Sub(d, "Accept")?.GetValueOrDefault("text") as string, Sub(d, "Submit")?.GetValueOrDefault("text") as string, LevelOf(id));
        }
        // A quest in front that the server does not have yet is replaced by the ones before it, so the order stays.
        foreach (int id in quests.Keys.ToArray())
        {
            var pre = new SortedSet<int>();
            var seen = new HashSet<int> { id };
            var open = new Queue<int>(Ints(Sub(names[id], "pre_ids")));
            while (open.TryDequeue(out int p))
            {
                if (!seen.Add(p)) continue;
                bool have = quests.ContainsKey(p);
                if (have) pre.Add(p);
                // The same if a scripted quest in front is not for all classes: for the others this one has to begin after an earlier one.
                bool some = have && quests[id] is { AcceptNpc: 0, AnyPre: false } q && quests[p].Goals.Any(g => g.Step > 0) && (q.Vocations & ~quests[p].Vocations) != 0;
                if ((!have || some) && names.TryGetValue(p, out var gap)) foreach (int before in Ints(Sub(gap, "pre_ids"))) open.Enqueue(before);
            }
            quests[id] = quests[id] with { Pre = [.. pre] };
        }

        var npcs = new SortedDictionary<int, SortedDictionary<int, object>>();
        // source: where the place comes from, "guess" if nothing in the client says it
        void Put(int map, int tid, float[] at, string? source = null)
        {
            if (tid <= 1 || Sub(t["new_npcs"], (long)tid) is not { } all) return;
            if (!npcs.TryGetValue(map, out var here)) npcs[map] = here = [];
            here.TryAdd(tid, new { place = at, from = source ?? From(map, tid), template = NpcFields.Where(all.ContainsKey).ToDictionary(f => f, f => all[f]) });
        }
        foreach (int id in StartQuests)
            foreach (var ((map, tid), places) in actors)
                if (map == quests[id].Map && places.TryGetValue(id, out var at)) Put(map, tid, at);
        // The client does not say where quest objects are. Guess: where the player stands in the next cutscene.
        foreach (int id in StartQuests)
            foreach (int gear in quests[id].Goals.SelectMany(g => g.Tids))
                if (actors.TryGetValue((quests[id].Map, 1), out var player) && player.FirstOrDefault(p => p.Key >= id && StartQuests.Contains(p.Key)).Value is { } at) Put(quests[id].Map, gear, at, "guess");
        foreach (var (id, q) in quests)
            foreach (var (map, tid) in new[] { (q.Map, q.AcceptNpc), (q.SubmitMap, q.SubmitNpc) })
                if (tid != 0 && actors.TryGetValue((map, tid), out var places)) Put(map, tid, places.TryGetValue(id, out var at) ? at : places.First().Value);
        var triedMaps = Vocations(t).Values.Select(v => Int(v, "BornScendTID")).Append(Place.Birth.Map).Append(2).ToHashSet();
        // The enemies stand a bit further away. Of a list of kinds that all count, three are enough.
        const int EnemyDistance = 1200, EnemyKinds = 3;
        var enemies = new SortedDictionary<int, SortedDictionary<int, object>>();
        // The level of the enemies is not in the client. They get the one of the first quest that asks for them.
        int EnemyLevel(int map, int tid) => Math.Max(Levels.First, quests.Values.Where(q => q.Goals.Any(g => g.Kind == "TargetMonster" && g.Map == map && g.Tids.Contains(tid))).Min(q => q.Level));
        void PutEnemy(int map, int tid, float[] at, string source)
        {
            if (!enemies.TryGetValue(map, out var here)) enemies[map] = here = [];
            if (!here.ContainsKey(tid)) here.Add(tid, new { place = at, from = source, level = EnemyLevel(map, tid), template = NpcFields.Where(Sub(t["new_npcs"], (long)tid)!.ContainsKey).ToDictionary(f => f, f => Sub(t["new_npcs"], (long)tid)![f]) });
        }
        // Neither does it say where the other objects and the areas are. Guess: around the NPC the quest leads to,
        // or the one that gives it. An NPC known from a cutscene stands where that shows it.
        foreach (var (id, q) in quests.ToArray())
        {
            if (StartQuests.Contains(id)) continue;
            float[]? Spot(int map)
            {
                // Without an NPC on that map: the one of the quest before, or the one before that
                var seen = new HashSet<int> { id };
                var open = new Queue<int>(seen);
                while (open.TryDequeue(out int one))
                {
                    if (!quests.TryGetValue(one, out var o)) continue;
                    foreach (var (m, tid) in new[] { (o.SubmitMap, o.SubmitNpc), (o.Map, o.AcceptNpc) })
                        if (tid != 0 && m == map && actors.TryGetValue((m, tid), out var places)) return places.TryGetValue(one, out var at) ? at : places.First().Value;
                    foreach (int before in o.Pre) if (seen.Add(before)) open.Enqueue(before);
                }
                return stationOf(map);
            }
            // A few steps give the coordinates of their place instead of its name
            float[]? Exact(int map, int step) => Str(Sub(t["quest_target"], (long)id), "TargetCustomProgressesTraceTriggers" + step).Split(',') is [var x, var y]
                && int.TryParse(x, out int atX) && int.TryParse(y, out int atY) ? groundOf(map)?.At(atX, atY) : null;
            var goals = q.Goals.Select(g => g with { Place = g.Step > 0 && g.Tids.Length == 0 && Exact(g.Map, g.Step) is { } exact ? exact : Spot(g.Map) }).ToArray();
            if (goals.Any(g => g.Place is null)) { quests.Remove(id); continue; }
            quests[id] = q with { Goals = goals };
            int n = 0;
            foreach (var g in goals)
                foreach (int tid in g.Kind == "TargetMonster" ? g.Tids.Take(EnemyKinds) : g.Tids)
                {
                    if (g.Kind == "TargetMonster")
                    {
                        // Best is where a cutscene shows this kind, then the named place the client files it under
                        if (actors.TryGetValue((g.Map, tid), out var seen)) { PutEnemy(g.Map, tid, seen.First().Value, From(g.Map, tid)); continue; }
                        double side = tid * 47 % 360 * Math.PI / 180;
                        if (HuntingGround(g.Map, tid, g.Place!, side) is { } home) { PutEnemy(g.Map, tid, home, "area"); continue; }
                        var stand = groundOf(g.Map)?.Near(g.Place!, EnemyDistance, side)
                            ?? [g.Place![0] + EnemyDistance * (float)Math.Cos(side), g.Place[1] + EnemyDistance * (float)Math.Sin(side), g.Place[2]];
                        PutEnemy(g.Map, tid, [.. stand, Towards(stand, g.Place!)], "guess");
                        continue;
                    }
                    double angle = (tid * 40 + 60 * n++) % 360 * Math.PI / 180;
                    var at = g.Place!;
                    if (actors.TryGetValue((g.Map, tid), out var places)) Put(g.Map, tid, places.First().Value);
                    else Put(g.Map, tid, groundOf(g.Map)?.Near(at, 400, angle) is { } spot ? [.. spot, at[3]]
                        : [at[0] + 300 * (float)Math.Cos(angle), at[1] + 300 * (float)Math.Sin(angle), at[2], at[3]], "guess");
                }
        }
        // Only if it is close enough to the NPCs of the quest to be found without a mark on the map, and not on a first map or map 2,
        // where the fights were tried out in the game.
        float[]? HuntingGround(int map, int tid, float[] quest, double side)
        {
            const double Farthest = 8000;
            if (triedMaps.Contains(map) || AreaOf(t, map, tid) is not var (x, y) || Math.Pow(x - quest[0], 2) + Math.Pow(y - quest[1], 2) > Farthest * Farthest) return null;
            return groundOf(map)?.Near([x, y, quest[2]], 300, side) is { } p ? [.. p, Towards(p, quest)] : null;
        }
        static float Towards(float[] at, float[] target) => (float)((Math.Atan2(target[1] - at[1], target[0] - at[0]) * 180 / Math.PI + 360) % 360);
        // A merchant a cutscene shows stands there
        merchants((map, tid, at) => Put(map, tid, actors.TryGetValue((map, tid), out var places) ? places.First().Value : at, actors.ContainsKey((map, tid)) ? null : "guess")); // last: an NPC with a known place stays there
        // Nothing would ever begin or take these.
        bool Lost(int id) => quests[id] is { AcceptNpc: 0, SubmitNpc: 0 } q && !q.Pre.Any(quests.ContainsKey);
        while (quests.Keys.Where(Lost).ToArray() is { Length: > 0 } lost) foreach (int id in lost) quests.Remove(id);
        // Removed quests must not block the ones after them.
        foreach (int id in quests.Keys.ToArray()) quests[id] = quests[id] with { Pre = [.. quests[id].Pre.Where(quests.ContainsKey)] };
        // A quest without giver and without one before it would never begin. Whoever takes it also gives it.
        foreach (var (id, q) in quests.ToArray())
            if (q is { AcceptNpc: 0, SubmitNpc: not 0 } && q.Pre.Length == 0) quests[id] = q with { AcceptNpc = q.SubmitNpc, Map = q.SubmitMap, Level = GivenLevel(id) };
        // Many of those ask for a level nobody reaches, as only a script gave them out. The first quest after them says when they are due.
        int GivenLevel(int id)
        {
            if (Int(Sub(t["quest_level"], (long)id), "LimitLvMin") <= Levels.Last) return quests[id].Level;
            var seen = new HashSet<int> { id };
            var open = new Queue<int>(seen);
            while (open.TryDequeue(out int one))
                foreach (var (next, q) in quests)
                    if (q.Pre.Contains(one) && seen.Add(next))
                    {
                        if (Int(Sub(t["quest_level"], (long)next), "LimitLvMin") is > 0 and <= Levels.Last and var level) return level;
                        open.Enqueue(next);
                    }
            return Levels.Last;
        }
        Program.Log($"{quests.Count} quests and {npcs.Values.Sum(n => n.Count)} NPCs on {npcs.Count} maps, {enemies.Values.Sum(n => n.Count)} enemies on {enemies.Count}");
        // How much is still made up, for docs/STAND.md
        static string Sources(SortedDictionary<int, SortedDictionary<int, object>> maps) => string.Join(", ", maps.Values.SelectMany(m => m.Values)
            .GroupBy(n => (string)n.GetType().GetProperty("from")!.GetValue(n)!).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));
        Program.Log($"Places of NPCs: {Sources(npcs)}. Of enemies: {Sources(enemies)}");
        replaced.IntersectWith(quests.Keys);
        Program.Log($"{replaced.Count} quests lose an objective that cannot be checked");
        return new { quests, npcs, enemies, replaced };
    }

    /// <summary>
    /// The NPCs that give or take a quest but stand in no cutscene. Most often the scene of the talk still says where the player
    /// stands and looks: the NPC is right in front, on average a quarter of a metre off where both are known. Some scenes only have
    /// camera positions, which look at the NPC from a metre or two away. The rest of them may be filed under a named place of the map.
    /// </summary>
    static void PlaceTheRest(Dictionary<string, Table> t, Dictionary<int, Table> names, Dictionary<(int Map, int Tid), SortedDictionary<int, float[]>> actors,
        Dictionary<(int Map, int Tid), string> from, Func<int, Ground?> groundOf)
    {
        const double InFront = 170; // how far the player stands from whom they talk to
        var talks = names.OrderBy(q => q.Key).SelectMany(q => new[] { ("Accept", "accept_npc_id", "scene_id"), ("Submit", "submit_npc_id", "submit_scene_id") }
            .Select(side => (Quest: q.Key, Tid: Int(q.Value, side.Item2), Map: Map(q.Value, side.Item3), Scene: Sub(Sub(t["quest_camera"], (long)q.Key), side.Item1))))
            .Where(x => x.Tid > 1 && Sub(t["scene"], (long)x.Map) is not null && !actors.ContainsKey((x.Map, x.Tid))).ToArray();

        // The first position and direction each mover of a scene has
        static IEnumerable<Table> Moves(Table? movers) => (movers?.Values.OfType<Table>() ?? []).Select(m => Sub(m, 1L)).OfType<Table>().Where(m => Sub(m, "tPos") is not null);
        static float[] Point(Table pos) => [(float)Num(pos, 1L), (float)Num(pos, 2L), (float)Num(pos, 3L)];
        void Put((int Quest, int Tid, int Map, Table? Scene) x, float[] at, double face, string source)
        {
            if (!actors.TryAdd((x.Map, x.Tid), new() { [x.Quest] = [.. at, (float)((face % 360 + 360) % 360)] })) return;
            from[(x.Map, x.Tid)] = source;
        }

        foreach (var x in talks)
        {
            var player = Sub(x.Scene, "tNpcs")?.Values.OfType<Table>().FirstOrDefault(a => Int(Sub(a, "tBase"), "dwTID") == 1);
            if (Moves(Sub(player, "tMove")).FirstOrDefault() is not { } move) continue;
            double yaw = Num(Sub(move, "tOri"), 1L), turn = yaw * Math.PI / 180;
            var at = Point(Sub(move, "tPos")!);
            Put(x, [at[0] + (float)(InFront * Math.Cos(turn)), at[1] + (float)(InFront * Math.Sin(turn)), at[2]], yaw + 180, "talk");
        }
        foreach (var x in talks)
        {
            var cameras = Sub(Sub(x.Scene, "tCameras"), "镜头");
            var shots = Moves(Sub(cameras, "tMove")).ToArray();
            if (shots.Length == 0) continue;
            var shot = shots[shots.Length / 2];
            var at = Point(Sub(shot, "tPos")!);
            if (groundOf(x.Map)?.At(at[0], at[1]) is { } below) Put(x, [at[0], at[1], below[2]], Num(Sub(shot, "tOri"), 1L) + 180, "camera");
        }
        foreach (var x in talks)
            if (AreaOf(t, x.Map, x.Tid) is var (ax, ay) && groundOf(x.Map)?.At(ax, ay) is { } below) Put(x, [ax, ay, below[2]], 0, "area");
    }

    /// <summary>
    /// The client's list of NPCs files each one in folders, the last ones often carry the name of a part of the map. The middle of that part,
    /// if it is one of this map.
    /// </summary>
    static (float X, float Y)? AreaOf(Dictionary<string, Table> t, int map, int tid)
    {
        foreach (var folder in Str(Sub(t["npcs"], (long)tid), "category").Split('\\').Reverse())
            foreach (var area in t["areas"].Values.OfType<Table>())
                if (folder.Length > 1 && Int(area, "map_id") == map && Str(area, "name") == $"L(\"{folder}\")" && Str(area, "centerPoint").Split('#') is [var x, var y, ..]
                    && float.TryParse(x, System.Globalization.CultureInfo.InvariantCulture, out float ax) && float.TryParse(y, System.Globalization.CultureInfo.InvariantCulture, out float ay) && (ax != 0 || ay != 0))
                    return (ax, ay);
        return null;
    }

    // Words for fighting and dungeons in the texts of the client
    static readonly System.Text.RegularExpressions.Regex Fighting = new("击败|打败|战胜|消灭|清缴|清除|讨伐|斩|杀|降服|收服|击退|对抗|挑战|比试|切磋|秘境");

    static readonly string[] NpcFields = ["prop_base_model_id", "prop_npc_race", "prop_npc_org", "prop_base_name", "prop_npc_title"];

    // The client stores a map as "map << 4 | part".
    static int Map(Table q, string field) => (Int(q, field) is var packed and not 0 ? packed : Int(q, "scene_id")) >> 4;

    static readonly string[] CanDo = ["TargetMonster", "TargetRegion", "TargetGear", "TargetDialog", "TargetInterNpc", "TargetInterGear", "TargetItemTraceScene"];

    /// <summary>Whether a quest asks for something the server cannot do yet: items to use, scripts.</summary>
    static bool NeedsMore(Table? target) => target is not null && (target.Any(kv => kv.Key is string k && k != "ID" && !k.StartsWith("TargetCustomProgresses") && !CanDo.Any(k.StartsWith) && HasTarget(kv.Value))
        || Enumerable.Range(1, Steps).Any(i => Step(target, i) is { Used: true, Known: false }));

    const int Steps = 4; // the client numbers up to four steps of a script

    /// <summary>
    /// A step of a quest that had its own script on the server. The script is lost, but the client knows where it leads: to NPCs (any of them will do)
    /// or to a place, of which it has only the name. A map alone says too little.
    /// </summary>
    static (int[] Tids, bool Used, bool Known) Step(Table? target, int i)
    {
        var tids = Ints(Sub(Sub(target, "TargetCustomProgressesTraceNpcs" + i), 1L)).Where(x => x != 0).ToArray();
        bool known = tids.Length > 0 || HasTarget(target?.GetValueOrDefault("TargetCustomProgressesTraceTriggers" + i));
        return (tids, known || HasTarget(target?.GetValueOrDefault("TargetCustomProgressesTraceScene" + i)), known);
    }


    /// <summary>
    /// The NPCs of TargetInterNpcIDs carry something the quest wants, thieves and animals, so they are fought. Those of TargetInterGearNpcIDs are plants
    /// and things to pick up. The client numbers up to three goals of each kind. How many times something is needed is not in the client, so it is once.
    /// </summary>
    static Quests.Goal[] Goals(Table? target, int questMap, bool regions, HashSet<int> peaceful)
    {
        var goals = new List<Quests.Goal>();
        int SceneOf(Table from, string field) => (int)(from.GetValueOrDefault(field) switch { long n => n, Table s => Num(s, 1L), _ => 0 }) >> 4 is var m and not 0 ? m : questMap;
        for (int i = 1; i <= 3 && target is not null; i++)
        {
            int Scene(string field) => SceneOf(target, field + i);
            if (regions && Str(target, "TargetRegionID" + i) is not ("" or "0"))
                goals.Add(new("TargetRegion", [], Int(target, "TargetRegionScene" + i) is var m and not 0 ? m : Scene("TargetRegionTraceScene")));
            foreach (var (field, kind, scene) in new[] { ("TargetMonsterIDs", "TargetMonster", "TargetMonsterTraceScene"), ("TargetGearIDs", "TargetGear", "TargetGearTraceScene"), ("TargetInterNpcIDs", "TargetMonster", "TargetItemTraceScene"), ("TargetInterGearNpcIDs", "TargetGear", "TargetItemTraceScene") })
                if (Ints(Sub(target, field + i)).Where(x => x != 0).ToArray() is { Length: > 0 } tids) goals.Add(new(field == "TargetInterNpcIDs" && tids.Any(peaceful.Contains) ? "TargetGear" : kind, tids, Scene(scene)));
            if (Int(target, "TargetDialogNpc" + i) is var npc and not 0) goals.Add(new("TargetDialog", [npc], Scene("TargetDialogTraceScene")));
        }
        // What the script asked for is not known. Being there or talking to the NPC has to do.
        for (int i = 1; i <= Steps && regions; i++)
            if (Step(target, i) is { Known: true } step) goals.Add(new("TargetCustom", step.Tids, SceneOf(target!, "TargetCustomProgressesTraceScene" + i), Step: i));
        return [.. goals];
    }

    static bool HasTarget(object? v) => v switch
    {
        Table x => x.Any(kv => !"ID".Equals(kv.Key) && HasTarget(kv.Value)),
        string s => s is not ("" or "0" or "nil"),
        null => false,
        long n => n != 0,
        double n => n != 0,
        _ => true,
    };
}
