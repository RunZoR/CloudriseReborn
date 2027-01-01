using System.Buffers.Binary;
using System.Text;

namespace CloudriseReborn;

/// <summary>
/// Entering the game world, as read from the client: message 772 loads the map, the client answers
/// with a "client enter" frame, then the server sends the player's properties and "enter finished".
/// </summary>
static class World
{
    // Frame types (names from the client's own protocol list)
    public const int ScriptFrame = 0, TimeSync = 2, SyncEnter = 7, SyncEnterFinish = 8, SyncLeave = 9, SyncUpdate = 10, MoveToPosition = 14, MoveCombat = 15, MoveJump = 16, MoveStop = 17, MoveTurn = 18, MoveChargeEnd = 19, MovePassive = 27;
    public const int ClientScript = 0, ClientTimeSync = 2, ClientEnter = 3, ClientLeave = 4, ClientFilter = 5, ClientAskPlaces = 6, ClientAskMoves = 7, ClientCast = 9, ClientChargeEnd = 10, ClientGateScript = 0xFF;

    /// <summary>prop_switch_kp: the display of each class in the middle (addons/KpHUD, OnDefaultKPSwitch).</summary>
    public const int ClassDisplay = 973;
    public const int LoadSceneMessage = 772, LogoutMessage = 330, CutsceneStart = 289, CutsceneEnded = 303, ChatMessage = 378, CombatResult = 348;
    public const int Unstuck = 352;
    /// <summary>Calls a function that a window of the client offers: window, function, values.</summary>
    public const int InvokeClient = 714;
    const int MostFace = 0x4000;
    const long PropertiesVersion = 4706187382722034291; // the client compares this constant

    /// <summary>
    /// The player goes from one map to another, sent before <see cref="LoadSceneMessage"/>: whether the server has loaded it, the map, the position. The client
    /// locks its own actor, sets it down there and takes all others away (client/scene_manager, system/UIMain).
    /// </summary>
    public const int SwitchScene = 92;
    public static object?[] NextScene(Place at) => [true, at.Map, new LuaTable(at.X, at.Y, at.Z, at.Face)];

    public static object?[] LoadScene(long pid, Place at) =>
    [
        pid,
        new LuaTable().Set("scene_uid", at.Scene).Set("scene_tid", at.Map).Set("scene_lv", at.Copy?.Difficulty ?? 1).Set("scene_type", at.Map == HomeRules.Map ? 4 : at.Copy is null ? 0 : 1)
            .Set("is_pvp", false).Set("is_switch", false).Set("is_load", true),
        new LuaTable(at.X, at.Y, at.Z, at.Face),
        PropertiesVersion,
    ];

    // Other players can come into view while the owner is changing items. They must never iterate the live bag.
    public sealed record Outfit(int Level, LuaTable Worn, Stats Stats, bool Head = false, LuaTable? Gear = null, LuaTable? Preferences = null)
    {
        /// <summary>Clothes from the shop stand next to the equipment in the same table, from slot 24 on. Where there are some the client shows them instead.</summary>
        public static Outfit From(Bag bag, Mall.State? mall = null, LuaTable? preferences = null)
        {
            var worn = bag.Shown();
            foreach (var (slot, id) in mall?.Worn ?? []) worn.Set((long)slot, id);
            return new(bag.Level, worn, bag.Stats(), worn[25L] is not null, bag.Gear(), preferences);
        }

        /// <summary>Whether there is something on the head to be seen.</summary>
        public void AddHead(Props p) => Visible.AddHead(p, Preferences, Head);

        static readonly string[] Parts = ["chest", "wrist", "boot", "weapon", "artifact1", "artifact2", "pendantmoon", "pendantcommon1", "pendantcommon2", "pendantcommon3",
            "pendantstar1", "pendantstar2", "cloak", "dualpendant", "dress", "footprint", "ears", "tail"];

        /// <summary>
        /// For the character selection, which reads the same things by name (pregame_actor, UpdataActorModel). What is missing there counts as "not shown",
        /// so without this the preview stands there without anything. Replaces what the client may have sent when the character was made.
        /// </summary>
        public void Show(LuaTable actor)
        {
            void Put(string key, object value) { actor.Hash.RemoveAll(kv => Equals(kv.Key, key)); actor.Set(key, value); }
            Put("prop_sys_equips", Worn);
            Put("prop_sys_show_equip_head", Head);
            foreach (var part in Parts) Put("prop_sys_show_equip_" + part, true);
            Put("prop_sys_show_exterior", true);
        }
    }

    /// <summary>Id, actor type 1 (player), 255, a number that is 0 here, then the property block.</summary>
    public static byte[] Enter(long pid, LuaTable actor, Place at, Outfit outfit, Bag? bag = null, Resources? resources = null, long team = 0, Mounts.State? mounts = null, Guilds.Badge? guild = null, Combat.Growth? growth = null, LuaTable? titles = null, Wallet? wallet = null)
    {
        long Int(string key, long fallback) => actor[key] is long n ? n : fallback;
        long skeleton = Int("prop_base_skeleton", 1);
        // The client stops reading the block at the first property it refuses, for example 1097 (prop_base_id).
        var p = new Props();
        p.Add(1, actor["prop_base_name"] as string ?? "Unbekannt");
        p.Add(1098, 1);                                    // prop_base_type: player
        p.Add(4, skeleton == 1 ? 0 : 1);                   // prop_base_gender, same rule as the character creation
        p.Add(5, Int("prop_base_vocation", 0));
        p.Add(6, skeleton);
        p.AddVector(16, (float)at.X, (float)at.Y, (float)at.Z, (float)at.Face); // prop_base_position
        p.Add(Portraits.Active, Int(Portraits.Property, 0));
        p.Add(214, Int("prop_sys_avatar_feature", 0));
        // Face, hair and colors as the client's creation wrote them: "v:5;1:…;2:…|…". '|' separates the parts of a hairstyle
        // (share/face_verification). Without it in this list the others, and the player in the world, saw a black bald head.
        p.Add(215, actor["prop_sys_avatar_feature_face"] is string { Length: <= MostFace } face && face.All(ch => char.IsAsciiDigit(ch) || "v:;,.-|".Contains(ch)) ? face : "");
        int vocation = (int)Int("prop_base_vocation", 0);
        bool self = bag is not null;
        p.Add(9, outfit.Level); p.Add(10, self ? Astral.Ranks.Renown : 1); p.Add(11, self ? Astral.Ranks.Record : 1); // the ranks in dungeons and duels start at 1 (vocation_templ)
        if (bag != null) p.Add(353, bag.Exp);
        p.Add(222, outfit.Worn);                          // prop_sys_equips
        if (bag != null)
        {
            p.Add(369, bag.Money);                         // prop_base_money, 1000 silver are one gold
            p.Add(401, Bag.OpenSets); p.Add(416, bag.SetNames()); p.Add(417, bag.Pieces()); // prop_sys_container_lock_mask, prop_sys_equip_solutions, and what belongs to each set
        }
        p.Add(36, Combat.WeaponType(vocation));            // prop_player_weapon_type
        var preferences = actor[IStorage.PreferenceKey] as LuaTable;
        Visible.AddHead(p, preferences, outfit.Head);
        Visible.AddFirst(p, preferences);                  // chest, wrist, boot, weapon
        if (self) p.Add(468, Travel.Unlocked());           // travel points the map lets the player click
        p.Add(Combat.Variant, Combat.Variants(vocation, preferences, growth));
        p.Add(490, Combat.Learned(vocation, false, preferences, growth)); // prop_combat_skills: {[skill]=level}
        p.Add(493, Combat.Learned(vocation, true, preferences, growth));  // the passive ones
        if (self)
        {
            p.Add(PlayerPreferences.Bars, PlayerPreferences.BarLayout(preferences, vocation, growth));
            if (preferences is not null)
                foreach (var (key, value) in preferences.Hash)
                    if (key is long id && PlayerPreferences.IsKept(id) && value is not null) PlayerPreferences.Write(p, (int)id, value);
            p.Add(PlayerPreferences.MouseSkills, PlayerPreferences.MouseLayout(preferences, vocation));
            p.Add(Combat.GlyphPages, Combat.Pages(vocation, preferences));
            p.Add(PlayerPreferences.ConfigurationNames, Combat.ConfigNames(preferences?[(long)PlayerPreferences.ConfigurationNames] as LuaTable)); // prop_combat_config_name
            p.Add(427, new LuaTable().Set("maxCount", 0).Set("currentIndex", 1)); // prop_sys_feature_face_list
            p.Add(428, new LuaTable().Set("maxCount", 0).Set("currentIndex", 1)); // prop_sys_feature_list
        }
        if (self)
        {
            var life = Crafting.State.From(actor[IStorage.CraftKey] as LuaTable);
            p.Add(405, life.Level); p.Add(406, life.Exp); // prop_sys_life_lv, _exp: the profession level
        }
        // Current health (1458) must not be sent: the client computes it as maximum (304) * ratio (300)
        // whenever one of the two changes.
        outfit.Stats.Add(p, self); p.Add(300, 1.0);
        (resources ?? new(vocation, false)).Add(p);
        // The client builds the plot tiles at runtime. Use their collision geometry for the local player.
        if (self && at.Map == HomeRules.Map) p.Add(242, true); // prop_move_cli_moving
        p.Add(1325, 100);                                  // prop_move_speed in percent: the client code compares it with 100, buffs reset it to 100
        if (team != 0) p.Add(102, team);                   // prop_sys_team_id. Without it the client drops its group on every new map
        if (guild is { Id: not 0 }) { p.Add(106, guild.Id); p.Add(107, guild.Name); } // prop_sys_guild_id, prop_sys_guild_name
        // prop_switch_jump, _dodge, _double_jump, _triple_jump, _fast_run (sprint),
        // _fast_run_water, _sit and _fall_down (slow fall, skill 1000060): the client refuses a movement skill while its switch is not above 0.
        // Last in the block: if the client refused one of them, nothing else would be lost.
        p.Add(MayWalk, 1);
        if (self) foreach (int move in (int[])[975, 976, 977, 978, 979, 980, 981, 982]) p.Add(move, 1);
        if (self) p.Add(ClassDisplay, 1);                  // without it the place between health and energy only shows the sign of the class, not what it has gathered
        if (self) p.Add(970, true);                        // prop_switch_skill_alert: without it the client shows nobody where on the ground an attack will land
        if (self && Config.Now.Auction.Enabled) { p.Add(1017, 1); p.Add(1018, 1); } // prop_switch_auction_sell and _buy
        if (self) p.Add(1022, 1); // FurnitureCraft and Life/Craft both check this before sending a request
        if (self) p.Add(227, Areas.At(at.Map, at.X, at.Y));  // which part of the map the minimap shows
        if (self) p.Add(Combat.Chosen, Combat.Choices(preferences?[(long)Combat.Chosen] as LuaTable)); // prop_combat_skill_choice
        // prop_sys_scene_markinfo and prop_sys_markinfos, the bosses this player has already beaten in this week. The client looks into the first one
        // for every boss it shows a bar for (GetKillRewardType) and has no list of its own: without it the bars of bosses and targets stand still.
        if (self) { p.Add(Agenda.Beaten, bag is null ? new LuaTable() : Agenda.BeatenBy(bag)); p.Add(459, new LuaTable()); }
        Visible.AddRest(p, preferences);
        // prop_switch_*: the pages of the window of collections and their entries in the menu, the overview with what was collected and the factions
        if (self) { p.Add(Collections, 1); p.Add(CloudriseReborn.Reputations.Open, 1); }
        if (self && Achievements.All.Count > 0) { p.Add(Achievements.Points, Achievements.State.From(preferences, vocation).Points); p.Add(Achievements.OtherPoints, 0); p.Add(Achievements.Open, 1); }
        // prop_sys_security_lock_status: known, and no lock is set. Without it the shop asks for a verification that does not exist here.
        if (self) p.Add(377, 2147483648.0);
        // prop_combat_lb_dps_switch and _lb_switch: beside the group it shows what is left of Blade Heart, in dungeons only. The first number is the smallest, fewer would sound like one used up.
        if (self)
        {
            bool deep = at.Copy is not null && Dungeons.All.ContainsKey(at.Map);
            p.Add(245, deep); p.Add(246, deep); p.Add(Rescues, deep ? 1 : MostRescues); p.Add(248, deep ? 1 : MostRescues);
        }
        if (mounts is not null)
        {
            p.Add(984, mounts.MayFly ? 1 : 0);             // prop_switch_fly
            p.Add(477, Mounts.CanFlyOn(at.Map) ? 0 : 1);   // prop_move_fly_banning
            p.Add(466, mounts.Favourites());               // prop_sys_ride_active_ids
            p.Add(778, (long)Fight.MaxBreath); p.Add(772, (long)Fight.MaxBreath); // see Breath
        }
        // The way of fighting and what belongs to it. Last, so that nothing else is lost if the client refuses one of them.
        p.Add(Combat.Mastery, Combat.MasteryOf(preferences));
        if (self)
        {
            p.Add(Combat.Configuration, Combat.ConfigurationsOf(preferences));
            p.Add(Combat.GlyphPoints, Combat.MostGlyphPoints);
            p.Add(Combat.MayChangeMastery, Combat.HasMastery(vocation, 2) ? 1 : 0);
        }
        // The companion: how it looks and that it may be seen
        p.Add(Pets.Shows, Pets.Table(Pets.Shown(preferences)));
        p.Add(Pets.Visible, true);
        if (self)
        {
            if (Pets.Level > 0) { p.Add(Pets.Tier, (long)Pets.Level); p.Add(Pets.Debris, new LuaTable()); }
            p.Add(Pets.Energy, (long)Pets.EnergyIn(preferences));
            AddAstral(p, vocation, growth?.Level ?? outfit.Level, preferences);
            // prop_switch_dungeon_match, _transform (the button of the bag that makes materials), _produce (crafting), _paragon (the star map) and _pet:
            // the client hides what belongs to them or refuses it while they are not above 0.
            foreach (int window in (int[])[963, 1020, 1022, Astral.Switch, Pets.Switch]) p.Add(window, 1);
        }
        p.Add(CloudriseReborn.Titles.Worn, titles ?? new());
        if (bag is not null)
        {
            p.Add(CloudriseReborn.Titles.Owned, CloudriseReborn.Titles.OwnedBy(bag));
            p.Add(Portraits.Owned, Portraits.List(actor, wallet));
            p.Add(Portraits.Switch, 1L);
            p.Add(Portraits.AddSwitch, 1L);
        }

        return Frame(pid, 1, 0, p);
    }

    /// <summary>The reputations of the player (modules/repute/repute_main). Only from these the client knows who is hostile: without them every NPC is neutral,
    /// and a skill that needs a target finds none.</summary>
    public const int Reputations = 658;
    static readonly int[] HostileFactions = [15, 16]; // nearly all enemies have one of these
    const int NeutralFaction = 12;                    // nearly all others, but some enemies too
    public static bool IsHostile(int faction) => HostileFactions.Contains(faction);

    /// <summary>The faction (prop_npc_org) an NPC is shown with, so that it fits to whether one can fight it here.</summary>
    static int Faction(int own, bool enemy) => HostileFactions.Contains(own) == enemy ? own : enemy ? HostileFactions[0] : NeutralFaction;

    /// <summary>versus_val -1 is hostile. The client looks for the level of repute_val in its table and fails below the first one, so this is more than any level needs.</summary>
    public static LuaTable Factions(Reputations.State? standing) => new([.. HostileFactions.Select(id => (object?)new LuaTable()
        .Set("orgid", (long)id).Set("repute_val", 1_000_000_000L).Set("versus_val", -1L).Set("show", false).Set("unlock", false)), .. standing?.All() ?? []]);

    /// <summary>prop_switch_move. As long as it is 0 the client takes over where somebody is, but does not let him walk (140211250). The same is true while he is stunned, held or uses a skill (1379).</summary>
    const int MayWalk = 974;
    /// <summary>prop_combat_immune_hitback: nothing pushes it. The programs of 33 skills and effects ask for it on both sides, a Spearmaster for example runs up to a boss then instead of taking it along.</summary>
    public const int PushProof = 1380;
    /// <summary>prop_move_gravity_ignore: it stays in the air instead of falling to the ground.</summary>
    public const int Weightless = 1334;
    /// <summary>prop_sys_action_borning: somebody rises from the ground or falls from the sky (asm_common_addi_non_player, npc_born).</summary>
    public const int Rising = 225;

    /// <summary>prop_sys_avatar_scale: how large it is drawn. The client only knows the model, the server has to say this.</summary>
    const int Size = 216;
    static void AddSize(Props p, Quests.Npc n) { if (n.Scale is var scale && scale != 1) p.Add(Size, scale); }
    /// <summary>It grows or shrinks while one looks at it.</summary>
    public static byte[] Sized(long id, double scale) { var p = new Props(); p.Add(Size, scale); return Update(id, p); }

    /// <summary>An NPC: same frame as for the player, with actor type 2 and the template id as last number.</summary>
    /// <param name="comes">It has just been called and still rises from the ground. The client lets it do nothing else until it hears that this is over.</param>
    public static byte[] EnterNpc(Quests.Npc n, double? enemyHealth = null, double? most = null, bool comes = false, string nick = "")
    {
        var p = new Props();
        p.Add(1098, 2);                                    // prop_base_type: NPC
        if (n.Text("prop_base_model_id") is var model && model != "nil") p.Add(2, model);
        AddSize(p, n);
        if (nick != "") p.Add(3, nick);                    // prop_base_uuid, the scripts of the client find somebody by it, see Quests.Talks
        p.AddVector(16, n.X, n.Y, n.Z, n.Face);
        p.Add(38, n.Int("prop_npc_race"));
        bool enemy = enemyHealth is not null;
        p.Add(42, Faction(n.Int("prop_npc_org"), enemy));
        if (enemy) p.Add(323, Combat.SightOf(n));          // prop_ai_alert_range, for the colour of the name
        // prop_base_out_of_combat: the client takes it from its own table where nothing is sent. The enemies of quests 2941 to 2944 have it there, and nobody could target them.
        if (enemy) p.Add(23, false);
        if (enemy) { p.Add(67, true); p.Add(1221, -1); }   // health bar, prop_sys_relation: hostile. The client works it out again from the faction, see Factions
        // Its rank (3 a boss): from 1 on the client warns of a charge with a line on the ground (combat/client/skill_range_alert), and a boss can be heard from further away.
        if (n.Int("prop_npc_rank") is var rank && (rank > 0 || n.Boss)) p.Add(63, rank > 0 ? rank : 3);
        if (n.Text("prop_npc_intensity") is { Length: > 0 } kind) p.Add(64, kind); // "BOSS", for the sign on the map
        if (n.Int("prop_npc_form") is > 0 and var form) p.Add(39, form);           // these two for what one reads about it
        if (n.Int("prop_npc_energy_type") is > 0 and var energy) p.Add(41, energy);
        if (n.Text("prop_npc_weapon_right") is { Length: > 0 } right) p.Add(72, right); // what it holds
        if (n.Text("prop_npc_weapon_left") is { Length: > 0 } left) p.Add(73, left);
        p.Add(51, !enemy);                                  // prop_npc_interactable, also for the quest objects
        p.Add(58, true); p.Add(59, true);                  // selectable, hover
        p.Add(68, true);                                   // name visible
        p.Add(MayWalk, 1);
        p.Add(Rising, comes);                              // whoever stands there already does not rise again. Without this ghosts have no steps until their first blow
        p.Add(1325, 80);                                   // prop_move_speed, see Pace
        p.Add(9, n.Level);
        p.Add(304, enemyHealth is null ? 10000 : (long)(most ?? Stats.EnemyHealth(n.Level) * n.Size)); p.Add(300, enemyHealth ?? 1.0);
        p.Add(1099, n.Tid);                                // prop_base_templ_id
        if (n.Spirit) p.Add(229, 3);                       // the maps mark it as a spirit (modules/map/mapsync), for those who have the lantern
        if (n.Mark != "") p.Add(89, n.Mark);               // prop_npc_custom_value1
        // Name and title last: if the client refused this notation, only the texts would be missing.
        p.Add(1, new LText(n.Text("prop_base_name")));
        if (n.Text("prop_npc_title") is { Length: > 0 } title) p.Add(45, new LText(title));
        if (n.Text("prop_npc_pre_title") is { Length: > 0 } before) p.Add(46, new LText(before));   // "Wu Yeyu · Demonsword Emissary": what stands before the name and behind it
        if (n.Text("prop_npc_post_title") is { Length: > 0 } behind) p.Add(47, new LText(behind));
        return Frame(n.Uid, 2, n.Tid, p, n.Mode);
    }

    /// <summary>
    /// What an enemy enters with has to be what the client expects there. With more among it the owner saw bosses of level 1 with an empty bar (export 119): whatever followed was lost. So what
    /// has been added since comes by itself as soon as the enemy stands there, the doubtful one last, and then once more its level and health.
    /// </summary>
    public static byte[][] Plate(Quests.Npc n, double most, double part)
    {
        var (plate, firm, usual) = (new Props(), new Props(), new Props());
        plate.Add(86, 1);                                  // prop_npc_valid_type: everybody has something of it. Without this the big plate is grey, as if somebody else had been faster (GetKillRewardType)
        if (n.MadeFor > 0) plate.Add(317, n.MadeFor);      // prop_num_result_tpl_lv, the number beside the sword over it (addons/ImportantNpcBars)
        if (n.Bars > 1) plate.Add(44, n.Bars);             // prop_npc_hp_bar_num, "x3" beside its health
        firm.Add(PushProof, true);
        usual.Add(9, n.Level); usual.Add(304, (long)most); usual.Add(300, part);
        return n.Boss || n.Dummy ? [Update(n.Uid, plate), Update(n.Uid, firm), Update(n.Uid, usual)] : [Update(n.Uid, plate), Update(n.Uid, usual)];
    }

    /// <summary>A skill as the client reports it (CTS_PROTOCOL_MOVE_COMBAT, read from its encoder at 140175140).</summary>
    public sealed record Cast(int Skill, long Target, byte[] Body)
    {
        /// <summary>When it began, by the clock of the client that uses it.</summary>
        public long Time { get; init; }
        public const int Most = 2048; // all others on the map get a copy
        // The skill begins at byte 165, in the message of a dodge (218 bytes) at byte 150. Read at the other place it is a senseless number.
        public static Cast? From(byte[] f) => (At(f, 165) is { Plausible: true } usual ? usual : At(f, 150) is { Plausible: true } dodge ? dodge : At(f, 165)) is { } cast
            ? cast with { Time = BinaryPrimitives.ReadInt64LittleEndian(f) is > 0 and < 1L << 50 and var time ? time : 0 } : null;
        static Cast? At(byte[] f, int header) => f.Length < header + 13 ? null
            : new(BinaryPrimitives.ReadInt32LittleEndian(f.AsSpan(header)), BinaryPrimitives.ReadInt64LittleEndian(f.AsSpan(header + 4)), f[header..]);
        bool Plausible => Skill is > 0 and < 10_000_000 && Body[12] <= 1;
        /// <summary>What its random numbers begin with, see <see cref="TinyMt"/>. It follows the direction.</summary>
        public ushort Seed => (Body[12] == 1 ? 45 : 29) is var at && Body.Length >= at + 2 ? BinaryPrimitives.ReadUInt16LittleEndian(Body.AsSpan(at)) : (ushort)0;

        /// <summary>
        /// Where the skill is aimed at, and what the client gives its program along. Null if the message is not in order. If the player has chosen a place it comes first and
        /// where he stands behind it, otherwise there is only the latter.
        /// </summary>
        public (double X, double Y, double Z, LuaTable? With)? Aim()
        {
            if (Checked() is not { } body) return null;
            int at = body[12] == 1 ? 29 : 13;
            double Of(int i) => BinaryPrimitives.ReadSingleLittleEndian(body.AsSpan(13 + i * 4));
            int length = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(at + 18));
            return (Of(0), Of(1), Of(2), length > 0 ? Pickle.Unpack(body[(at + 20)..(at + 20 + length)]).OfType<LuaTable>().FirstOrDefault() : null);
        }

        /// <summary>
        /// A skill the client asks for instead of beginning it by itself (message 112): from the back of a mount, or in another body. The same as the message it sends otherwise.
        /// The place is null if the player has not chosen one.
        /// </summary>
        public static Cast Asked(int skill, long target, Place? place, Place from, LuaTable? with, ushort seed)
        {
            byte[] table = Along(with ?? new LuaTable().Set("__dir", 0L));
            int at = place is null ? 13 : 29;
            var b = new byte[at + 20 + table.Length + 16];
            BinaryPrimitives.WriteInt32LittleEndian(b, skill);
            BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(4), target);
            void Write(int to, Place p) { foreach (var (i, v) in new[] { p.X, p.Y, p.Z, p.Face }.Index()) BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(to + i * 4), (float)v); }
            if (place is not null) { b[12] = 1; Write(13, place); }
            Write(at, from);
            BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(at + 16), seed);
            BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(at + 18), (ushort)table.Length);
            table.CopyTo(b, at + 20);
            BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(at + 20 + table.Length + 8), 20);
            return new(skill, target, b);
        }

        /// <summary>
        /// What the others may get: skill, target, switch (then four floats: the chosen place), where it begins and the direction, u16, u16 length and a table, two floats, i64.
        /// The clients of the others read this in machine code, so everything is checked and the table is written anew. Null if it is not built like that.
        /// </summary>
        public byte[]? Checked()
        {
            int at = 12;
            if (Body[at] > 1) return null;
            int floats = Body[at++] == 1 ? 8 : 4;
            if (!Finite(at, floats)) return null;
            at += floats * 4 + 2;
            if (Body.Length < at + 2) return null;
            int length = BinaryPrimitives.ReadUInt16LittleEndian(Body.AsSpan(at)), end = at + 2 + length;
            if (Body.Length != end + 16 || !Finite(end, 2)) return null;
            byte[] table = [];
            if (length > 0)
                try
                {
                    var values = Pickle.Unpack(Body[(at + 2)..end]);
                    int tables = 0;
                    if (values.Length > 8 || !values.All(v => Plain(v, ref tables, 0))) return null;
                    table = Along(values);
                }
                catch (InvalidDataException) { return null; }
            return [.. Body[..at], (byte)table.Length, (byte)(table.Length >> 8), .. table, .. Body[end..]];
        }

        bool Finite(int at, int count)
        {
            if (Body.Length < at + count * 4) return false;
            for (int i = 0; i < count; i++) if (!float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(Body.AsSpan(at + i * 4)))) return false;
            return true;
        }

        static bool Plain(object? v, ref int tables, int depth)
        {
            if (v is null or bool or long or string { Length: <= 64 } || v is double d && double.IsFinite(d)) return true;
            if (v is not LuaTable t || depth > 4 || ++tables > 64) return false;
            foreach (var x in t.Array) if (!Plain(x, ref tables, depth + 1)) return false;
            foreach (var (k, x) in t.Hash) if (k is not (long or string { Length: <= 64 }) || !Plain(x, ref tables, depth + 1)) return false;
            return true;
        }
    }

    /// <summary>Another actor uses a skill. After the header this is what the client sent, or our own if that was not in order.</summary>
    public static byte[] Casting(long id, Place at, Cast cast, long began = 0)
    {
        if (cast.Checked() is not { } body) return Casting(id, at, cast.Skill, cast.Target, at, began);
        var f = new byte[31 + body.Length];
        MoveHead(f, id, at, began);
        body.CopyTo(f, 31);
        return f;
    }

    /// <summary>
    /// A skill the server itself lets someone use. After the direction come the seed of its random numbers (<see cref="TinyMt"/>), what its program gets along, and what
    /// the client sends there as well.
    /// </summary>
    /// <param name="began">When it begins. By this number the clients find what belongs to it, such as the place a shot starts from (message 77).</param>
    public static byte[] Casting(long id, Place at, int skill, long target, Place aim, long began = 0, ushort seed = 0, LuaTable? with = null)
    {
        with ??= new LuaTable();
        if (with["__dir"] is null) with.Set("__dir", 0L); // without it the program on the client may stop with an error
        byte[] table = Along(with);
        var f = new byte[31 + 33 + table.Length + 16];
        MoveHead(f, id, at, began);
        var b = f.AsSpan(31);
        BinaryPrimitives.WriteInt32LittleEndian(b, skill);
        BinaryPrimitives.WriteInt64LittleEndian(b[4..], target);
        BinaryPrimitives.WriteSingleLittleEndian(b[13..], (float)aim.X);
        BinaryPrimitives.WriteSingleLittleEndian(b[17..], (float)aim.Y);
        BinaryPrimitives.WriteSingleLittleEndian(b[21..], (float)aim.Z);
        BinaryPrimitives.WriteSingleLittleEndian(b[25..], (float)at.Face);
        BinaryPrimitives.WriteUInt16LittleEndian(b[29..], seed != 0 ? seed : (ushort)2784);
        BinaryPrimitives.WriteUInt16LittleEndian(b[31..], (ushort)table.Length);
        table.CopyTo(b[33..]);
        BinaryPrimitives.WriteInt64LittleEndian(b[(33 + table.Length + 8)..], 20);
        return f;
    }

    /// <summary>Values for the program of a skill, the way the client writes them: how many there are and how many tables come first.</summary>
    static byte[] Along(params object?[] values)
    {
        static int Tables(object? v) => v is LuaTable t ? 1 + t.Array.Sum(Tables) + t.Hash.Sum(p => Tables(p.Value)) : 0;
        int tables = values.Sum(Tables);
        return [(byte)(0x80 | values.Length), 0, (byte)(tables >> 8), (byte)tables, .. Pickle.PackUpTo(Cast.Most, values)[1..]];
    }

    /// <summary>The time of a movement: the client drops every one whose time is not a multiple of 16 ms (140177257).</summary>
    public static long Moment => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() & ~15L;

    /// <summary>
    /// An actor turns on the spot in so many ms, also in the middle of a skill (STC_PROTOCOL_MOVE_YAW, read from the client's decoder at 140174A30). It turns to where the angles
    /// grow, or the other way if it is said so, and never takes the shorter way by itself (1401745E0). With 0 ms it stands like that at once.
    /// </summary>
    public static byte[] TurnTo(long id, Place at, double face, int ms, bool back = false)
    {
        var f = new byte[47];
        MoveHead(f, id, at);
        BinaryPrimitives.WriteSingleLittleEndian(f.AsSpan(31), (float)face);
        BinaryPrimitives.WriteInt32LittleEndian(f.AsSpan(35), Math.Max(0, ms));
        BinaryPrimitives.WriteInt32LittleEndian(f.AsSpan(39), back ? 1 : 0);
        return f;
    }

    /// <summary>Another actor lets go of a skill it was holding, jumps included. Only the header: the client's decoder of this kind (14008E470) reads nothing more.</summary>
    public static byte[] ChargeEnd(long id, Place at)
    {
        var f = new byte[31];
        MoveHead(f, id, at);
        return f;
    }

    /// <summary>The start of every movement message: id, then time, position and direction.</summary>
    static void MoveHead(Span<byte> s, long id, Place at, long time = 0)
    {
        BinaryPrimitives.WriteInt64LittleEndian(s, id);
        s[8] = 1; // full header: time, position, direction
        BinaryPrimitives.WriteInt64LittleEndian(s[9..], time != 0 ? time & ~15L : Moment);
        BinaryPrimitives.WriteInt32LittleEndian(s[17..], (int)at.X);
        BinaryPrimitives.WriteInt32LittleEndian(s[21..], (int)at.Y);
        BinaryPrimitives.WriteInt32LittleEndian(s[25..], (int)at.Z);
        BinaryPrimitives.WriteInt16LittleEndian(s[29..], (short)Math.Clamp(at.Face, -360, 360));
    }

    /// <summary>A player with another body: its model and its set of moves. Without a name it is his own again.</summary>
    public static byte[] Shape(long id, string model, long moves) { var p = new Props(); p.Add(2, model); p.Add(224, moves); return Update(id, p); }

    /// <summary>A bar that takes the place of the player's own ones (prop_sys_shortcuts_bar), with its skills by their places. 0 gives him his own back.</summary>
    public static byte[] OtherBar(long id, int bar, long[] skills) { var p = new Props(); p.Add(423, new LuaTable([.. skills.Cast<object?>()])); p.Add(421, (long)bar); return Update(id, p); }

    /// <summary>Changed properties of an actor that is already there: i64 id, then a property block.</summary>
    static byte[] Update(long id, Props p)
    {
        var blob = p.ToArray();
        var f = new byte[8 + blob.Length];
        BinaryPrimitives.WriteInt64LittleEndian(f, id);
        blob.CopyTo(f, 8);
        return f;
    }

    /// <summary>A part of the outfit is shown from now on, or is not.</summary>
    public static byte[] Seen(long id, int property, bool on) { var p = new Props(); Visible.Add(p, property, on); return Update(id, p); }

    public static byte[] Worn(long id, Outfit outfit, bool self) { var p = new Props(); p.Add(222, outfit.Worn); p.Add(9, outfit.Level); outfit.AddHead(p); outfit.Stats.Add(p, self); return Update(id, p); }
    public static byte[] Experience(long id, Bag bag) { var p = new Props(); p.Add(353, bag.Exp); return Update(id, p); }
    public static byte[] SetPieces(long id, Bag bag) { var p = new Props(); p.Add(417, bag.Pieces()); return Update(id, p); }
    public static byte[] SetNames(long id, Bag bag) { var p = new Props(); p.Add(416, bag.SetNames()); return Update(id, p); }
    /// <summary>
    /// prop_combat_lb_point and _max: how often a healer may still raise somebody. The skill can cost one, then the client refuses it without any, and it counts by itself.
    /// While a boss fights the group shares a few (Fight.Hearts), elsewhere the client always has enough.
    /// </summary>
    public const int Rescues = 247, MostRescues = 3;
    /// <summary>prop_sys_bgm_combat_bgm of the own character: the music of a fight, over that of the area. Empty stops it.</summary>
    public static byte[] Music(long id, string name) { var p = new Props(); p.Add(455, name); return Update(id, p); }
    /// <summary>An item in a line of the chat. The client shows its name and, after a click, its hint.</summary>
    public static string ItemLink(int tid) => $" [link type=\"item\" pid=\"0\" tid=\"{tid}\"] ";
    public static byte[] BladeHearts(long id, int left, int most) { var p = new Props(); p.Add(Rescues, left); p.Add(248, most); return Update(id, p); }
    public static byte[] ShortcutStyle(long id, int style) { var p = new Props(); p.Add(421, style); return Update(id, p); }
    public static byte[] Preference(long id, int property, object value) { var p = new Props(); PlayerPreferences.Write(p, property, value); return Update(id, p); }
    /// <summary>What the player has learned, after a choice in the skill book. The client takes a choice as done when 494 has it, so that comes last.</summary>
    public static byte[] Learned(long id, int vocation, LuaTable? preferences, Combat.Growth? growth = null) { var p = new Props(); p.Add(Combat.Variant, Combat.Variants(vocation, preferences, growth)); p.Add(490, Combat.Learned(vocation, false, preferences, growth)); p.Add(493, Combat.Learned(vocation, true, preferences, growth)); p.Add(Combat.Chosen, Combat.Choices(preferences?[(long)Combat.Chosen] as LuaTable)); return Update(id, p); }
    /// <summary>How the companion of a player looks.</summary>
    public static byte[] PetLook(long id, int[] looks) { var p = new Props(); p.Add(Pets.Shows, Pets.Table(looks)); return Update(id, p); }
    /// <summary>The energy of the own companion. The client tells the difference in the chat.</summary>
    public static byte[] PetEnergy(long id, int energy) { var p = new Props(); p.Add(Pets.Energy, (long)energy); return Update(id, p); }
    /// <summary>The Astral Points in all, those in use, and the level of the Astral Essence, one for each point from a boss.</summary>
    public static byte[] AstralPoints(long id, int vocation, int level, LuaTable? preferences) { var p = new Props(); AddAstral(p, vocation, level, preferences); return Update(id, p); }
    static void AddAstral(Props p, int vocation, int level, LuaTable? preferences)
    {
        long bosses = Astral.BossPoints(preferences);
        p.Add(Astral.Total, (long)Astral.PointsOf(preferences, level)); p.Add(Astral.Used, (long)Astral.SpentNow(vocation, preferences)); p.Add(Astral.Level, bosses);
    }
    /// <summary>The glyphs, see <see cref="Combat.Pages"/>.</summary>
    public static byte[] Glyphs(long id, int vocation, LuaTable? preferences) { var p = new Props(); p.Add(Combat.GlyphPages, Combat.Pages(vocation, preferences)); return Update(id, p); }
    /// <summary>The action bars and the mouse skills.</summary>
    public static byte[] Bars(long id, int vocation, LuaTable? preferences, Combat.Growth? growth = null) { var p = new Props(); p.Add(PlayerPreferences.Bars, PlayerPreferences.BarLayout(preferences, vocation, growth)); p.Add(PlayerPreferences.MouseSkills, PlayerPreferences.MouseLayout(preferences, vocation)); return Update(id, p); }
    /// <summary>The way of fighting, 0 or 1.</summary>
    public static byte[] Fights(long id, long mastery) { var p = new Props(); p.Add(Combat.Mastery, mastery); return Update(id, p); }
    /// <summary>What the compass adds to the resets of treasure maps a day and to the maps of one place.</summary>
    public static byte[] Compass(long id, int resets, int limit) { var p = new Props(); p.Add(866, resets); p.Add(868, limit); return Update(id, p); }
    public static byte[] Purse(long id, long money) { var p = new Props(); p.Add(369, money); return Update(id, p); }
    public static byte[] Life(long id, int level, int exp) { var p = new Props(); p.Add(405, level); p.Add(406, exp); return Update(id, p); } // prop_sys_life_lv, _exp

    /// <summary>The part of the map a player is in, see <see cref="Areas"/>.</summary>
    public static byte[] Area(long id, int area) { var p = new Props(); p.Add(227, area); return Update(id, p); }

    /// <summary>What a program notes on a buff for the clients (156): the actor, then for each buff its keys and values.</summary>
    public static object?[] BuffNote(long owner, long buff, string key, object? value) => [156, owner, new LuaTable().Set(buff, new LuaTable().Set(key, value))];
    /// <summary>Whom an actor has chosen (prop_sys_target_select), 0 for nobody. The client shows the target of the target with it, and players look at theirs.</summary>
    public static byte[] Aim(long id, long target) { var p = new Props(); p.Add(185, target); return Update(id, p); }
    /// <summary>prop_sys_target_duel: with whom somebody duels, 0 for nobody.</summary>
    public static byte[] Duels(long id, long with) { var p = new Props(); p.Add(188, with); return Update(id, p); }

    /// <summary>The group of a player, 0 for none.</summary>
    public static byte[] Team(long id, long team) { var p = new Props(); p.Add(102, team); return Update(id, p); }

    /// <summary>The guild of a player, 0 and no name for none.</summary>
    /// <summary>The titles a player wears, for everybody who sees it. Owned only for the player itself.</summary>
    public static byte[] Titled(long id, LuaTable worn, LuaTable? owned = null) { var p = new Props(); p.Add(CloudriseReborn.Titles.Worn, worn); if (owned is not null) p.Add(CloudriseReborn.Titles.Owned, owned); return Update(id, p); }
    public static byte[] Portrait(long id, long value) { var p = new Props(); p.Add(Portraits.Active, value); return Update(id, p); }
    public static byte[] PortraitList(long id, LuaTable owned) { var p = new Props(); p.Add(Portraits.Owned, owned); return Update(id, p); }
    public static byte[] Guild(long id, long guild, string name) { var p = new Props(); p.Add(106, guild); p.Add(107, name); return Update(id, p); }

    public static byte[] Resource(long id, Resources r) { var p = new Props(); r.Add(p); return Update(id, p); }

    /// <summary>For the player himself: numbers of the character window that have changed. Attack and healing are whole, the others shares.</summary>
    public static byte[] Values(long id, IEnumerable<(int Id, double Value)> values)
    {
        var p = new Props();
        foreach (var (property, value) in values) if (property is 788 or 791 or 792) p.Add(property, (long)Math.Round(value)); else p.Add(property, value);
        return Update(id, p);
    }

    /// <summary>For the player himself: what the character window shows under its fifth heading, how much more attack, armour, threat and healing the passives of his way of fighting give him.</summary>
    public static byte[] Trained(long id, double attack, double armour, double threat, double healing)
    {
        var p = new Props();
        p.Add(834, attack); p.Add(822, armour); p.Add(775, threat); p.Add(824, healing);
        return Update(id, p);
    }

    /// <summary>For the player himself: his haste as the character window shows it (835) and as programs ask for it (1524), and what it leaves of a second, see <see cref="Fight.WaitOf"/>.</summary>
    public static byte[] Haste(long id, double haste, double wait)
    {
        var p = new Props();
        p.Add(835, haste); p.Add(1524, haste); p.Add(244, wait); p.Add(487, wait); p.Add(488, wait);
        return Update(id, p);
    }

    /// <summary>Which of several skills stands in a place, see <see cref="Combat.Variants"/>.</summary>
    public static byte[] Variants(long id, LuaTable places) { var p = new Props(); p.Add(Combat.Variant, places); return Update(id, p); }

    /// <summary>How fast somebody runs, 1 is normal. The client also takes the speed of the moves from it, an NPC without it slides. Below 0.6 it walks.</summary>
    public static byte[] Pace(long id, double speed) { var p = new Props(); p.Add(1325, (long)Math.Round(speed * 100)); return Update(id, p); } // prop_move_speed

    /// <summary>Whether the player may fly at all: prop_switch_fly.</summary>
    public static byte[] MayFly(long id, bool may) { var p = new Props(); p.Add(984, may ? 1L : 0); return Update(id, p); }

    /// <summary>What a mount changes besides the speed on the ground: prop_move_fly_perform_switch, _fly_dodge_switch, _fly_dash_switch.
    /// Not prop_move_fly_speed_base (1328): the client refuses it and stops reading the block there.</summary>
    public static byte[] Riding(long id, Mounts.Mount? m)
    {
        var p = new Props();
        p.Add(479, m is { Perform: true } ? 1L : 0); p.Add(480, m is { Dodge: true } ? 1L : 0); p.Add(481, m is { Dash: true } ? 1L : 0);
        // No dodge, no second or third jump, no sprint and no sitting in the saddle. The client's script of buff 10105 only lowers the shares of these
        // switches (2335 to 2341), the result comes from the server. With the second jump left on, the space bar ended in "cannot be used in the current state".
        foreach (int move in (int[])[976, 977, 978, 979, 981]) p.Add(move, m is null ? 1L : 0);
        return Update(id, p);
    }
    /// <summary>
    /// Free movement in all directions (prop_move_is_free_move_mode) and gravity (prop_move_gravity, 20 is normal). The engine asks the first one whether
    /// the space bar means rising or a jump, and takes the second one as it comes from the server.
    /// </summary>
    public static byte[] Wings(long id, bool on) { var p = new Props(); p.Add(234, on ? 1L : 0); p.Add(1330, on ? 0L : 20); return Update(id, p); }
    /// <summary>Whether somebody flies at the moment (prop_move_fly_state). The client's moves for flying begin with it.</summary>
    public static byte[] Soars(long id, bool on) { var p = new Props(); p.Add(232, on ? 1L : 0); return Update(id, p); }
    /// <summary>How much slower somebody falls than usual (prop_move_gravity_buff), -0.95 hardly at all.</summary>
    public static byte[] Falls(long id, double less) { var p = new Props(); p.Add(1331, less); return Update(id, p); }
    public static byte[] GlideGravity(long id, bool on) { var p = new Props(); p.Add(1330, on ? 1L : 20); return Update(id, p); }
    /// <summary>What a boost in the air uses up: prop_num_result_sp_max and prop_num_cur_sp.</summary>
    const int Collections = 1014;
    /// <summary>The points of all achievements somebody has.</summary>
    public static byte[] Renown(long id, long points) { var p = new Props(); p.Add(Achievements.Points, points); return Update(id, p); }
    /// <summary>prop_sys_scene_markinfo: the bosses of the open world this player has defeated this week.</summary>
    public static byte[] Beaten(long id, LuaTable marks) { var p = new Props(); p.Add(458, marks); return Update(id, p); }
    public static byte[] Breath(long id, double left) { var p = new Props(); p.Add(778, (long)Fight.MaxBreath); p.Add(772, (long)left); return Update(id, p); }
    public static byte[] Elixirs(long id, LuaTable supply) { var p = new Props(); p.Add(CloudriseReborn.Elixirs.Supply, supply); return Update(id, p); }
    public static byte[] FavouriteMounts(long id, Mounts.State s) { var p = new Props(); p.Add(466, s.Favourites()); return Update(id, p); }

    /// <summary>Message 542 puts a player on a model, or down again. The last value (a model of its own) is not needed.</summary>
    public static object?[] Bind(long id, Mounts.Mount? m, bool starting) => [542, id, m?.Bind ?? 0, m?.Action ?? 0, starting, null];

    /// <summary>
    /// A boss with another body, such as the animal it rides: model, right weapon, and the set of moves for standing and running (monster_action), once for
    /// peace and once for the fight. The original did the same (SetNewModel, SetActionStateTID and SetCombatActionStateTID in combat/buff/4210046).
    /// </summary>
    public static byte[] Body(long id, string model, string weapon, int moves) { var p = new Props(); p.Add(2, model); p.Add(72, weapon); p.Add(224, (long)moves); return Update(id, p); }

    /// <summary>The bosses somebody has beaten in this week, see <see cref="Agenda"/>.</summary>
    public static byte[] BeatenNow(long id, LuaTable marks) { var p = new Props(); p.Add(Agenda.Beaten, marks); return Update(id, p); }

    /// <summary>One property of somebody, whichever it is. The value has to be of the kind the client keeps there.</summary>
    public static byte[] Look(long id, int property, object value) { var p = new Props(); Put(p, property, value); return Update(id, p); }
    static void Put(Props p, int property, object value)
    {
        switch (value)
        {
            case bool yes: p.Add(property, yes); break;
            case string text: p.Add(property, text); break;
            case double size: p.Add(property, size); break;
            case LuaTable table: p.Add(property, table); break;
            case LText words: p.Add(property, words); break;
            default: p.Add(property, Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture)); break;
        }
    }
    /// <summary>Another set of moves (prop_sys_action, a row of monster_action) for somebody who keeps his body, 0 for his own ones.</summary>
    public static byte[] Stance(long id, int moves) { var p = new Props(); p.Add(224, (long)moves); return Update(id, p); }

    /// <summary>The one on the back of a boss. It is only seen: it cannot be chosen and has no name.</summary>
    public static byte[] EnterRider(Quests.Npc n, string model, int moves) => EnterThing(n, model, moves);

    /// <summary>Something that only stands there, without a name and nothing to click.</summary>
    public static byte[] EnterThing(Quests.Npc n, string model, int? moves = null)
    {
        var p = new Props();
        p.Add(1098, 2); p.Add(2, model);
        p.AddVector(16, n.X, n.Y, n.Z, n.Face);
        p.Add(19, 0);                                      // prop_base_invisible
        p.Add(42, NeutralFaction);
        p.Add(51, false); p.Add(58, false); p.Add(59, false); p.Add(68, false);
        p.Add(9, n.Level); p.Add(304, 10000); p.Add(300, 1.0); p.Add(1099, n.Tid);
        if (moves is { } way) p.Add(224, (long)way);
        p.Add(MayWalk, 1);
        return Frame(n.Uid, 2, n.Tid, p, n.Mode);
    }

    /// <summary>
    /// Something a skill has put on the ground, a "dummy" in the client's tables: actor type 4 with the number of its row (252) and its master (28). The client runs the
    /// program of that row and draws it that way (module/dummy.lua, client_dummy), so there is nothing to see of one that has no program for the client.
    /// </summary>
    public static byte[] EnterDummy(long id, int tid, Place at, long master, long target, double radius, bool floats, string model)
    {
        var p = new Props();
        p.Add(1098, 4);
        if (model != "") p.Add(2, model);
        p.AddVector(16, (float)at.X, (float)at.Y, (float)at.Z, (float)at.Face);
        p.Add(19, 0);
        p.Add(28, master);
        p.Add(252, tid);
        if (target != 0) p.Add(448, target);
        p.Add(218, radius);
        if (floats) p.Add(Weightless, true);
        p.Add(MayWalk, 1);
        p.Add(1099, tid);
        return Frame(id, 4, tid, p);
    }

    /// <summary>Somebody a skill has called, like the cauldron of the bards. Model and name are in the client's own table.</summary>
    public static byte[] EnterHelper(long id, int tid, Place at, long master, int level, bool useful = true, double most = 0, IReadOnlyDictionary<int, object>? seen = null)
    {
        var p = new Props();
        p.Add(1098, 2);
        if (Combat.Create(tid, at) is { } known) AddSize(p, known with { Uid = id });
        p.AddVector(16, (float)at.X, (float)at.Y, (float)at.Z, (float)at.Face);
        p.Add(19, 0);
        p.Add(28, master);
        p.Add(42, NeutralFaction);
        foreach (int property in (int[])[51, 58, 59, 68]) if (seen?.ContainsKey(property) != true) p.Add(property, property == 51 ? useful : true);
        foreach (var (property, value) in seen ?? new Dictionary<int, object>()) Put(p, property, value);
        p.Add(MayWalk, 1);
        p.Add(9, level); p.Add(304, most > 0 ? (long)most : 10000); p.Add(300, 1.0); p.Add(1099, tid);
        return Frame(id, 2, tid, p, 0);
    }

    /// <summary>The spirit beast of a summoner: somebody with a master, whom nobody can fight or talk to. See Fight.Beasts.cs.</summary>
    /// <param name="seen">What the programs have changed in how it looks, by property.</param>
    public static byte[] EnterBeast(long id, Quests.Npc n, Place at, long master, int level, double most, IReadOnlyDictionary<int, object> seen)
    {
        var p = new Props();
        p.Add(1098, 2);
        if (!seen.ContainsKey(2) && n.Text("prop_base_model_id") is { Length: > 0 } model && model != "nil") p.Add(2, model);
        if (!seen.ContainsKey(Size)) AddSize(p, n);
        p.AddVector(16, (float)at.X, (float)at.Y, (float)at.Z, (float)at.Face);
        p.Add(28, master);                                 // prop_base_master
        p.Add(38, n.Int("prop_npc_race"));
        p.Add(42, NeutralFaction);
        foreach (var (property, usual) in new[] { (51, false), (58, true), (59, true), (67, true), (68, true) }) if (!seen.ContainsKey(property)) p.Add(property, usual);
        foreach (var (property, value) in seen) Put(p, property, value);
        p.Add(MayWalk, 1);
        p.Add(1325, 100);
        p.Add(9, level); p.Add(304, (long)most); p.Add(300, 1.0); p.Add(1099, n.Tid);
        p.Add(1, new LText(n.Text("prop_base_name")));     // last, see EnterNpc
        return Frame(id, 2, n.Tid, p, 0);
    }

    /// <summary>A battle companion: an NPC with the group of the player it came with (102). Property 40 is 9 for its kind (client/actor_interface, IsFightNpc), and nobody can fight it.</summary>
    public static byte[] EnterAlly(long id, Quests.Npc n, string name, Place at, long team, int level, double most)
    {
        var p = new Props();
        p.Add(1098, 2);
        if (n.Text("prop_base_model_id") is { Length: > 0 } model && model != "nil") p.Add(2, model);
        AddSize(p, n);
        p.AddVector(16, (float)at.X, (float)at.Y, (float)at.Z, (float)at.Face);
        p.Add(38, n.Int("prop_npc_race"));
        p.Add(40, 9);
        p.Add(42, NeutralFaction);
        foreach (int property in (int[])[58, 59, 67, 68]) p.Add(property, true);
        p.Add(51, false);
        if (n.Text("prop_npc_weapon_right") is { Length: > 0 } right) p.Add(72, right);
        if (n.Text("prop_npc_weapon_left") is { Length: > 0 } left) p.Add(73, left);
        if (team != 0) p.Add(102, team);
        p.Add(MayWalk, 1);
        p.Add(1325, 100);
        p.Add(9, level); p.Add(304, (long)most); p.Add(300, 1.0); p.Add(1099, n.Tid);
        p.Add(1, name.Length > 0 ? new LText(name) : new LText(n.Text("prop_base_name"))); // last, see EnterNpc
        return Frame(id, 2, n.Tid, p, 0);
    }

    /// <summary>Message 484 sets an actor onto another one: bind is a row of model_binds. Without a master it gets off. (modules/bind, OnActorBindInfoChanged)</summary>
    public static object?[] Seat(long rider, long master, int bind) => [484, rider, master, bind, null, true];

    /// <summary>What a boss says, channel 67: the line in the middle of the screen.</summary>
    public static object?[] Speech(long id, string name, string text) => [ChatMessage, 67, $" [link type=\"npc\" pid=\"{id}\" text=\"{name}\"] ", text, null]; // share/link_creater, GetNpcLink

    /// <summary>A large line in the middle of the screen: 59 yellow, 60 red, 61 green (addons/GameAlert, which takes the time out of the text and the rest as HTML).</summary>
    public static object?[] Warning(string color, string text) =>
        [ChatMessage, color switch { "yellow" => 59L, "green" => 61L, _ => 60L }, "", $"[duration 5000]<font size='34'>{text.Replace("<", "&lt;")}</font>", null];

    /// <summary>An actor makes a sound everybody near it hears. The pairs are number and value: 6 how far it reaches in metres, 3 how loud.</summary>
    public static object?[] Voice(long id, string sound) => [630, id, sound, 6, 65, 3, 1.0]; // combat/client/combat_system, PlayNewBeeSound

    /// <summary>The health of an actor from 0 to 1. At 0 it is dead.</summary>
    public static byte[] Health(long id, double part, bool fighting)
    {
        var p = new Props();
        p.Add(300, part);                                  // prop_num_cur_hp_rat
        p.Add(253, fighting);                              // prop_combat_state_fighting, also shows the health bar of an enemy
        if (part <= 0) p.Add(15, 1);                       // prop_base_dead
        return Update(id, p);
    }

    /// <summary>How much health an enemy has when it is whole (prop_num_result_hp_max), and which part of that is left.</summary>
    public static byte[] Vigour(long id, double most, double part) { var p = new Props(); p.Add(304, (long)most); p.Add(300, part); return Update(id, p); }

    /// <summary>Standing up on the spot: full health and no longer dead. The client's figure leaves its state "dead" when property 15 changes.</summary>
    public static byte[] Risen(long id)
    {
        var p = new Props();
        p.Add(300, 1.0);
        p.Add(253, false);
        p.Add(15, 0);
        return Update(id, p);
    }

    /// <summary>
    /// The values of message 348 (combat/server/combat_system): who, whom, immune, missed, critical, focused (without it the client writes that the target has seen through the blow), the change of health, kind (1 a skill, 2 a buff, 3 a passive, 5 a
    /// thing, 6 something that flies) and id of the source, how much of a heal was too much, the change of qi, time and direction of a heavy hit, what shields took (buff, who gave it,
    /// how much, one after the other), what it took of a golden shell, the skill it has broken off, the number of the process, the effect, and whether the client shows its huge number for
    /// special attacks. That one knows no critical hits and adds up those of the same process.
    /// The four and the last must be real booleans: for the client a 0 means "yes", and it shows no damage or only huge numbers. No process is nil for the same reason.
    /// A negative damage is a heal.
    /// </summary>
    public static object?[] HitMessage(long from, long to, double damage, int source, int effect, bool critical = false, bool buff = false, (int Tid, long From, double Amount)[]? absorbed = null, double dent = 0, int kind = 0,
        bool immune = false, Combat.Jolt? jolt = null, bool focused = true, long broken = 0, double over = 0)
        => [CombatResult, from, to, immune, false, critical, focused, -damage, kind > 0 ? kind : buff ? 2 : 1, source, over, 0, jolt?.Time ?? 0, jolt is null ? 0 : jolt.Way,
            absorbed is { Length: > 0 } ? new LuaTable([.. absorbed.SelectMany(a => new object?[] { a.Tid, a.From, a.Amount })]) : null, dent > 0 ? -Math.Round(dent) : 0, broken, null, effect, false];

    /// <summary>The golden shell of a boss: prop_combat_endure_max, _cur, and whether it is whole (_bar_state).</summary>
    public static byte[] Shell(long id, double now, double most, bool whole) { var p = new Props(); p.Add(285, (long)Math.Round(most)); p.Add(284, Math.Round(now)); p.Add(282, whole); return Update(id, p); }

    /// <summary>Whether somebody hides: prop_base_stealth. The client shows friends as a shade and others not at all.</summary>
    public static byte[] Stealth(long id, bool on) { var p = new Props(); p.Add(20, on ? 1 : 0); return Update(id, p); }

    /// <summary>What the shields of a player still take: prop_num_cur_shield.</summary>
    public static byte[] Shield(long id, double left) { var p = new Props(); p.Add(299, (long)Math.Ceiling(left)); return Update(id, p); }

    /// <summary>
    /// Difficulty: of the dungeon an NPC stands in, 0 in the open world, 255 for a player (prop_npc_difficulty, 88). From it the client takes how long a boss
    /// announces a skill (see <see cref="Combat.SingAt"/>), whether it marks the ground, and the row of its table ai_data.
    /// </summary>
    static byte[] Frame(long id, byte type, int templateId, Props p, int difficulty = 255)
    {
        var blob = p.ToArray();
        var f = new byte[14 + blob.Length];
        BinaryPrimitives.WriteInt64LittleEndian(f, id);
        f[8] = type;
        f[9] = (byte)difficulty;
        BinaryPrimitives.WriteInt32LittleEndian(f.AsSpan(10), templateId);
        blob.CopyTo(f, 14);
        return f;
    }

    public static byte[] EnterFinish(long pid)
    {
        var f = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(f, pid);
        return f;
    }

    /// <summary>
    /// Another actor walks to a position (STC_PROTOCOL_MOVE_POS, read from the client's decoder at 140173A50).
    /// `from` is where it is now, speed is in units per second.
    /// </summary>
    /// <param name="ground">It walks on the ground and straight on, forward (switch 2, without it the client moves the actor but has no direction, 1322, to show a move for). Without it the client moves the actor through everything and takes it for one in the air, which has no moves for walking (140173155).</param>
    /// <param name="sideways">The client works out from where it looks whether it walks forward, back or to a side (switch 8, 1401720AA). Players do, enemies look where they go.</param>
    public static byte[] MoveTo(long id, Place from, Place to, double speed, bool ground = false, bool sideways = false)
    {
        static short Yaw(double v) => (short)Math.Clamp(v, -360, 360);
        var f = new byte[75];
        var s = f.AsSpan();
        MoveHead(s, id, from);
        BinaryPrimitives.WriteInt64LittleEndian(s[31..], (long)to.X);
        BinaryPrimitives.WriteInt64LittleEndian(s[39..], (long)to.Y);
        BinaryPrimitives.WriteInt64LittleEndian(s[47..], (long)to.Z);
        BinaryPrimitives.WriteInt64LittleEndian(s[55..], Yaw(to.Face));
        BinaryPrimitives.WriteInt16LittleEndian(s[63..], (short)Math.Clamp(speed, 1, short.MaxValue));
        // i16 0, then u16 switches: 0x20 skips the "may move" check, no path finding
        BinaryPrimitives.WriteUInt16LittleEndian(s[67..], (ushort)(!ground ? 0x20 : Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) < 1 ? 4 : 4 | 2 | (sideways ? 8 : 0)));
        // u8 way (1 always looks for a path, 2 never, 0 if something is in between), path index -1 = none, u8 0
        s[69] = (byte)(ground ? 2 : 0);
        BinaryPrimitives.WriteInt32LittleEndian(s[70..], -1);
        return f;
    }

    /// <summary>The own character walks to a place, and the client looks for the way there (way 1, see <see cref="MoveTo"/>).</summary>
    public static byte[] Lead(long id, Place from, Place to, double speed) { var f = MoveTo(id, from, to, speed, true); f[69] = 1; return f; }

    /// <summary>
    /// Somebody is moved by a blow, also the own character (the format of <see cref="MoveTo"/>, with the switches the client uses for it itself in modules/combat, plus 0x20:
    /// whoever is stunned or lies on the ground is moved as well). The speed is the one at the start, and the pull changes it by so much in every second. Ground: along the floor.
    /// </summary>
    public static byte[] Shove(long id, Place from, Place to, double speed, double pull, bool ground)
    {
        var f = MoveTo(id, from, to, speed);
        BinaryPrimitives.WriteInt16LittleEndian(f.AsSpan(65), (short)Math.Clamp(pull, short.MinValue, short.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(67), (ushort)(1 | 8 | 0x20 | (ground ? 4 : 0x10)));
        f[69] = 2;
        return f;
    }

    /// <summary>
    /// Somebody flies to a place in a curve (STC_PROTOCOL_MOVE_JUMP_POS, decoder 14016FF20): where to, how long and how high, then switches, 1 through whatever is in the way
    /// and 2 without turning round, and a name that is always empty here.
    /// </summary>
    public static byte[] Fling(long id, Place from, Place to, int ms, int height)
    {
        var f = new byte[75];
        var s = f.AsSpan();
        MoveHead(s, id, from);
        foreach (var (i, v) in new[] { to.X, to.Y, to.Z, from.Face }.Index()) BinaryPrimitives.WriteInt64LittleEndian(s[(31 + 8 * i)..], (long)v);
        BinaryPrimitives.WriteInt32LittleEndian(s[63..], Math.Max(16, ms));
        BinaryPrimitives.WriteInt32LittleEndian(s[67..], height);
        s[71] = 3;
        return f;
    }

    /// <summary>Somebody stops where he is (STC_PROTOCOL_MOVE_STOP, 140174400).</summary>
    public static byte[] Halt(long id, Place at)
    {
        var f = new byte[32];
        MoveHead(f, id, at);
        return f;
    }

    /// <summary>
    /// Something draws somebody along, who can still walk against it (STC_PROTOCOL_MOVE_PASSIVE, decoder 1401760A0, reckoned in 140160C40): the direction, or by how much it is off
    /// the way to the actor that draws, then the speed there and upwards in percent of 500 units a second, below 0 the other way, and until when. Without a time it ends.
    /// </summary>
    public static byte[] Drift(long id, Place at, double yaw, long toward, double speed, double up, int ms)
    {
        var f = new byte[53];
        var s = f.AsSpan();
        MoveHead(s, id, at);
        BinaryPrimitives.WriteInt16LittleEndian(s[31..], (short)Math.IEEERemainder(yaw, 360));
        BinaryPrimitives.WriteInt64LittleEndian(s[33..], toward);
        BinaryPrimitives.WriteInt16LittleEndian(s[41..], (short)Math.Clamp(speed, -1000, 1000));
        BinaryPrimitives.WriteInt16LittleEndian(s[43..], (short)Math.Clamp(up, -1000, 1000));
        BinaryPrimitives.WriteInt64LittleEndian(s[45..], ms > 0 ? Moment + ms : 0);
        return f;
    }

    /// <summary>What holds somebody, see <see cref="Fight"/>: numbers of properties, and how strongly.</summary>
    public static byte[] Held(long id, IEnumerable<(int Property, long Level)> all) { var p = new Props(); foreach (var (property, level) in all) p.Add(property, level); return Update(id, p); }
    /// <summary>Somebody flinches after a hard blow (276), or is pushed away (277): prop_combat_state_heavy_hit and _hit_back.</summary>
    public static byte[] Reels(long id, int property, bool on) { var p = new Props(); p.Add(property, on); return Update(id, p); }

    /// <summary>
    /// Left and right mouse button in turn: whoever does that so many times in this time gets free (modules/control/control_qte). The client tells it with 416. With kind 4
    /// it only shows that nothing helps. Then the end of it.
    /// </summary>
    public static object?[] Struggle(int kind, int times, int ms) => kind == Useless ? [622, kind] : [622, kind, "", times, ms, false];
    public static object?[] StruggleOver(int kind) => [377, kind];
    public const int LeftRight = 1, Useless = 4, Freed = 416;

    /// <summary>
    /// The name of a player as the chat expects it, from the client's GetPlayerLink. The menu of the name offers an invitation to a guild
    /// only if the link says guildID 0 (addons/ChatBox/ChatBoxMsgLine), so a player without a guild needs it as well. Null leaves it out.
    /// </summary>
    public static string PlayerLink(LuaTable actor, Guilds.Badge? guild = null)
    {
        static string Escape(string s)
        {
            var t = new StringBuilder();
            foreach (char ch in s) t.Append(ch is '[' or ' ' or '\'' or '"' or '\\' or ']' ? $"\\{(int)ch:000}" : ch);
            return t.ToString();
        }
        string of = guild is null ? "" : $" guildID=\"{guild.Id}\" guildName=\"{Escape(guild.Name)}\"";
        return $" [link type=\"player\" pid=\"{actor["pid"]}\" name=\"{Escape(actor["prop_base_name"] as string ?? "")}\" vocation=\"{actor["prop_base_vocation"] ?? 0L}\" gid=\"1\"{of}] ";
    }

    /// <summary>Removes actors: a plain list of i64 ids.</summary>
    public static byte[] Leave(IReadOnlyCollection<long> ids)
    {
        var f = new byte[ids.Count * 8];
        int o = 0;
        foreach (long id in ids) { BinaryPrimitives.WriteInt64LittleEndian(f.AsSpan(o), id); o += 8; }
        return f;
    }

    /// <summary>
    /// Requests of the client about what it hears of others, none needs an answer here:
    /// 5 how much it wants to hear of one actor (i64 id, i32 filter, 6 bytes about its own state), only a way to save traffic.
    /// 6 where the listed actors are (i32 kind, i32 count, i64 ids). It asks every 1.6 s for all that are more than 100 m away.
    /// 7 how the listed actors move (i32 count, i64 ids), once for each that has come closer than that.
    /// The server tells everybody who sees an actor about each of its moves, however far away, so the client knows both already.
    /// </summary>
    public static bool IsSightRequest(int type, ReadOnlySpan<byte> p)
    {
        static bool Lists(ReadOnlySpan<byte> p, int at) => p.Length >= at + 4 && p.Length == at + 4 + 8L * BinaryPrimitives.ReadUInt32LittleEndian(p[at..]);
        return type switch
        {
            ClientFilter => p.Length == 18,
            ClientAskPlaces => Lists(p, 4),
            ClientAskMoves => Lists(p, 0),
            _ => false
        };
    }

    /// <summary>The client's own clock value back, then the server time in milliseconds.</summary>
    public static byte[] TimeReply(byte[] request)
    {
        var f = new byte[12];
        request.AsSpan(0, Math.Min(4, request.Length)).CopyTo(f);
        BinaryPrimitives.WriteInt64LittleEndian(f.AsSpan(4), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return f;
    }
}

/// <summary>Property block: u16 = property id | value type shifted by 12 bits, then the value.</summary>
sealed class Props
{
    readonly MemoryStream _s = new();

    void Head(int id, int type)
    {
        if (id is <= 0 or > 0xFFF) throw new ArgumentOutOfRangeException(nameof(id));
        Span<byte> b = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)(id | type << 12));
        _s.Write(b);
    }

    public void Add(int id, long v)
    {
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(b, v);
        if (v == (sbyte)v) { Head(id, 3); _s.Write(b[..1]); }
        else if (v == (short)v) { Head(id, 4); _s.Write(b[..2]); }
        else if (v == (int)v) { Head(id, 5); _s.Write(b[..4]); }
        else { Head(id, 6); _s.Write(b); }
    }

    public void Add(int id, bool v) => Head(id, v ? 2 : 1);

    public void Add(int id, double v)
    {
        Head(id, 7);
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteDoubleLittleEndian(b, v);
        _s.Write(b);
    }

    public void AddVector(int id, float x, float y, float z, float w)
    {
        Head(id, 8);
        Span<byte> b = stackalloc byte[4];
        foreach (var f in (ReadOnlySpan<float>)[x, y, z, w]) { BinaryPrimitives.WriteSingleLittleEndian(b, f); _s.Write(b); }
    }

    public void Add(int id, string v) => AddStringBytes(id, Encoding.UTF8.GetBytes(v));

    public void AddStringBytes(int id, byte[] raw)
    {
        Sized(id, 9, raw);
        _s.WriteByte(0); // the client writes its string end here
    }

    public void Add(int id, LText v) => Sized(id, 12, Pickle.Pack(v));

    public void Add(int id, LuaTable v) => Sized(id, 12, Pickle.Pack(v));

    void Sized(int id, int type, byte[] raw)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, raw.Length);
        if (raw.Length <= 0xFF) { Head(id, type); _s.Write(b[..1]); }
        else if (raw.Length <= 0xFFFF) { Head(id, type + 1); _s.Write(b[..2]); }
        else { Head(id, type + 2); _s.Write(b); }
        _s.Write(raw);
    }

    public byte[] ToArray() => _s.ToArray();
}
