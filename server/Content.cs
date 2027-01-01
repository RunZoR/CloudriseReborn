using System.Text.Encodings.Web;
using System.Text.Json;

namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>
/// Game data the server needs: quests, NPCs, maps, travel points. It is read from the user's own client
/// on the first start and kept in the data folder. The project itself contains no game texts.
/// </summary>
static partial class Content
{
    const int UnknownGift = 16794217; // lies in the boxes of the calendar, but the client does not say what is in it. Nothing would happen with it here
    public const int Version = 148; // raise it when the exported files change, then they are created again
    static readonly int[] StartQuests = [2932, 2933, 2934, 2935, 2936];

    /// <summary>Set by hand: who appears in the vision of the mausoleum, along the dry corridor of its floor (see Game.Mausoleum), at least 3 m from the ponds beside it.
    /// Left to chance they stood on mounds and stairs of the terrace. The heights count the surface of the ponds as a floor as well, so a floor there is no proof.</summary>
    internal static readonly Dictionary<(int Map, int Tid), float[]> InMausoleum = new()
    {
        [(5, 5630)] = [23200, -65300, 77660, 143], [(5, 5631)] = [24000, -65700, 77660, 146], [(5, 5632)] = [25200, -66800, 77660, 137], [(5, 5637)] = [25800, -67600, 77660, 127],
        [(5, 5651)] = [27000, -68000, 77660, 162], [(5, 5652)] = [28800, -66300, 77660, 223], [(5, 5633)] = [29000, -63400, 77660, 185],
    };
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static string _dir = "";
    // One name for each version, so a new one never has to remove the file of the version before. Windows has refused that on one PC.
    static readonly string StampFile = $"source-{Version}.json";

    public static T Load<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllBytes(Path.Combine(_dir, file)), Json)!;

    /// <summary>A file that is not JSON. Null if it is not there.</summary>
    public static byte[]? Bytes(string file) => Path.Combine(_dir, file) is var path && File.Exists(path) ? File.ReadAllBytes(path) : null;

    /// <summary>Whether data/content is complete and made by this version. Then the server runs without the game, for example on Linux.</summary>
    public static bool IsReady(string dataDir)
    {
        _dir = Path.Combine(dataDir, "content");
        var stamp = Path.Combine(_dir, StampFile);
        return File.Exists(stamp) && File.ReadAllText(stamp).StartsWith($"{Version} ", StringComparison.Ordinal);
    }

    /// <summary>Length and time of the index of the game. They tell whether its files have changed.</summary>
    public static string IndexOf(string client)
    {
        if (File.Exists(client)) { using var pack = new GamePack(client); return pack.Index; }
        var index = new FileInfo(Path.Combine(client, "data", "_index"));
        return $"{index.Length} {index.LastWriteTimeUtc.Ticks}";
    }

    /// <param name="client">The folder of the game, or the file of a <see cref="GamePack"/>.</param>
    public static void Prepare(string client, string dataDir)
    {
        _dir = Path.Combine(dataDir, "content");
        var source = $"{Version} {IndexOf(client)}";
        var stamp = Path.Combine(_dir, StampFile);
        var last = File.Exists(stamp) ? File.ReadAllText(stamp) : Directory.Exists(_dir) && Directory.GetFiles(_dir, "source*").Length > 0 ? "older" : "";
        if (last == source) return;

        Program.Log($"Reading the game data from the client, {WhyRead(last)}. This takes a few seconds and is not repeated on the next start …");
        Directory.CreateDirectory(_dir);
        // The notes of other versions go too: the files they speak of are about to be replaced. An empty note counts as "not complete".
        foreach (var note in Directory.GetFiles(_dir, "source*"))
            try { try { File.Delete(note); } catch (UnauthorizedAccessException) { File.WriteAllText(note, ""); } }
            catch (Exception e) when (note != stamp && e is (UnauthorizedAccessException or IOException)) { Program.Log($"The old note {Path.GetFileName(note)} cannot be removed: {e.Message}"); }
        // The tables are nested deeply, so this needs more stack than the main thread has.
        Exception? error = null;
        var t = new Thread(() => { try { Export(client); } catch (Exception e) { error = e; } }, 256 << 20);
        t.Start();
        t.Join();
        if (error is not null) throw new InvalidDataException("The game data could not be read: " + (error is OutOfMemoryException ? "not enough memory. It takes about 6 GB for some minutes, see docs/HOSTING.md" : error.Message), error);
        File.WriteAllText(stamp, source); // last, so an interrupted export is repeated
        Program.Log("Game data is ready");
    }

    /// <summary>What the message at the start says. No stamp means that there is no complete export.</summary>
    public static string WhyRead(string last) =>
        last == "" ? "because it is not there yet or was not read completely"
        : last.StartsWith($"{Version} ", StringComparison.Ordinal) ? "because the files of the game have changed"
        : "because this server version needs it in a new form";

    /// <summary>Something the server can do without: if it cannot be read, the export goes on all the same.</summary>
    static T Optional<T>(string what, T otherwise, Func<T> read)
    {
        try { return read(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Program.Log($"{what}: not read, the server goes on without it. {e.GetType().Name}: {e.Message}"); return otherwise; }
    }

    static readonly JsonSerializerOptions Dense = new(Json) { WriteIndented = false };
    static void Write(string file, object value, bool dense = false) => File.WriteAllBytes(Path.Combine(_dir, file), JsonSerializer.SerializeToUtf8Bytes(value, dense ? Dense : Json));

    // How deep each table is read. A new topic adds its own line, a table may be named by several.
    static readonly Dictionary<string, int> Depths = new()
    {
        ["scene"] = 3, ["traffic"] = 6, ["biography"] = 5,
        ["npcfav_lv"] = 3, ["npcfav_templ"] = 4, ["npclvup_reward"] = 4, ["favor_reward"] = 3,
        ["quest_name"] = 5, ["quest"] = 6, ["quest_dialog"] = 4, ["quest_target"] = 5, ["new_npcs"] = 5, ["quest_camera"] = 10, ["quest_level"] = 3, ["cutscene"] = 2, ["cutscene_replay"] = 3,
        ["skill_book_by_vocation"] = 4, ["prop_mastery"] = 3, ["skill_choice"] = 4, ["skill_upgrade"] = 5, ["skill_group_set"] = 3, ["remnant_page"] = 3, ["skill"] = 4, ["instant_effect"] = 3, ["buff"] = 4, ["skill_combo"] = 3, ["public_cd"] = 1, ["skill_pub_cd_info"] = 2, ["vocation_initequip_templ"] = 5, ["vocation_templ"] = 3, ["vocation_skill_templ"] = 3, ["fight_npc_prop"] = 2, ["mastery_templ"] = 3,
        ["model_avatar_configs"] = 2, ["weapon_avatar_configs"] = 2, ["passive_skill"] = 3,
        ["items"] = 5, ["item_source"] = 3, ["fishdropinfo"] = 2, ["recipe"] = 5, ["material"] = 6, ["cook_recipe"] = 5, ["pocket_upgrade"] = 3, ["cook_pool"] = 9,
        ["equipment_suite"] = 20, ["prop_passive"] = 1, ["equip_pool"] = 8, ["equip_rand_mother"] = 12, ["gems"] = 10,
        ["shops"] = 3, ["helper_guide"] = 2, ["npcs"] = 3, ["npc_function"] = 2,
        ["strengthen_cost"] = 7, ["strengthen_bonus"] = 3, ["enchant_prop_table"] = 5, ["gem_enchant_lv_max"] = 12,
        ["player_course_lv"] = 3, ["tutorials"] = 2, ["recruitment"] = 3, ["reputation"] = 3, ["npcorg"] = 2, ["repute_levelup"] = 2, ["quest_chapter"] = 5,
        ["exteriors"] = 4, ["portraits"] = 2, ["vocation_skel_templ"] = 4, ["title"] = 4, ["achieve_list"] = 5, ["achieve_tree"] = 2,
        ["collection"] = 5, ["medicine"] = 3, ["emotion_act"] = 3, ["model_binds_client"] = 2, ["model_binds_action_client"] = 2, ["monster_action"] = 4,
        ["guild_lv"] = 3, ["guild_ability"] = 5, ["guild_quest"] = 4, ["guild_quest_progress"] = 4,
        ["submaps"] = 3, ["areas"] = 3, ["path_infos"] = 5,
        ["dungeons"] = 3, ["dungeon_process"] = 2, ["lv_templates"] = 2, ["pubquest_target"] = 2, ["catalog_boss_list"] = 3, ["arena_queue"] = 3, ["catalog_skill_list"] = 3, ["world_boss"] = 2, ["daily_practice"] = 3, ["chiyujinling_bosses"] = 7, ["jambu_bosses"] = 7, ["areaquest"] = 4,
        ["home_templates"] = 4, ["facility_templates"] = 5, ["homeland_templates"] = 4, ["seed_templates"] = 4, ["seed_extra_templates"] = 3, ["prefab_limit_templates"] = 3,
        ["galaxy"] = 8, ["lesson"] = 10, ["pets"] = 5, ["equip_breakinfo"] = 1, ["ai_data"] = 2,
        ["fightnpc_list"] = 3,
        ["home_objects"] = 3, ["home_recipe_templates"] = 5, ["home_recipe_learn_templates"] = 5, ["model_binds_home"] = 2, ["quest_templates"] = 5,
        ["model_avatar_configs"] = 2,
    };

    /// <summary>What the files are made from. Each file has its own method below, a new one also gets a line in <see cref="Export"/>.</summary>
    sealed class Source(ClientArchive archive, Dictionary<string, Table> tables)
    {
        public ClientArchive Archive => archive;
        public readonly Dictionary<string, Table> Tables = tables;
        public Story.Scene[] Story = []; // see StoryScenes, known before the quests are written
        public bool Listed(string file) => (_listed ??= new(archive.Files, StringComparer.OrdinalIgnoreCase)).Contains(file); // also encrypted ones
        HashSet<string>? _listed;
        public string Client = ""; // the folder of the game and all of its tables, for what is not read as a whole
        public ClientTables? Raw;
        public readonly SortedSet<string> Music = new(StringComparer.Ordinal); // see WriteMusic
        public Dictionary<string, int[]> StarPassives = []; // see StarPassivesOf, known once the programs are read
        public SortedDictionary<int, Combat.Buff> OtherBuffs = []; // those with a name that no skill gives, known once the fight is written
        public SortedSet<int> Helpers = []; // whom the programs of the skills call, known then too
        public (int[] Still, SortedDictionary<int, int> Stances) Steps = ([], []); // see StepContent, known once the attacks are
        public SortedDictionary<int, Combat.Attack[]> Partings = []; // what somebody does when he falls, see AddBosses, known then too
        public SortedDictionary<int, Travel.Station> Stations = [];
        public SortedDictionary<int, Travel.MapInfo> Maps = [];
        public readonly SortedDictionary<int, SortedDictionary<int, int>> Merchants = []; // by map, known once the quests are written
        readonly Dictionary<int, Ground?> _grounds = [];
        public readonly Dictionary<int, List<float[]>> Homes = []; // where enemies stand, by map
        public void Lives(int map, float[] at) => (Homes.TryGetValue(map, out var here) ? here : Homes[map] = []).Add(at);

        string HeightsAt(int map) => $"asset/hmaps/{Str(Sub(Tables["scene"], (long)map), "map")}/";
        /// <summary>The exact heights of a map, read part by part. Not kept here, they are large.</summary>
        public HeightMap? HeightsOf(int map) => HeightsAt(map) is var at && archive.Has(at + "info.block") ? new(archive.Read(at + "info.block"), name => archive.Has(at + name) ? archive.Read(at + name) : null) : null;

        public Ground? GroundOf(int map)
        {
            if (_grounds.TryGetValue(map, out var g)) return g;
            string at = HeightsAt(map);
            return _grounds[map] = archive.Has(at + "waypoints.graph") && archive.Has(at + "info.block") ? new(archive.Read(at + "info.block"), archive.Read(at + "waypoints.graph")) : null;
        }

        public float[]? StationOf(int map) => Maps.TryGetValue(map, out var m) && Stations.TryGetValue(m.Station, out var s) ? [(float)s.X, (float)s.Y, (float)s.Z, (float)s.Face] : null;
    }

    static void Export(string client)
    {
        using var archive = new ClientArchive(client);
        var raw = new ClientTables(archive.Read("data/caches/all_tables.new_cache"));
        var t = raw.Load(Depths, "skill_group_set", "galaxy", "pets", "ai_data", "npc_function", "model_avatar_configs");
        _boxes = t.GetValueOrDefault("model_avatar_configs") ?? [];
        // Some maps are only left in the table (map "test" or a folder that is gone). The client shows nothing but sky there.
        var present = archive.Maps();
        foreach (var k in t["scene"].Where(s => s.Value is not Table m || !present.Contains(Str(m, "map").Split('#')[0])).Select(s => s.Key).ToArray()) t["scene"].Remove(k);
        var from = new Source(archive, t) { Client = client, Raw = raw };
        MendBook(t);
        WriteTravel(from); // first: the others need the travel points
        WriteCombat(from);
        WriteItems(from);
        WriteElixirs(from);
        WriteAllies(from);
        WriteEquips(from);
        WriteSuites(from);
        from.Story = StoryScenes(from);
        WriteQuests(from);
        WriteStory(from); // after the quests, the scenes of the biographies look for theirs
        WriteLevels(from);
        WriteHints(from);
        WriteRecruitment(from);
        WriteExteriors(from);
        WriteAchievements(from);
        WriteShops(from); // after the quests, which place the merchants
        WriteAreas(from);
        WriteMounts(from);
        WriteGestures(from);
        WriteCrafting(from);
        WriteCooking(from);
        WriteDungeons(from);
        WriteBosses(from);
        WriteActivities(from); // after the bosses
        WriteLessons(from);
        WriteSpirits(from);
        WriteTreasures(from);
        WriteEvents(from); // after the quests, which know the levels, and before the floor
        WriteFishing(from);
        WriteChoreography(from);
        WriteVoices(from);
        WriteBuffNames(from); // after the fight, which knows the buffs
        WriteShouts(from);
        WriteMusic(from); // after the fight, which reads the programs
        WriteAuction(from);
        WriteForge(from);
        WriteGems(from);
        WriteGuilds(from);
        WriteHomes(from);
        WriteFloor(from);
        WriteAstral(from); // after the fight, which reads the programs
        WritePets(from);
        WriteCards(from);
        WriteLights(from);
        WriteAgenda(from);
        WriteChapters(from);
        WriteTitles(from);
        WriteCollections(from);
        WritePortraits(from);
        if (archive.Fault is { } fault) throw new InvalidDataException(fault);
    }

    /// <summary>A thing is named by its group and number in some tables: 1_22100.</summary>
    static int Thing(string? name) => name?.Split('_') is [var g, var n] && int.TryParse(g, out int group) && int.TryParse(n, out int number) ? group << 24 | number : 0;

    /// <summary>What the chapters of the story ask for and what they give, see <see cref="Chapters"/>. The table counts the classes from 1.</summary>
    static void WriteChapters(Source from) => Write("chapters.json", Optional<SortedDictionary<int, SortedDictionary<int, Chapters.Chapter>>>("The chapters of the story", [], () =>
    {
        const string Name = "quest_chapter";
        var all = from.Raw!.Rows(Name)[Name];
        static int[][] Gifts(Table c, string kind) => [.. Enumerable.Range(1, 4).Select(i => (int[])[Thing(c.GetValueOrDefault($"{kind}RewardItemIDs{i}") as string), Math.Max(1, Int(c, $"{kind}RewardItemNum{i}")),
            c.GetValueOrDefault($"{kind}RewardItemBind{i}") is 1L ? 0 : 1]).Where(g => g[0] > 0)];
        static Chapters.Chapter Of(Table c) => new(Int(c, "LimitLevel"), Ints(Sub(c, "LimitQuest")), Ints(Sub(c, "LimitCamp")).Length > 0, (long)Num(c, "LimitTime"), Ints(Sub(c, "QuestByAnd")), Ints(Sub(c, "QuestByOr")),
            Ints(Sub(c, "Biography")), new[] { "Reputation", "AreaReputation", "AchieveID" }.Any(n => Ints(Sub(c, n)).Length > 0), Gifts(c, ""), Gifts(c, "Quest"));
        return new(all.Keys.Where(v => v is >= 1 and <= 20).ToDictionary(v => (int)v - 1, v => new SortedDictionary<int, Chapters.Chapter>((all.Row(v) ?? []).Where(c => c is { Key: long and > 0 and < 1024, Value: Table })
            .ToDictionary(c => (int)(long)c.Key, c => Of((Table)c.Value!)))));
    }));

    /// <summary>What there is to do in each dungeon, the goals of the season and their rewards, see <see cref="Agenda"/>.</summary>
    static void WriteAgenda(Source from) => Write("agenda.json", Optional<Agenda.File>("The goals of the season", new([], [], [], []), () =>
    {
        const string Lines = "equipment_route_process", Goals = "first_completion", Guides = "practiceroute_guide", Prizes = "seasongoal_reward";
        var all = from.Raw!.Rows(Lines, Goals, Guides, Prizes);
        static SortedDictionary<int, object?> Numbered(Table? t) => new((t ?? []).Where(x => x.Key is long and >= 0 and < int.MaxValue).ToDictionary(x => (int)(long)x.Key, x => (object?)x.Value));
        static SortedDictionary<int, T> Each<T>(IEnumerable<(int Key, T? Value)> list) where T : class => new(list.Where(x => x.Value is not null).ToDictionary(x => x.Key, x => x.Value!));
        string[]? LinesOf(Table? mode)
        {
            var list = Numbered(mode).Where(l => l.Value is string).ToDictionary(l => l.Key, l => (string)l.Value!);
            return list.Count == 0 ? null : [.. Enumerable.Range(1, Math.Min(62, list.Keys.Max())).Select(i => list.GetValueOrDefault(i, ""))];
        }
        var lines = Each(all[Lines].Keys.Select(map => ((int)map, Each(Numbered(all[Lines].Row(map)).Select(m => (m.Key, LinesOf(m.Value as Table)))) is { Count: > 0 } modes ? modes : null)));
        Agenda.Goal? GoalOf(Table? g)
        {
            var mark = Sub(g, "tSceneMark");
            int At(long i) => mark?.GetValueOrDefault(i) switch { string s when int.TryParse(s, out int n) => n, long n => (int)n, double n => (int)n, _ => 0 };
            int[][] gifts = [.. (Sub(g, "tReward") ?? []).Select(x => (Tid: Thing(x.Key as string), Count: x.Value is long n ? (int)n : 0)).Where(x => x is { Tid: > 0, Count: > 0 }).Select(x => (int[])[x.Tid, x.Count])];
            return g?.GetValueOrDefault("bShow") is true && At(1) > 0 && At(2) > 0 && At(3) > 0 ? new(At(2), At(3), At(1), Int(g, "dwDifficulty"), Int(g, "dwScore"), gifts) : null;
        }
        Agenda.Prize PrizeOf(Table? p) => new(Int(p ?? [], "dwNeedScore"), [.. Numbered(p).Values.OfType<Table>().Select(x => (int[])[Thing(Str(x, "szItemTID")), Math.Max(1, Int(x, "dwCount"))]).Where(x => x[0] > 0)]);
        return new(lines, Each(all[Goals].Keys.Select(id => ((int)id, GoalOf(all[Goals].Row(id))))), [.. all[Guides].Keys.Where(id => all[Guides].Row(id)?.GetValueOrDefault("bShow") is true).Select(id => (int)id).Order()],
            Each(all[Prizes].Keys.Select(v => ((int)v, Enumerable.Range(1, 3).Select(tier => Numbered(all[Prizes].Row(v)).GetValueOrDefault(tier) as Table).ToArray() is var tiers && tiers.All(x => x is not null) ? tiers.Select(PrizeOf).ToArray() : null))));
    }));

    /// <summary>The names of the light by day and at night on each map, see <see cref="Daylight"/>.</summary>
    static void WriteLights(Source from) => Write("lights.json", Optional<SortedDictionary<int, Daylight.Lights>>("The lights of the maps", [], () =>
    {
        const string Sets = "areagroups";
        var all = from.Raw!.Rows(Sets)[Sets];
        var lights = new SortedDictionary<int, Daylight.Lights>();
        foreach (long map in all.Keys)
            if ((all.Row(map) ?? []).Where(s => s is { Key: string, Value: Table }).Select(s => (Name: (string)s.Key, Kind: Int((Table)s.Value!, "eType"))).ToArray() is var sets && Daylight.Of(sets) is { } both)
                lights[(int)map] = both with { All = [.. sets.Select(s => s.Name).Order(StringComparer.Ordinal)] };
        return lights;
    }));

    /// <summary>What everybody can put on his card from the start, see <see cref="Cards"/>.</summary>
    static void WriteCards(Source from) => Write("cards.json", Optional<Cards.File>("The cards of the players", new([], [], []), () =>
    {
        const string Figure = "visiting_card_facade", Background = "visiting_card_background", Labels = "visiting_card_tag";
        var all = from.Raw!.Rows(Figure, Background, Labels);
        IEnumerable<Table> Own(string table) => all[table].Keys.Order().Select(all[table].Row).OfType<Table>().Where(x => x.GetValueOrDefault("Init") is true);
        Cards.Piece[] Pieces(string table) => [.. Own(table).Select(x => new Cards.Piece(Int(x, "ID"), Int(x, "Part"), Int(x, "Skeleton")))];
        return new(Pieces(Figure), Pieces(Background), [.. Own(Labels).Select(x => Int(x, "ID"))]);
    }));

    /// <summary>Levels, prices and furniture of the homes. Where things stand on an island is mostly our own choice, see <see cref="HomeRules.Spots"/>. Here they get the height of the ground.</summary>
    static void WriteHomes(Source from)
    {
        var t = from.Tables;
        static int[] Twelve(Table? x) => [.. Enumerable.Range(1, HomeRules.Kinds).Select(i => (int)Num(x, (long)i))];
        static int[][] Pairs(Table? x, object first, object second) => [.. (x?.OrderBy(kv => kv.Key is long n ? n : 0).Select(kv => kv.Value).OfType<Table>() ?? []).Select(p => (int[])[(int)Num(p, first), (int)Num(p, second)])];
        static SortedDictionary<int, T> Each<T>(Table all, Func<Table, T> make) => new(all.Where(x => x.Key is long && x.Value is Table).ToDictionary(x => (int)(long)x.Key, x => make((Table)x.Value!)));
        // An item stands there as a number or as "group_number".
        static int Item(object? v) => v switch { long n => (int)n, string s when s.Split('_') is [var g, var n] && int.TryParse(g, out int a) && int.TryParse(n, out int b) => a << 24 | b, _ => 0 };

        var levels = Each(t["home_templates"], l => new HomeRules.Level(Twelve(Sub(l, "cost_res")), Twelve(Sub(l, "res_limit")), Ints(Sub(l, "prefab_num")), Int(l, "req_building_lv"), Int(l, "req_building_num"),
            Int(l, "req_item_point"), Int(l, "req_item_unlock")));
        var facilities = Each(t["facility_templates"], f => Each(f, l => new HomeRules.Facility(Twelve(Sub(l, "cost_res")), Twelve(Sub(l, "res_limit")), Int(l, "req_homelv"))));
        var lands = Each(t["homeland_templates"], l => new HomeRules.Land(Twelve(Sub(l, "cost_res")), Int(l, "object_limit"), Int(l, "render_cost")));
        var seeds = Each(t["seed_templates"], s => new HomeRules.Seed(Twelve(Sub(s, "gen_res")), Ints(Sub(s, "ratios")), Int(s, "type"), Int(s, "unlock_lv")));
        var essences = Each(t["seed_extra_templates"], e => new HomeRules.Essence(Item(e.GetValueOrDefault("item_tid")), Num(e, "time_reduce_ratio"), Num(e, "extra_res_ratio")));
        var plans = Each(t["prefab_limit_templates"], p => new HomeRules.PlanLimit(Int(p, "object_limit"), Int(p, "render_cost")));
        var objects = Each(t["home_objects"], o => new HomeRules.Object(Int(o, "own_limit"), Int(o, "render_cost"), Int(o, "point"), o.GetValueOrDefault("scalable") is true, Num(o, "min_scale"), Num(o, "max_scale"), Num(o, "ori_scale"),
            o.GetValueOrDefault("can_white") is true, o.GetValueOrDefault("can_prefab") is true, Str(o, "interact_script"), Int(o, "interact_buff"), Item(o.GetValueOrDefault("item_tid"))));
        var recipes = Each(t["home_recipe_templates"], r => new HomeRules.Recipe(Int(r, "object_id"), Int(r, "object_num"), Int(r, "cost_money"), Twelve(Sub(r, "cost_res")), Pairs(Sub(r, "cost_extra"), 1L, 2L), Pairs(Sub(r, "cost_mat"), "mid", "count"),
            Int(r, "cost_activity"), [Int(r, "req_lv_1"), Int(r, "req_lv_2"), Int(r, "req_lv_3"), Int(r, "req_lv_4")], Int(r, "chant_time")));
        var lessons = Each(t["home_recipe_learn_templates"], l => new HomeRules.Lesson(Int(l, "cost_money"), Pairs(Sub(l, "cost_extra"), 1L, 2L), Int(l, "home_lv"), Int(l, "learn_type"), Ints(Sub(l, "recipe")), Item(l.GetValueOrDefault("item_tid"))));
        var seats = new SortedDictionary<int, int>(t["model_binds_home"].Keys.OfType<long>().GroupBy(k => (int)(k & 0xFFFFFFFF)).ToDictionary(g => g.Key, g => (int)(g.Max() >> 32) + 1));

        var stands = new List<HomeRules.Stand>();
        void Put(int map, int island, int tid, double x, double y, double z, double face)
        {
            if (Sub(t["new_npcs"], (long)tid) is not { } npc) return;
            var fields = LookOf(npc).ToDictionary(f => f.Key, f => JsonSerializer.SerializeToElement(f.Value));
            fields["tid"] = JsonSerializer.SerializeToElement(tid);
            if (map == HomeRules.Map && tid == HomeRules.WorldPortal)
                fields["prop_base_name"] = JsonSerializer.SerializeToElement("L(\"Cloudrise\")");
            // Keep the measured portal heights. Central gates still use the waypoint mesh.
            bool measured = island > 0 && tid is HomeRules.Portal or HomeRules.WorldPortal
                || map == HomeRules.CloudrisePortal.Map && tid == HomeRules.WorldPortal;
            float height = measured ? (float)z :
                from.GroundOf(map)?.At((float)x, (float)y) is { } g && Math.Abs(g[2] - z) < 200 ? g[2] : (float)z;
            stands.Add(new(map, island, tid, [(float)x, (float)y, height, (float)((face % 360 + 360) % 360)], fields));
        }
        for (int island = 1; island <= HomeRules.Islands; island++)
            foreach (var (tid, x, y, z, turn) in HomeRules.Spots)
                if (HomeRules.OnIsland(island, x, y, z) is var at) Put(HomeRules.Map, island, tid, at.X, at.Y, at.Z, at.Face + turn);
        foreach (var (station, tid, ahead, side) in HomeRules.Gates)
            if (from.Stations.TryGetValue(station, out var s))
            {
                double a = s.Face * Math.PI / 180;
                Put(s.Map, 0, tid, s.X + ahead * Math.Cos(a) - side * Math.Sin(a), s.Y + ahead * Math.Sin(a) + side * Math.Cos(a), s.Z, s.Face + 180);
            }
        var portal = HomeRules.CloudrisePortal;
        if (from.Stations.ContainsKey(HomeRules.Cloudrise))
            Put(portal.Map, 0, HomeRules.WorldPortal, portal.X, portal.Y, portal.Z, portal.Face);
        Program.Log($"{objects.Count} pieces of furniture, {recipes.Count} recipes for them, {lessons.Count} to learn");
        var tasks = Each(t["quest_templates"], q => new HomeRules.TaskInfo(Int(q, "target"),
            Sub(q, "reward_item")!.Values.OfType<Table>().Select(r => new Crafting.Need((int)Num(r, 1L), (int)Num(r, 2L), Num(r, 3L) != 0)).ToArray()));
        Write("homes.json", new HomeRules.File(levels, facilities, lands, seeds, essences, plans, objects, recipes, lessons, seats, [.. stands], tasks), true);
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
        var meals = Meals(from, templates);
        Program.Log($"{dishes.Length} cooking recipes, {categories.Count} cooking ingredients, {meals.Count} dishes with an effect");
        Write("cooking.json", new Cooking.File(categories, dishes, meals), true);
    }

    /// <summary>
    /// What eating a dish does: the buff of the client ("831#1") and the properties of its pool in cook_pool. As the client's own
    /// generator the level of a dish from 360 on counts 15 less.
    /// </summary>
    static Dictionary<int, Cooking.Meal> Meals(Source from, IEnumerable<Table> templates)
    {
        var meals = new SortedDictionary<int, Cooking.Meal>();
        foreach (var i in templates)
        {
            if (Sub(i, "cook_basic_prop_idx") is not { Count: > 0 } pools
                || !int.TryParse(Str(Sub(i, "effects"), "Effect_buff").Split('#')[0], out int buff)
                || Sub(from.Tables["buff"], (long)buff) is not { } effect) continue;
            int level = Int(i, "templ_lv");
            if (level >= 360) level -= 15;
            var bonuses = new List<Cooking.Bonus>();
            foreach (var name in pools.Values.OfType<string>())
                foreach (var group in (Sub(Sub(from.Tables["cook_pool"], name), "groups")?.Values ?? Enumerable.Empty<object?>()).OfType<Table>())
                    foreach (var entry in group.Values.OfType<Table>())
                    {
                        var numeric = Sub(entry, "numeric");
                        if (numeric is null || Sub(numeric, (long)Math.Clamp(level, 0, numeric.Count - 1)) is not { } range) continue;
                        double min = Num(range, 1L), max = Num(range, 2L);
                        if (max > 0) bonuses.Add(new(Str(entry, "magic_prop"), min, max));
                    }
            if (bonuses.Count > 0) meals[Int(i, "tid")] = new(buff, Int(effect, "duration"), Int(i, "level_restriction"), Math.Max(1, Int(i, "cook_basic_prop_count")), [.. bonuses]);
        }
        return new(meals);
    }

    /// <summary>
    /// Recipes, materials, what raw items turn into and what the gathering nodes of a map give: all from the client's tables. Where the
    /// nodes, crafting tables and trainers stood is not in them: they stand around the travel point of each map, which is our own choice.
    /// </summary>
    static object CraftingContent(Source from)
    {
        var t = from.Tables;
        static Crafting.Need[] Needs(Table? list, string id, string count, bool cookingProducts = false) => list is null ? [] :
            [.. list.OrderBy(e => e.Key.ToString()).Select(e => e.Value).OfType<Table>()
                .Select(n => new Crafting.Need(Int(n, id), Int(n, count), cookingProducts && Int(n, "binding_status") == 2)).Where(n => n.Id > 0 && n.Count > 0)];

        var recipes = new SortedDictionary<int, Crafting.Recipe>();
        foreach (var r in t["recipe"].Values.OfType<Table>())
        {
            bool cooking = Int(r, "klass") == 10;
            var products = Needs(Sub(r, "products"), "tid", "count", cooking);
            if (r.GetValueOrDefault("shown") is not true || products.Length == 0) continue;
            var source = Sub(r, "source");
            recipes[Int(r, "id")] = new(Int(r, "money"), Int(r, "chant_time"), Int(r, "cd"), Int(r, "npc_restriction"),
                Needs(Sub(r, "elements"), "tid", "count"), Needs(Sub(r, "materials"), "mid", "count"), products,
                Ints(Sub(source, "npc")), Ints(Sub(source, "quest")), Int(r, "study_cost_money"), Needs(Sub(r, "study_cost_item"), "tid", "count"),
                Int(r, "study_level_restriction"), Ints(Sub(r, "study_recipe_restriction")), [.. (Sub(r, "study_repute_restriction") ?? []).Values.OfType<Table>().Select(n => new Reputations.Need(Int(n, "id"), Int(n, "value")))], cooking,
                Int(r, "craft_exp"), Int(r, "first_craft_exp"), Int(r, "master_exp"));
        }

        var materials = new SortedDictionary<int, Crafting.Material>();
        foreach (var m in t["material"].Values.OfType<Table>())
        {
            var demand = Sub(m, "item_demand");
            // The capacity of each profession level, the one at 0 is what the client shows without a level.
            var byLevel = Sub(m, "capacity");
            int[] capacities = [.. Enumerable.Range(0, byLevel?.Count ?? 0).Select(level => (int)Num(byLevel, (long)level))];
            materials[Int(m, "ID")] = new(capacities, (int)Num(Sub(m, "chant_time"), 0L),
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
                here.Add(new { tid, place = new[] { spot[0], spot[1], spot[2], face }, template = LookOf(all) });
            }
            foreach (var (i, tid) in stations.Concat(trainers).Index()) Put(tid, 700, 10 + 40 * i);
            Put(Cooking.Kitchen, 650, 200);
            if (yields.TryGetValue(map, out var nodes))
                foreach (var (i, node) in nodes.Keys.Index())
                    for (int n = 0; n < Crafting.MostNodes; n++) Put(node, 1500 + 500 * n, 360.0 * i / nodes.Count + 25 * n);
            if (here.Count > 0) stands[map] = here;
        }
        Program.Log($"{recipes.Count} recipes, {materials.Count} materials, gathering nodes on {yields.Keys.Count(stands.ContainsKey)} maps");
        // What each profession level (神工) asks for before the next one.
        var pocket = t["pocket_upgrade"];
        int[] levels = [.. Enumerable.Range(1, pocket.Count).Select(level => Int(Sub(pocket, (long)level), "exp"))];
        // Some scrolls are the reward for a level of the pocket: the client says so where it tells where an item comes from.
        var gifts = new SortedDictionary<int, SortedSet<int>>();
        foreach (var s in t["item_source"].Values.OfType<Table>())
            if (scrolls.ContainsKey(Int(s, "ID")) && System.Text.RegularExpressions.Regex.Match(Str(s, "custom_source"), @"乾坤袋等级提升至(\d+)级") is { Success: true } at)
            {
                int level = int.Parse(at.Groups[1].Value);
                if (!gifts.TryGetValue(level, out var list)) gifts[level] = list = [];
                list.Add(Int(s, "ID"));
            }
        return new { recipes, materials, ores, scrolls, yields, stands, levels, gifts };
    }

    /// <summary>The heights of the ground on every map somebody can be on, see <see cref="Floor"/>.</summary>
    /// <summary>
    /// How high the ground is, see <see cref="Floor"/>: the waypoint net of every map, and around the enemies the exact heights where the net alone would be wrong.
    /// </summary>
    static void WriteFloor(Source from)
    {
        const double Far = 2000; // from an enemy, most fights end closer than that
        // The start script waits five minutes for the server. With a pack nobody waits like that, and a small home server may need longer.
        double most = File.Exists(from.Client) ? double.MaxValue : 150;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var maps = new SortedDictionary<int, Floor.Spots>();
        var ways = new SortedDictionary<int, Walkways>();
        int added = 0, exact = 0;
        bool proven = false;
        // The spirit realm has the floor of its open map. Reading it twice would take the time from other maps.
        foreach (var (realm, body) in Spirits.Realms) if (from.Homes.Remove(realm, out var there)) foreach (var at in there) from.Lives(body, at);
        // Maps with a net first: only there one sees whether the exact heights are read right.
        foreach (var (map, net) in from.Maps.Keys.Union(from.Homes.Keys).Where(map => Spirits.BodyOf(map) == 0).Select(map => (map, Net: Try(map, "waypoint net", () => from.GroundOf(map)?.Spots) ?? [])).OrderBy(m => m.Net.Length == 0).ToArray())
        {
            var spots = new Floor.Spots();
            foreach (var (x, y, z) in net) spots.Add((int)MathF.Round(x), (int)MathF.Round(y), (int)MathF.Round(z));
            if (from.Homes.TryGetValue(map, out var homes) && clock.Elapsed.TotalSeconds < most && Try(map, "exact heights", () => from.HeightsOf(map)) is { } heights
                && Try(map, "exact heights", () => Exact(heights, net, homes, Far, ref proven)) is { Count: > 0 } found)
            {
                added += Floor.Refine(spots, found, HeightMap.Grid);
                var way = ways[map] = new();
                foreach (var (x, y, z) in found) way.Add(x, y, z);
                exact++;
            }
            if (spots.Count > 0) maps[map] = spots;
        }
        foreach (var (realm, body) in Spirits.Realms)
        {
            if (maps.TryGetValue(body, out var spots)) maps[realm] = spots;
            if (ways.TryGetValue(body, out var way)) ways[realm] = way;
        }
        File.WriteAllBytes(Path.Combine(_dir, Floor.File), Floor.Write(maps.Select(m => (m.Key, m.Value))));
        File.WriteAllBytes(Path.Combine(_dir, Walkways.File), Walkways.Write(ways.Select(w => (w.Key, w.Value))));
        Program.Log($"Ways around the enemies of {ways.Count} maps, {ways.Values.Sum(w => (long)w.Count)} points");
        Program.Log($"Heights of the ground on {maps.Count} maps, {maps.Sum(m => m.Value.Count)} spots, {added} of them exact ones around the enemies of {exact} maps, {clock.Elapsed.TotalSeconds:0} seconds");

        // Without the heights the server works too, so a map that cannot be read must not stop the export.
        static T? Try<T>(int map, string what, Func<T?> read) { try { return read(); } catch (Exception e) { Program.Log($"The {what} of map {map} cannot be read: {e.Message}"); return default; } }
    }

    /// <summary>
    /// The exact heights around the enemies of a map. The net was made from the same heights, so where there is one, most of its points have to fit (78 % on map 2).
    /// A map without a net is only believed after another one has fitted.
    /// </summary>
    internal static HashSet<(int X, int Y, int Z)> Exact(HeightMap heights, IReadOnlyCollection<(float X, float Y, float Z)> net, IReadOnlyCollection<float[]> homes, double far, ref bool proven)
    {
        const int Least = 20;
        var near = net.Where(n => homes.Any(h => (h[0] - n.X) * (h[0] - n.X) + (h[1] - n.Y) * (h[1] - n.Y) < far * far)).Take(2000).ToArray();
        if (near.Length >= Least)
        {
            int fit = near.Count(n => heights.Floor(n.X + 1, n.Y + 1, n.Z, 10) is not null);
            if (fit < near.Length * 0.7) throw new InvalidDataException($"only {fit} of {near.Length} points of the net fit");
            proven = true;
        }
        var all = new HashSet<(int X, int Y, int Z)>();
        var done = new List<float[]>(); // one for each group is enough
        if (proven)
            foreach (var h in homes)
                if (!done.Any(d => Math.Abs(d[0] - h[0]) + Math.Abs(d[1] - h[1]) + Math.Abs(d[2] - h[2]) < 400)) { done.Add(h); all.UnionWith(heights.Around(h[0], h[1], h[2], far)); }
        return all;
    }

    static void WriteDungeons(Source from) => Write("dungeons.json", DungeonContent(from), true);

    /// <summary>Where secret bosses fight: the middle of the places that their skills mark, throw things at or go to.</summary>
    static readonly Dictionary<int, float[]> Hidden = new()
    {
        [205] = [-13180, 10880, 1030, 90], [2637] = [7946, 30072, -10657, 90], [12608] = [9960, -14897, 53848, 90], [13647] = [72, 48053, -2680, 275], // skill 4101369 names it, and three platforms above
        [10646] = [-7258, 5371, 17310, 162], // skill 4101140 lets mushrooms come around it
    };
    /// <summary>More places of theirs, so that the server knows the ground there.</summary>
    static readonly Dictionary<int, float[][]> Lairs = new() { [13647] = [[-4462, 50157, -1390, 275], [4770, 46761, 370, 195], [380, 52449, 2020, 267]] };

    /// <summary>Where one arrives at a secret enemy and the way out, for those whose place nobody can walk away from: the web of the spider of map 1022 hangs far below the last arena. Our own choice.</summary>
    static readonly Dictionary<int, float[][]> SecretWays = new() { [12608] = [[9960, -16697, 53795, 90], [10360, -16697, 53780, 135]] };

    // Practice and extreme have no entrance gear level. Their numeric difficulty varies by map.
    static Dungeons.Mode DungeonMode(Table? row, int level, int min, int max, Dungeons.Search? search)
    {
        bool practice = Str(row, "szDifficultyText").Contains("体验");
        int token = !Str(row, "szDifficultyText").Contains("豪侠") ? 0 : Int(row, "dwFilter") switch
        {
            1 => Int(row, "dwSceneTID") == 1009 ? 33554593 : 33554575,
            2 => Int(row, "dwSceneTID") is 1042 or 1049 ? 33554525 : 33554594,
            _ => 0
        };
        return new(level, min, max) { Search = search, Gear = Int(row, "nDropInfo"), Practice = practice, Name = Math.Max(0, Array.FindIndex(Dungeons.Mode.Names, 1, n => Str(row, "szDifficultyText").Contains(n))),
            Refresh = Int(row, "dwRefreshType"), Token = token };
    }

    /// <summary>
    /// Levels, group sizes and which difficulties were open come from `dungeons`, the entrances and the places of the bosses from the client's
    /// book of bosses, `catalog_boss_list`. The secret ones have no place there. For some of them the middle of the places their skills name is known, the others come
    /// where the last bosses have fallen. Where players arrived is not in the client: see RouteContent. A portal leads to some 15 meters from the next boss,
    /// which is our own choice.
    /// </summary>
    static Dungeons.File DungeonContent(Source from)
    {
        const int Entrance = 89, Passage = 148; // new_npcs: a dungeon's entrance, a portal circle
        var npcs = from.Tables["new_npcs"];
        var byModel = npcs.Values.OfType<Table>().GroupBy(n => Str(n, "prop_base_model_id")).ToDictionary(g => g.Key, g => Int(g.First(), "ID"));
        Dictionary<string, JsonElement> Template(long tid, string? name = null)
        {
            var t = Sub(npcs, tid)!;
            var fields = LookOf(t).ToDictionary(f => f.Key, f => JsonSerializer.SerializeToElement(f.Value));
            fields["tid"] = JsonSerializer.SerializeToElement(tid);
            if (name is not null) fields["prop_base_name"] = JsonSerializer.SerializeToElement(name);
            return fields;
        }
        static float[]? At(Table row) => Sub(row, "Position") is { Count: >= 3 } p ? [(float)Num(p, 1L), (float)Num(p, 2L), (float)Num(p, 3L), (float)((Num(p, 4L) + 720) % 360)] : null;
        static bool IsOpen(string when) => when == "1" || DateTime.TryParseExact(when, "yyyy-MM-dd-HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) && day < DateTime.UtcNow;

        var rows = from.Tables["catalog_boss_list"].Values.OfType<Table>().OrderBy(r => Int(r, "ID")).ToArray();
        var all = new SortedDictionary<int, Dungeons.Dungeon>();
        var ordinary = OrdinaryContent(from);
        // 3 and 6 are the kinds the entrance window of the client looks for: dungeons and large dungeons.
        var searches = from.Tables["arena_queue"].Values.OfType<Table>().Where(q => Int(q, "queue_type") is 3 or 6).OrderBy(q => Int(q, "id"))
            .GroupBy(q => (Int(q, "scene_tid"), Int(q, "scene_lv"))).ToDictionary(g => g.Key, g => new Dungeons.Search(Int(g.First(), "id"), Int(g.First(), "max_num"), Int(g.First(), "commit_time"), Int(g.First(), "is_replenish") == 2)); // the window of the group compares with exactly this number
        var process = from.Tables["dungeon_process"].Values.OfType<Table>().ToLookup(r => (Int(r, "dwSceneTID"), Int(r, "nDifficulty")));
        // The level of everybody for each difficulty, and which one is the normal one. Raids with a map of their own for the hard forms have it on the other map.
        int LevelOf(int tid, int difficulty) => Int(Sub(from.Tables["lv_templates"], ((long)difficulty << 32) + tid), "prop_num_result_tpl_lv");
        var usual = rows.SelectMany(r => Ints(Sub(r, "npcID")).SelectMany(n => Ints(Sub(r, "difficulty")).Select(m => (Tid: n, Mode: m, Map: Int(r, "sceneID")))))
            .Where(x => x.Tid > 0 && Str(process[(x.Map, x.Mode)].FirstOrDefault(), "szDifficultyText").Contains(Dungeons.Mode.Names[Dungeons.Normal]) && LevelOf(x.Tid, x.Mode) > 0)
            .GroupBy(x => x.Tid).ToDictionary(g => g.Key, g => LevelOf(g.Key, g.First().Mode));
        foreach (var d in from.Tables["dungeons"].Values.OfType<Table>())
        {
            int id = Int(d, "ID");
            if (Sub(from.Tables["scene"], (long)id) is not { } scene || Int(scene, "type") != 1) continue;
            var modes = new SortedDictionary<int, Dungeons.Mode>();
            foreach (var (i, difficulty) in Sub(d, "difficulty") ?? [])
                if (IsOpen(Str(Sub(d, "open_time"), i)) && Str(Sub(d, "array"), i).Split('-') is [var least, var most] && int.TryParse(least, out int min) && int.TryParse(most, out int max))
                {
                    int number = (int)(long)difficulty!;
                    // The lines of the progress window: one for each stop, in small dungeons one more for the ordinary enemies.
                    string[] Lines(long list) => Sub(from.Tables["pubquest_target"], list) is { } t ? [.. Enumerable.Range(1, 14).Select(n => Str(t, "target" + n)).Where(s => s != "")] : [];
                    modes[number] = DungeonMode(process[(id, number)].FirstOrDefault(), (int)Num(Sub(d, "level"), i), min, max, searches.GetValueOrDefault((id, number)))
                        with { Targets = Lines(Dungeons.Mode.List(id, number)), Secret = Lines(Dungeons.Mode.SecretList(id, number)).FirstOrDefault() };
                }
            if (modes.Count == 0) continue;

            var ground = from.GroundOf(id);
            // Without a waypoint net nearby a few steps to the side have to do.
            float[] Beside(float[] at, double distance, double toward = 0, float[]? taken = null)
            {
                for (int turn = 0; turn < 12; turn++)
                    if (ground?.Near(at, distance, (at[3] + toward + 30 * (turn % 2 == 0 ? turn / 2 : -(turn + 1) / 2)) * Math.PI / 180, taken) is { } p)
                        return [p[0], p[1], p[2], (float)((Math.Atan2(at[1] - p[1], at[0] - p[0]) * 180 / Math.PI + 360) % 360)];
                // Nobody knows how far the floor goes there, so not too far. But two things beside the same place have to stay apart.
                double way = (at[3] + toward) * Math.PI / 180, few = distance > 600 ? 400 : distance;
                return [at[0] + (float)(few * Math.Cos(way)), at[1] + (float)(few * Math.Sin(way)), at[2], (float)((at[3] + toward + 180) % 360)];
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
            // The most difficult ones of some have no bosses in the book, although the lists of the dungeons have the difficulty. They are those of the closest one.
            bool Known(int mode) => stops.Any(s => s.Bosses.Any(b => b.Difficulties.Contains(mode)));
            foreach (int empty in modes.Keys.Where(m => !Known(m)).ToArray())
            {
                int like = process[(id, empty)].Any() ? modes.Keys.Where(m => modes[m].Like == 0 && Known(m)).OrderBy(m => Math.Abs(m - empty)).ThenBy(m => m).FirstOrDefault() : 0;
                if (like == 0) { modes.Remove(empty); continue; }
                modes[empty] = modes[empty] with { Like = like };
                if (modes[empty].Targets.Length == 0) modes[empty] = modes[empty] with { Borrows = true, Targets = modes[like].Targets, Secret = modes[like].Secret };
                stops = [.. stops.Select(s => s with { Bosses = [.. s.Bosses.Select(b => b.Difficulties.Contains(like) ? b with { Difficulties = [.. b.Difficulties, empty] } : b)] })];
                Program.Log($"Dungeon {id}: difficulty {empty} is not in the book of bosses, they are those of {like}");
            }
            if (stops.Count == 0) continue;

            Dungeons.Stand? door = null;
            foreach (var r in rows.Where(r => Int(r, "sceneID") == id && r.GetValueOrDefault("isBoss") is true))
                if (At(r) is { } at && (int)Num(Sub(r, "MapID"), 1L) is var map && from.Maps.ContainsKey(map))
                    door ??= new(map, at, Template(byModel.TryGetValue("portal_dungeons_" + Str(scene, "map"), out var own) ? own : NamedPortal(from, Unwrapped(Str(d, "name"))) ?? Entrance, Str(d, "name")));
            door ??= RaidDoor(from, Str(d, "name"), modes.Keys.Min(), Template);
            var kinds = ordinary.GetValueOrDefault(id, []);
            (stops, var start) = RouteContent(from, id, stops, kinds.Length > 0);
            var before = Routes.GetValueOrDefault(id)?.Kinds ?? KindsByStop(from, id, stops, kinds);
            for (int i = 0; i < stops.Count && i < before.Length; i++) stops[i] = stops[i] with { Ordinary = [.. before[i].Where(kinds.Contains).Select(k => Template(k))] };
            var exit = Beside(start, 400, 180);
            foreach (var at in stops.SelectMany(s => s.Bosses.Select(b => b.Place).Append(s.Enter).Concat(s.Packs.SelectMany(p => p)))) from.Lives(id, at);
            // The secret encounter comes after the last bosses. Where its place is known and elsewhere, a portal leads there.
            var catalogue = rows.Where(r => Int(r, "sceneID") == id).ToArray();
            Dungeons.Stop? hidden = null;
            foreach (var row in catalogue.Where(r => r.GetValueOrDefault("isBoss") is not true && At(r) is null && (int)Num(Sub(r, "MapID"), 1L) == id))
            {
                int[] listed = [.. Ints(Sub(row, "difficulty")).Where(modes.ContainsKey)], when = [.. listed, .. modes.Where(m => m.Value.Like != 0 && listed.Contains(m.Value.Like) && !listed.Contains(m.Key)).Select(m => m.Key)];
                int[] who = [.. Ints(Sub(row, "npcID")).Where(n => n > 0 && Sub(npcs, (long)n) is not null)];
                if (when.Length == 0 || who.Length == 0) continue;
                var arena = stops[^1];
                var spot = Hidden.GetValueOrDefault(who[0]) ?? Beside(arena.Bosses[0].Place, 900, 180);
                hidden = new(arena.Arrive, arena.Gate, [.. who.Select((n, i) => new Dungeons.Boss(n, i == 0 ? spot : Beside(spot, 300, i * 90), when, Template(n)))]);
                if (Dungeons.IsApart(hidden, arena)) hidden = Beside(spot, 1500) is var arrive ? new(arrive, Beside(arrive, 400, 90), hidden.Bosses) : hidden;
                if (SecretWays.GetValueOrDefault(who[0]) is { } way) hidden = new(way[0], way[1], hidden.Bosses);
                hidden = WithChests(hidden, spot);
                foreach (var b in hidden.Bosses) { from.Lives(id, b.Place); foreach (var at in Lairs.GetValueOrDefault(b.Tid, []).Concat(SecretWays.GetValueOrDefault(b.Tid, []))) from.Lives(id, at); }
                stops.Add(hidden);
                break;
            }
            var rewards = ChestContent(from, catalogue, stops, tid => Template(tid));
            if (hidden is not null) { hidden = stops[^1]; stops.RemoveAt(stops.Count - 1); }
            for (int i = 0; i < stops.Count; i++)
                stops[i] = WithChests(stops[i], stops[i].Bosses[0].Place);
            // The net has a point every two meters at most, and the closest one was often the same for both
            Dungeons.Stop WithChests(Dungeons.Stop s, float[] boss) => Beside(boss, 300, 90) is var chest ? s with { ChestAt = chest, RewardAt = Beside(boss, 600, 90, chest) } : s;
            Dungeons.Boss Rated(Dungeons.Boss b) => b with { Usual = usual.GetValueOrDefault(b.Tid), Levels = b.Difficulties.Select(m => (Mode: m, Level: LevelOf(b.Tid, m) is > 0 and var known ? known : Guessed(b.Tid, m))).Where(x => x.Level > 0).ToDictionary(x => x.Mode, x => x.Level) };
            // Where the client has no level for an extreme form: raids ask for 5 to 10 more than for the hard one, small dungeons for 25 to 30
            int Guessed(int tid, int mode) => modes[mode] is { Name: Dungeons.Extreme, Like: > 0 and var like } && LevelOf(tid, like) is > 0 and var hard ? hard + (modes[like].Name == Dungeons.Hard ? 0 : usual.GetValueOrDefault(tid) - hard + 15) + (Int(scene, "is_raid") == 1 ? 10 : 25) : 0;
            stops = [.. stops.Select(s => s with { Bosses = [.. s.Bosses.Select(Rated)] })];
            if (hidden is not null) hidden = hidden with { Bosses = [.. hidden.Bosses.Select(Rated)] };
            // A difficulty the book leaves out has no chest there either, so it is the one of the closest form with the finds of its own
            Dungeons.Chest[] Also(Dungeons.Chest[] chests)
            {
                foreach (var (mode, m) in modes)
                    if (m.Like != 0 && !chests.Any(c => c.Difficulties.Contains(mode))) chests = [.. chests.Select(c => c.Difficulties.Contains(m.Like) ? c with { Difficulties = [.. c.Difficulties, mode] } : c)];
                return chests;
            }
            stops = [.. stops.Select(s => s with { Chests = Also(s.Chests) })];
            if (hidden is not null) hidden = hidden with { Chests = Also(hidden.Chests) };
            all[id] = new(Str(d, "name"), modes, door, exit, [.. stops], [.. kinds.Select(k => Template(k))], Int(scene, "is_raid") == 1) { Rewards = Also(rewards), Hidden = hidden, Rounds = Optional($"The patrols of dungeon {id}", [], () => RoundsOf(from.Tables["path_infos"], from.Tables["new_npcs"], id, kinds)), Pieces = Optional($"The gate of dungeon {id}", [], () => Barriers.PiecesOf(id).ToDictionary(k => k, k => Template(k))) };
        }
        Program.Log($"{all.Count} dungeons, {all.Values.Count(d => d.Door is not null)} of them with an entrance, {all.Values.Sum(d => d.Stops.Sum(s => s.Bosses.Length))} bosses, ordinary enemies in {all.Values.Count(d => d.Stops.Any(s => s.Packs.Length > 0))} of them");
        // "Guide to the Nuowu ruins" near the entrance of the Raging River Ruins (map 6) leads into the special zone with the portals (mmos.com, 2021-08-26).
        const long NuowuGuide = 20413;
        const int Grassland = 6;
        List<Dungeons.Guide> guides = [];
        if (from.Tables["traffic"].Values.OfType<Table>().SelectMany(g => g.Values).OfType<Table>().FirstOrDefault(s => Int(s, "map_id") == Grassland && Str(s, "name").Contains("江流堙虚")) is { } ruins && Sub(npcs, NuowuGuide) is not null)
            guides.Add(new(Grassland, Ahead([(float)Num(ruins, "fX"), (float)Num(ruins, "fY"), (float)Num(ruins, "fZ"), (float)Num(ruins, "fYaw")], 300, 60), Template(NuowuGuide), NuowuZone, NuowuArrival));
        // 10 is the search for the dungeon of the day. The entrance window shows it as a dungeon of its own without a map, and it ends in one of those named here.
        int[] Open(Table q) => [.. Ints(Sub(q, "scene_tid_list")).Where(m => all.TryGetValue(m, out var d) && d.Modes.ContainsKey(Int(q, "scene_lv")))];
        var chances = from.Tables["arena_queue"].Values.OfType<Table>().Where(q => Int(q, "queue_type") == 10 && Open(q).Length > 1).OrderBy(q => Int(q, "id"))
            .Select(q => new Dungeons.Chance(Int(q, "id"), Open(q), Int(q, "scene_lv"), Math.Max(Int(q, "level_limit"), Open(q).Max(m => all[m].Modes[Int(q, "scene_lv")].Level)), Int(q, "max_num"), Int(q, "commit_time")));
        return new(all, Template(Passage), Template(LeavesMap)) { Guides = [.. guides], Chances = [.. chances] };
    }

    /// <summary>A place so far away in a direction, seen from another one, facing it. For short ways on level ground.</summary>
    static float[] Ahead(float[] at, double distance, double toward)
    {
        double way = (at[3] + toward) * Math.PI / 180;
        return [at[0] + (float)(distance * Math.Cos(way)), at[1] + (float)(distance * Math.Sin(way)), at[2], (float)((at[3] + toward + 900) % 360)];
    }

    const int NuowuZone = 7;
    static readonly float[] NuowuArrival = [5152, 31017, -10229, 288]; // where quests 1406 and 3791 say "reach the Nuowu ruins"
    static readonly float[] NuowuRaid = [12397.8f, 29199.2f, -11662.1f, 282]; // where quest 1458 gathers the group for the raid

    /// <summary>
    /// Four raids have two maps each, one for normal and hard, one for easy and extreme, and a portal for each. The boss book leaves out where they stand, but the client has the portals and
    /// a travel point in front of them. Those of other dungeons stand 70 to 150 units before the portal and face it, so two portals side by side are an estimate of a few meters.
    /// </summary>
    static Dungeons.Stand? RaidDoor(Source from, string name, int difficulty, Func<long, string?, Dictionary<string, JsonElement>> template)
    {
        string plain = Unwrapped(name), modes = difficulty is 1 or 2 ? "普通/困难" : "体验/豪侠";
        if (from.Tables["new_npcs"].Values.OfType<Table>().FirstOrDefault(n => Unwrapped(Str(n, "prop_base_name")) == $"{plain}·{modes}" && Str(n, "prop_base_model_id").StartsWith("portal_", StringComparison.Ordinal)) is not { } portal) return null;
        double side = difficulty is 1 or 2 ? 40 : -40;
        var point = from.Tables["traffic"].Values.OfType<Table>().SelectMany(g => g.Values).OfType<Table>().FirstOrDefault(s => Unwrapped(Str(s, "name")).StartsWith(plain, StringComparison.Ordinal));
        if (point is not null) return new(Int(point, "map_id"), Ahead([(float)Num(point, "fX"), (float)Num(point, "fY"), (float)Num(point, "fZ"), (float)Num(point, "fYaw")], 300, side), template(Int(portal, "ID"), null));
        return plain == "傩巫遗迹" ? new(NuowuZone, Ahead(NuowuRaid, 400, side * 2), template(Int(portal, "ID"), null)) : null;
    }
    /// <summary>The portal that carries the name of a dungeon. Those of the war domains leave out the first part of the name.</summary>
    static long? NamedPortal(Source from, string name) => from.Tables["new_npcs"].Values.OfType<Table>()
        .Where(n => Str(n, "prop_base_model_id").StartsWith("portal_", StringComparison.Ordinal) && Unwrapped(Str(n, "prop_base_name")) is { Length: > 0 } own && (own == name || name.EndsWith("·" + own, StringComparison.Ordinal)))
        .Select(n => (long?)Int(n, "ID")).Min();
    static string Unwrapped(string text) => text.StartsWith("L(\"", StringComparison.Ordinal) && text.EndsWith("\")", StringComparison.Ordinal) ? text[3..^2] : text;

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
        var codes = items.Select(i => i.Key >> 24 << 8 | i.Value[0]).Distinct().Order().ToArray();
        Write("auction.json", new Goods.File(codes, new(items), LocalNames(from, origins)), true);
    }

    static Dictionary<int, string[]> LocalNames(Source from, Dictionary<int, string> origins)
    {
        // Lines of "number, original, translation"
        var translated = origins.Values.Distinct().ToDictionary(n => n, n => new[] { n, "", "" });
        foreach (var (language, at) in new[] { ("en", 1), ("de", 2) })
            foreach (var line in System.Text.Encoding.UTF8.GetString(from.Archive.Read($"data/tables/locale/{language}.tab")).Split('\n'))
                if (line.Split('\t') is [_, var origin, var translation, ..] && translated.TryGetValue(origin, out var t)) t[at] = translation.Trim();
        return origins.ToDictionary(o => o.Key, o => translated[o.Value]);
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

    /// <summary>Gems that are items, and the sockets of equipment. The client draws sockets like values, but every one of its lists has a single result.</summary>
    static void WriteGems(Source from)
    {
        var all = from.Tables["items"].Values.OfType<Table>().ToArray();
        var items = new SortedDictionary<int, int[]>(all.Where(i => Int(i, "gem_id") > 0 && Int(i, "gem_lv") > 0 && Sub(from.Tables["gems"], (long)Int(i, "gem_id")) is not null)
            .ToDictionary(i => Int(i, "tid"), i => new[] { Int(i, "gem_id"), Int(i, "gem_lv") }));
        var gems = new SortedDictionary<int, Gems.Gem>();
        foreach (var (id, most) in items.Values.GroupBy(i => i[0]).Select(g => (g.Key, g.Max(i => i[1]))))
        {
            var g = Sub(from.Tables["gems"], (long)id)!;
            gems[id] = new(Int(g, "type"), [.. Enumerable.Range(1, most).Select(n => Sub(Sub(g, "hierarchy"), (long)n)).TakeWhile(r => r is not null)
                    .Select(r => new Gems.Rule(Int(r, "player_level_restriction"), Int(r, "equip_level_restriction"), Int(r, "max_level_restriction"), Int(r, "vocation_restriction")))],
                [.. (Sub(g, "pool") ?? []).OrderBy(e => e.Key.ToString()).Select(e => e.Value).OfType<Table>()
                    .Select(e => new Gems.Effect(Str(e, "prop"), [.. Enumerable.Range(1, most).Select(n => Num(Sub(e, "numeric"), (long)n))], (int)Num(e, "part_filter"), Int(e, "vocation_filter")))]);
        }

        var masks = new Dictionary<string, long[]>();
        long[] Masks(string pool) => masks.TryGetValue(pool, out var known) ? known : masks[pool] = [.. (Sub(Sub(from.Tables["equip_pool"], pool), "groups") ?? []).Values.OfType<Table>().OrderByDescending(g => Int(g, "gweight"))
            .Select(g => (long)Num(g.Values.OfType<Table>().FirstOrDefault(), "magic_prop"))];
        var sockets = new SortedDictionary<int, int>();
        var highest = new SortedDictionary<int, int>();
        var (lists, numbers) = (new List<long[]>(), new Dictionary<string, int>());
        foreach (var i in all.Where(i => Items.IsEquip(Int(i, "tid"))))
        {
            int tid = Int(i, "tid"), klass = Int(i, "klass"), level = Int(i, "templ_lv");
            string mode = i.GetValueOrDefault("is_pvp") is true ? "pvp" : "pve";
            var mother = Sub(Sub(from.Tables["equip_rand_mother"], mode), long.Parse(Equips.MotherKey(tid, klass, Int(i, "quality"), mode == "pvp")[4..]));
            int count = i.GetValueOrDefault("socket_distribution_num") is long own ? (int)own : Int(mother, "socket_count");
            string pool = Str(Sub(i, "socket_distribution_idx") ?? Sub(Sub(mother, "socket_distribution_idx"), (long)level), 1L);
            if (count <= 0 || pool == "" || Masks(pool).Take(count).ToArray() is not { Length: > 0 } list) continue;
            string text = string.Join(",", list);
            if (!numbers.TryGetValue(text, out int n)) { numbers[text] = n = lists.Count; lists.Add(list); }
            sockets[tid] = n;
            // The highest gem: of the level of the piece, or of the next lower one in the table
            var limits = Sub(from.Tables["gem_enchant_lv_max"], mode) ?? [];
            int from2 = limits.Keys.Select(k => int.TryParse(k.ToString(), out int l) ? l : -1).Where(l => l >= 0 && l <= level).DefaultIfEmpty(-1).Max();
            if (Int(Sub(Sub(Sub(limits, (long)from2), (long)(tid >> 24)), (long)klass), "gem_max_lv") is > 0 and var most) highest[tid] = most;
        }
        Program.Log($"{items.Count} gems, {sockets.Count} pieces of equipment with sockets");
        Write("gems.json", new Gems.File(new(gems), new(items), [.. lists], new(sockets), new(highest)), true);
    }

    static void WriteAreas(Source from) => Write("areas.json", AreaContent(from.Tables["areas"], from.Tables["submaps"]));

    /// <summary>
    /// The parts of a map that have their own picture on the minimap: the area number the client knows them by and the rectangle
    /// of the picture. The picture's name carries it: "g10_left_top_width_height", top is the largest y.
    /// </summary>
    /// <summary>
    /// Dungeons with a picture for each half, the names of those pictures end with a number of their own. Only those whose halves lie side by side: there the
    /// rectangles name the same half as the client's book of bosses. Elsewhere such pictures lie above each other and a rectangle cannot tell them apart.
    /// </summary>
    static readonly int[] Halves = [1002, 1028, 2525];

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
            bool halved = name.Length is 5 or 6 && Halves.Contains(map);
            if (sub == 0 && !halved || s.GetValueOrDefault("isShow") is not true || name.Length != 5 && !halved || !numbers.TryGetValue((map, sub), out int area)) continue;
            var at = name[1..5].Select(n => double.TryParse(n, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : double.NaN).ToArray();
            if (at.Any(double.IsNaN)) continue;
            if (!parts.TryGetValue(map, out var list)) parts[map] = list = [];
            list.Add(new(area, at[0], at[1], at[2], at[3]));
        }
        Program.Log($"{parts.Values.Sum(p => p.Count)} map sections on {parts.Count} maps");
        var sorted = new SortedDictionary<int, Areas.Part[]>(parts.ToDictionary(p => p.Key, p => p.Value.OrderBy(x => x.Width * x.Height).ToArray()));
        // The pictures of Yemo City overlap. The waypoint net shows which half the ground in between belongs to: the palace side reaches up to 8000, in the east further.
        if (sorted.TryGetValue(1028, out var yemo) && yemo.MaxBy(p => p.Width * p.Height) is { } palace)
        {
            double right = palace.Left + palace.Width, bottom = palace.Top - palace.Height;
            sorted[1028] = [new(palace.Number, 12000, palace.Top, right - 12000, palace.Height), new(palace.Number, -13000, 8000, right + 13000, 8000 - bottom), .. yemo];
        }
        return sorted;
    }

    static void WriteTravel(Source from)
    {
        (from.Stations, from.Maps) = TravelContent(from.Tables["scene"], from.Tables["traffic"]);
        // Where each class begins. A class whose own map the client no longer has begins with the first ones.
        var births = Vocations(from.Tables).Where(v => Sub(from.Tables["scene"], (long)Int(v.Value, "BornScendTID")) is not null)
            .ToDictionary(v => v.Key, v => new Place(Int(v.Value, "BornScendTID"), Num(v.Value, "Bornfx"), Num(v.Value, "Bornfy"), Num(v.Value, "Bornfz"), (Num(v.Value, "BornFaceDegree") + 360) % 360));
        static bool IsText(string name) => name.StartsWith("L(\"", StringComparison.Ordinal) && name.EndsWith("\")", StringComparison.Ordinal);
        var names = LocalNames(from, from.Maps.Where(m => from.Stations.ContainsKey(m.Value.Station) && IsText(m.Value.Name)).ToDictionary(m => m.Key, m => m.Value.Name[3..^2]));
        // For people to choose from: the names of the dungeons, too, and of the travel points.
        var titles = LocalNames(from, from.Maps.Where(m => IsText(m.Value.Name)).ToDictionary(m => m.Key, m => m.Value.Name[3..^2]));
        var spots = LocalNames(from, from.Stations.Where(s => s.Value.Shown && IsText(s.Value.Name)).ToDictionary(s => s.Key, s => s.Value.Name[3..^2]));
        Write("travel.json", new { stations = from.Stations, maps = from.Maps, births, names, titles, spots });
    }

    static void WriteCombat(Source from) => Write("combat.json", CombatContent(from));

    /// <summary>The skills whose preparation depends on the difficulty, see <see cref="Combat.SingAt"/>.</summary>
    public static int[] PacedContent(Table skills, Func<int, bool> wanted) => [.. skills.Values.OfType<Table>().Where(s => Int(s, "sing_time") > 0 && Num(s, "effect_scope_scale") != 0 && Num(s, "change_sing") != 0)
        .Select(s => Int(s, "ID")).Where(wanted).Order()];

    static void WriteItems(Source from) => Write("items.json", ItemContent(from.Tables), true);

    static void WriteEquips(Source from) => Write("equips.json", EquipContent(from.Tables), true);

    const int LeavesMap = 80; // new_npcs: "Leave Map", the white door the original put behind the last boss of a dungeon

    static void WriteQuests(Source from)
    {
        Write("quests.json", QuestContent(from.Tables, from.Story, from.GroundOf, from.StationOf, (put, here) =>
        {
            foreach (var (map, m) in from.Maps)
            {
                if (from.StationOf(map) is { } at)
                {
                    from.Merchants[map] = [];
                    foreach (var one in PlaceMerchants(from.Tables, map, m.Name, at, from.GroundOf(map))) { put(map, one.Tid, one.Place); from.Merchants[map][one.Tid] = one.Shop; }
                }
                // Whoever else stands there with such a title sells it as well.
                foreach (int tid in here(map))
                    if (TradeOf(Sub(from.Tables["npcs"], (long)tid)) is { } shop) (from.Merchants.TryGetValue(map, out var known) ? known : from.Merchants[map] = []).TryAdd(tid, shop);
            }
            foreach (var coin in CoinPlaces(from.Tables))
            {
                put(coin.Map, coin.Npc, coin.Place);
                if (!from.Merchants.TryGetValue(coin.Map, out var sells)) from.Merchants[coin.Map] = sells = [];
                sells[coin.Npc] = coin.Shop;
            }
            var places = GuidePlaces(from.Tables);
            foreach (var one in Sellers(from.Tables))
            {
                put(one.Map, one.Npc, places[(one.Map, one.Npc)]); // the guide has already put them there
                if (!from.Merchants.TryGetValue(one.Map, out var goods)) from.Merchants[one.Map] = goods = [];
                goods[one.Npc] = one.Shop;
            }
            foreach (var (map, npc, place) in AcademyMerchants(from))
            {
                put(map, npc, place);
                if (!from.Merchants.TryGetValue(map, out var sold)) from.Merchants[map] = sold = [];
                sold[npc] = Treasures.Shop;
            }
        }, from.Lives, out var quests));
        WriteBiographies(from, quests);
        WriteFriendship(from.Tables, quests);
        WriteReputations(from, quests.Keys.ToHashSet());
        from.Story = [.. from.Story, .. BiographyScenes(from, quests)];
    }

    /// <summary>How often each hint for beginners may come and the level from which it no longer does. The client reads only the first, so the second was for its server.</summary>
    static void WriteHints(Source from) => Write("hints.json", new SortedDictionary<int, Hints.Rule>(from.Tables["tutorials"].Values.OfType<Table>()
        .Where(h => Int(h, "ID") > 0).ToDictionary(h => Int(h, "ID"), h => new Hints.Rule(Int(h, "count"), Int(h, "close_lv")))), true);

    /// <summary>What a group can be advertised for, by the tag of the client.</summary>
    static void WriteRecruitment(Source from) => Write("recruitment.json", new SortedDictionary<int, Recruitment.Goal>(from.Tables["recruitment"].Values.OfType<Table>()
        .Where(r => Int(r, "ID") > 0 && Int(r, "team_member") > 0).ToDictionary(r => Int(r, "ID"), r => new Recruitment.Goal(Int(r, "team_member"), Int(r, "num_adjust"), Int(r, "duration"), Int(r, "leader_lv"), Int(r, "member_lv")))), true);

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

    static bool IsClothing(Table x) => Int(x, "klass") is >= 1 and <= 11 && Int(x, "tid") > 0 && Str(x, "name").StartsWith("L(\"", StringComparison.Ordinal);

    /// <summary>Clothes for the wardrobe. Sold: what the client itself lists for its shop (exterior_class 0) and shows.</summary>
    static void WriteExteriors(Source from)
    {
        var large = LargePictures(from.Archive);
        Write("exteriors.json", new SortedDictionary<int, Mall.Exterior>(from.Tables["exteriors"].Values.OfType<Table>()
        .Where(IsClothing).ToDictionary(x => Int(x, "tid"), x =>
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
        Write("gestures.json", new Gestures.File(new(own), Gestures.GuessActs.ToDictionary(id => id, id => Act(id) ?? throw new InvalidDataException($"gesture {id} is missing")), Act(Gestures.Map)));
    }

    static void WriteShops(Source from) => Write("shops.json", new { shops = ShopContent(from.Tables), merchants = from.Merchants, reputation = ReputationScrolls(from.Tables), supplies = Supplies(from.Tables) });

    /// <summary>The shops for reputation and of the homestead, of which only the recipe scrolls are taken.</summary>
    static readonly int[] ScrollShops = [37, 39, 51, 1267];

    /// <summary>A scroll of a recipe that can be made, the others are of no use.</summary>
    static bool IsScroll(Table items, Table recipes, int tid) => Sub(items, (long)tid) is { } item
        && int.TryParse(Str(Sub(item, "effects"), "Effect_master_recipe"), out int id) && Sub(recipes, (long)id)?.GetValueOrDefault("shown") is true;

    /// <summary>Scrolls the original sold for reputation. The server has none, so it is a setting whether they are sold for silver.</summary>
    static int[] ReputationScrolls(Dictionary<string, Table> t) => [.. t["item_source"].Values.OfType<Table>()
        .Where(s => IsScroll(t["items"], t["recipe"], Int(s, "ID"))
            && System.Text.RegularExpressions.Regex.Match(Str(s, "shop_source"), @"shop:\{([\d,]+)\}") is { Success: true } m
            && Numbers(m.Groups[1].Value).Any(n => ScrollShops.Contains((int)n)) && !Numbers(m.Groups[1].Value).Any(n => Trades.Any(k => k.Shops.Contains((int)n))))
        .Select(s => Int(s, "ID")).Order()];

    /// <summary>
    /// Gems of the first level and materials for strengthening for which the client names no quest, enemy or recipe a player could get here, dearest last.
    /// The first stone for the lowest weapons, armour and the like is always among them, or nobody could begin.
    /// </summary>
    static int[] Supplies(Dictionary<string, Table> t)
    {
        var elsewhere = new HashSet<int>();
        foreach (var s in t["item_source"].Values.OfType<Table>())
            if (Str(s, "quest_source").Any(char.IsDigit) || System.Text.RegularExpressions.Regex.Matches(Str(s, "scene_source"), @"(\d+)\*\d+:npc_id=").Any(m => Sub(t["scene"], long.Parse(m.Groups[1].Value)) is not null)) elsewhere.Add(Int(s, "ID"));
        foreach (var r in t["recipe"].Values.OfType<Table>())
            if (r.GetValueOrDefault("shown") is true && Sub(Sub(r, "source"), "npc") is { Count: > 0 } && Sub(r, "study_repute_restriction") is not { Count: > 0 })
                foreach (var p in (Sub(r, "products") ?? []).Values.OfType<Table>()) elsewhere.Add(Int(p, "tid"));
        var first = new Dictionary<(long, string), (int Level, int Stone)>();
        var stones = new HashSet<int>();
        foreach (var (key, row) in t["strengthen_cost"].Where(r => r.Value is Table).Select(r => (long.TryParse(r.Key.ToString(), out long k) ? k : -1, (Table)r.Value!)))
            foreach (string mode in new[] { "pve", "pvp" })
                foreach (var (level, cost) in Sub(row, mode) ?? [])
                    if (cost is Table c && Num(Sub(Sub(c, "mats"), 1L), 1L) is > 0 and var stone && Sub(t["items"], (long)stone) is not null)
                    {
                        stones.Add((int)stone);
                        if ((key & 0xFF) == 0 && int.TryParse(level.ToString(), out int l) && l < first.GetValueOrDefault((key >> 24, mode), (int.MaxValue, 0)).Item1) first[(key >> 24, mode)] = (l, (int)stone);
                    }
        var gems = t["items"].Values.OfType<Table>().Where(i => Int(i, "gem_id") > 0 && Int(i, "gem_lv") == 1).Select(i => Int(i, "tid"));
        return [.. stones.Concat(gems).Distinct().Where(i => first.Values.Any(f => f.Stone == i) || !elsewhere.Contains(i)).OrderBy(i => Int(Sub(t["items"], (long)i), "buy_price")).ThenBy(i => i)];
    }

    // Some tables use "2932" as a key, others 2932.
    static Table? Sub(Table? t, object key) => (t?.GetValueOrDefault(key) ?? (key is long n ? t?.GetValueOrDefault(n.ToString()) : null)) as Table;
    static string Str(Table? t, object key) => t?.GetValueOrDefault(key) as string ?? "";
    static double Num(Table? t, object key) => t?.GetValueOrDefault(key) switch { long n => n, double d => d, _ => 0 };
    static int Int(Table? t, string key) => (int)Num(t, key);
    static int[] Ints(Table? t) => t is null ? [] : [.. t.OrderBy(kv => kv.Key is long n ? n : 0).Select(kv => kv.Value).OfType<long>().Select(n => (int)n)];

    /// <summary>Classes whose own first map is gone (the bow) take part in everything that all the first six classes can do: its quests and their cutscenes.</summary>
    static int WithHomeless(Dictionary<string, Table> t, int classes)
    {
        const int FirstClasses = 63;
        return (classes & FirstClasses) != FirstClasses ? classes
            : classes | Vocations(t).Where(v => Sub(t["scene"], (long)Int(v.Value, "BornScendTID")) is null).Sum(v => 1 << v.Key);
    }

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
            // How deep it goes. With -99999 the game means that it has no bottom.
            maps[(int)id] = new(Str(m, "name"), Int(m, "type"), here.FirstOrDefault(s => s.Value.Shown, here.FirstOrDefault()).Key, Sub(m, "zlimit") is { } deep && Num(deep, 1L) is > -90_000 and var bottom ? bottom : null);
        }
        return (stations, maps);
    }

    /// <summary>The texts of the boxes with "one random piece of equipment of item level N", from a certain boss or for the own class.</summary>
    static readonly System.Text.RegularExpressions.Regex GearBox = new(@"获得(?:随机)?一件(?:\[[^\]]*\]掉落的)?(?:本职业)?(\d+)(?:装等|等)(?:的随机)?装备");

    /// <summary>All items with the rules for where they go, what using them does, and where the client says they come from: quests and enemies.</summary>
    static object ItemContent(Dictionary<string, Table> t)
    {
        static int[] Numbers(string s) => [.. s.Split(',').Select(x => int.TryParse(x, out int n) ? n : 0).Where(n => n != 0)];
        var items = new SortedDictionary<int, int[]>();
        var uses = new SortedDictionary<int, Items.Use>();
        var pauses = new SortedDictionary<int, Items.Pause>();
        var boxNames = new Dictionary<int, string>();
        var wearable = t["exteriors"].Values.OfType<Table>().Where(IsClothing).Select(x => Int(x, "tid")).ToHashSet();
        foreach (var i in t["items"].Values.OfType<Table>())
        {
            int tid = Int(i, "tid");
            items[tid] = new Items.Template(Int(i, "part_restriction"), Int(i, "storage"), Int(i, "max_stack"), Int(i, "sell_price"),
                Int(i, "vocation_restriction"), Int(i, "level_restriction"), i.GetValueOrDefault("discard") is true, Int(i, "capacity"), Int(i, "buy_price")).Save();
            // Kinds from 2 on count uses by the day or the week, those are not here yet.
            if (Int(i, "usable") != 0 && new Items.Pause(Int(i, "cd_type") is 0 or 1 ? Int(i, "cd") : 0, [.. Ints(Sub(i, "pub_cd")).Where(n => Num(t["public_cd"], (long)n) > 0)]) is var pause && (pause.Time > 0 || pause.Together.Length > 0)) pauses[tid] = pause;
            var effects = Sub(i, "effects");
            long money = long.TryParse(Str(effects, "Effect_money"), out long m) ? m : 0;
            // "10000", or three numbers of which the last one is the amount
            int heal = int.TryParse(Str(effects, "Effect_recovery").Split('#')[^1], out int h) ? h : 0;
            // "1_816;10#2_101;1": kind_number;count, sometimes followed by how it is bound
            var gives = Str(effects, "Effect_additem").Split('#').Select(g => g.Split(';', '_')).Where(g => g.Length >= 3 && g.Take(3).All(x => int.TryParse(x, out _)))
                .Select(g => new[] { int.Parse(g[0]) << 24 | int.Parse(g[1]), int.Parse(g[2]) }).Where(g => g[0] != UnknownGift).ToArray();
            int mount = Sub(t["collection"], (long)(int.TryParse(Str(effects, "Effect_mount"), out int c) ? c : 0)) is { } x && Int(x, "klass") == Mounts.Kind ? c : 0;
            int pet = PetLook(effects) is > 0 and var look && Sub(Sub(t.GetValueOrDefault("pets"), "pet_show_sheet"), (long)look) is not null ? look : 0;
            int gear = tid >> 24 == 1 && Int(i, "usable") != 0 && GearBox.Match(Str(i, "tips_desc")) is { Success: true } box ? int.Parse(box.Groups[1].Value) : 0;
            if (gear > 0 && System.Text.RegularExpressions.Regex.Match(Str(i, "tips_desc"), @"\[([^\]]+)\]掉落的") is { Success: true } named)
                boxNames[tid] = named.Groups[1].Value;
            int clothes = int.TryParse(Str(effects, "Effect_exterior"), out int e) && wearable.Contains(e) ? e : 0;
            int title = TitleOf(t, i);
            int portrait = PortraitOf(t, i);
            var elixirs = ChargesOf(t, effects);
            var collected = CollectionOf(t, effects);
            if (money != 0 || heal != 0 || gives.Length > 0 || mount != 0 || pet != 0 || gear != 0 || clothes != 0 || title != 0 || portrait != 0 || elixirs.Length > 0 || collected.Id != 0)
                uses[tid] = new(Int(i, "consume_count"), money, heal, gives, mount, pet, gear, Exterior: clothes, Portrait: portrait, Title: title, Elixirs: elixirs.Length > 0 ? elixirs : null,
                    Collection: collected.Id, CollectionLevel: collected.Level, CollectionExperience: collected.Experience);
        }
        var rewards = new SortedDictionary<int, SortedSet<int>>();
        var common = new SortedSet<int>();
        foreach (var s in t["item_source"].Values.OfType<Table>())
        {
            int tid = Int(s, "ID");
            if (!items.ContainsKey(tid)) continue;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "quest_source"), @"quest:\{([\d,]+)\}"))
                foreach (int quest in Numbers(m.Groups[1].Value)) { if (!rewards.TryGetValue(quest, out var list)) rewards[quest] = list = []; list.Add(tid); }
        }
        // Our own rule for enemies the client lists nothing for: the ordinary healing potions (class 3, up to quality 3).
        foreach (var i in t["items"].Values.OfType<Table>())
            if (Int(i, "tid") is var potion && uses.GetValueOrDefault(potion) is { Heal: > 0 } && Int(i, "klass") == 3 && Int(i, "quality") <= 3) common.Add(potion);
        var listed = LootLines(t["item_source"], t["items"]);
        var drops = listed.GroupBy(l => l.Key.Map).ToDictionary(m => m.Key, m => m.ToDictionary(l => l.Key.Npc, l => l.Value));
        Program.Log($"{items.Count} items, {rewards.Count} quests with rewards, drops for {listed.Count} enemies, {common.Count} common items");
        // A named box draws only from matching book entries at its own equipment tier.
        var book = t["catalog_boss_list"].Values.OfType<Table>().ToArray();
        foreach (var (id, name) in boxNames)
        {
            var pool = new SortedSet<int>();
            foreach (var row in book.Where(r => Str(r, "name").Contains(name, StringComparison.Ordinal)
                || Ints(Sub(r, "npcID")).Any(n => Str(Sub(t["new_npcs"], (long)n), "prop_base_name") == $"L(\"{name}\")")))
                foreach (int source in Ints(Sub(row, "drop")))
                    if (listed.TryGetValue((Int(row, "sceneID"), source), out var lists))
                        foreach (int item in lists.Values.SelectMany(l => l))
                            if (item >> 24 is 5 or 6 or 7 && Int(Sub(t["items"], (long)item), "templ_lv") == uses[id].Gear) pool.Add(item);
            if (pool.Count > 0) uses[id] = uses[id] with { Pool = [.. pool] };
        }
        Program.Log($"Equipment boxes matched to sources: {uses.Values.Count(u => u.Pool is not null)}/{boxNames.Count}");
        var (finds, contents) = FieldFinds(t, items.Keys.ToHashSet());
        foreach (var (box, inside) in contents) uses[box] = new(1, 0, 0, [], Any: inside);
        foreach (var (box, inside) in GemBoxes(t, items.Keys.ToHashSet())) uses[box] = new(1, 0, 0, [], Any: inside);
        var most = t["items"].Values.OfType<Table>().Where(i => Int(i, "max_own") > 0 && Int(i, "tid") >> 24 is not (5 or 6 or 7)).ToDictionary(i => Int(i, "tid"), i => Int(i, "max_own"));
        var shared = pauses.Values.SelectMany(p => p.Together).Distinct().Order().ToDictionary(id => id, id => (int)Num(t["public_cd"], (long)id));
        Program.Log($"{pauses.Count} items that rest after their use, {shared.Count} cooldowns they share");
        return new { items, uses, rewards, drops, common, finds, most, pauses, shared };
    }

    /// <summary>
    /// What the client lists for all enemies of a map: "17*0:Level=37~73&NpcRank={1,2,3}" or without the level. And what is in the packages, which it says with the contents.
    /// Items that only start a quest are left out, nothing would happen with them here.
    /// </summary>
    static (Items.Find[] Finds, SortedDictionary<int, int[]> Contents) FieldFinds(Dictionary<string, Table> t, HashSet<int> known)
    {
        static int[] Numbers(string s) => [.. s.Split(',').Select(x => int.TryParse(x, out int n) ? n : 0).Where(n => n != 0)];
        static string Plain(string s) => s.StartsWith("L(\"") ? s[3..^2] : s;
        var found = new SortedDictionary<(int Map, int From, int To, string Ranks), SortedSet<int>>();
        var inside = new Dictionary<int, SortedSet<int>>();
        foreach (var s in t["item_source"].Values.OfType<Table>())
        {
            int tid = Int(s, "ID");
            if (!known.Contains(tid)) continue;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "itemdrop_source"), @"(\d+)_(\d+)"))
            {
                int box = int.Parse(m.Groups[1].Value) << 24 | int.Parse(m.Groups[2].Value);
                if (!inside.TryGetValue(box, out var list)) inside[box] = list = [];
                list.Add(tid);
            }
            if (Str(Sub(Sub(t["items"], (long)tid), "effects"), "Effect_quest") != "") continue;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(Str(s, "scene_source"), @"(\d+)\*0:(?:Level=(\d+)~(\d+)&)?NpcRank=\{([\d,]+)\}"))
            {
                int Bound(int group) => int.TryParse(m.Groups[group].Value, out int n) ? n : 0;
                var key = (int.Parse(m.Groups[1].Value), Bound(2), Bound(3), m.Groups[4].Value);
                if (!found.TryGetValue(key, out var list)) found[key] = list = [];
                list.Add(tid);
            }
        }
        var contents = new SortedDictionary<int, int[]>();
        foreach (int box in found.Values.SelectMany(l => l).Distinct()) if (inside.TryGetValue(box, out var list)) contents[box] = [.. list];
        // The boxes of the world bosses let the player choose. That window is not known, so chance decides.
        var byName = t["items"].Values.OfType<Table>().ToLookup(i => Plain(Str(i, "name")), i => Int(i, "tid"));
        foreach (int box in t["world_boss"].Values.OfType<Table>().SelectMany(GiftsIn).Select(g => g.Gift.Item).Distinct())
            if (System.Text.RegularExpressions.Regex.Match(Plain(Str(Sub(t["items"], (long)box), "tips_desc")), "从(.+)任选其一") is { Success: true } choice
                && choice.Groups[1].Value.Split('、').Select(n => byName[n].ToArray()).ToArray() is { Length: > 1 } named && named.All(n => n.Length == 1)) contents[box] = [.. named.Select(n => n[0])];
        Program.Log($"{found.Count} loot rules for the enemies of whole maps, {contents.Count} packages with contents");
        return ([.. found.Select(f => new Items.Find(f.Key.Map, f.Key.From, f.Key.To, Numbers(f.Key.Ranks), [.. f.Value]))], contents);
    }

    /// <summary>
    /// The boxes with one gem of a list, which their text names: "choose one of" or "one of by chance". The window for the choice is not known, so chance always decides.
    /// Boxes with gems that this version does not have are left out.
    /// </summary>
    static SortedDictionary<int, int[]> GemBoxes(Dictionary<string, Table> t, HashSet<int> known)
    {
        static string Plain(string s) => s.StartsWith("L(\"") ? s[3..^2] : s;
        // Two gems of the third level share a name and an effect. The recipes use the one with the higher number.
        var gems = t["items"].Values.OfType<Table>().Where(i => Int(i, "gem_id") > 0 && Int(i, "gem_lv") > 0 && known.Contains(Int(i, "tid")))
            .GroupBy(i => Plain(Str(i, "name"))).ToDictionary(g => g.Key, g => g.Max(i => Int(i, "tid")));
        var boxes = new SortedDictionary<int, int[]>();
        foreach (var i in t["items"].Values.OfType<Table>())
            if (known.Contains(Int(i, "tid")) && System.Text.RegularExpressions.Regex.Match(Plain(Str(i, "tips_desc")), "从(.+?)(?:任选其一|中获得一颗|随机获得其一)") is { Success: true } text
                && text.Groups[1].Value.Split('、') is { Length: > 1 } names && names.All(gems.ContainsKey)) boxes[Int(i, "tid")] = [.. names.Select(n => gems[n])];
        Program.Log($"{boxes.Count} boxes with gems");
        return boxes;
    }

    // Merchants by the word in their title, the shops of all their levels, and one from the city of Jiangdu for maps without an own one
    static readonly (string[] Titles, int[] Shops, int Anyone)[] Trades =
        [(["武器商", "武器师"], [1, 53, 52], 5534), (["防具商"], [2, 55, 54], 5527), (["食材商", "食品商"], [57, 349, 531], 5535 /* 349 sells recipes, 531 goods for quests */), (["杂货商", "道具商"], [3, 4], 5536), (["仓库"], [CloudriseReborn.Shops.Bank], 5531), (["信使"], [CloudriseReborn.Shops.Post], 5532),
            (["龙星商会"], [CloudriseReborn.Shops.Auction], 5523), (["盟会管理员", "盟会管事"], [CloudriseReborn.Shops.Guild], 5522), ([], [CloudriseReborn.Shops.GuildBank], 7753),
            (["炼铸师", "铸造师"], [CloudriseReborn.Shops.Smith], 2044)];

    /// <summary>
    /// The goods of the common shops and of those in <see cref="CoinShops"/>. The client lists with every item where to buy it. The other
    /// shops for reputation, events and arenas are left out.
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
        var shops = Trades.Where(k => k.Shops[0] > 0).ToDictionary(k => k.Shops[0], k => new Shops.Shop(Str(Sub(t["shops"], (long)k.Shops[0]), "name"), Int(Sub(t["shops"], (long)k.Shops[0]), "type"),
            [.. k.Shops.SelectMany(s => goods.GetValueOrDefault(s, [])).Distinct().OrderBy(g => g.Level).ThenBy(g => g.Tid).Select(g => g.Tid)], Num(Sub(t["shops"], (long)k.Shops[0]), "repair_coef")));
        // The food merchants also sell the scrolls of the reputation shops, see Crafting.ReputationRecipes in the settings.
        if (shops.TryGetValue(57, out var food))
            shops[57] = food with { Goods = [.. food.Goods.Concat(ReputationScrolls(t)).Distinct()] };
        foreach (var coin in CoinPlaces(t))
        {
            var row = Sub(t["shops"], (long)coin.Shop);
            shops[coin.Shop] = new(Str(row, "name"), Int(row, "type"), [.. goods.GetValueOrDefault(coin.Shop, []).Select(g => g.Tid).Concat(CoinShops[coin.Shop].More).Distinct().Where(i => IsOfUse(t, i)).Order()], Num(row, "repair_coef"), coin.Currency, FactionOf(t, coin.Shop));
            Program.Log($"Shop {coin.Shop}: {shops[coin.Shop].Goods.Length} goods for {coin.Currency}");
        }
        foreach (var one in Sellers(t))
        {
            var row = Sub(t["shops"], (long)one.Shop);
            // For the classes that came later the client lists no goods. They get what all other classes have in common.
            var own = goods.GetValueOrDefault(one.Shop, []).Select(g => g.Tid).ToArray();
            if (own.Length == 0) own = [.. ClassShops.Select(s => goods.GetValueOrDefault(s, []).Select(g => g.Tid)).Aggregate((a, b) => a.Intersect(b))];
            shops[one.Shop] = new(Str(row, "name"), Int(row, "type"), [.. own.Where(i => IsOfUse(t, i)).Order()], Num(row, "repair_coef"), one.Currency, one.Currency == 0 ? FactionOf(t, one.Shop) : 0);
            Program.Log($"Shop {one.Shop}: {shops[one.Shop].Goods.Length} goods, faction {shops[one.Shop].Faction}, by {one.Npc} on map {one.Map}");
        }
        var academy = Sub(t["shops"], (long)Treasures.Shop);
        shops[Treasures.Shop] = new(Str(academy, "name"), Int(academy, "type"), Treasures.Goods, 0, Treasures.Coin, Treasures.Faction);
        foreach (int id in ArenaShops.All)
        {
            var row = Sub(t["shops"], (long)id);
            shops[id] = new(Str(row, "name"), Int(row, "type"), [.. goods.GetValueOrDefault(id, []).Select(g => g.Tid).Where(i => IsOfUse(t, i) || i >> 24 is 5 or 6 or 7 || i >> 24 == 4 && Int(Sub(t["items"], (long)i), "klass") == 6)], Num(row, "repair_coef"),
                id == ArenaShops.ForMoney ? 0 : CloudriseReborn.Shops.Writ);
            Program.Log($"Shop {id}: {shops[id].Goods.Length} goods against players");
        }
        // The smith sells nothing, here is only what the map calls that kind of service
        long smith = (t.GetValueOrDefault("npc_function") ?? []).Where(f => f.Key is long && f.Value is Table row && new[] { "炼铸", "强化", "铸造" }.Any(Str(row, "name").Contains)).Select(f => (long)f.Key).Order().FirstOrDefault(1);
        shops[CloudriseReborn.Shops.Smith] = new("", (int)smith, [], 0);
        return shops;
    }

    static int? TradeOf(Table? npc) => npc is not null && Plain(Str(npc, "npc_title")) is { Length: > 0 } title && Trades.FirstOrDefault(k => k.Titles.Any(title.StartsWith)) is { Shops: not null } trade ? trade.Shops[0] : null;
    /// <summary>
    /// The shops for Dew coins and the currencies of the world bosses. Currency: for the one whose text in the client names none, the text of the
    /// item does. More: goods public guides and the texts of the client name, for shops whose goods are missing in the client.
    /// </summary>
    static readonly Dictionary<int, (int Currency, int[] More)> CoinShops = new()
    {
        [51] = (0, []), [37] = (0, []), [11] = (CloudriseReborn.Shops.Token, []),
        [506] = (0, [134217898, 16783903, 16843245, 16843288, 16843289, 16843291, 67109131, 67109132]), // bag, mount, recipes, stones
        [540] = (0, [16783912]), // a mount
        [Fishing.Shop] = (Fishing.Coin, [])
    };

    /// <summary>The shops of six classes. Those of the later ones are 504 and 505. 539 is on a map nobody can travel to yet.</summary>
    static readonly int[] ClassShops = [21, 22, 23, 24, 25, 26];
    /// <summary>The shops of cities and factions, of the classes, and 60 for the days one has been there.</summary>
    static readonly int[] FactionShops = [61, 33, 42, 43, 48, 35, 38, 47, .. ClassShops, 504, 505];
    const int AttendanceShop = 60;
    /// <summary>Of the trader for equipment against players the guide of the client only names this older shop, of whose goods this server knows none, not those of version 2.1.</summary>
    const int ArenaGuide = 17;

    static int FactionOf(Dictionary<string, Table> t, int shop) => t["reputation"].Values.OfType<Table>().Where(r => Sub(r, "shop_id")?.ContainsValue((long)shop) == true).Select(r => Int(r, "ID")).FirstOrDefault();

    /// <summary>Who runs these shops, and on which map. Whoever has no place in the guide is left out.</summary>
    static (int Shop, int Npc, int Map, int Currency)[] Sellers(Dictionary<string, Table> t)
    {
        var guide = t["helper_guide"].Values.OfType<Table>().Where(g => Int(g, "shop_id") > 0).ToLookup(g => Int(g, "shop_id"), g => int.TryParse(Unwrapped(Str(g, "shop_npc")), out int npc) ? npc : 0);
        var places = GuidePlaces(t);
        return [.. FactionShops.Append(AttendanceShop).Append(ArenaGuide).SelectMany(shop => places.Keys.Where(p => p.Tid == guide[shop].FirstOrDefault()).Take(1)
            .Select(p => (shop == ArenaGuide ? ArenaShops.ForWrits : shop, p.Tid, p.Map, shop == AttendanceShop ? CloudriseReborn.Shops.Attendance : shop == ArenaGuide ? CloudriseReborn.Shops.Writ : 0)))];
    }

    /// <summary>Their merchants, as the guide in the client knows them: who, where, for which currency.</summary>
    static (int Shop, int Npc, int Map, float[] Place, int Currency)[] CoinPlaces(Dictionary<string, Table> t)
    {
        var guide = t["helper_guide"].Values.OfType<Table>().ToArray();
        var found = new List<(int Shop, int Npc, int Map, float[] Place, int Currency)>();
        foreach (var (shop, (currency, _)) in CoinShops)
        {
            if (guide.FirstOrDefault(g => Int(g, "shop_id") == shop) is not { } entry || !int.TryParse(Str(entry, "shop_npc"), out int npc)
                || guide.FirstOrDefault(g => Int(g, "npc_id") == npc) is not { } person || !int.TryParse(Unwrapped(Str(person, "npc_scene")).Split('#')[0], out int map)
                || Unwrapped(Str(person, "npc_location")).Split('#')[0].Split(';').Select(n => float.TryParse(n, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : float.NaN).ToArray() is not [var x, var y, var z] || float.IsNaN(x + y + z)
                || (System.Text.RegularExpressions.Regex.Match(Str(entry, "shop_des"), @"tid=\\?""(\d+)") is { Success: true } named ? int.Parse(named.Groups[1].Value) : currency) is not (> 0 and var coin))
            {
                Program.Log($"Shop {shop}: the client does not say who runs it where");
                continue;
            }
            found.Add((shop, npc, map, [x, y, z, 0], coin));
        }
        // It does not say where they look. Guess: at each other, across the hall.
        foreach (var hall in found.GroupBy(f => f.Map))
            foreach (var f in hall)
                f.Place[3] = (float)((Math.Atan2(hall.Average(o => o.Place[1]) - f.Place[1], hall.Average(o => o.Place[0]) - f.Place[0]) * 180 / Math.PI + 360) % 360);
        return [.. found];
    }

    /// <summary>The number of the portrait or title an item gives, 0 if it gives none the client knows.</summary>
    /// <summary>Where the guide of the client says that somebody stands: about 160 people, most of them merchants. The last number, where they look, is not in there.</summary>
    static Dictionary<(int Map, int Tid), float[]> GuidePlaces(Dictionary<string, Table> t)
    {
        var places = new Dictionary<(int Map, int Tid), float[]>();
        foreach (var person in t["helper_guide"].Values.OfType<Table>().Where(g => Int(g, "npc_id") > 0))
            // Somebody with two places has them one after the other: "14#33"
            foreach (var (map, at) in Unwrapped(Str(person, "npc_scene")).Split('#').Zip(Unwrapped(Str(person, "npc_location")).Split('#')))
                if (int.TryParse(map, out int scene) && t["scene"].ContainsKey((long)scene)
                    && at.Split(';').Select(n => float.TryParse(n, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : float.NaN).ToArray() is [var x, var y, var z] && !float.IsNaN(x + y + z))
                    places.TryAdd((scene, Int(person, "npc_id")), [x, y, z, 0]);
        return places;
    }

    /// <summary>Whether this server knows what the item does. Name cards, music and effects of a week are missing.</summary>
    static bool IsOfUse(Dictionary<string, Table> t, int tid)
    {
        if (Sub(t["items"], (long)tid) is not { } item) return false;
        var effects = Sub(item, "effects");
        return IsScroll(t["items"], t["recipe"], tid) || Sub(item, "enchant") is not null || Int(item, "capacity") > 0
            || Int(item, "klass") == 6 && tid >> 24 == 4 || Fishing.IsBait(tid) || Fishing.IsRod(tid)
            || PetLook(effects) != 0 || tid == SignIn.Bell || TitleOf(t, item) != 0 || PortraitOf(t, item) != 0 || CollectionOf(t, effects).Id != 0
            || int.TryParse(Str(effects, "Effect_home_recipe"), out int plan) && Sub(t["home_recipe_learn_templates"], (long)plan) is { } lesson && Int(lesson, "learn_type") != 1
            || int.TryParse(Str(effects, "Effect_mount"), out int mount) && Int(Sub(t["collection"], (long)mount), "klass") == Mounts.Kind
            || ChargesOf(t, effects).Length > 0
            || int.TryParse(Str(effects, "Effect_exterior"), out int clothes) && t["exteriors"].Values.OfType<Table>().Any(x => Int(x, "tid") == clothes && IsClothing(x));
    }

    /// <summary>Where the guild manager stands, if the guide of the client tells it. At the owner's wish those without a known place join him.</summary>
    static float[]? GuildPlace(Dictionary<string, Table> t, int map)
    {
        var titles = Trades.Single(k => k.Shops[0] == CloudriseReborn.Shops.Guild).Titles;
        return GuidePlaces(t).Where(p => p.Key.Map == map && Sub(t["npcs"], (long)p.Key.Tid) is { } n && titles.Any(w => Unwrapped(Str(n, "npc_title")).StartsWith(w))).Select(p => p.Value).FirstOrDefault();
    }

    /// <summary>
    /// One merchant of each kind where the guide of the client says, otherwise next to the guild manager if his place is known, or around the travel point. Taken are those the client files under a place of the same name.
    /// </summary>
    static List<(int Tid, int Shop, float[] Place)> PlaceMerchants(Dictionary<string, Table> t, int map, string mapName, float[] station, Ground? ground)
    {
        var npcs = t["npcs"];
        const double Room = 260;
        var guild = GuildPlace(t, map);
        if (guild is not null) station = guild;
        static double Away(float x, float y, float[] from) => Math.Sqrt(Math.Pow(x - from[0], 2) + Math.Pow(y - from[1], 2));
        static string Plain(string s) => s.StartsWith("L(\"") ? s[3..^2] : s;
        string name = Plain(mapName);
        var here = npcs.Values.OfType<Table>().Where(n => name.Length >= 3 && Str(n, "category").Split('\\').Skip(1).FirstOrDefault()?.StartsWith(name[..3]) == true).OrderBy(n => Int(n, "ID")).ToArray();
        var result = new List<(int Tid, int Shop, float[] Place)>();
        var known = GuidePlaces(t);
        var taken = CoinPlaces(t).Where(c => c.Map == map).Select(c => c.Place).Concat(known.Where(k => k.Key.Map == map).Select(k => k.Value)).ToList();
        foreach (var (i, trade) in Trades.Index())
        {
            int tid = here.FirstOrDefault(n => trade.Titles.Any(w => Plain(Str(n, "npc_title")).StartsWith(w))) is { } own ? Int(own, "ID") : trade.Anyone;
            if (known.TryGetValue((map, tid), out var original)) { result.Add((tid, trade.Shops[0], original)); continue; }
            float[]? spot = null;
            for (int turn = 0; guild is not null && turn < 24 && spot is null; turn++) // close by and on the same floor
                if (ground?.Near(guild, turn < 12 ? 300 : 450, (guild[3] + 90 + 30 * turn) * Math.PI / 180) is { } p && Math.Abs(p[2] - guild[2]) < 50 && taken.All(o => Away(p[0], p[1], o) >= Room)) spot = p;
            for (int turn = 0; turn < 12 && spot is null; turn++)
                if (ground?.Near(station, 500, (45 + 72 * i + 30 * turn) * Math.PI / 180) is { } p && taken.All(o => Math.Pow(o[0] - p[0], 2) + Math.Pow(o[1] - p[1], 2) > 150 * 150)) spot = p;
            double side = (45 + 72 * i + (i > 4 ? 36 : 0)) * Math.PI / 180;
            spot ??= [station[0] + 350 * (float)Math.Cos(side), station[1] + 350 * (float)Math.Sin(side), station[2]];
            taken.Add(spot);
            result.Add((tid, trade.Shops[0], [spot[0], spot[1], spot[2], (float)((Math.Atan2(station[1] - spot[1], station[0] - spot[0]) * 180 / Math.PI + 360) % 360)]));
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
                kinds[tid] = new(Int(i, "klass"), Int(i, "quality"), i.GetValueOrDefault("is_pvp") is true, Int(i, "templ_lv"), Int(i, "vocation_restriction"), Keys(Sub(i, "key_basic")), Keys(Sub(i, "key_hyper")), Int(i, "recommend_mastery"));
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
    static object CombatContent(Source from)
    {
        var t = from.Tables;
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
        // The levels of all of them. The first is there from the start.
        var upgrades = (Active: new SortedDictionary<int, Combat.Upgrade>(), Passive: new SortedDictionary<int, Combat.Upgrade>());
        int without = 0;
        Combat.Skill? Known(int id) => Sub(t["skill"], (long)id) is null ? null : SkillOf(id, false, true);
        void Steps(Combat.Skill of)
        {
            var into = of.Passive ? upgrades.Passive : upgrades.Active;
            if (into.ContainsKey(of.Id) || Sub(t["skill_upgrade"], long.Parse($"{(of.Passive ? 2 : 1)}{of.Id}")) is not { } rows) return;
            int mastery = of.Passive ? Int(Sub(t["passive_skill"], (long)of.Id), "mastery") : of.Mastery;
            var steps = new List<Combat.Step>();
            for (long n = 1; Sub(rows, n) is { } row; n++)
            {
                // A level of a transformed skill is bought with points of its own, that is not built.
                if (n > 1 && Int(row, "TransformSkillPoint") > 0) break;
                bool named = row.ContainsKey("NeedPlayerLv");
                if (!named) without++;
                var before = Sub(row, "PreCondition");
                bool passive(int id) => id > 0 && Sub(t["passive_skill"], (long)id) is not null;
                steps.Add(new(named ? Int(row, "NeedPlayerLv") : n == 1 ? 0 : int.MaxValue, Int(row, "UnlockQuestID"), Int(before, "Type") is 1 or 2 ? [Int(before, "Type"), Int(before, "ID"), Int(before, "Level")] : null,
                    passive(Int(row, "UnlockPassiveID")) && row.GetValueOrDefault("PassiveAutoUnlock") is not false ? Int(row, "UnlockPassiveID") : 0, mastery != 0 ? mastery : Int(row, "UnlockPassiveMastery"),
                    [.. Ints(Sub(row, "AdditionPassiveID")).Where(passive)], [.. Ints(Sub(row, "UnlockSkillID")).Where(id => id > 0).Distinct().Select(Known).OfType<Combat.Skill>()]));
            }
            if (steps.Count == 0) return;
            into[of.Id] = new(mastery, [.. steps]);
            foreach (var add in steps.SelectMany(s => s.Adds)) Steps(add);
        }
        foreach (var s in skills.Values.SelectMany(s => s).Concat(choices.Values.SelectMany(c => c).SelectMany(c => c.Options).Select(o => o.Skill))) Steps(s);
        var levels = upgrades.Active.Values.Concat(upgrades.Passive.Values).SelectMany(u => u.Steps).ToArray();
        Program.Log($"Levels of skills: {levels.Length} for {upgrades.Active.Count} skills and {upgrades.Passive.Count} passives, {levels.Count(s => s.Quest != 0)} with a quest, {without} without a level");
        var later = levels.SelectMany(s => s.Adds).DistinctBy(s => s.Id).ToArray();
        // The glyphs of the skill book. The key of a class in "vocation" is there if it may use the page.
        var glyphs = t["remnant_page"].Values.OfType<Table>().Where(r => Int(r, "ID") > 0).Select(r => new Combat.Glyph(Int(r, "ID"), Int(r, "mastery"), Int(r, "cost"),
            [.. (Sub(r, "vocation") ?? []).Where(v => v.Value is not (null or false)).Select(v => v.Key).OfType<long>().Select(v => (int)v)], Int(r, "passive_skill_id"))).OrderBy(g => g.Id).ToArray();
        // What passives change, a glyph works through its passive. Where the value is a text it belongs to something the server does not calculate with.
        static Combat.Mod[] Modded(Table p) => [.. Enumerable.Range(1, 6).Where(i => Str(p, "imp_type" + i) is "skill" or "ie" && Str(p, "imp_val_str" + i) == "" && Str(p, "imp_func" + i) is "abs" or "per" or "overwrite")
            .Select(i => new Combat.Mod(Str(p, "imp_type" + i) == "ie", Int(p, "imp_id" + i), Str(p, "imp_prop" + i), Str(p, "imp_func" + i), Num(p, "imp_val" + i)))];
        var passives = new SortedDictionary<int, Combat.Passive>();
        foreach (int id in skills.Values.SelectMany(s => s).Concat(choices.Values.SelectMany(c => c).SelectMany(c => c.Options).Select(o => o.Skill)).Where(s => s.Passive).Select(s => s.Id).Concat(glyphs.Select(g => g.Passive)).Concat(Groundwork.All).Concat(SuiteContent(t).Passives.Values).Concat(levels.SelectMany(s => s.More.Append(s.Passive))).Distinct())
            if (Sub(t["passive_skill"], (long)id) is { } p) passives[id] = new(Changed(p, "duration_effects_type", "duration_effects_params", 4), Modded(p));
        var monsters = new SortedDictionary<int, Table>();
        foreach (var target in t["quest_target"].Values.OfType<Table>())
            for (int i = 1; i <= 3; i++)
                foreach (int tid in Ints(Sub(target, "TargetMonsterIDs" + i)))
                    if (tid != 0 && Sub(t["new_npcs"], (long)tid) is { } all) monsters[tid] = all;
        // Everybody hostile with a name and a body: bosses call helpers no quest asks for
        foreach (var n in t["new_npcs"].Values.OfType<Table>())
            if (Int(n, "prop_npc_org") == Hostile && Str(n, "prop_base_name") != "" && Str(n, "prop_base_model_id") != "" && Int(n, "ID") is > 0 and var foe) monsters.TryAdd(foe, n);
        foreach (int figure in Figures) if (Sub(t["new_npcs"], (long)figure) is { } stone) monsters.TryAdd(figure, stone);
        var sizes = t["new_npcs"].Values.OfType<Table>().Select(n => (Id: Int(n, "ID"), Boss: Str(n, "prop_npc_intensity") == "BOSS", Scale: ScaleOf(n))).Where(n => n.Scale is not null).ToArray();
        Program.Log($"{sizes.Length} NPCs are larger or smaller than their model, {sizes.Count(n => n.Boss)} of them bosses: {string.Join(", ", sizes.Where(n => n.Boss).Take(12).Select(n => FormattableString.Invariant($"{n.Id} {n.Scale![0]}-{n.Scale[1]}")))}");
        Program.Log($"{skills.Values.Sum(s => s.Length)} skills, {choices.Values.Sum(c => c.Length)} skill choices, {glyphs.Length} glyphs and {monsters.Count} enemies");
        // The bosses and the other enemies of the dungeons are not asked for by quests.
        var carriers = t["quest_target"].Values.OfType<Table>().SelectMany(q => Enumerable.Range(1, 3).SelectMany(i => Ints(Sub(q, "TargetInterNpcIDs" + i)))).Where(n => n != 0); // those who have something a quest wants
        var attacks = AttackContent(from, monsters.Keys.Concat(carriers).Concat(t["catalog_boss_list"].Values.OfType<Table>().SelectMany(b => Ints(Sub(b, "npcID"))).Where(n => n != 0)).Concat(t["world_boss"].Values.OfType<Table>().Select(b => Int(b, "dwNpcTID"))).Concat(Bounties(t).Select(b => b.Tid)).Concat(OrdinaryContent(from).Values.SelectMany(o => o)));
        // What a new character wears, by equipment slot. There are three sets, the first one is taken.
        var equips = new SortedDictionary<int, Dictionary<string, object?>>();
        foreach (var (voc, sets) in Sub(t["vocation_initequip_templ"], "CteateEquips") ?? [])
            if (int.TryParse(voc.ToString(), out int v) && Sub(sets as Table, 1L) is { } set) equips[v] = set.ToDictionary(e => e.Key.ToString()!, e => e.Value);
        var weapons = equips.Keys.ToDictionary(v => v, v => Int(Sub(t["vocation_templ"], (long)v), "WeaponEnum"));
        // What the skills hit. A skill in the book stands for its whole group, the later steps of a combo are not in it.
        var known = skills.Values.SelectMany(s => s).Concat(choices.Values.SelectMany(c => c).SelectMany(c => c.Options).SelectMany(o => o.Adds.Prepend(o.Skill))).Concat(later).Where(s => !s.Passive).ToArray();
        var ids = known.Select(s => s.Id).ToHashSet();
        var groups = known.Select(s => s.Group).Where(g => g != 0).ToHashSet();
        // One of several skills stands in the same place, which one the choices decide (see Combat.Variants). The book names only one of them.
        var places = new SortedDictionary<int, int[]>();
        foreach (var (key, v) in t.GetValueOrDefault("skill_group_set") ?? [])
            if (int.TryParse(key.ToString(), out int set) && Ints(Sub(v as Table, "groups")) is { Length: > 1 } all && all.Any(groups.Contains)) places[set] = all;
        foreach (var all in places.Values) groups.UnionWith(all.Where(g => g != 0));
        Program.Log($"{places.Count} places for one of several skills");
        // Also what the files of the boss fights name. Some of it stands neither in the tables of the enemies nor in the dungeon book.
        var enemies = attacks.Values.Concat(from.Partings.Values).SelectMany(a => a).Select(a => a.Skill).Concat(Choreography.Named().Where(n => n.Kind == "skill").Select(n => n.Id)).ToHashSet();
        // For the files in data/bosses: every skill of an enemy, also those the dungeon book does not name
        var booked = Booked(t);
        Program.Log($"{booked.Count} skills outside the usual range are in the dungeon book");
        var times = new SortedDictionary<int, int[]>();
        foreach (var s in t["skill"].Values.OfType<Table>()) if (Choreographed(Int(s, "ID")) || booked.Contains(Int(s, "ID")) || enemies.Contains(Int(s, "ID"))) times[Int(s, "ID")] = [Math.Max(0, Int(s, "sing_time")), Math.Max(0, Int(s, "launch_time"))];
        int[] paced = Optional("How long skills are prepared at other difficulties", [], () => PacedContent(t["skill"], id => Choreographed(id) || enemies.Contains(id) || booked.Contains(id)));
        Program.Log($"{paced.Length} skills of enemies take longer or shorter at other difficulties");
        var minds = Optional("The behaviour of the enemies", [], () => MindContent(t.GetValueOrDefault("ai_data"), attacks.Keys.Concat(monsters.Keys)));
        var hits = new SortedDictionary<int, Combat.SkillHits>();
        var cooldowns = new SortedDictionary<int, int>();
        var sharedBy = new SortedDictionary<int, List<int>>();
        var charges = new SortedDictionary<int, Combat.Charge>();
        var costs = new SortedDictionary<int, Combat.Cost[]>();
        var hearts = new SortedDictionary<int, Combat.HeartCost>();
        var gains = new SortedDictionary<int, Combat.Gain[]>();
        var gives = new SortedDictionary<int, Combat.Give[]>();
        var buffs = new SortedDictionary<int, Combat.Buff>();
        // In the parameters numbers are sometimes written as text.
        static int Whole(Table? p, long n) => p?.GetValueOrDefault(n) switch { string s => int.TryParse(s, out int i) ? i : 0, _ => (int)Num(p, n) };
        // Condition 6: only those who do not have the buff yet. 2: only those who have it, written as a negative number. The others are not evaluated.
        // How much a hit breaks of a golden shell, see Fight.Shell.cs.
        static Combat.Jolt? JoltOf(Table e) => Int(e, "heavy_hit") is > 0 and var ms ? new(ms, Combat.Jolt.From(Num(e, "hit_angle"))) : null;
        static double? DentOf(Table e) => Num(e, "extra_endure_compute_time") * 0.1 + Num(e, "endure_cost") * 10 is > 0 and var dent ? Math.Round(dent, 1) : null;
        static int Unless(Table e) => Whole(Sub(e, "condition_params1"), 1) * Int(e, "condition_type1") switch { 6 => 1, 2 => -1, _ => 0 };
        // What an effect adds: 2 gives a buff, 13 holds somebody
        Combat.Given[] Added(Table e)
        {
            var given = new List<Combat.Given>();
            for (int i = 1; i <= 4; i++)
                if (Int(e, "addition_result" + i) == 2 && Sub(e, "addition_params" + i) is { } add && Whole(add, 1) is var tid && Keep(tid)) given.Add(new(tid, Whole(add, 2), Whole(add, 3)));
                // 13 gives one with its time first. Of these only the taunt is known well enough to go without the programs of the skills.
                else if (Int(e, "addition_result" + i) == 13 && Sub(e, "addition_params" + i) is { } held && Whole(held, 1) == Combat.Taunt && Keep(Combat.Taunt)) given.Add(new(Combat.Taunt, 1, Whole(held, 2)));
            return [.. given];
        }
        bool Keep(int tid)
        {
            if (Sub(t["buff"], (long)tid) is not { } b) return false;
            if (buffs.ContainsKey(tid)) return true;
            buffs[tid] = Kept(b, Int(b, "sync_type") != 0); // first, the effects of a buff may give the same one
            if (Beats(b) is { Length: > 0 } beats) buffs[tid] = buffs[tid] with { Beats = beats };
            return true;
        }
        // Effects that come again and again while the buff lasts, on the one who has it. An effect without a value gets it from a script of the original server.
        Combat.Beat[] Beats(Table b)
        {
            var beats = new List<Combat.Beat>();
            foreach (var (n, v) in Sub(b, "duration_effect") ?? [])
            {
                if (v is not long id || Sub(t["instant_effect"], id) is not { } e || Int(e, "range_type") > 1) continue;
                bool worth = Num(e, "basic_value") > 0 || Num(e, "ratio1") > 0 && Int(e, "property1") != 0;
                int resource = Int(e, "effect_type") switch { >= 1 and <= 4 when worth && Int(e, "IFF") == 1 => 0, 5 or 9 when worth && Int(e, "resource") is 1 or 4 or 5 or 6 or 8 => Int(e, "resource"), _ => -1 };
                var added = Added(e);
                if (resource >= 0 || added.Length > 0)
                    beats.Add(new((int)id, (int)Num(Sub(b, "duration_effect_first"), n), (int)Num(Sub(b, "duration_effect_interval"), n), resource, Num(e, "basic_value"), Int(e, "property1"), Num(e, "ratio1"), Int(e, "effect_type") == 4, added));
            }
            return [.. beats];
        }
        // Effect 11 changes a property, by its name. Others stand for one, see Buffs.EffectOf.
        static Combat.Change[] Changed(Table b, string type, string values, int most) => [.. Enumerable.Range(1, most).Where(k => Int(b, type + k) == 11).Select(k => Sub(b, values + k)).OfType<Table>()
            .Where(p => p.GetValueOrDefault(1L) is string).Select(p => new Combat.Change((string)p[1L]!, Num(p, 2L), [.. (Sub(p, 3L) ?? []).OrderBy(x => x.Key is long at ? at : 0).Select(x => Num(Sub(p, 3L), x.Key))])),
            .. Enumerable.Range(1, most).Select(k => (Kind: Buffs.EffectOf(Int(b, type + k)), Level: Num(Sub(b, values + k), 1L))).Where(k => k.Kind is not null)
                .Select(k => new Combat.Change(k.Kind!.Value.Prop, k.Level > 0 && k.Kind.Value.Prop != Buffs.Guard ? k.Level : k.Kind.Value.Usual, []))];
        static Combat.Buff Kept(Table b, bool shown) => new(Int(b, "duration"), Int(b, "max_stack"), Int(b, "crowd_controls"), shown,
            Changed(b, "duration_effects_type", "duration_effects_params", 8), b.GetValueOrDefault("run_script_on_client") is true, null, Int(b, "stack_type"), Int(b, "is_resetable") == 0,
            Sub(b, "mutex_group")?.GetValueOrDefault(1L) is string { Length: > 0 } only ? only : null, (int)Num(Sub(b, "mutex_group"), 2L), Sub(b, "mutex_group")?.GetValueOrDefault(3L) is false,
            Sub(b, "buff_restrict_list_black") is { Count: > 0 } never ? [.. never.Keys.OfType<long>().Select(n => (int)n)] : null, Math.Max(1, Int(b, "crowd_control_level")), Int(b, "die_clean") != 1, b.GetValueOrDefault("time_type") is long away ? (int)away : 2);
        // The scripts of the dungeon skills give and look for buffs no table connects with them.
        foreach (var b in t["buff"].Keys.OfType<long>().Where(b => Choreographed((int)b)).ToArray()) Keep((int)b);
        foreach (int b in ScriptedBuffs) Keep(b);
        // The blessings of the calendar, the original server gave them on its own.
        foreach (int b in SignIn.Blessings) Keep(b);
        // Sprinting: a script gives this buff, no skill table does. The client has to know it for the slow fall.
        if (Sub(t["buff"], (long)Combat.SprintBuff) is { } sprint) buffs[Combat.SprintBuff] = Kept(sprint, true);
        if (Sub(t["buff"], (long)Combat.LandingBuff) is { } landing) buffs[Combat.LandingBuff] = Kept(landing, true);
        if (Sub(t["buff"], (long)Combat.GlideBuff) is { } glide) buffs[Combat.GlideBuff] = Kept(glide, true);
        foreach (var s in t["skill"].Values.OfType<Table>())
        {
            int id = Int(s, "ID");
            if (!ids.Contains(id) && !groups.Contains(Int(s, "group")) && !enemies.Contains(id) && !Choreographed(id) && !booked.Contains(id)) continue;
            // Skills with charges come back by the rule of their group. Below 0 only other skills give the charges back.
            if (Int(s, "charge_cost") > 0 && Sub(t["skill_combo"], (long)Int(s, "group")) is { } combo && Int(combo, "max_layer_num") > 0 && Int(combo, "layer_charge_time") != 0)
                charges[id] = new(Int(s, "group"), Int(combo, "max_layer_num"), Int(combo, "layer_charge_time"), Int(s, "charge_cost"));
            if (Int(s, "cd") > 0) cooldowns[id] = Int(s, "cd"); // also with charges: both have to be there
            // The boost of a mount shares one as well.
            if (ids.Contains(id) || groups.Contains(Int(s, "group")) || Mounts.IsRidersSkill(id)) foreach (int with in Numbers(s.GetValueOrDefault("pub_cd_id")).Select(n => (int)n).Distinct()) (sharedBy.TryGetValue(with, out var by) ? by : sharedBy[with] = []).Add(id);
            var whens = Sub(s, "ie_time");
            // When an effect comes. The times count from the launch, and before that comes the swing (sing_time). An effect can take a moment more (fly_speed below 0).
            // Without a time a program starts it, as far as measured at the launch. The announcing of enemies is counted in Combat.Attack, and a held skill is launched by the player.
            bool plain = enemies.Contains(id) || Choreographed(id) || Int(s, "charging_time") != 0;
            int swing = plain ? 0 : Math.Max(0, Int(s, "sing_time"));
            int When(object n, Table effect)
            {
                bool known = whens?.GetValueOrDefault(n) is not null && Num(whens, n) >= 0;
                if (plain || !known && swing == 0) return Num(whens, n) is var at and > 0 ? (int)at : 200;
                return swing + (known ? (int)Num(whens, n) : 0) + (int)Math.Clamp(-Num(effect, "fly_speed"), 0, 2000);
            }
            foreach (var (slot, kind) in Sub(s, "cost_property") ?? [])
                if (kind is "LB_POINT" or "LB_DPS_POINT" && Num(Sub(s, "cost_point_type"), slot) == 1 && Num(Sub(s, "cost_point_value"), slot) is > 0 and var price)
                    hearts[id] = new(kind is "LB_DPS_POINT", (int)Math.Ceiling(price));
            var cost = (Sub(s, "cost_property") ?? []).Where(c => Resources.Named(c.Value as string) != 0)
                .Select(c => new Combat.Cost(Resources.Named(c.Value as string), (int)Num(Sub(s, "cost_point_type"), c.Key), Num(Sub(s, "cost_point_value"), c.Key))).Where(c => c.Value > 0).ToArray();
            if (cost.Length > 0) costs[id] = cost;
            // What helps: healing (5) and getting qi or points (9). Resource 1 is health, 4 qi, 5, 6 and 8 the kinds of points, 12 a shield.
            var gain = new List<Combat.Gain>();
            foreach (var (n, v) in Sub(s, "ie_id") ?? [])
                if (v is long good && Sub(t["instant_effect"], good) is { } h && Int(h, "effect_type") is 5 or 9 && Int(h, "IFF") == 2 && (Int(h, "resource") is 1 or 4 or 5 or 6 or 8 || Int(h, "resource") == 12 && Keep(Int(h, "shield_buff_tid"))))
                    gain.Add(new((int)good, When(n, h), Int(h, "resource"), Int(h, "target_relation") == 5, Int(h, "range_type"), Num(h, "range_param1"),
                        Num(h, "basic_value"), Int(h, "property1"), Num(h, "ratio1"), Int(h, "max_effected"), Int(h, "resource") == 12 ? Int(h, "shield_buff_tid") : 0));
            if (gain.Count > 0) gains[id] = [.. gain];
            var give = new List<Combat.Give>();
            foreach (var (n, v) in Sub(s, "ie_id") ?? [])
                if (v is long effect && Sub(t["instant_effect"], effect) is { } e && Int(e, "condition_type1") is 0 or 2 or 6)
                {
                    var given = Added(e);
                    // Many buffs of enemies only do something in a script of the original server. Players would see a sign without a meaning.
                    if (!ids.Contains(id) && !groups.Contains(Int(s, "group"))) given = [.. given.Where(g => buffs[g.Buff] is { Control: not 0 } or { Changes.Length: > 0 } or { Beats: not null })];
                    if (given.Length > 0)
                        // Raising somebody works when the bar of the player is full. It shows launch_time, the effect has no time of its own.
                        give.Add(new((int)effect, given.Any(g => g.Buff == Combat.Rescue) && !(Num(whens, n) > 0) ? Math.Max(200, Int(s, "launch_time")) : When(n, e), Int(e, "IFF") != 2, Int(e, "target_relation") == 5, Int(e, "range_type"), Num(e, "range_param1"), Num(e, "range_param2"),
                            Int(e, "max_effected"), Unless(e), given, Int(e, "target_require"), Num(e, "range_offset_w"), Num(e, "range_offset_x"), Num(e, "range_offset_y")));
                }
            if (give.Count > 0) gives[id] = [.. give];
            var list = new List<Combat.Hit>();
            foreach (var (n, v) in Sub(s, "ie_id") ?? [])
                if (v is long effect && Sub(t["instant_effect"], effect) is { } e && Int(e, "effect_type") is >= 1 and <= 4 && Int(e, "IFF") == 1 && Num(e, "ratio1") > 0)
                    list.Add(new((int)effect, When(n, e), Int(e, "range_type"), Num(e, "range_param1"), Num(e, "range_param2"), Num(e, "ratio1"), Int(e, "max_effected"), Num(e, "basic_value"), Int(e, "effect_type") == 4, Unless(e), DentOf(e), JoltOf(e), Int(e, "target_require"), Num(e, "range_offset_w"), Num(e, "range_offset_x"), Num(e, "range_offset_y")));
            // Projectiles and scripts are not evaluated yet: such a skill hits its target once.
            if (list.Count == 0 && Int(s, "cast_target_relation") == 1 && Ints(Sub(s, "ie_id")) is { Length: > 0 } any) list.Add(new(any[0], 300, 1, 0, 0, 1, 1));
            if (list.Count > 0) hits[id] = new(Int(s, "cast_distance"), [.. list]);
        }
        // The skill of each class that makes an enemy turn to it, should none of its effects say so
        foreach (int voc in skills.Keys)
            if (Int(Sub(t["vocation_templ"], (long)voc), "ForceThreatSkill") is > 0 and var taunt && !gives.GetValueOrDefault(taunt, []).Any(g => g.Buffs.Any(b => b.Buff == Combat.Taunt)) && Keep(Combat.Taunt))
                gives[taunt] = [.. gives.GetValueOrDefault(taunt, []), new(0, 200, true, false, 1, 0, 0, 1, 0, [new(Combat.Taunt, 1, 3000)])];
        Program.Log($"{gives.Count(g => g.Value.Any(x => x.Buffs.Any(b => b.Buff == Combat.Taunt)))} skills that taunt");
        // Buffs that no table connects with a skill, only the programs do.
        foreach (int b in ScriptContent(from, ids, groups, passives.Keys, times.Keys)) Keep(b);
        // Its program adds a tenth to several properties. Two of them count here: critical hits as they are, and the damage in place of the others (custom rule).
        if (Keep(Combat.Heartened) && Keep(Combat.HeartSpent) && buffs[Combat.Heartened] is { Changes.Length: 0 } heart) buffs[Combat.Heartened] = heart with { Changes = [new(Buffs.CriticalChance, 0.1, []), new("prop_num_rat_pd", 0.1, [])] };
        foreach (var (b, _, changes) in Buffs.OfCompany) if (Keep(b) && buffs[b] is { Changes.Length: 0 } band) buffs[b] = band with { Changes = changes };
        foreach (var (id, b) in t["buff"]) if (id is long n && n > 0 && b is Table other && Str(other, "name") != "" && !buffs.ContainsKey((int)n)) from.OtherBuffs[(int)n] = Kept(other, true);
        // Whom the programs of the skills call: many of them have no name, some are only there to be seen or to mark a place
        foreach (int n in from.Helpers.Concat(Fight.Pills.Keys).Concat(AllyContent(t).Kinds.Select(k => k.Tid))) if (Sub(t["new_npcs"], (long)n) is { } helper && Str(helper, "prop_base_model_id") != "") monsters.TryAdd(n, helper);
        Program.Log($"{hits.Count} skills with hits, {gives.Count} with {buffs.Count} buffs");
        // How much threat an effect makes, where it is not simply as much as the damage
        var threats = new SortedDictionary<int, double[]>();
        foreach (int id in hits.Values.SelectMany(h => h.Hits).Select(h => h.Id).Concat(gains.Values.SelectMany(g => g).Select(g => g.Id)).Concat(buffs.Values.SelectMany(b => b.Beats ?? []).Select(b => b.Id)).Distinct())
            if (Sub(t["instant_effect"], (long)id) is { } effect && (effect.ContainsKey("threat_rate") ? Num(effect, "threat_rate") : 1) is var rate && Num(effect, "threat_rate_main") is var own && (rate != 1 || own != 0)) threats[id] = [rate, own];
        // Health and damage by level: damage and health of a simple fighter, health of a tough one
        var fighters = new SortedDictionary<int, double[]>();
        foreach (var (level, v) in t["fight_npc_prop"])
            if (int.TryParse(level.ToString(), out int l) && v is Table f) fighters[l] = [Num(f, "prop_num_fight_npc_damage_0"), Num(f, "prop_num_fight_npc_hp_max_0"), Num(f, "prop_num_fight_npc_hp_max_1"), Num(f, "prop_num_fight_npc_def_0")];
        // Of each class and way of fighting the main attribute and the kind of fighter: 1 physical, 2 magical, 3 tank, 4 healer. Some values of equipment mean something else for each kind.
        var ways = new SortedDictionary<int, object[]>();
        foreach (var (voc, v) in t["mastery_templ"])
            if (int.TryParse(voc.ToString(), out int job) && Sub(v as Table, 0L) is not null)
                ways[job] = [.. new[] { 0L, 1L }.Select(w => Sub(v as Table, w)).OfType<Table>().Select(w => (object)new { main = Str(w, "MainProps"), kind = Int(w, "PropType") })];
        const string For = "prop_num_mastery_";
        var meanings = new SortedDictionary<string, object>(StringComparer.Ordinal);
        foreach (var (prop, v) in t["prop_mastery"])
            if (v is Table kinds) meanings[prop.ToString()!] = kinds.Where(k => k.Value is Table && int.TryParse(k.Key.ToString(), out _)).ToDictionary(k => k.Key.ToString()!,
                k => ((Table)k.Value!).Where(p => p.Key.ToString()!.StartsWith(For, StringComparison.Ordinal)).ToDictionary(p => "prop_num_add_" + p.Key.ToString()![For.Length..], p => Num((Table)k.Value!, p.Key.ToString()!)));
        // The main attribute of each class, for its first way of fighting
        var mains = new SortedDictionary<int, string>();
        var points = new SortedDictionary<int, int[]>();
        foreach (var (voc, v) in t["mastery_templ"])
            if (int.TryParse(voc.ToString(), out int m) && Sub(v as Table, 0L) is { } first) { mains[m] = Str(first, "MainProps"); points[m] = [Int(first, "KpExchange"), Int(Sub(v as Table, 1L), "KpExchange")]; }
        // Skills that rest together. The table says which ones wait, the skills themselves which of them start it.
        var shared = sharedBy.Where(s => Num(t["public_cd"], (long)s.Key) > 0)
            .ToDictionary(s => s.Key, s => new Combat.CommonRest((int)Num(t["public_cd"], (long)s.Key), [.. Numbers(Sub(t["skill_pub_cd_info"], (long)s.Key)).Select(n => (int)n).Union(s.Value).Order()], [.. s.Value.Order()]));
        return new { attacks, partings = from.Partings, passives, fighters, mains, ways, meanings, skills, choices, glyphs, hits, threats, cooldowns, shared, charges, costs, gains, points, gives, buffs, equips, weapons, times, paced, minds, hearts, still = from.Steps.Still, stances = from.Steps.Stances, upgrades = upgrades.Active, passiveUpgrades = upgrades.Passive, sets = places, monsters = monsters.ToDictionary(m => m.Key, m => LookOf(m.Value, called: true)) };
    }

    /// <summary>The developers have left some quests in the tables that say so in their name: "deprecated", "out of use for now", "placeholder", or that have none.</summary>
    internal static bool OutOfUse(string name) => name == "" || name.Contains("废弃") || name.Contains("暂废") || name.TrimEnd('"', ')').EndsWith('废') || name.Contains("占坑");

    /// <summary>
    /// The first quests, and every quest between NPCs whose place is known that needs no items to use. Of the quests that had a script of their own
    /// on the server, those where the client says whom or which place each step leads to.
    /// NPCs stand where the cutscenes of the quests show them; actor template 1 is the player.
    /// </summary>
    static object QuestContent(Dictionary<string, Table> t, Story.Scene[] story, Func<int, Ground?> groundOf, Func<int, float[]?> stationOf, Action<Action<int, int, float[]>, Func<int, int[]>> merchants, Action<int, float[]> lives,
        out SortedDictionary<int, Quests.Quest> loaded)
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

        // The talks in the middle of a quest have scenes of their own. The first map is as it was tried out in the game.
        foreach (var (id, q) in names.OrderBy(q => q.Key))
            for (int i = 1; i <= 3; i++)
                foreach (var actor in Sub(Sub(Sub(t["quest_camera"], (long)id), "Dialog" + i), "tNpcs")?.Values.OfType<Table>() ?? [])
                {
                    var move = Sub(actor, "tMove")?.Values.OfType<Table>().Select(m => Sub(m, 1L)).FirstOrDefault(m => Sub(m, "tPos") is not null);
                    int tid = Int(Sub(actor, "tBase"), "dwTID"), map = DialogMap(Sub(t["quest_target"], (long)id), i) is var m2 and not 0 ? m2 : Map(q, "scene_id");
                    if (move is null || tid <= 1 || map == Place.Birth.Map || Sub(t["scene"], (long)map) is null) continue;
                    var pos = Sub(move, "tPos");
                    if (actors.TryAdd((map, tid), new() { [id] = [(float)Num(pos, 1L), (float)Num(pos, 2L), (float)Num(pos, 3L), (float)((Num(Sub(move, "tOri"), 1L) + 360) % 360)] })) from[(map, tid)] = "dialog";
                }

        PlaceTheRest(t, names, actors, from, groundOf);
        var steps = BiographySteps(t);
        var givers = names.Values.SelectMany(q => new[] { Int(q, "accept_npc_id"), Int(q, "submit_npc_id") }).ToHashSet(); // nobody fights those
        // Some quests ask for level 143 or 999, which the character levels of the client do not reach. They stay for the last level.
        int LevelOf(int id) => Math.Min(Int(Sub(t["quest_level"], (long)id), "LimitLvMin"), Levels.Last);
        var quests = new SortedDictionary<int, Quests.Quest>();
        var dropped = new Dictionary<int, int[]>(); // what came before a quest that was taken out again
        void Drop(int id) { dropped[id] = quests[id].Pre; quests.Remove(id); }
        int gaps = 0; // people of quests nobody knows the place of
        var replaced = new SortedSet<int>(); // quests with a goal that was left out
        foreach (var (id, q) in names)
        {
            bool start = StartQuests.Contains(id);
            int accept = Int(q, "accept_npc_id"), submit = Int(q, "submit_npc_id"), map = Map(q, "scene_id"), submitMap = Map(q, "submit_scene_id");
            if (!start)
            {
                bool Known(int tid, int m) => tid == 0 || actors.ContainsKey((m, tid)) && Sub(t["new_npcs"], (long)tid) is not null && Sub(t["scene"], (long)m) is not null;
                // Without any NPC a quest needs something to do: it begins after the quest before it and ends on its own.
                // A gap in a chain hides what comes after it. Whoever has no known place is left out: the quest begins after the one before it,
                // or ends with what it asks for.
                if (!Known(accept, map) && Sub(t["scene"], (long)map) is not null && Ints(Sub(q, "pre_ids")).Any(p => p != 0)) (accept, gaps) = (0, gaps + 1);
                if (!Known(submit, submitMap) && Sub(t["scene"], (long)submitMap) is not null && Goals(Sub(t["quest_target"], (long)id), map, true, givers).Length > 0) (submit, gaps) = (0, gaps + 1);
                if (accept == 0 && submit == 0 && Goals(Sub(t["quest_target"], (long)id), map, true, givers).Length == 0 || !Known(accept, map) || !Known(submit, submitMap)) continue;
                if (OutOfUse(Str(q, "name"))) continue;
                // Where the server cannot check a goal (an item to use, a step that names only a map), the quest is just handed in.
                bool lacking = NeedsMore(Sub(t["quest_target"], (long)id));
                // In a biography it is enough if something is left to do, otherwise the story would have a hole.
                if (lacking && submit == 0 && !(steps.ContainsKey(id) && Goals(Sub(t["quest_target"], (long)id), map, true, givers).Length > 0) || Sub(q, "camp") is { Count: > 0 } || Num(q, "open_time") != 0) continue;
                if (lacking) replaced.Add(id);
            }
            var d = Sub(t["quest"], (long)id);
            var goals = Goals(Sub(t["quest_target"], (long)id), map, !start, givers);
            if (goals.Any(g => g.Tids.Any(tid => Sub(t["new_npcs"], (long)tid) is null) || Sub(t["scene"], (long)g.Map) is null)) continue;
            // Nobody gives it, it has nothing to do and not a single word: a test of the developers. At the last level such a one appeared by itself.
            if (!start && accept == 0 && goals.Length == 0 && Str(q, "description") + Str(q, "finish_hint") == "" && Sub(d, "Accept")?.GetValueOrDefault("text") is not string && Sub(d, "Submit")?.GetValueOrDefault("text") is not string) continue;
            // Handing it in would be all that is left of a fight or a dungeon run. Such a quest waits until the server can check that.
            if (goals.Length == 0 && replaced.Contains(id) && Fighting.IsMatch(Str(q, "name") + Str(q, "description") + Str(q, "finish_hint"))) continue;
            quests[id] = new(Str(q, "name"), Str(q, "description"), Str(q, "finish_hint"), accept, submit, map, submitMap, WithHomeless(t, Int(q, "vocation")),
                [], Int(q, "pre_op") == 1, Ints(Sub(q, "mutex_ids")), goals,
                Sub(d, "Accept")?.GetValueOrDefault("text") as string, Sub(d, "Submit")?.GetValueOrDefault("text") as string, LevelOf(id), q.GetValueOrDefault("main") is true, ActsOf(Sub(t["quest_dialog"], (long)id)));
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
            // What comes before a biography is a condition of the biography. Many of its quests ask for a level nobody reaches, as only a script gave them out.
            if (steps.TryGetValue(id, out var part)) quests[id] = quests[id] with { Pre = [.. pre.Where(part.All.Contains)], Level = Math.Min(quests[id].Level, part.Level) };
        }

        // Where the guide of the client puts somebody counts more than a cutscene
        // for merchants, which do not move with the story. Of all others it only tells what no cutscene shows.
        var guided = CoinPlaces(t).ToDictionary(c => (c.Map, Tid: c.Npc), c => c.Place);
        var sellers = Sellers(t).Select(s => (s.Map, Tid: s.Npc)).ToHashSet();
        foreach (var (who, at) in GuidePlaces(t))
        {
            bool trades = sellers.Contains(who) || Trades.Any(k => k.Titles.Any(w => Unwrapped(Str(Sub(t["npcs"], (long)who.Tid), "npc_title")).StartsWith(w)));
            if (guided.ContainsKey(who) || actors.TryGetValue(who, out var shown) && !trades) continue;
            var toward = stationOf(who.Map) ?? at;
            guided[who] = [at[0], at[1], groundOf(who.Map)?.At(at[0], at[1]) is { } floor && Math.Abs(floor[2] - at[2]) < 100 ? floor[2] : at[2], shown?.First().Value[3] ?? (float)((Math.Atan2(toward[1] - at[1], toward[0] - at[0]) * 180 / Math.PI + 360) % 360)];
        }
        // The bosses with a bounty stand where the map of the client marks them.
        var wanted = Bounties(t).ToDictionary(b => (b.Map, b.Tid), b => (b.Level, Place: (float[])[b.Place[0], b.Place[1],
            groundOf(b.Map)?.At(b.Place[0], b.Place[1]) is { } floor && Math.Abs(floor[2] - b.Place[2]) < 100 ? floor[2] : b.Place[2], b.Place[3]]));
        foreach (var (who, at) in guided) { actors[who] = new() { [0] = at }; from[who] = "guide"; }

        var npcs = new SortedDictionary<int, SortedDictionary<int, object>>();
        var people = new Dictionary<int, List<float[]>>(); // where they stand
        // source: where the place comes from, "guess" if nothing in the client says it
        void Put(int map, int tid, float[] at, string? source = null)
        {
            if (tid <= 1 || Sub(t["new_npcs"], (long)tid) is not { } all) return;
            if (tid == LeavesMap && t.GetValueOrDefault("dungeons")?.ContainsKey((long)map) == true) return; // the portal behind the last boss, see Dungeons.GateOf
            if (!npcs.TryGetValue(map, out var here)) npcs[map] = here = [];
            if (here.TryAdd(tid, new { place = at, from = source ?? From(map, tid), template = LookOf(all) }))
                (people.TryGetValue(map, out var known) ? known : people[map] = []).Add(at);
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
        var camps = new Dictionary<int, List<float[]>>();
        var outside = new List<(int Map, int Tid, float[] At)>(); // those whose place nothing tells
        // The level of the enemies is not in the client. They get the one of the first quest that asks for them.
        int EnemyLevel(int map, int tid) => wanted.TryGetValue((map, tid), out var bounty) ? bounty.Level : Math.Max(Levels.First, quests.Values.Where(q => q.Goals.Any(g => g.Hunt && g.Map == map && g.Tids.Contains(tid))).Min(q => q.Level));
        void PutEnemy(int map, int tid, float[] at, string source)
        {
            if (!enemies.TryGetValue(map, out var here)) enemies[map] = here = [];
            if (here.ContainsKey(tid)) return;
            lives(map, at);
            (camps.TryGetValue(map, out var others) ? others : camps[map] = []).Add(at);
            here.Add(tid, new { place = at, from = source, level = EnemyLevel(map, tid), rank = RankOf(Sub(t["new_npcs"], (long)tid)!), kind = Int(Sub(t["new_npcs"], (long)tid)!, "prop_npc_rank"), template = LookOf(Sub(t["new_npcs"], (long)tid)!) });
        }
        foreach (var ((map, tid), bounty) in wanted) PutEnemy(map, tid, bounty.Place, "bounty");
        int staged = 0, named = 0, reached = 0; // goals placed by a cutscene or by a name, and those one can walk to from the NPCs of the quest
        var cut = new SortedSet<int>(); // quests with a goal nobody can walk to
        // Neither does it say where the other objects and the areas are. Guess: around the NPC the quest leads to,
        // or the one that gives it. An NPC known from a cutscene stands where that shows it.
        foreach (var (id, q) in quests.ToArray())
        {
            if (StartQuests.Contains(id)) continue;
            float[]? Spot(int map, bool stage = false)
            {
                // Things and enemies stand where the cutscene of the quest happens, unless the quest also leads to a place
                if (stage && !q.Goals.Any(g => g.Tids.Length == 0) && StageOf(id, map) is { } there && (Spot(map) is not { } near || groundOf(map)?.Joins(there, near) != false)) return there;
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
            var goals = q.Goals.Select(g => g with { Place = g.Tids is [var one] && guided.TryGetValue((g.Map, one), out var stand) ? stand : g.Tids is [var prey] && wanted.TryGetValue((g.Map, prey), out var mark) ? mark.Place : g.Step > 0 && g.Tids.Length == 0 && Exact(g.Map, g.Step) is { } exact ? exact : g.Tids.Length == 0 && Spot(g.Map) is var near && Told(id, q, g, near) is { } told && (near is null || groundOf(g.Map)?.Joins(told, near) != false) ? told : Spot(g.Map, g.Tids.Length > 0) }).ToArray();
            if (goals.Any(g => g.Place is null)) { Drop(id); continue; }
            quests[id] = q with { Goals = goals };
            foreach (var g in goals)
                if (Spot(g.Map) is { } home && groundOf(g.Map)?.Joins(g.Place!, home) is { } joined) { if (joined) reached++; else cut.Add(id); }
            int n = 0;
            foreach (var g in goals)
                foreach (int tid in g.Hunt ? g.Tids.Take(EnemyKinds) : g.Tids)
                {
                    if (g.Hunt)
                    {
                        if (InMausoleum.TryGetValue((g.Map, tid), out var vision)) { PutEnemy(g.Map, tid, vision, "hand"); continue; }
                        // Best is where a cutscene shows this kind, then the named place the client files it under
                        if (actors.TryGetValue((g.Map, tid), out var seen)) { PutEnemy(g.Map, tid, seen.First().Value, From(g.Map, tid)); continue; }
                        double side = tid * 47 % 360 * Math.PI / 180;
                        if (HuntingGround(g.Map, tid, g.Place!, side) is { } home) { PutEnemy(g.Map, tid, home, "area"); continue; }
                        var stand = groundOf(g.Map)?.Near(g.Place!, EnemyDistance, side)
                            ?? [g.Place![0] + EnemyDistance * (float)Math.Cos(side), g.Place[1] + EnemyDistance * (float)Math.Sin(side), g.Place[2]];
                        outside.Add((g.Map, tid, stand));
                        continue;
                    }
                    double angle = (tid * 40 + 60 * n++) % 360 * Math.PI / 180;
                    var at = g.Place!;
                    if (actors.TryGetValue((g.Map, tid), out var places)) Put(g.Map, tid, places.First().Value);
                    else Put(g.Map, tid, groundOf(g.Map)?.Near(at, 400, angle) is { } spot ? [.. spot, at[3]]
                        : [at[0] + 300 * (float)Math.Cos(angle), at[1] + 300 * (float)Math.Sin(angle), at[2], at[3]], "guess");
                }
        }
        // Where the cutscene of a quest happens, on the ground
        float[]? StageOf(int id, int map)
        {
            foreach (var scene in story)
                if (scene.Place is { } at && scene.Quests.Contains(id) && scene.Maps.Contains(map) && groundOf(map) is { } ground)
                    foreach (var spot in ground.Room([at[0], at[1], at[2]], 1500).Prepend([at[0], at[1], at[2]]).Where(ground.Has).Take(1)) { staged++; return [spot[0], spot[1], spot[2], 0]; }
            return null;
        }
        // A place to reach has a name in the client, often that of somebody who stands there or of a part of the map. Where both are known, the person is about
        // 10 m off. Next best is the cutscene of the quest. Without any of them it is the NPC the quest leads to, and if there is none on that map, what the hint names.
        float[]? Told(int id, Quests.Quest q, Quests.Goal goal, float[]? near)
        {
            var target = Sub(t["quest_target"], (long)id);
            string name = goal.Step > 0 ? Str(target, "TargetCustomProgressesTraceTriggers" + goal.Step)
                : Enumerable.Range(1, 3).Select(i => Str(target, "TargetRegionID" + i)).Where(r => r is not ("" or "0")).ElementAtOrDefault(q.Goals.Where(g => g.Kind == goal.Kind).Index().First(g => ReferenceEquals(g.Item, goal)).Index) ?? "";
            var stage = StageOf(id, goal.Map);
            var from = near ?? stage;
            if (name.Length > 1 && from is not null
                && actors.Where(a => a.Key.Map == goal.Map && a.Key.Tid > 1 && Bare(Str(Sub(t["new_npcs"], (long)a.Key.Tid), "prop_base_name")) is { Length: > 1 } who && name.Contains(who))
                    .Select(a => a.Value.First().Value).OrderBy(at => Off(at, from)).FirstOrDefault() is { } person) { named++; return person; }
            var area = NamedArea(t, goal.Map, name, groundOf);
            if (stage is not null && (area is null || Off(stage, area) < 20000)) return stage;
            if (area is not null) { named++; return area; }
            if (new[] { (q.SubmitMap, q.SubmitNpc), (q.Map, q.AcceptNpc) }.Any(n => n.Item1 == goal.Map && n.Item2 != 0)) return null;
            if ((NamedArea(t, goal.Map, q.Hint, groundOf) ?? NamedArea(t, goal.Map, q.Description, groundOf)) is not { } hinted) return null;
            named++;
            return hinted;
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
        // In the vision one is told to go on. The scene of these quests is at the door, so a place to reach is where their enemy waits.
        foreach (var (id, q) in quests.ToArray())
            if (q.Goals.FirstOrDefault(g => g.Tids is [var foe] && InMausoleum.ContainsKey((g.Map, foe))) is { } prey && q.Goals.Any(g => g.Kind == "TargetRegion" && g.Map == prey.Map))
                quests[id] = q with { Goals = [.. q.Goals.Select(g => g.Kind == "TargetRegion" && g.Map == prey.Map ? g with { Place = InMausoleum[(prey.Map, prey.Tids[0])] } : g)] };
        // The owner's rule: ordinary merchants without a known place stand next to the guild manager, if his is known.
        foreach (int map in guided.Keys.Select(g => g.Map).Distinct())
            if (GuildPlace(t, map) is not null && stationOf(map) is { } station)
                foreach (var (tid, _, at) in PlaceMerchants(t, map, Str(Sub(t["scene"], (long)map), "name"), station, groundOf(map)))
                {
                    if (actors.ContainsKey((map, tid))) continue;
                    npcs.GetValueOrDefault(map)?.Remove(tid);
                    Put(map, tid, at, "hand");
                    foreach (var (id, q) in quests.ToArray())
                        if (q.Goals.Any(g => g.Map == map && g.Tids.Contains(tid))) quests[id] = q with { Goals = [.. q.Goals.Select(g => g.Map == map && g.Tids.Contains(tid) ? g with { Place = at } : g)] };
                }
        // A merchant a cutscene shows stands there
        merchants((map, tid, at) => Put(map, tid, actors.TryGetValue((map, tid), out var places) ? places.First().Value : at, actors.ContainsKey((map, tid)) ? null : "guess"),
            map => npcs.TryGetValue(map, out var here) ? [.. here.Keys] : []); // last: an NPC with a known place stays there
        // Now it is known where everybody is, and the enemies can stand away from them.
        foreach (var (map, tid, at) in outside)
        {
            var spot = groundOf(map) is { } net ? Crowd.Outdoors(net.Around(at, Crowd.FarOutside), people.GetValueOrDefault(map, []), camps.GetValueOrDefault(map, [])) ?? at : at;
            PutEnemy(map, tid, [spot[0], spot[1], spot[2], Towards(spot, at)], "guess");
        }
        // Nothing would ever begin or take these.
        bool Lost(int id) => !steps.ContainsKey(id) && quests[id] is { AcceptNpc: 0, SubmitNpc: 0 } q && !q.Pre.Any(quests.ContainsKey);
        while (quests.Keys.Where(Lost).ToArray() is { Length: > 0 } lost) foreach (int id in lost) Drop(id);
        // Removed quests must not block the ones after them. Those follow on what came before the removed one, so the order stays.
        foreach (int id in quests.Keys.ToArray())
        {
            var (pre, seen, open) = (new SortedSet<int>(), new HashSet<int> { id }, new Queue<int>(quests[id].Pre));
            while (open.TryDequeue(out int p))
                if (!seen.Add(p)) continue;
                else if (quests.ContainsKey(p)) pre.Add(p);
                else foreach (int before in dropped.GetValueOrDefault(p, [])) open.Enqueue(before);
            quests[id] = quests[id] with { Pre = [.. pre] };
        }
        // A quest without giver and without one before it would never begin. Whoever takes it also gives it.
        foreach (var (id, q) in quests.ToArray())
            if (q is { AcceptNpc: 0, SubmitNpc: not 0 } && q.Pre.Length == 0 && !steps.ContainsKey(id)) quests[id] = q with { AcceptNpc = q.SubmitNpc, Map = q.SubmitMap, Level = GivenLevel(id) };
        // The first quest of a biography begins with it. Another one that has lost those in front of it follows the last one that is left.
        foreach (var (id, part) in steps)
            if (quests.TryGetValue(id, out var q) && q.Pre.Length == 0
                && part.All.TakeWhile(p => p != id).LastOrDefault(p => quests.TryGetValue(p, out var o) && (o.Vocations & q.Vocations) == q.Vocations) is > 0 and var last) quests[id] = q with { Pre = [last] };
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
        // How much is still made up, for docs/QUESTS.md
        static string Sources(SortedDictionary<int, SortedDictionary<int, object>> maps) => string.Join(", ", maps.Values.SelectMany(m => m.Values)
            .GroupBy(n => (string)n.GetType().GetProperty("from")!.GetValue(n)!).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));
        Program.Log($"Places of NPCs: {Sources(npcs)}. Of enemies: {Sources(enemies)}");
        Program.Log($"{named} goals lie where a name says, {staged} looks at the cutscene of a quest. On foot from the NPC to {reached} goals, not to those of {(cut.Count == 0 ? "none" : string.Join(", ", cut))}");
        replaced.IntersectWith(quests.Keys);
        Program.Log($"{replaced.Count} quests lose an objective that cannot be checked");
        loaded = quests;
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
            if (AreaOf(t, x.Map, x.Tid) is var (ax, ay) && groundOf(x.Map)?.SpotAt(ax, ay) is { } spot) Put(x, [spot[0], spot[1], spot[2]], 0, "area"); // the middle itself can be inside a building or a rock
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

    /// <summary>How strong the client calls an enemy: 0 ordinary, 1 elite, 2 boss. By how much is not in the client.</summary>
    static int RankOf(Table npc) => Str(npc, "prop_npc_intensity") switch { "BOSS" => 2, "精英" or "大精英" => 1, _ => 0 };

    static readonly string[] NpcFields = ["prop_base_model_id", "prop_npc_race", "prop_npc_org", "prop_base_name", "prop_npc_title", "prop_npc_pre_title", "prop_npc_post_title", "prop_ai_alert_range", "prop_npc_rank", "prop_npc_intensity", "prop_npc_form", "prop_npc_energy_type",
        "prop_npc_weapon_right", "prop_npc_weapon_left", "prop_npc_action_born", "prop_npc_action_born_time"];
    // Nearly everybody has these. Only for those the programs of the skills call it matters who has not.
    static readonly string[] NpcYes = ["prop_npc_selectable", "prop_npc_hover", "prop_npc_show_bar", "prop_npc_show_name"];

    /// <summary>What is kept of the row of an NPC: how it looks and what the client shows of it. What is nothing is left out.</summary>
    static Dictionary<string, object?> LookOf(Table npc, bool called = false)
    {
        var look = NpcFields.Where(f => npc.GetValueOrDefault(f) is not (null or "" or 0L or 0.0 or false)).Concat(called ? NpcYes.Where(f => npc.GetValueOrDefault(f) is 0L or 0.0 or false) : []).ToDictionary(f => f, f => npc[f]);
        // How large it is for what hits it: half the width and the height, from the box of its body
        if (ScaleOf(npc) is { } scale) look["scale"] = scale;
        if (_boxes.GetValueOrDefault(Str(npc, "prop_base_model_id")) is Table box && Num(box, "length") + Num(box, "width") is > 0 and var wide && Num(box, "height") is > 0 and var tall) look["body"] = new[] { Math.Round(wide / 4), Math.Round(tall) };
        return look;
    }
    static Table _boxes = []; // see combat/combat_system, update_avatar_box_base

    /// <summary>
    /// Between which two numbers an NPC is drawn larger or smaller than its model. The original server chose one of them (prop_base_scale_range, "scale随机范围") and told the client
    /// with prop_sys_avatar_scale. Null if it is as large as the model.
    /// </summary>
    internal static double[]? ScaleOf(Table npc)
    {
        double[] range = npc.GetValueOrDefault("prop_base_scale_range") switch
        {
            string text => [.. System.Text.RegularExpressions.Regex.Matches(text, @"\d+(?:\.\d+)?").Select(m => double.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture))],
            Table t => [.. t.Values.Select(v => v is long l ? l : v is double d ? d : 0)],
            long l => [l],
            double d => [d],
            _ => [],
        };
        if (range.Length == 0) range = [Num(npc, "prop_sys_avatar_scale")];
        double low = Math.Min(range[0], range[^1]), high = Math.Max(range[0], range[^1]);
        return low < 0.05 || high > 50 || low == 1 && high == 1 ? null : [low, high];
    }

    // The client stores a map as "map << 4 | part".
    static int Map(Table q, string field) => (Int(q, field) is var packed and not 0 ? packed : Int(q, "scene_id")) >> 4;

    /// <summary>The client gives up a whole text if one of its lines has no [d_perform], so such a one is left out. The text cannot be mended: the client looks up its translation by it.</summary>
    static Quests.Acts? ActsOf(Table? of)
    {
        string? Text(string part) => Sub(of, part)?.GetValueOrDefault("text") is string text && text.Split('\n').All(line => line.Contains("[d_perform ")) ? text : null;
        var acts = new Quests.Acts(Text("AcceptAction"), Text("FinishAction"), Text("SubmitAction"));
        return acts is { Accepted: null, Finished: null, Submitted: null } ? null : acts;
    }

    static int DialogMap(Table? target, int i) => (int)(target?.GetValueOrDefault("TargetDialogTraceScene" + i) switch { long n => n, Table s => Num(s, 1L), _ => 0 }) >> 4;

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
