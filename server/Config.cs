using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// What the owner of a server may want to change, from data/server.json. Without the file everything stays as it is here.
/// server.example.json in the project folder explains the entries. start.ps1 reads the same file, so both follow the same simple rules:
/// JSON, and lines that begin with // are comments.
/// </summary>
sealed record Config
{
    public const string FileName = "server.json";

    public string ServerName { get; init; } = "CloudriseReborn";
    public string RealmName { get; init; } = "CloudriseReborn";
    public int Port { get; init; } = 8001;
    public int LoginPort { get; init; } // 0: Port + 100
    public bool Lan { get; init; }
    [JsonIgnore] public bool Internet { get; init; } // only from the command line, never from the file
    public string Address { get; init; } = "";
    public bool Passwords { get; init; }
    public bool Registration { get; init; } = true;
    public int MaxPlayers { get; init; } = 1000;
    public bool ShopPage { get; init; } = true; // the shop management starts along with the server, on 127.0.0.1
    public Rate Rates { get; init; } = new();
    public Mall Shop { get; init; } = new();
    public AuctionRules Auction { get; init; } = new();
    public GearRules Gear { get; init; } = new();
    public CoinMerchants Merchants { get; init; } = new();
    public Professions Crafting { get; init; } = new();
    public GuildRates Guild { get; init; } = new();

    /// <summary>How fast guilds grow. The limit of a day is the client's own, it shows how much is left of it.</summary>
    public sealed record GuildRates
    {
        public double Experience { get; init; } = 1;
        public double Tokens { get; init; } = 1;
        public int DailyExperience { get; init; } = 5000;
    }

    public Homestead Housing { get; init; } = new();

    /// <summary>What a plot costs in silver. The client shows its own prices, which are these, and does not let anybody buy with less.</summary>
    public sealed record Homestead
    {
        public long FirstPrice { get; init; } = 200_000;
        public long NextPrice { get; init; } = 50_000; // after giving a plot back
    }

    public Copies Dungeons { get; init; } = new();
    public BossRules Bosses { get; init; } = new();

    /// <summary>Our own rules for the bosses of the dungeons and of the open world.</summary>
    public sealed record BossRules
    {
        public double Health { get; init; } = 1; // factor
        public bool ByDifficulty { get; init; } = true; // each form of a dungeon as strong as in the original, by the levels of the client
        public bool World { get; init; } = true; // whether there are bosses in the open world
        public bool Walls { get; init; } = true; // whether a wall of light shows how far the place of a boss fight reaches, see Fight.Arena.cs
        public int ReturnMinutes { get; init; } = 20; // as players of the original wrote. Only those come back by themselves
        public string Music { get; init; } = ""; // for the fights whose file names none, such as "event:/bgm/2_2/bgm_temp_swhx_judabosszhandou". Without it the music of the area plays
    }

    public EnemyRules Enemies { get; init; } = new();
    public EventRules Events { get; init; } = new();

    /// <summary>The events of the open world, see <see cref="HeroicEvents"/>. The client only knows what they are about, so all of this is our own.</summary>
    public sealed record EventRules
    {
        public bool Enabled { get; init; } = true;
        /// <summary>How many are open on a map at the same time, how long each waits for players, and how long it takes until another one follows.</summary>
        public int Open { get; init; } = 3;
        public double Minutes { get; init; } = 15;
        public double PauseSeconds { get; init; } = 60;
        /// <summary>Factor for the health of their enemies, and how much of it each further player adds.</summary>
        public double Health { get; init; } = 1;
        public double PerPlayer { get; init; } = 0.5;
        /// <summary>How many levels below an event one may be.</summary>
        public int LevelsBelow { get; init; } = 10;
        /// <summary>Factors for what an event gives: the experience of a quest and money by its level. Tokens: how many Cloudrise Tokens, twice as many for the strong ones.</summary>
        public double Experience { get; init; } = 0.5;
        public double Money { get; init; } = 1;
        public int Tokens { get; init; } = 5;
    }

    /// <summary>Whether skills, buffs and passives follow the programs of the client, see Fight.Stage.cs. Without that they only do what its tables say.</summary>
    public bool SkillPrograms { get; init; } = true;
    /// <summary>Whether the clients hear how the programs change their skills: time, cost, cooldown. Without it they show and check what is in their tables.</summary>
    public bool ShareRows { get; init; } = true;

    /// <summary>Whether a click on a travel point of the same map lets the player walk or ride there by himself, as in the original. Without it he is there at once.</summary>
    public bool WalkToTravelPoints { get; init; } = true;

    /// <summary>Whether the skills of a class come one after the other with the level of the character and with quests, as in the original. Otherwise all of them are there from the start.</summary>
    public bool SkillsByLevel { get; init; } = true;

    /// <summary>What the rules find wrong with a player is only written into the log, as for administrators. For an evening with people one knows, and to find rules that are too strict for the real game.</summary>
    public bool TrustPlayers { get; init; }

    /// <summary>The way a map changed before 27 December 2026: the client loses its own character and gets a new one. A way back in case the new one (<see cref="World.NextScene"/>) causes trouble.</summary>
    public bool RebuildFigure { get; init; }

    /// <summary>Whether ordinary enemies attack those who come near, how far they see compared with the usual, whether they walk about, and whether their skills follow the
    /// programs of the client (see <see cref="Fight.UsePrograms"/>). Damage: how hard they and the bosses hit compared with the usual.</summary>
    public sealed record EnemyRules
    {
        public double Damage { get; init; } = 1;
        public bool Attack { get; init; } = true;
        public double Sight { get; init; } = 1;
        public bool Stroll { get; init; } = true;
        public bool Programs { get; init; } = true;
        /// <summary>Whether players who have not chosen themselves see the lines of the encounter files that say what to do, see Game.Warnings.cs.</summary>
        public bool Warnings { get; init; }
        public double Elite { get; init; } = 3; // health of those the client calls elite or boss, compared with ordinary ones. Our own numbers, and only outside of dungeons
        public double Boss { get; init; } = 10;
        public double HealthOf(int rank) => rank switch { 2 => Boss, 1 => Elite, _ => 1 };
    }

    /// <summary>The battle companions. Level: how strong they are, by the table of the client, 160 is what the original gave everybody since version 2.0. Strength makes more or less of it.
    /// FromLevel: from which level on a character has them. Groups: who can be chosen, the three of the Western version are 5, 7 and 8.</summary>
    public sealed record Companions
    {
        public bool On { get; init; } = true;
        public int Level { get; init; } = 160;
        /// <summary>Their level counts only up to the equipment a difficulty is made for. Off: it counts in full, except in story.</summary>
        public bool Fit { get; init; } = true;
        public double Strength { get; init; } = 1;
        public int FromLevel { get; init; } = 30;
        public int[] Groups { get; init; } = Western;
        static readonly int[] Western = [5, 7, 8]; // always the same one, so that two untouched settings are equal
    }

    /// <summary>The copies of the dungeons. Our own rules, except that the client names the group sizes that fullGroups asks for.</summary>
    public sealed record Copies
    {
        public int KeepMinutes { get; init; } = 10; // how long an empty one stays as it is
        public int LeaveSeconds { get; init; } = 60; // for whoever is no longer in the group
        public int MostCopies { get; init; } = 200;
        public bool FullGroups { get; init; } = true;
        /// <summary>Ordinary enemies: how many groups wait on each 100 meters of the way to a boss (before it if the way is unknown) and how many are in one. 0 groups leave only the bosses.</summary>
        public int Groups { get; init; } = 3;
        public int GroupSize { get; init; } = 3;
        /// <summary>How many players the group finder puts together. 0 takes the numbers of the client (10, or 20 for the large dungeons), a small server may want fewer.</summary>
        public int FinderPlayers { get; init; }
        /// <summary>Everybody gets the loot of a dungeon boss once in the time the client names for it: a day or a week. Off: every time.</summary>
        public bool LootLimits { get; init; } = true;
        /// <summary>Whether equipment counts only up to the level the dungeon is made for. In story it always does.</summary>
        public bool FitEquipment { get; init; }
        public Companions Companions { get; init; } = new();
    }

    /// <summary>Gathering. These are our own rules, the original ones ran on the server of the game.</summary>
    public sealed record Professions
    {
        public double GatherSeconds { get; init; } = 3;
        public int GatherAmount { get; init; } = 1;
        public double RegrowSeconds { get; init; } = 60; // until the same player can use the same node again
        public double RarePercent { get; init; } = 5;
        public int NodesPerKind { get; init; } = 3;
        public bool ReputationRecipes { get; init; } = true; // merchants sell the scrolls the original gave for reputation
    }

    /// <summary>The merchants for Dew coins and what world bosses give. The client names merchant, place and currency, but no price: those are our own.</summary>
    public sealed record CoinMerchants
    {
        public bool Enabled { get; init; } = true;
        /// <summary>Factor for all their prices.</summary>
        public double Prices { get; init; } = 1;
    }

    public sealed record Rate
    {
        public double Experience { get; init; } = 1;
        public double Money { get; init; } = 1;
        public double Drops { get; init; } = 1;
    }

    /// <summary>The shop window. The goods stand in their own file, see <see cref="CloudriseReborn.Mall"/>. The coins belong to the account and are only for the game.</summary>
    public sealed record Mall
    {
        public bool Enabled { get; init; } = true;
        public int StartCoins { get; init; } = 2000;
        public int QuestCoins { get; init; } = 5;
        public int EnemyCoins { get; init; }
    }

    /// <summary>
    /// The auction house. Deposit, tax and the most offers are what the client itself has in its table global_config and shows to the players,
    /// so change them only if you accept that its numbers no longer match. The other two are our own.
    /// </summary>
    public sealed record AuctionRules
    {
        public bool Enabled { get; init; } = true;
        public int DepositMin { get; init; } = 10;
        public double DepositRate12Hours { get; init; } = 0.01;
        public double DepositRate24Hours { get; init; } = 0.02;
        public double DepositRate48Hours { get; init; } = 0.04;
        public double TaxRate { get; init; } = 0.05;
        public int MostListings { get; init; } = 50;
        /// <summary>A bid near the end moves the end to at least this many minutes from now.</summary>
        public int ExtendMinutes { get; init; } = 10;
        /// <summary>How long what comes by letter from the house waits to be taken.</summary>
        public int LetterDays { get; init; } = 365;

        internal bool Sensible => DepositMin is >= 0 and <= 1_000_000 && MostListings is >= 0 and <= 1000 && ExtendMinutes is >= 0 and <= 1440 && LetterDays is >= 1 and <= 3650
            && new[] { DepositRate12Hours, DepositRate24Hours, DepositRate48Hours, TaxRate }.All(r => r is >= 0 and <= 1);
    }

    /// <summary>
    /// Strengthening and wear of equipment. The client knows prices and materials, but neither a chance nor when something wears out: those are our own rules.
    /// It tells the players that strengthening binds the piece.
    /// </summary>
    public sealed record GearRules
    {
        /// <summary>In percent. If it fails, silver and material are gone and the piece stays as it was.</summary>
        public double StrengthenChance { get; init; } = 100;
        /// <summary>How much durability everything worn loses when an enemy defeats the player, in percent.</summary>
        public double WearOnDeath { get; init; } = 5;
        /// <summary>Whether pieces that are strengthened, enchanted or get a gem are bound to the character.</summary>
        public bool BindOnUpgrade { get; init; } = true;
        /// <summary>Whether equipment from the bosses of dungeons is bound to whoever gets it.</summary>
        public bool BindBossLoot { get; init; } = true;
        /// <summary>Whether grocers sell simple gems and stones for strengthening, and take the crystals of hard dungeons. No merchant of the original did, but without it they have no other source.</summary>
        public bool SellSupplies { get; init; } = true;
    }

    /// <summary>What the running server uses.</summary>
    public static Config Now { get => Used.Now; set => Used.Now = value; }
    static readonly Setting<Config> Used = new(new());

    [JsonIgnore] public int ShopPageAt => Math.Min(Port + 200, 65535);
    [JsonIgnore] public int LoginAt => LoginPort == 0 ? Port + 100 : LoginPort;
    [JsonIgnore] public IPAddress ListenOn => !Lan && !Internet ? IPAddress.Loopback : Address == "" ? IPAddress.Any : IPAddress.Parse(Address);

    // A settings file must never open the server to other computers on its own.
    // Keep the password requirement of a configured LAN even on a local start.
    public Config ForStart(bool lan, bool accounts, bool internet = false) => lan && internet
        ? throw new InvalidDataException("--lan and --internet cannot be used together")
        : (this with
        {
            Lan = lan,
            Internet = internet,
            Address = lan || internet ? Address : "",
            Passwords = Passwords || Lan || lan || internet || accounts
        }).Checked();

    public long Money(long amount) => (long)Math.Round(amount * Rates.Money);

    static readonly JsonSerializerOptions Rules = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    /// <summary>Throws <see cref="InvalidDataException"/> with a text for the owner if something is wrong. A typing error must not go unnoticed.</summary>
    public static Config Parse(string text)
    {
        Config c;
        try { c = JsonSerializer.Deserialize<Config>(Regex.Replace(text, @"(?m)^\s*//.*$", ""), Rules) ?? throw new JsonException("empty"); }
        catch (JsonException e) { throw new InvalidDataException($"{FileName} cannot be read{(e.LineNumber is { } line ? $", line {line + 1}" : "")}{(e.Path is { Length: > 2 } path ? $", entry {path[2..]}" : "")}: {e.Message}"); }
        return c.Checked();
    }

    public Config Checked()
    {
        static void Need(bool ok, string what) { if (!ok) throw new InvalidDataException($"{FileName}: {what}"); }
        foreach (var (key, name) in new[] { ("serverName", ServerName), ("realmName", RealmName) })
            Need(name is { Length: >= 1 and <= 32 } && !string.IsNullOrWhiteSpace(name) && !name.Any(ch => char.IsControl(ch) || ":[]{}\"\\".Contains(ch)), $"{key} needs 1 to 32 characters, without : [ ] {{ }} \" and \\");
        Need(Auction is { Sensible: true }, "auction has a value out of range: rates 0 to 1, mostListings up to 1000, letterDays 1 to 3650");
        Need(Gear is not null && new[] { Gear.StrengthenChance, Gear.WearOnDeath }.All(p => p is >= 0 and <= 100), "strengthenChance and wearOnDeath under gear must be between 0 and 100");
        Need(Guild is { Experience: >= 0 and <= 100, Tokens: >= 0 and <= 100, DailyExperience: >= 0 and <= 10_000_000 }, "guild has a value out of range: experience and tokens 0 to 100, dailyExperience up to 10000000");
        Need(Port is >= 1024 and <= 65535, "port must be between 1024 and 65535");
        Need(LoginAt is >= 1024 and <= 65535 && LoginAt != Port, "loginPort must be between 1024 and 65535 and differ from port");
        Need(Address == "" || (Lan || Internet) && IPAddress.TryParse(Address, out var a) && a.ToString() == Address && Program.IsPrivate(a), "address must be an address of the home network and needs lan: true");
        Need(MaxPlayers is >= 1 and <= 5000, "maxPlayers must be between 1 and 5000");
        Need(Rates is not null && new[] { Rates.Experience, Rates.Money, Rates.Drops }.All(r => r is >= 0 and <= 100), "rates must be between 0 and 100");
        Need(Shop is not null && new[] { Shop.StartCoins, Shop.QuestCoins, Shop.EnemyCoins }.All(n => n is >= 0 and <= 1_000_000), "the coins under shop must be between 0 and 1000000");
        Need(Crafting is { GatherSeconds: >= 0 and <= 60, GatherAmount: >= 1 and <= 99, RegrowSeconds: >= 0 and <= 86_400, RarePercent: >= 0 and <= 100, NodesPerKind: >= 1 and <= CloudriseReborn.Crafting.MostNodes },
            "crafting needs gatherSeconds 0 to 60, gatherAmount 1 to 99, regrowSeconds 0 to 86400, rarePercent 0 to 100 and nodesPerKind 1 to 6");
        Need(Housing is { FirstPrice: >= 0 and <= 1_000_000_000, NextPrice: >= 0 and <= 1_000_000_000 }, "housing needs firstPrice and nextPrice between 0 and 1000000000");
        Need(Dungeons is { KeepMinutes: >= 1 and <= 1440, LeaveSeconds: >= 0 and <= 3600, MostCopies: >= 1 and <= 5000, Groups: >= 0 and <= 6, GroupSize: >= 1 and <= 5, FinderPlayers: >= 0 and <= 20 }, "dungeons needs keepMinutes 1 to 1440, leaveSeconds 0 to 3600, mostCopies 1 to 5000, groups 0 to 6, groupSize 1 to 5 and finderPlayers 0 to 20");
        Need(Dungeons.Companions is { Level: >= 1 and <= 270, Strength: >= 0.1 and <= 20, FromLevel: >= 1 and <= 100, Groups: { Length: <= 20 } },
            "dungeons.companions needs level 1 to 270, strength 0.1 to 20, fromLevel 1 to 100 and at most 20 groups");
        Need(Enemies is { Sight: >= 0.1 and <= 5, Damage: >= 0 and <= 100, Elite: >= 0.1 and <= 100, Boss: >= 0.1 and <= 100 }, "enemies needs sight 0.1 to 5, damage 0 to 100, elite and boss 0.1 to 100");
        Need(Events is { Open: >= 1 and <= 10, Minutes: >= 1 and <= 1440, PauseSeconds: >= 0 and <= 86_400, Health: >= 0.01 and <= 100, PerPlayer: >= 0 and <= 10, LevelsBelow: >= 0 and <= 100,
                Experience: >= 0 and <= 100, Money: >= 0 and <= 100, Tokens: >= 0 and <= 1000 },
            "events needs open 1 to 10, minutes 1 to 1440, pauseSeconds 0 to 86400, health 0.01 to 100, perPlayer 0 to 10, levelsBelow 0 to 100, experience and money 0 to 100 and tokens 0 to 1000");
        Need(Merchants is { Prices: >= 0.01 and <= 100 }, "merchants needs prices between 0.01 and 100");
        Need(Bosses is { Health: >= 0.01 and <= 100, ReturnMinutes: >= 1 and <= 1440 }, "bosses needs health 0.01 to 100 and returnMinutes 1 to 1440");
        Need(Bosses.Music == "" || Choreography.IsMusic(Bosses.Music), "the music of the bosses is the name of a sound, such as event:/bgm/...");
        return this;
    }

    public static Config Load(string dataDir)
    {
        var file = Path.Combine(dataDir, FileName);
        return File.Exists(file) ? Parse(File.ReadAllText(file)) : new();
    }
}
