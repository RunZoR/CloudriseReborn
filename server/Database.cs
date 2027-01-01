using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace CloudriseReborn;

/// <summary>
/// The characters in an SQLite file, next to the accounts (see <see cref="Accounts"/>), in tables that people can read and change with a program such as DB Browser for SQLite (docs/DATABASE.md).
/// One thread writes. The game only leaves the changes here and never waits for the disk. Changes of the same character that come
/// before the next writing replace each other, and each writing is one transaction: after a crash the file is as it was after one of them.
/// </summary>
sealed class Database : IStorage
{
    /// <summary>Only what belongs to players. Data of the world (quests, NPCs, loot, shops) stays apart, so that either can be replaced without the other.</summary>
    public const string FileName = "players.db";
    const int Corrupt = 11, NotADatabase = 26, Busy = 5, Locked = 6, Constraint = 19;
    static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100), AfterError = TimeSpan.FromSeconds(1), CopyEvery = TimeSpan.FromHours(1);

    /// <summary>
    /// The steps from an empty file to the tables of today. The file knows how many it has (PRAGMA user_version), the rest runs at the start after a copy
    /// was made. A step that has been published is never changed, a new one goes to the end.
    /// </summary>
    internal static readonly string[] Steps = [First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth, Ninth, Tenth, Eleventh, Twelfth, Thirteenth, Fourteenth, Fifteenth, Sixteenth, Sockets, DungeonClaims, Cutscenes, BiographyTables, ReputationTables, AccountBankTable, OnlineTime, AccountPortraits, ModerationTables, BiographyMarks, CollectionTables];

    // Collections, see Collectibles: most belong to one character, some to all of an account. Experience counts from the first level on.
    const string CollectionTables = """
        CREATE TABLE character_collections (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            collection_id INTEGER NOT NULL,
            level         INTEGER NOT NULL CHECK (level > 0),
            experience    INTEGER NOT NULL CHECK (experience >= 0),
            since         TEXT    NOT NULL,
            PRIMARY KEY (character_id, collection_id)
        ) STRICT;
        CREATE TABLE account_collections (
            account       TEXT    NOT NULL REFERENCES account_shop (account) ON DELETE CASCADE,
            collection_id INTEGER NOT NULL,
            level         INTEGER NOT NULL CHECK (level > 0),
            experience    INTEGER NOT NULL CHECK (experience >= 0),
            since         TEXT    NOT NULL,
            PRIMARY KEY (account, collection_id)
        ) STRICT;
        """;

    // The time online at which a character took the step a biography counts from, see Biographies.Note.
    const string BiographyMarks = """
        CREATE TABLE character_biography_marks (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            biography_id INTEGER NOT NULL,
            online_ms    INTEGER NOT NULL,
            PRIMARY KEY (character_id, biography_id)
        ) STRICT;
        """;

    const string OnlineTime = "ALTER TABLE characters ADD COLUMN online_ms INTEGER NOT NULL DEFAULT 0 CHECK (online_ms >= 0);";

    const string AccountPortraits = """
        CREATE TABLE account_portraits (
            account TEXT NOT NULL REFERENCES account_shop(account) ON DELETE CASCADE,
            portrait_id INTEGER NOT NULL,
            PRIMARY KEY (account, portrait_id)
        );
        """;

    // What players report, and who may not write in the chat, see Moderation. Reports stay when a character is deleted, but only for a time.
    const string ModerationTables = """
        CREATE TABLE player_reports (
            id               INTEGER PRIMARY KEY AUTOINCREMENT,
            reported_at      TEXT    NOT NULL,
            reporter_id      INTEGER NOT NULL,
            reporter_name    TEXT    NOT NULL,
            reporter_account TEXT    NOT NULL COLLATE NOCASE,
            target_id        INTEGER NOT NULL,
            target_name      TEXT    NOT NULL,
            target_account   TEXT    NOT NULL COLLATE NOCASE,
            reason           TEXT    NOT NULL,
            content          TEXT    NOT NULL DEFAULT '',
            closed_at        TEXT,
            closed_by        TEXT
        ) STRICT;
        CREATE INDEX player_reports_by_reporter ON player_reports (reporter_account, reported_at);
        CREATE TABLE account_mutes (
            account  TEXT NOT NULL COLLATE NOCASE PRIMARY KEY,
            until    TEXT NOT NULL,
            muted_by TEXT NOT NULL,
            muted_at TEXT NOT NULL
        ) STRICT;
        """;

    // What the characters of an account share. It stays when one of them is deleted.
    const string AccountBankTable = """
        CREATE TABLE account_bank_items (
            account         TEXT    NOT NULL COLLATE NOCASE,
            slot            INTEGER NOT NULL CHECK (slot BETWEEN 1 AND 1000),
            uid             INTEGER,
            item_id         INTEGER NOT NULL,
            count           INTEGER NOT NULL DEFAULT 1 CHECK (count > 0),
            bound           INTEGER NOT NULL DEFAULT 0 CHECK (bound IN (0, 1)),
            basic_values    TEXT,
            random_values   TEXT,
            strength_level  INTEGER NOT NULL DEFAULT 0 CHECK (strength_level BETWEEN 0 AND 100),
            wear            INTEGER NOT NULL DEFAULT 0 CHECK (wear BETWEEN 0 AND 100000),
            enchant_item    INTEGER NOT NULL DEFAULT 0 CHECK (enchant_item >= 0),
            gems            TEXT    NOT NULL DEFAULT '',
            PRIMARY KEY (account, slot)
        ) STRICT;
        """;

    // Points with the factions, and the chapters (kind 0) and biographies (kind 1) that have already given theirs.
    const string ReputationTables = """
        CREATE TABLE character_reputations (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            faction_id   INTEGER NOT NULL,
            points       INTEGER NOT NULL CHECK (points >= 0),
            PRIMARY KEY (character_id, faction_id)
        ) STRICT;
        CREATE TABLE character_reputation_rewards (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            kind         INTEGER NOT NULL CHECK (kind IN (0, 1)),
            source_id    INTEGER NOT NULL,
            PRIMARY KEY (character_id, kind, source_id)
        ) STRICT;
        """;

    // The biographies played to the end or running, the quests done in the current run, and those of the day in this week.
    const string BiographyTables = """
        CREATE TABLE character_biographies (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            biography_id INTEGER NOT NULL,
            finished     INTEGER NOT NULL DEFAULT 0 CHECK (finished >= 0),
            running      INTEGER NOT NULL DEFAULT 0 CHECK (running IN (0, 1)),
            PRIMARY KEY (character_id, biography_id)
        ) STRICT;
        CREATE TABLE character_biography_steps (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            quest_id     INTEGER NOT NULL,
            PRIMARY KEY (character_id, quest_id)
        ) STRICT;
        CREATE TABLE character_biography_weeks (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            week         INTEGER NOT NULL,
            finished     INTEGER NOT NULL CHECK (finished >= 0),
            last_day     INTEGER NOT NULL,
            PRIMARY KEY (character_id, week)
        ) STRICT;
        """;

    const string Cutscenes = """
        CREATE TABLE character_cutscenes (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            cutscene_id  INTEGER NOT NULL,
            PRIMARY KEY (character_id, cutscene_id)
        ) STRICT;
        """;

    const string DungeonClaims = """
        CREATE TABLE character_dungeon_loot (
            character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE ON UPDATE CASCADE,
            map INTEGER NOT NULL,
            difficulty INTEGER NOT NULL,
            source INTEGER NOT NULL,
            period INTEGER NOT NULL,
            PRIMARY KEY (character_id, map, difficulty, source)
        ) STRICT;
        """;

    // The gems in the sockets of a piece, the item of each one: "67110865,0".
    static string Sockets => string.Concat(new[] { "character_items", "letter_items", "auctions", "guild_bank_items" }.Select(table => $"ALTER TABLE {table} ADD COLUMN gems TEXT NOT NULL DEFAULT '';\n"));

    // The profession level and the experience within it.
    const string Fourteenth = """
        ALTER TABLE characters ADD COLUMN life_level INTEGER NOT NULL DEFAULT 1 CHECK (life_level BETWEEN 1 AND 100);
        ALTER TABLE characters ADD COLUMN life_exp INTEGER NOT NULL DEFAULT 0 CHECK (life_exp >= 0);
        """;

    const string First = """
        CREATE TABLE accounts (
            name            TEXT    NOT NULL COLLATE NOCASE PRIMARY KEY CHECK (length(name) BETWEEN 2 AND 32),
            role            TEXT    NOT NULL DEFAULT 'player' CHECK (role IN ('player', 'admin')),
            banned          INTEGER NOT NULL DEFAULT 0 CHECK (banned IN (0, 1)),
            created_at      TEXT    NOT NULL,
            password_salt   TEXT    NOT NULL,
            password_hash   TEXT    NOT NULL,
            password_rounds INTEGER NOT NULL CHECK (password_rounds > 0)
        ) STRICT;
        CREATE TABLE characters (
            id            INTEGER PRIMARY KEY,
            account       TEXT    NOT NULL,
            slot          INTEGER NOT NULL,
            name          TEXT    NOT NULL CHECK (length(name) > 0),
            class         INTEGER NOT NULL,
            level         INTEGER NOT NULL DEFAULT 1 CHECK (level >= 1),
            experience    INTEGER NOT NULL DEFAULT 0 CHECK (experience >= 0),
            money         INTEGER NOT NULL DEFAULT 0 CHECK (money >= 0),
            map           INTEGER NOT NULL DEFAULT 0,
            x             REAL    NOT NULL DEFAULT 0,
            y             REAL    NOT NULL DEFAULT 0,
            z             REAL    NOT NULL DEFAULT 0,
            direction     REAL    NOT NULL DEFAULT 0,
            equipment_set INTEGER NOT NULL DEFAULT 9,
            saved_at      TEXT    NOT NULL
        ) STRICT;
        CREATE INDEX characters_account ON characters (account);
        CREATE TABLE character_items (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            place         INTEGER NOT NULL,
            slot          INTEGER NOT NULL CHECK (slot >= 1),
            item_id       INTEGER NOT NULL,
            count         INTEGER NOT NULL DEFAULT 1 CHECK (count >= 1),
            bound         INTEGER NOT NULL DEFAULT 0 CHECK (bound IN (0, 1)),
            uid           INTEGER,
            basic_values  TEXT CHECK (basic_values IS NULL OR json_valid(basic_values)),
            random_values TEXT CHECK (random_values IS NULL OR json_valid(random_values)),
            PRIMARY KEY (character_id, place, slot)
        ) STRICT;
        CREATE TABLE character_waiting_items (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            position      INTEGER NOT NULL,
            item_id       INTEGER NOT NULL,
            count         INTEGER NOT NULL CHECK (count >= 1),
            PRIMARY KEY (character_id, position)
        ) STRICT;
        CREATE TABLE character_equipment_sets (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            number        INTEGER NOT NULL,
            name          TEXT    NOT NULL,
            short_name    TEXT    NOT NULL,
            PRIMARY KEY (character_id, number)
        ) STRICT;
        CREATE TABLE character_quests (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            quest_id      INTEGER NOT NULL,
            status        TEXT    NOT NULL CHECK (status IN ('accepted', 'ready', 'done')),
            goals_reached INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (character_id, quest_id)
        ) STRICT;
        CREATE TABLE character_properties (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            name          TEXT    NOT NULL,
            value         ANY     NOT NULL,
            PRIMARY KEY (character_id, name)
        ) STRICT;
        CREATE TABLE imported_files (
            name          TEXT NOT NULL PRIMARY KEY,
            imported_at   TEXT NOT NULL
        ) STRICT;
        """;
    // shop_coins is empty until the character first enters a world with a shop, then it gets the starting coins.
    const string Second = """
        ALTER TABLE characters ADD COLUMN shop_coins INTEGER CHECK (shop_coins >= 0);
        CREATE TABLE character_exteriors (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            exterior_id   INTEGER NOT NULL,
            price         INTEGER NOT NULL DEFAULT 0 CHECK (price >= 0),
            bought_at     TEXT    NOT NULL DEFAULT (datetime('now')),
            worn_slot     INTEGER,
            PRIMARY KEY (character_id, exterior_id)
        ) STRICT;
        """;
    const string Third = """
        CREATE TABLE character_mounts (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            mount_id      INTEGER NOT NULL,
            unlocked_at   TEXT    NOT NULL DEFAULT (datetime('now')),
            favourite     INTEGER NOT NULL DEFAULT 0 CHECK (favourite IN (0, 1)),
            PRIMARY KEY (character_id, mount_id)
        ) STRICT;
        """;
    /// <summary>
    /// Coins, clothes and mounts belong to the account instead of the character. The starting coins count once: what each character spent is taken from its starting coins first,
    /// so whatever it had beyond them was earned and stays. What two characters had bought both is paid once. The price of a mount was not kept, it shows as missing coins.
    /// </summary>
    const string Fourth = """
        CREATE TABLE account_shop (
            account       TEXT    NOT NULL PRIMARY KEY,
            coins         INTEGER NOT NULL CHECK (coins >= 0)
        ) STRICT;
        CREATE TABLE account_exteriors (
            account       TEXT    NOT NULL,
            exterior_id   INTEGER NOT NULL,
            price         INTEGER NOT NULL DEFAULT 0 CHECK (price >= 0),
            bought_at     TEXT    NOT NULL DEFAULT (datetime('now')),
            PRIMARY KEY (account, exterior_id)
        ) STRICT;
        CREATE TABLE account_mounts (
            account       TEXT    NOT NULL,
            mount_id      INTEGER NOT NULL,
            unlocked_at   TEXT    NOT NULL DEFAULT (datetime('now')),
            PRIMARY KEY (account, mount_id)
        ) STRICT;
        CREATE TABLE character_outfits (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            slot          INTEGER NOT NULL,
            exterior_id   INTEGER NOT NULL,
            PRIMARY KEY (character_id, slot)
        ) STRICT;
        CREATE TABLE character_favourite_mounts (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            mount_id      INTEGER NOT NULL,
            PRIMARY KEY (character_id, mount_id)
        ) STRICT;
        INSERT INTO account_exteriors (account, exterior_id, price, bought_at)
            SELECT c.account, e.exterior_id, max(e.price), min(e.bought_at) FROM character_exteriors e JOIN characters c ON c.id = e.character_id GROUP BY c.account, e.exterior_id;
        INSERT INTO account_mounts (account, mount_id, unlocked_at)
            SELECT c.account, m.mount_id, min(m.unlocked_at) FROM character_mounts m JOIN characters c ON c.id = m.character_id GROUP BY c.account, m.mount_id;
        INSERT INTO character_outfits (character_id, slot, exterior_id)
            SELECT character_id, worn_slot, min(exterior_id) FROM character_exteriors WHERE worn_slot > 0 AND character_id IN (SELECT id FROM characters) GROUP BY character_id, worn_slot;
        INSERT INTO character_favourite_mounts (character_id, mount_id)
            SELECT character_id, mount_id FROM character_mounts WHERE favourite = 1 AND character_id IN (SELECT id FROM characters);
        WITH each_one AS (
            SELECT c.account, c.shop_coins AS coins,
                max(coalesce((SELECT sum(e.price) FROM character_exteriors e WHERE e.character_id = c.id), 0), start_coins() - c.shop_coins) AS used
            FROM characters c WHERE c.shop_coins IS NOT NULL
        ), twice AS (
            SELECT c.account, sum(e.price) - max(e.price) AS price FROM character_exteriors e JOIN characters c ON c.id = e.character_id GROUP BY c.account, e.exterior_id
        )
        INSERT INTO account_shop (account, coins)
            SELECT o.account, sum(o.coins - max(0, start_coins() - o.used))
                + max(0, start_coins() - sum(o.used) + coalesce((SELECT sum(t.price) FROM twice t WHERE t.account = o.account), 0))
            FROM each_one o GROUP BY o.account;
        DROP TABLE character_exteriors;
        DROP TABLE character_mounts;
        ALTER TABLE characters DROP COLUMN shop_coins;
        """;
    // Whether an administrator let the character fly without the quest.
    const string Fifth = "ALTER TABLE characters ADD COLUMN may_fly INTEGER NOT NULL DEFAULT 0 CHECK (may_fly IN (0, 1));";
    const string Sixth = "ALTER TABLE characters ADD COLUMN preferences BLOB;";
    // The view is only for people who look into the file.
    const string Seventh = """
        CREATE TABLE character_contacts (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            contact_id    INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            relation      TEXT    NOT NULL CHECK (relation IN ('friend', 'requested', 'ignored')),
            since         TEXT    NOT NULL DEFAULT (datetime('now')),
            PRIMARY KEY (character_id, contact_id),
            CHECK (character_id <> contact_id)
        ) STRICT;
        CREATE INDEX character_contacts_contact ON character_contacts (contact_id);
        CREATE VIEW contacts_by_name AS
            SELECT a.name AS character, c.relation, b.name AS contact, c.since
            FROM character_contacts c JOIN characters a ON a.id = c.character_id JOIN characters b ON b.id = c.contact_id;
        """;
    const string Eighth = """
        CREATE TABLE letters (
            id            INTEGER PRIMARY KEY,
            recipient_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            sender_id     INTEGER REFERENCES characters (id) ON DELETE SET NULL ON UPDATE CASCADE,
            sender_name   TEXT    NOT NULL,
            kind          TEXT    NOT NULL DEFAULT 'system' CHECK (kind IN ('player', 'system')),
            title         TEXT    NOT NULL,
            content       TEXT    NOT NULL DEFAULT '',
            money         INTEGER NOT NULL DEFAULT 0 CHECK (money >= 0),
            price         INTEGER NOT NULL DEFAULT 0 CHECK (price >= 0),
            paid          INTEGER NOT NULL DEFAULT 0 CHECK (paid IN (0, 1)),
            read          INTEGER NOT NULL DEFAULT 0 CHECK (read IN (0, 1)),
            sent_at       TEXT    NOT NULL DEFAULT (datetime('now')),
            expires_at    TEXT    NOT NULL DEFAULT (datetime('now', '+30 days'))
        ) STRICT;
        CREATE INDEX letters_recipient ON letters (recipient_id);
        CREATE INDEX letters_sender ON letters (sender_id);
        CREATE INDEX letters_expires ON letters (expires_at);
        CREATE TABLE letter_items (
            letter_id     INTEGER NOT NULL REFERENCES letters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            slot          INTEGER NOT NULL CHECK (slot BETWEEN 1 AND 8),
            item_id       INTEGER NOT NULL,
            count         INTEGER NOT NULL DEFAULT 1 CHECK (count >= 1),
            bound         INTEGER NOT NULL DEFAULT 0 CHECK (bound IN (0, 1)),
            uid           INTEGER,
            basic_values  TEXT CHECK (basic_values IS NULL OR json_valid(basic_values)),
            random_values TEXT CHECK (random_values IS NULL OR json_valid(random_values)),
            PRIMARY KEY (letter_id, slot)
        ) STRICT;
        CREATE VIEW letters_by_name AS
            SELECT l.id, c.name AS recipient, l.sender_name AS sender, l.kind, l.title, l.money, l.price, l.paid, l.read,
                (SELECT count(*) FROM letter_items i WHERE i.letter_id = l.id) AS items, l.sent_at, l.expires_at
            FROM letters l JOIN characters c ON c.id = l.recipient_id;
        """;
    // The auction house. No foreign keys: the server does not delete a character that offers or bids, and a lot must not vanish when somebody edits the file by hand.
    const string Ninth = """
        CREATE TABLE auctions (
            id            INTEGER PRIMARY KEY,
            seller_id     INTEGER NOT NULL,
            seller_name   TEXT    NOT NULL,
            item_id       INTEGER NOT NULL,
            count         INTEGER NOT NULL DEFAULT 1 CHECK (count >= 1),
            uid           INTEGER,
            basic_values  TEXT CHECK (basic_values IS NULL OR json_valid(basic_values)),
            random_values TEXT CHECK (random_values IS NULL OR json_valid(random_values)),
            start_price   INTEGER NOT NULL CHECK (start_price >= 1),
            buyout_price  INTEGER NOT NULL DEFAULT 0 CHECK (buyout_price >= 0),
            deposit       INTEGER NOT NULL DEFAULT 0 CHECK (deposit >= 0),
            bidder_id     INTEGER NOT NULL DEFAULT 0,
            bidder_name   TEXT    NOT NULL DEFAULT '',
            bid           INTEGER NOT NULL DEFAULT 0 CHECK (bid >= 0),
            anonymous     INTEGER NOT NULL DEFAULT 0 CHECK (anonymous IN (0, 1)),
            created_at    TEXT    NOT NULL DEFAULT (datetime('now')),
            ends_at       TEXT    NOT NULL DEFAULT (datetime('now', '+1 day'))
        ) STRICT;
        CREATE INDEX auctions_seller ON auctions (seller_id);
        CREATE INDEX auctions_ends ON auctions (ends_at);
        """;
    /// <summary>The rights of a rank in the order of the client's numbers, 1 to 10. The last three belong to things that do not exist here yet.</summary>
    static readonly string[] Rights = ["may_change_ranks", "may_invite", "may_remove", "may_speak", "may_write_notice", "may_write_recruitment", "may_write_memos", "may_use_abilities", "may_manage_land", "may_start_activities"];
    // The leader is the member with rank 1.
    const string Tenth = """
        CREATE TABLE guilds (
            id            INTEGER PRIMARY KEY,
            name          TEXT    NOT NULL COLLATE NOCASE UNIQUE CHECK (length(name) > 0),
            hobby         INTEGER NOT NULL DEFAULT 4 CHECK (hobby BETWEEN 1 AND 7),
            recruitment   TEXT    NOT NULL DEFAULT '',
            notice        TEXT    NOT NULL DEFAULT '',
            founded_at    TEXT    NOT NULL DEFAULT (datetime('now'))
        ) STRICT;
        CREATE TABLE guild_ranks (
            guild_id              INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            rank                  INTEGER NOT NULL CHECK (rank BETWEEN 1 AND 10),
            name                  TEXT    NOT NULL,
            position              INTEGER NOT NULL CHECK (position BETWEEN 1 AND 10),
            usable                INTEGER NOT NULL DEFAULT 1 CHECK (usable IN (0, 1)),
            may_change_ranks      INTEGER NOT NULL DEFAULT 0 CHECK (may_change_ranks IN (0, 1)),
            may_invite            INTEGER NOT NULL DEFAULT 0 CHECK (may_invite IN (0, 1)),
            may_remove            INTEGER NOT NULL DEFAULT 0 CHECK (may_remove IN (0, 1)),
            may_speak             INTEGER NOT NULL DEFAULT 1 CHECK (may_speak IN (0, 1)),
            may_write_notice      INTEGER NOT NULL DEFAULT 0 CHECK (may_write_notice IN (0, 1)),
            may_write_recruitment INTEGER NOT NULL DEFAULT 0 CHECK (may_write_recruitment IN (0, 1)),
            may_write_memos       INTEGER NOT NULL DEFAULT 0 CHECK (may_write_memos IN (0, 1)),
            may_use_abilities     INTEGER NOT NULL DEFAULT 0 CHECK (may_use_abilities IN (0, 1)),
            may_manage_land       INTEGER NOT NULL DEFAULT 0 CHECK (may_manage_land IN (0, 1)),
            may_start_activities  INTEGER NOT NULL DEFAULT 0 CHECK (may_start_activities IN (0, 1)),
            PRIMARY KEY (guild_id, rank)
        ) STRICT;
        CREATE TABLE guild_members (
            guild_id      INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            character_id  INTEGER NOT NULL UNIQUE REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            rank          INTEGER NOT NULL CHECK (rank BETWEEN 1 AND 10),
            memo          TEXT    NOT NULL DEFAULT '',
            joined_at     TEXT    NOT NULL DEFAULT (datetime('now')),
            PRIMARY KEY (guild_id, character_id)
        ) STRICT;
        CREATE TABLE guild_applications (
            guild_id      INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            applied_at    TEXT    NOT NULL DEFAULT (datetime('now')),
            PRIMARY KEY (guild_id, character_id)
        ) STRICT;
        CREATE INDEX guild_applications_character ON guild_applications (character_id);
        CREATE VIEW guild_members_by_name AS
            SELECT g.name AS guild, c.name AS member, coalesce(r.name, m.rank) AS rank, m.memo, m.joined_at
            FROM guild_members m JOIN guilds g ON g.id = m.guild_id JOIN characters c ON c.id = m.character_id
                LEFT JOIN guild_ranks r ON r.guild_id = m.guild_id AND r.rank = m.rank;
        """;

    // Professions: the learned recipes and the pocket materials.
    const string Eleventh = """
        CREATE TABLE character_recipes (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            recipe_id     INTEGER NOT NULL,
            crafted       INTEGER NOT NULL DEFAULT 0 CHECK (crafted >= 0),
            next_at       INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (character_id, recipe_id)
        ) STRICT;
        CREATE TABLE character_materials (
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            material_id   INTEGER NOT NULL,
            count         INTEGER NOT NULL CHECK (count > 0),
            PRIMARY KEY (character_id, material_id)
        ) STRICT;
        """;

    /// <summary>What has been done to a piece of equipment. The same three columns wherever a piece can be.</summary>
    static string Twelfth => string.Concat(new[] { "character_items", "letter_items", "auctions" }.Select(table => $"""
        ALTER TABLE {table} ADD COLUMN strength_level INTEGER NOT NULL DEFAULT 0 CHECK (strength_level BETWEEN 0 AND 100);
        ALTER TABLE {table} ADD COLUMN wear INTEGER NOT NULL DEFAULT 0 CHECK (wear BETWEEN 0 AND 100000);
        ALTER TABLE {table} ADD COLUMN enchant_item INTEGER NOT NULL DEFAULT 0 CHECK (enchant_item >= 0);

        """));
    /// <summary>Level, abilities, tasks of the week and the bank of a guild. Days are written as year-month-day.</summary>
    const string Thirteenth = """
        ALTER TABLE guilds ADD COLUMN level INTEGER NOT NULL DEFAULT 1 CHECK (level BETWEEN 1 AND 100);
        ALTER TABLE guilds ADD COLUMN exp INTEGER NOT NULL DEFAULT 0 CHECK (exp >= 0);
        ALTER TABLE guilds ADD COLUMN tokens INTEGER NOT NULL DEFAULT 0 CHECK (tokens >= 0);
        ALTER TABLE guilds ADD COLUMN day TEXT NOT NULL DEFAULT '';
        ALTER TABLE guilds ADD COLUMN day_exp INTEGER NOT NULL DEFAULT 0 CHECK (day_exp >= 0);
        ALTER TABLE guilds ADD COLUMN week TEXT NOT NULL DEFAULT '';
        ALTER TABLE guilds ADD COLUMN activity INTEGER NOT NULL DEFAULT 0 CHECK (activity >= 0);
        ALTER TABLE guilds ADD COLUMN activity_kind INTEGER NOT NULL DEFAULT 1 CHECK (activity_kind IN (1, 2));
        ALTER TABLE guilds ADD COLUMN next_activity_kind INTEGER NOT NULL DEFAULT 0 CHECK (next_activity_kind IN (0, 1, 2));
        ALTER TABLE guild_members ADD COLUMN week_points INTEGER NOT NULL DEFAULT 0 CHECK (week_points >= 0);
        ALTER TABLE guild_members ADD COLUMN seen_day TEXT NOT NULL DEFAULT '';
        CREATE TABLE guild_abilities (
            guild_id    INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            ability_id  INTEGER NOT NULL,
            bought_at   TEXT    NOT NULL DEFAULT (datetime('now')),
            ends_at     TEXT,
            PRIMARY KEY (guild_id, ability_id)
        ) STRICT;
        CREATE TABLE guild_ability_votes (
            guild_id      INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            ability_id    INTEGER NOT NULL,
            PRIMARY KEY (guild_id, character_id, ability_id)
        ) STRICT;
        CREATE TABLE guild_tasks (
            guild_id  INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            task_id   INTEGER NOT NULL,
            count     INTEGER NOT NULL CHECK (count >= 0),
            PRIMARY KEY (guild_id, task_id)
        ) STRICT;
        CREATE TABLE guild_bank_rights (
            guild_id   INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            rank       INTEGER NOT NULL CHECK (rank BETWEEN 1 AND 10),
            page       INTEGER NOT NULL CHECK (page BETWEEN 1 AND 100),
            may_store  INTEGER NOT NULL DEFAULT 0 CHECK (may_store IN (0, 1)),
            may_take   INTEGER NOT NULL DEFAULT 0 CHECK (may_take IN (0, 1)),
            PRIMARY KEY (guild_id, rank, page)
        ) STRICT;
        INSERT INTO guild_bank_rights (guild_id, rank, page, may_store, may_take) SELECT g.id, r.value, 1, 1, r.value < 4 FROM guilds g, json_each('[2, 3, 4, 5]') r;
        CREATE TABLE guild_bank_items (
            guild_id        INTEGER NOT NULL REFERENCES guilds (id) ON DELETE CASCADE ON UPDATE CASCADE,
            page            INTEGER NOT NULL CHECK (page BETWEEN 1 AND 100),
            slot            INTEGER NOT NULL CHECK (slot BETWEEN 1 AND 60),
            uid             INTEGER,
            item_id         INTEGER NOT NULL,
            count           INTEGER NOT NULL DEFAULT 1 CHECK (count > 0),
            bound           INTEGER NOT NULL DEFAULT 0 CHECK (bound IN (0, 1)),
            basic_values    TEXT,
            random_values   TEXT,
            strength_level  INTEGER NOT NULL DEFAULT 0 CHECK (strength_level BETWEEN 0 AND 100),
            wear            INTEGER NOT NULL DEFAULT 0 CHECK (wear BETWEEN 0 AND 100000),
            enchant_item    INTEGER NOT NULL DEFAULT 0 CHECK (enchant_item >= 0),
            PRIMARY KEY (guild_id, page, slot)
        ) STRICT;
        """;
    /// <summary>The home of an account. Island 0: it was given back, what belongs to it waits for the next plot.</summary>
    const string Fifteenth = """
        CREATE TABLE homes (
            id          INTEGER PRIMARY KEY,
            account     TEXT    NOT NULL COLLATE NOCASE UNIQUE,
            planet      INTEGER NOT NULL CHECK (planet >= 1),
            island      INTEGER NOT NULL CHECK (island BETWEEN 0 AND 20),
            name        TEXT    NOT NULL,
            owner_id    INTEGER REFERENCES characters (id) ON DELETE SET NULL ON UPDATE CASCADE,
            owner_name  TEXT    NOT NULL,
            bought_at   TEXT    NOT NULL DEFAULT (datetime('now')),
            level       INTEGER NOT NULL DEFAULT 1 CHECK (level BETWEEN 1 AND 10),
            land_level  INTEGER NOT NULL DEFAULT 1 CHECK (land_level BETWEEN 1 AND 3),
            is_public   INTEGER NOT NULL DEFAULT 1 CHECK (is_public IN (0, 1)),
            music       TEXT    NOT NULL DEFAULT '',
            last_piece  INTEGER NOT NULL DEFAULT 0 CHECK (last_piece >= 0),
            pond        TEXT    NOT NULL DEFAULT ''
        ) STRICT;
        CREATE UNIQUE INDEX homes_plot ON homes (planet, island) WHERE island > 0;
        CREATE INDEX homes_owner ON homes (owner_id);
        CREATE TABLE home_stock (
            home_id  INTEGER NOT NULL REFERENCES homes (id) ON DELETE CASCADE ON UPDATE CASCADE,
            kind     TEXT    NOT NULL CHECK (kind IN ('resource', 'facility', 'object', 'essence', 'recipe')),
            id       INTEGER NOT NULL,
            count    INTEGER NOT NULL CHECK (count >= 0),
            PRIMARY KEY (home_id, kind, id)
        ) STRICT;
        CREATE TABLE home_soils (
            home_id     INTEGER NOT NULL REFERENCES homes (id) ON DELETE CASCADE ON UPDATE CASCADE,
            soil        INTEGER NOT NULL CHECK (soil BETWEEN 1 AND 4),
            seed_id     INTEGER NOT NULL,
            essence_id  INTEGER NOT NULL DEFAULT 0,
            planted_ms  INTEGER NOT NULL,
            watered     INTEGER NOT NULL DEFAULT 0 CHECK (watered >= 0),
            watered_ms  INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (home_id, soil)
        ) STRICT;
        CREATE TABLE home_guests (
            home_id       INTEGER NOT NULL REFERENCES homes (id) ON DELETE CASCADE ON UPDATE CASCADE,
            character_id  INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            name          TEXT    NOT NULL,
            class         INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (home_id, character_id)
        ) STRICT;
        CREATE INDEX home_guests_character ON home_guests (character_id);
        CREATE TABLE home_furniture (
            home_id    INTEGER NOT NULL REFERENCES homes (id) ON DELETE CASCADE ON UPDATE CASCADE,
            piece      INTEGER NOT NULL CHECK (piece >= 1),
            object_id  INTEGER NOT NULL,
            parent     INTEGER NOT NULL DEFAULT 0,
            x          REAL    NOT NULL,
            y          REAL    NOT NULL,
            z          REAL    NOT NULL,
            w          REAL    NOT NULL DEFAULT 0,
            turn_x     REAL    NOT NULL DEFAULT 0,
            turn_y     REAL    NOT NULL DEFAULT 0,
            turn_z     REAL    NOT NULL DEFAULT 0,
            scale      REAL    NOT NULL DEFAULT 1,
            on_wall    INTEGER NOT NULL DEFAULT 0 CHECK (on_wall IN (0, 1)),
            state      TEXT    NOT NULL DEFAULT '',
            is_model   INTEGER NOT NULL DEFAULT 0 CHECK (is_model IN (0, 1)),
            links      TEXT    NOT NULL DEFAULT '',
            PRIMARY KEY (home_id, piece)
        ) STRICT;
        CREATE TABLE home_plans (
            home_id   INTEGER NOT NULL REFERENCES homes (id) ON DELETE CASCADE ON UPDATE CASCADE,
            kind      INTEGER NOT NULL CHECK (kind BETWEEN 0 AND 4),
            slot      INTEGER NOT NULL CHECK (slot >= 1),
            name      TEXT    NOT NULL,
            saved_at  TEXT    NOT NULL,
            pond      TEXT    NOT NULL DEFAULT '',
            pieces    TEXT    NOT NULL,
            PRIMARY KEY (home_id, kind, slot)
        ) STRICT;
        """;
    const string Sixteenth = """
        CREATE TABLE character_residence_tasks (
            character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE ON UPDATE CASCADE,
            task_id INTEGER NOT NULL,
            day_number INTEGER NOT NULL,
            progress INTEGER NOT NULL CHECK (progress >= 0),
            claimed INTEGER NOT NULL CHECK (claimed IN (0,1)),
            PRIMARY KEY (character_id, task_id)
        ) STRICT;
        """;
    static readonly string[] OfHomes = ["home_stock", "home_soils", "home_guests", "home_furniture", "home_plans"];

    static readonly string[] OfGuilds = ["guild_ranks", "guild_members", "guild_applications", "guild_abilities", "guild_ability_votes", "guild_tasks", "guild_bank_rights", "guild_bank_items"];
    static object?[] Columns(CloudriseReborn.Upgrade? u) => [(long)(u?.Strength ?? 0), (long)(u?.Wear ?? 0), (long)(u?.Enchant ?? 0), u?.Gems ?? ""];
    static CloudriseReborn.Upgrade Upgraded(object?[] row, int from) => CloudriseReborn.Upgrade.From(new LuaTable(row[from], row[from + 1], row[from + 2], row[from + 3]));

    static readonly string[] Children = ["character_reputations", "character_reputation_rewards", "character_dungeon_loot", "character_cutscenes", "character_biographies", "character_biography_steps", "character_biography_weeks", "character_biography_marks", "home_guests", "guild_members", "guild_applications", "guild_ability_votes", "character_items", "character_waiting_items", "character_equipment_sets", "character_quests", "character_properties", "character_outfits", "character_favourite_mounts", "character_contacts",
        "character_recipes", "character_materials", "character_residence_tasks"];

    readonly string _dir;
    readonly SqliteConnection _read, _write; // the second one belongs to the writing thread
    readonly Lock _reading = new();
    readonly Thread _writer;

    public Database(string dir)
    {
        _dir = Path.GetFullPath(dir);
        _write = Ready(_dir, true);
        try
        {
            // Another program may have deleted a character without what belongs to it. The next one with this id must not get that.
            foreach (var table in Children) Do(_write, $"DELETE FROM {table} WHERE character_id NOT IN (SELECT id FROM characters)");
            Do(_write, "DELETE FROM character_contacts WHERE contact_id NOT IN (SELECT id FROM characters) OR relation = 'requested' AND since < datetime('now', '-30 days')");
            Do(_write, "DELETE FROM letters WHERE recipient_id NOT IN (SELECT id FROM characters)");
            Do(_write, "UPDATE letters SET sender_id = NULL WHERE sender_id NOT IN (SELECT id FROM characters)");
            Do(_write, "DELETE FROM letter_items WHERE letter_id NOT IN (SELECT id FROM letters)");
            foreach (var table in OfGuilds) Do(_write, $"DELETE FROM {table} WHERE guild_id NOT IN (SELECT id FROM guilds)");
            foreach (var table in OfHomes) Do(_write, $"DELETE FROM {table} WHERE home_id NOT IN (SELECT id FROM homes)");
            Do(_write, "UPDATE homes SET owner_id = NULL WHERE owner_id NOT IN (SELECT id FROM characters)");
            Do(_write, "DELETE FROM guild_applications WHERE applied_at < datetime('now', '-30 days')");
            Do(_write, "DELETE FROM guilds WHERE id NOT IN (SELECT guild_id FROM guild_members)"); // its last member was deleted
            _read = Open(PathIn(_dir));
        }
        catch { _write.Dispose(); throw; }
        _writer = new Thread(WriteAll) { IsBackground = true, Name = "Datenbank" };
        _writer.Start();
    }

    /// <summary>Opens the database with the tables of today, whatever state it was in. Commands on the console may do this at the same time as the server.</summary>
    public static SqliteConnection Ready(string dir, bool isServer = false)
    {
        using var alone = Alone(dir);
        Prepare(dir, isServer);
        var c = Open(PathIn(dir));
        try
        {
            Do(c, "PRAGMA journal_mode = WAL");
            Upgrade(c, dir, Steps);
            return c;
        }
        catch { c.Dispose(); throw; }
    }

    /// <summary>Whether there is a database, or a copy from which it comes back.</summary>
    public static bool Exists(string dir) => File.Exists(PathIn(dir)) || Copies(dir).Length > 0;
    static string[] Copies(string dir) => Directory.Exists(BackupIn(dir)) ? Directory.GetFiles(BackupIn(dir), FileName, SearchOption.AllDirectories) : [];

    // Keep this file in place: deleting it would let two processes lock different files.
    static FileStream Alone(string dir)
    {
        Directory.CreateDirectory(dir);
        long start = Environment.TickCount64;
        while (true)
            try { return new FileStream(Path.Combine(dir, "players.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException e) when ((e.HResult & 0xFFFF) is 11 or 32 or 33)
            {
                if (Environment.TickCount64 - start >= 30_000) throw new IOException("The database is busy.", e);
                Thread.Sleep(20);
            }
    }

    /// <summary>Every step is done completely or not at all.</summary>
    public static void Upgrade(SqliteConnection c, string dir, string[] steps)
    {
        long version = Number(c, "PRAGMA user_version");
        if (version >= steps.Length) return;
        c.CreateFunction("start_coins", () => StartCoins(dir)); // for step 4
        if (version > 0)
        {
            Copy(dir, Path.Combine(BackupIn(dir), $"vor-version-{steps.Length}", FileName));
            Program.Log($"Upgrading the database from version {version} to {steps.Length}, the backup from before is in backup/vor-version-{steps.Length}");
        }
        for (; version < steps.Length; version++)
        {
            using var t = c.BeginTransaction();
            Do(c, steps[version]);
            Do(c, $"PRAGMA user_version = {version + 1}");
            t.Commit();
        }
    }

    /// <summary>From the settings next to the database: a command on the console can do the upgrade before the server reads them.</summary>
    static long StartCoins(string dir)
    {
        try { return Config.Load(dir).Shop.StartCoins; } catch (InvalidDataException) { return Config.Now.Shop.StartCoins; }
    }

    static string PathIn(string dir) => Path.Combine(dir, FileName);
    static string BackupIn(string dir) => Path.Combine(dir, "backup");

    public static SqliteConnection Open(string file, bool create = true)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = file, Pooling = false, ForeignKeys = true, DefaultTimeout = 3,
            Mode = create ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite,
        }.ToString());
        try
        {
            c.Open();
            Do(c, "PRAGMA synchronous = FULL"); // a finished transaction survives a power cut
            return c;
        }
        catch { c.Dispose(); throw; }
    }

    // ---- a damaged or missing file, and copies ----

    enum Condition { Good, Empty, Damaged }

    static Condition Examine(string file)
    {
        if (!File.Exists(file) || new FileInfo(file).Length == 0) return Condition.Empty;
        try
        {
            using var c = Open(file, false);
            if (Rows(c, "PRAGMA quick_check(1)") is not [["ok"]]) return Condition.Damaged;
            long version = Number(c, "PRAGMA user_version");
            if (version > Steps.Length) throw new NotSupportedException($"{file} comes from a newer version of the server");
            return version == 0 ? Condition.Empty : Condition.Good;
        }
        catch (SqliteException e) when (e.SqliteErrorCode is Corrupt or NotADatabase) { return Condition.Damaged; } // any other error is not the file's fault
    }

    /// <summary>
    /// Puts the newest good copy in the place of a damaged or missing file. Throws <see cref="InvalidDataException"/> if the file is damaged and
    /// there is no copy, and then changes nothing. A command on the console must not do this under a running server.
    /// </summary>
    public static void Prepare(string dir, bool isServer)
    {
        Directory.CreateDirectory(dir);
        var file = PathIn(dir);
        var state = Examine(file);
        if (state == Condition.Good) return;
        var copy = Copies(dir).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault(f => Examine(f) == Condition.Good);
        if (copy is null)
        {
            if (state == Condition.Damaged) throw new InvalidDataException($"{FileName} is damaged and there is no readable backup. The file stays unchanged");
            return;
        }
        using var claim = isServer ? null : ServerStatus.Claim(dir);
        Program.Log($"WARNING: {FileName} {(state == Condition.Damaged ? "is damaged" : "is missing")}, using the backup from {File.GetLastWriteTime(copy):yyyy-MM-dd HH:mm}");
        var stamp = $".defekt-{DateTime.Now:yyyyMMdd-HHmmss-fff}";
        foreach (var end in new[] { "", "-wal", "-shm" }) if (File.Exists(file + end)) File.Move(file + end, file + stamp + end);
        File.Copy(copy, file + ".neu", true);
        File.Move(file + ".neu", file);
    }

    /// <summary>A complete copy, also while the server is running. An older one with this name is only replaced when the new one is finished.</summary>
    public static void Copy(string dir, string target)
    {
        if (!File.Exists(PathIn(dir))) return;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var fresh = target + ".neu";
        File.Delete(fresh);
        using (var c = Open(PathIn(dir), false)) Do(c, "VACUUM INTO @0", fresh);
        using (var f = new FileStream(fresh, FileMode.Open, FileAccess.ReadWrite)) f.Flush(true);
        File.Move(fresh, target, true);
    }

    // ---- changes that are not written yet ----

    /// <summary>What has changed for one character. Whole is a new character without its parts.</summary>
    sealed record Change(string? Account = null, LuaTable? Whole = null, bool Gone = false, LuaTable? Items = null, LuaTable? Quests = null,
        LuaTable? Place = null, LuaTable? Mall = null, LuaTable? Mounts = null, LuaTable? Preferences = null, LuaTable? Craft = null, LuaTable? Online = null, LuaTable? Collections = null)
    {
        public Change Then(Change later) => Gone ? this : later.Gone ? later
            : new(later.Account ?? Account, later.Whole ?? Whole, false, later.Items ?? Items, later.Quests ?? Quests, later.Place ?? Place,
                later.Mall ?? Mall, later.Mounts ?? Mounts, later.Preferences ?? Preferences, later.Craft ?? Craft, later.Online ?? Online, later.Collections ?? Collections);

        public static Change Part(string part, LuaTable value) => part switch
        {
            IStorage.ItemKey => new(Items: value),
            IStorage.QuestKey => new(Quests: value),
            IStorage.PlaceKey => new(Place: value),
            IStorage.MallKey => new(Mall: value),
            IStorage.MountKey => new(Mounts: value),
            IStorage.PreferenceKey => new(Preferences: value),
            IStorage.CraftKey => new(Craft: value),
            IStorage.OnlineKey => new(Online: value),
            IStorage.CollectionKey => new(Collections: value),
            _ => throw new ArgumentException(part),
        };

        public static Change New(string account, LuaTable actor)
        {
            var whole = new LuaTable();
            whole.Hash.AddRange(actor.Hash.Where(kv => !IStorage.Parts.Contains(kv.Key)));
            return new(account, whole, false, actor[IStorage.ItemKey] as LuaTable, actor[IStorage.QuestKey] as LuaTable, actor[IStorage.PlaceKey] as LuaTable,
                actor[IStorage.MallKey] as LuaTable, actor[IStorage.MountKey] as LuaTable, actor[IStorage.PreferenceKey] as LuaTable, actor[IStorage.CraftKey] as LuaTable, actor[IStorage.OnlineKey] as LuaTable, actor[IStorage.CollectionKey] as LuaTable);
        }
    }

    readonly object _gate = new(); // for all fields below
    Dictionary<long, Change> _pending = [], _writing = [];
    Dictionary<string, LuaTable> _pendingAccounts = [], _writingAccounts = [];
    Dictionary<(long Pid, long Other), string?> _pendingContacts = [], _writingContacts = []; // null: nothing any more
    Dictionary<long, Letter?> _pendingLetters = [], _writingLetters = []; // null: deleted
    Dictionary<long, Lot?> _pendingLots = [], _writingLots = []; // the same
    Dictionary<long, Guild?> _pendingGuilds = [], _writingGuilds = []; // null: dissolved
    Dictionary<long, Dictionary<(int Page, int Slot), Bag.Parcel>> _pendingBanks = [], _writingBanks = [];
    Dictionary<string, Dictionary<int, Bag.Parcel>> _pendingShared = new(StringComparer.OrdinalIgnoreCase), _writingShared = new(StringComparer.OrdinalIgnoreCase);
    Dictionary<long, Home> _pendingHomes = [], _writingHomes = [];
    internal int PendingChanges { get { lock (_gate) return _pendingShared.Count + _pendingHomes.Count + _pendingBanks.Count + _pending.Count + _pendingAccounts.Count + _pendingContacts.Count + _pendingLetters.Count + _pendingLots.Count + _pendingGuilds.Count; } }
    bool Waiting => PendingChanges > 0;
    bool Writing => _writingShared.Count + _writingHomes.Count + _writingBanks.Count + _writing.Count + _writingAccounts.Count + _writingContacts.Count + _writingLetters.Count + _writingLots.Count + _writingGuilds.Count > 0;
    int _together;
    bool _closing, _hurry, _ended;

    void Put(long pid, Change change)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: character {pid} was changed after the database was closed, this is no longer saved"); return; }
            _pending[pid] = _pending.TryGetValue(pid, out var earlier) ? earlier.Then(change) : change;
            Monitor.PulseAll(_gate);
        }
    }

    public void Add(string account, LuaTable actor) => Put((long)actor["pid"]!, Change.New(account, actor));
    public void Save(long pid, string part, LuaTable value) => Put(pid, Change.Part(part, value));
    public void SaveAccount(string account, LuaTable value)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: account {account} was changed after the database was closed, that is not saved any more"); return; }
            _pendingAccounts[account] = value;
            Monitor.PulseAll(_gate);
        }
    }
    public void SaveContact(long pid, long other, string? relation)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: the contacts of character {pid} were changed after the database was closed, that is not saved any more"); return; }
            _pendingContacts[(pid, other)] = relation;
            Monitor.PulseAll(_gate);
        }
    }
    public void SaveLetter(Letter letter) => PutLetter(letter.Id, letter);
    public void DeleteLetter(long id) => PutLetter(id, null);
    void PutLetter(long id, Letter? letter)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: letter {id} was changed after the database was closed, that is not saved any more"); return; }
            _pendingLetters[id] = letter;
            Monitor.PulseAll(_gate);
        }
    }
    public void SaveLot(Lot lot) => PutLot(lot.Id, lot);
    public void DeleteLot(long id) => PutLot(id, null);
    void PutLot(long id, Lot? lot)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: auction {id} was changed after the database was closed, that is not saved any more"); return; }
            _pendingLots[id] = lot;
            Monitor.PulseAll(_gate);
        }
    }
    public void SaveGuild(Guild guild) => PutGuild(guild.Id, guild);
    public void DeleteGuild(long id) => PutGuild(id, null);
    void PutGuild(long id, Guild? guild)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: guild {id} was changed after the database was closed, that is not saved any more"); return; }
            _pendingGuilds[id] = guild;
            Monitor.PulseAll(_gate);
        }
    }
    public void SaveGuildBank(long id, Dictionary<(int Page, int Slot), Bag.Parcel> items)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: the bank of guild {id} was changed after the database was closed, that is not saved any more"); return; }
            _pendingBanks[id] = new(items);
            Monitor.PulseAll(_gate);
        }
    }
    public void SaveAccountBank(string account, Dictionary<int, Bag.Parcel> items)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: the storage of account {account} was changed after the database was closed, that is not saved any more"); return; }
            _pendingShared[account] = new(items);
            Monitor.PulseAll(_gate);
        }
    }
    public void SaveHome(Home home)
    {
        lock (_gate)
        {
            if (_ended) { Program.Log($"WARNING: home {home.Id} was changed after the database was closed, that is not saved any more"); return; }
            _pendingHomes[home.Id] = home;
            Monitor.PulseAll(_gate);
        }
    }
    public void Delete(long pid) => Put(pid, new(Gone: true));

    sealed class Release(Database d) : IDisposable
    {
        Database? _d = d;
        public void Dispose() { if (Interlocked.Exchange(ref _d, null) is { } d) lock (d._gate) { d._together--; Monitor.PulseAll(d._gate); } }
    }
    public IDisposable Together() { lock (_gate) _together++; return new Release(this); }

    public bool Flush(TimeSpan patience)
    {
        long until = Environment.TickCount64 + (long)patience.TotalMilliseconds;
        lock (_gate)
        {
            _hurry = true;
            Monitor.PulseAll(_gate);
            while (Waiting || Writing)
            {
                if (until - Environment.TickCount64 is var left && left <= 0) return false;
                Monitor.Wait(_gate, (int)left);
            }
            return true;
        }
    }

    public void Dispose()
    {
        lock (_gate) { if (_closing) return; _closing = true; Monitor.PulseAll(_gate); }
        if (!Flush(TimeSpan.FromSeconds(10))) Program.Log("WARNING: the last changes could not be written to the database");
        lock (_gate) { _ended = true; Monitor.PulseAll(_gate); }
        _writer.Join(TimeSpan.FromSeconds(10));
        lock (_reading) _read.Dispose();
    }

    // ---- the writing thread ----

    void WriteAll()
    {
        long copied = Environment.TickCount64, complained = long.MinValue;
        bool dirty = false; // changed since the last copy
        while (true)
        {
            lock (_gate)
            {
                while (!_ended && (!Waiting || _together > 0))
                {
                    if (dirty && Environment.TickCount64 - copied > CopyEvery.TotalMilliseconds) break;
                    Monitor.Wait(_gate, 60_000);
                }
                if (_ended) break;
                if (_together == 0) (_writing, _pending, _writingAccounts, _pendingAccounts, _writingContacts, _pendingContacts, _writingLetters, _pendingLetters, _writingLots, _pendingLots) = (_pending, [], _pendingAccounts, [], _pendingContacts, [], _pendingLetters, [], _pendingLots, []);
                if (_together == 0) (_writingGuilds, _pendingGuilds, _writingBanks, _pendingBanks, _writingHomes, _pendingHomes) = (_pendingGuilds, [], _pendingBanks, [], _pendingHomes, []);
                if (_together == 0) (_writingShared, _pendingShared) = (_pendingShared, new(StringComparer.OrdinalIgnoreCase));
                _hurry = false;
            }
            var pause = Pause;
            try
            {
                if (Writing) { Write(_writing, _writingAccounts, _writingContacts, _writingLetters, _writingLots, _writingGuilds); dirty = true; }
                lock (_gate) { _writing = []; _writingAccounts = []; _writingContacts = []; _writingLetters = []; _writingLots = []; _writingGuilds = []; _writingBanks = []; _writingShared = new(StringComparer.OrdinalIgnoreCase); _writingHomes = []; Monitor.PulseAll(_gate); }
            }
            catch (Exception e)
            {
                // Nothing is lost: the changes wait together with the newer ones.
                lock (_gate)
                {
                    foreach (var (pid, change) in _writing) _pending[pid] = _pending.TryGetValue(pid, out var later) ? change.Then(later) : change;
                    foreach (var (account, value) in _writingAccounts) _pendingAccounts.TryAdd(account, value);
                    foreach (var (pair, relation) in _writingContacts) _pendingContacts.TryAdd(pair, relation);
                    foreach (var (id, letter) in _writingLetters) _pendingLetters.TryAdd(id, letter);
                    foreach (var (id, guild) in _writingGuilds) _pendingGuilds.TryAdd(id, guild);
                    _writingGuilds = [];
                    foreach (var (id, items) in _writingBanks) _pendingBanks.TryAdd(id, items);
                    _writingBanks = [];
                    foreach (var (account, items) in _writingShared) _pendingShared.TryAdd(account, items);
                    _writingShared = new(StringComparer.OrdinalIgnoreCase);
                    foreach (var (id, home) in _writingHomes) _pendingHomes.TryAdd(id, home);
                    _writingHomes = [];
                    foreach (var (id, lot) in _writingLots) _pendingLots.TryAdd(id, lot);
                    _writingLots = [];
                    _writing = [];
                    _writingLetters = [];
                    _writingAccounts = [];
                    _writingContacts = [];
                }
                bool busy = e is SqliteException { SqliteErrorCode: Busy or Locked };
                if (!busy) pause = AfterError;
                if (complained == long.MinValue || Environment.TickCount64 - complained > 30_000)
                {
                    complained = Environment.TickCount64;
                    Program.Log(busy ? "WARNING: another program is holding the database (in DB Browser: \"Write Changes\" or \"Revert Changes\"). The server continues saving after that."
                        : "WARNING: saving is not possible, trying again: " + e);
                    if (!busy) Interlocked.Increment(ref Program.Faults);
                }
            }
            if (dirty && Environment.TickCount64 - copied > CopyEvery.TotalMilliseconds)
            {
                copied = Environment.TickCount64;
                try { Copy(_dir, Path.Combine(BackupIn(_dir), "stuendlich", FileName)); dirty = false; }
                catch (Exception e) { Program.Log("WARNING: the hourly backup of the database failed: " + e.Message); }
            }
            // Many small changes become one transaction.
            long until = Environment.TickCount64 + (long)pause.TotalMilliseconds;
            lock (_gate)
                while (!_ended && (pause == AfterError || !_hurry && !_closing) && until - Environment.TickCount64 is > 0 and var left) Monitor.Wait(_gate, (int)left);
        }
        _write.Dispose(); // the last one that closes the file also tidies up the log next to it
    }

    void Write(Dictionary<long, Change> changes, Dictionary<string, LuaTable> accounts, Dictionary<(long Pid, long Other), string?> contacts, Dictionary<long, Letter?> letters, Dictionary<long, Lot?> lots, Dictionary<long, Guild?> guilds)
    {
        using var t = _write.BeginTransaction();
        foreach (var (pid, change) in changes) One($"character {pid}", () => Write(pid, change));
        foreach (var (account, value) in accounts) One($"account {account}", () => Write(account, value));
        foreach (var (pair, relation) in contacts) One($"contact {pair}", () => Write(pair.Pid, pair.Other, relation)); // after new characters
        foreach (var (id, letter) in letters) One($"letter {id}", () => Write(id, letter));
        // First who has left, then who has come: a name or a member may have moved from one guild to another.
        foreach (var (id, guild) in guilds) One($"guild {id}", () => Leave(id, guild));
        foreach (var guild in guilds.Values.OfType<Guild>()) One($"guild {guild.Id}", () => Write(guild));
        foreach (var (id, items) in _writingBanks) One($"bank of guild {id}", () => WriteBank(id, items));
        foreach (var (account, items) in _writingShared) One($"storage of account {account}", () => WriteBank(account, items));
        foreach (var (id, lot) in lots) One($"auction {id}", () => Write(id, lot));
        foreach (var home in _writingHomes.Values) One($"home {home.Id}", () => Leave(home)); // another one may have taken its plot since
        foreach (var home in _writingHomes.Values) One($"home {home.Id}", () => Write(home));
        t.Commit();

        void One(string who, Action write)
        {
            t.Save("one");
            try { write(); }
            catch (SqliteException e) when (e.SqliteErrorCode == Constraint)
            {
                t.Rollback("one"); // one that cannot be saved must not stop the others
                Interlocked.Increment(ref Program.Faults);
                Program.Log($"WARNING: {who} could not be saved: {e.Message}");
            }
            t.Release("one");
        }
    }

    public static string Now => DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    const int Uncounted = Levels.First - 1; // the table has the level the player sees, from 1
    static readonly string[] OwnColumn = ["pid", "slot", "prop_base_name", "prop_base_vocation", "prop_base_lv"];

    void Write(long pid, Change c)
    {
        if (c.Gone) { Do(_write, "DELETE FROM characters WHERE id = @0", pid); return; }
        if (c.Whole is { } w)
        {
            Do(_write, "INSERT INTO characters (id, account, slot, name, class, saved_at) VALUES (@0, @1, @2, @3, @4, @5)",
                pid, c.Account, N(w["slot"]), w["prop_base_name"] is string { Length: > 0 } name ? name : "?", N(w["prop_base_vocation"]), Now);
            Sync("character_properties", pid, ["name"], ["value"],
                w.Hash.Where(kv => kv.Key is string k && !OwnColumn.Contains(k) && kv.Value is not null).DistinctBy(kv => kv.Key).Select(kv => new[] { kv.Key, Plain(kv.Value) }));
        }
        else if (Do(_write, "UPDATE characters SET saved_at = @1 WHERE id = @0", pid, Now) == 0)
        {
            Program.Log($"WARNING: character {pid} is no longer in the database and is not saved");
            return;
        }
        else if (c.Account is not null) Do(_write, "UPDATE characters SET account = @1 WHERE id = @0", pid, c.Account);
        if (c.Place is { Array: [var map, var x, var y, var z, var face] })
            Do(_write, "UPDATE characters SET map = @1, x = @2, y = @3, z = @4, direction = @5 WHERE id = @0", pid, N(map), R(x), R(y), R(z), R(face));
        if (c.Online is { } online) Do(_write, "UPDATE characters SET online_ms = @1 WHERE id = @0", pid, N(online["ms"]));
        if (c.Quests is { } q)
        {
            Sync("character_residence_tasks", pid, ["task_id"], ["day_number", "progress", "claimed"],
                List(q["residence"]).OfType<LuaTable>().Select(a => a.Array.ToArray()));
            Sync("character_cutscenes", pid, ["cutscene_id"], [], List(q["seen"]).Select(id => new object?[] { N(id) }));
            Sync("character_biographies", pid, ["biography_id"], ["finished", "running"], List(q["biographies"]).OfType<LuaTable>().Select(b => b.Array.ToArray()));
            Sync("character_biography_steps", pid, ["quest_id"], [], List(q["round"]).Select(id => new object?[] { N(id) }));
            Sync("character_biography_marks", pid, ["biography_id"], ["online_ms"], List(q["marks"]).OfType<LuaTable>().Select(m => m.Array.ToArray()));
            Sync("character_biography_weeks", pid, ["week"], ["finished", "last_day"], List(q["weekly"]).OfType<LuaTable>().Select(w => w.Array.ToArray()));
            Sync("character_reputations", pid, ["faction_id"], ["points"], List(q["reputations"]).OfType<LuaTable>().Select(r => r.Array.ToArray()));
            Sync("character_reputation_rewards", pid, ["kind", "source_id"], [], List(q["reputation_paid"]).OfType<LuaTable>().Select(r => r.Array.ToArray()));
            Sync("character_quests", pid, ["quest_id"], ["status", "goals_reached"],
                List(q["done"]).Select(id => new object?[] { N(id), "done", 0L })
                .Concat(List(q["active"]).OfType<LuaTable>().Select(a => new object?[] { N(a.Array[0]), N(a.Array[1]) == 4 ? "ready" : "accepted", a.Array.Count > 2 ? N(a.Array[2]) : 0L }))
                .DistinctBy(r => r[0]));
        }
        if (c.Mall is { } m) Sync("character_outfits", pid, ["slot"], ["exterior_id"], m.Array.OfType<LuaTable>().Select(o => o.Array.ToArray()));
        if (c.Preferences is { } preferences) Do(_write, "UPDATE characters SET preferences = @1 WHERE id = @0", pid, Pickle.Pack(preferences));
        if (c.Craft is { } craft)
        {
            Sync("character_recipes", pid, ["recipe_id"], ["crafted", "next_at"], List(craft["recipes"]).OfType<LuaTable>().Select(o => o.Array.ToArray()));
            Sync("character_materials", pid, ["material_id"], ["count"], List(craft["materials"]).OfType<LuaTable>().Select(o => o.Array.ToArray()));
            if (craft["life"] is LuaTable { Array: [var level, var exp] })
                Do(_write, "UPDATE characters SET life_level = @1, life_exp = @2 WHERE id = @0", pid, N(level), N(exp));
        }
        if (c.Mounts is { } r)
        {
            Sync("character_favourite_mounts", pid, ["mount_id"], [], r.Array.Select(id => new[] { id }));
            Do(_write, "UPDATE characters SET may_fly = @1 WHERE id = @0", pid, r["flying"] is 1L ? 1L : 0L);
        }
        if (c.Collections is { } own) Sync("character_collections", pid, ["collection_id"], ["level", "experience", "since"], own.Array.OfType<LuaTable>().Select(o => o.Array.ToArray()));
        if (c.Items is not { } b) return;
        Do(_write, "UPDATE characters SET money = @1, level = @2, experience = @3, equipment_set = @4 WHERE id = @0", pid, Math.Max(0, N(b["money"])), Math.Max(1, N(b["level"]) - Uncounted), Math.Max(0, N(b["exp"])), N(b["set"]));
        Sync("character_equipment_sets", pid, ["number"], ["name", "short_name"], List(b["sets"]).OfType<LuaTable>().Select((s, i) => new[] { i + 1L, s.Array[0], s.Array[1] }));
        Sync("character_dungeon_loot", pid, ["map", "difficulty", "source"], ["period"], List(b["claims"]).OfType<LuaTable>().Select(s => s.Array.ToArray()));
        foreach (var claim in List(b["claims"]).OfType<LuaTable>())
            if (claim.Array is [0L, (long)Bag.PortraitChoice, 0L, long packed] && packed is > 0 and <= (long)uint.MaxValue + 1)
                Do(_write, "INSERT INTO character_properties (character_id, name, value) VALUES (@0, @1, @2) ON CONFLICT (character_id, name) DO UPDATE SET value = excluded.value",
                    pid, Portraits.Property, packed - 1);
        Sync("character_waiting_items", pid, ["position"], ["item_id", "count"], List(b["waiting"]).OfType<LuaTable>().Where(s => N(s.Array[1]) > 0).Select((s, i) => new object?[] { i + 1L, N(s.Array[0]), N(s.Array[1]) }));
        Sync("character_items", pid, ["place", "slot"], ["uid", "item_id", "count", "bound", "basic_values", "random_values", "strength_level", "wear", "enchant_item", "gems"], List(b["items"]).OfType<LuaTable>().Where(i => N(i.Array[4]) > 0).Select(i =>
        {
            var (basic, random) = i.Array.Count > 7 ? (ToJson(i.Array[6]), ToJson(i.Array[7])) : (null, null);
            return (object?[])[N(i.Array[0]), N(i.Array[1]), N(i.Array[2]), N(i.Array[3]), N(i.Array[4]), N(i.Array[5]), basic, random, .. Columns(CloudriseReborn.Upgrade.From(i.Array.ElementAtOrDefault(8)))];
        }));
    }

    void Write(string account, LuaTable w)
    {
        Do(_write, "INSERT INTO account_shop (account, coins) VALUES (@0, @1) ON CONFLICT (account) DO UPDATE SET coins = excluded.coins", account, Math.Max(0, N(w["coins"])));
        Sync("account_exteriors", account, ["exterior_id"], ["price", "bought_at"], List(w["exteriors"]).OfType<LuaTable>().Select(o => o.Array.ToArray()), "account");
        Sync("account_mounts", account, ["mount_id"], ["unlocked_at"], List(w["mounts"]).OfType<LuaTable>().Select(o => o.Array.ToArray()), "account");
        Sync("account_portraits", account, ["portrait_id"], [], List(w["portraits"]).OfType<LuaTable>().Select(o => o.Array.ToArray()), "account");
        Sync("account_collections", account, ["collection_id"], ["level", "experience", "since"], List(w["collections"]).OfType<LuaTable>().Select(o => o.Array.ToArray()), "account");
    }

    void Write(long pid, long other, string? relation)
    {
        if (relation is null) Do(_write, "DELETE FROM character_contacts WHERE character_id = @0 AND contact_id = @1", pid, other);
        else Do(_write, "INSERT INTO character_contacts (character_id, contact_id, relation, since) SELECT a.id, b.id, @2, @3 FROM characters a, characters b WHERE a.id = @0 AND b.id = @1 " // one may be gone
            + "ON CONFLICT (character_id, contact_id) DO UPDATE SET relation = excluded.relation, since = excluded.since", pid, other, relation, Now);
    }

    void Write(long id, Lot? w)
    {
        if (w is null) { Do(_write, "DELETE FROM auctions WHERE id = @0", id); return; }
        Do(_write, "INSERT INTO auctions (id, seller_id, seller_name, item_id, count, uid, basic_values, random_values, start_price, buyout_price, deposit, bidder_id, bidder_name, bid, anonymous, created_at, ends_at, strength_level, wear, enchant_item, gems) "
            + "VALUES (@0, @1, @2, @3, @4, @5, @6, @7, @8, @9, @10, @11, @12, @13, @14, @15, @16, @17, @18, @19, @20) "
            + "ON CONFLICT (id) DO UPDATE SET bidder_id = @11, bidder_name = @12, bid = @13, ends_at = @16",
            [id, w.Seller, w.SellerName, (long)w.Item.Tid, (long)w.Item.Count, w.Item.Uid, ToJson(w.Item.Basic), ToJson(w.Item.Random), w.Start, w.Buyout, w.Deposit, w.Bidder, w.BidderName, w.Bid, w.Anonymous ? 1L : 0L, Stamp(w.Created), Stamp(w.Ends), .. Columns(w.Item.Up)]);
    }

    void Write(long id, Letter? w)
    {
        if (w is null) { Do(_write, "DELETE FROM letters WHERE id = @0", id); return; }
        if (Do(_write, "INSERT INTO letters (id, recipient_id, sender_id, sender_name, kind, title, content, money, price, paid, read, sent_at, expires_at) "
            + "SELECT @0, c.id, (SELECT id FROM characters WHERE id = @2), @3, @4, @5, @6, @7, @8, @9, @10, @11, @12 FROM characters c WHERE c.id = @1 " // one may be gone
            + "ON CONFLICT (id) DO UPDATE SET money = excluded.money, paid = excluded.paid, read = excluded.read, expires_at = excluded.expires_at",
            id, w.To, w.From, w.Sender, w.System ? "system" : "player", w.Title, w.Content, w.Money, w.Price, w.Paid ? 1L : 0L, w.Read ? 1L : 0L, Stamp(w.Sent), Stamp(w.Until)) == 0)
        {
            Program.Log($"WARNING: letter {id} is not saved, character {w.To} does not exist any more");
            return;
        }
        Sync("letter_items", id, ["slot"], ["uid", "item_id", "count", "bound", "basic_values", "random_values", "strength_level", "wear", "enchant_item", "gems"],
            w.Items.Select(i => (object?[])[(long)i.Key, i.Value.Uid, (long)i.Value.Tid, (long)i.Value.Count, i.Value.Bound ? 1L : 0L, ToJson(i.Value.Basic), ToJson(i.Value.Random), .. Columns(i.Value.Up)]), "letter_id");
    }
    void Leave(long id, Guild? g)
    {
        if (g is null) Do(_write, "DELETE FROM guilds WHERE id = @0", id);
        else Do(_write, "DELETE FROM guild_members WHERE guild_id = @0 AND character_id NOT IN (SELECT value FROM json_each(@1))", id, JsonSerializer.Serialize(g.Members.Select(m => m.Pid)));
    }

    void Write(Guild g)
    {
        string[] fields = ["name", "hobby", "recruitment", "notice", .. Grown];
        Do(_write, $"INSERT INTO guilds (id, founded_at, {string.Join(", ", fields)}) VALUES (@0, @1, {string.Join(", ", fields.Select((_, i) => $"@{i + 2}"))}) ON CONFLICT (id) DO UPDATE SET {string.Join(", ", fields.Select(f => $"{f} = excluded.{f}"))}",
            g.Id, Stamp(g.Founded), g.Name, g.Hobby, g.Recruitment, g.Notice, (long)g.Level, g.Exp, g.Tokens, g.Day, g.DayExp, g.Week, g.Activity, (long)g.Kind, (long)g.NextKind);
        Sync("guild_ranks", g.Id, ["rank"], ["name", "position", "usable", .. Rights],
            g.Ranks.Select(r => new object?[] { (long)r.Number, r.Name, (long)r.Position, r.Usable ? 1L : 0L }.Concat(Rights.Select((_, i) => (object?)(r.Rights >> i + 1 & 1))).ToArray()), "guild_id");
        // One may be gone, that must not stop the others.
        var there = Rows(_write, "SELECT id FROM characters WHERE id IN (SELECT value FROM json_each(@0))", JsonSerializer.Serialize(g.Members.Select(m => m.Pid).Concat(g.Askers.Select(a => a.Pid)))).Select(r => (long)r[0]!).ToHashSet();
        Sync("guild_members", g.Id, ["character_id"], ["rank", "memo", "joined_at", "week_points", "seen_day"], g.Members.Where(m => there.Contains(m.Pid)).Select(m => new object?[] { m.Pid, (long)m.Rank, m.Memo, Stamp(m.Joined), m.Points, m.Seen }), "guild_id");
        Sync("guild_abilities", g.Id, ["ability_id"], ["bought_at", "ends_at"], g.Abilities.Select(a => new object?[] { (long)a.Id, Stamp(a.Bought), a.Ends is { } end ? Stamp(end) : null }), "guild_id");
        Sync("guild_ability_votes", g.Id, ["character_id", "ability_id"], [], g.Votes.Where(v => there.Contains(v.Pid)).Select(v => new object?[] { v.Pid, (long)v.Ability }), "guild_id");
        Sync("guild_tasks", g.Id, ["task_id"], ["count"], g.Tasks.Select(t => new object?[] { (long)t.Key, t.Value }), "guild_id");
        Sync("guild_bank_rights", g.Id, ["rank", "page"], ["may_store", "may_take"], g.BankRights.Select(r => new object?[] { (long)r.Rank, (long)r.Page, r.Store ? 1L : 0L, r.Take ? 1L : 0L }), "guild_id");
        Sync("guild_applications", g.Id, ["character_id"], ["applied_at"], g.Askers.Where(a => there.Contains(a.Pid)).Select(a => new object?[] { a.Pid, Stamp(a.At) }), "guild_id");
    }
    static readonly string[] Grown = ["level", "exp", "tokens", "day", "day_exp", "week", "activity", "activity_kind", "next_activity_kind"];

    static readonly string[] BankFields = ["uid", "item_id", "count", "bound", "basic_values", "random_values", "strength_level", "wear", "enchant_item", "gems"];
    void WriteBank(long id, Dictionary<(int Page, int Slot), Bag.Parcel> items)
    {
        if (Rows(_write, "SELECT 1 FROM guilds WHERE id = @0", id).Count == 0) return; // disbanded
        Sync("guild_bank_items", id, ["page", "slot"], BankFields, items.Select(i => (object?[])[(long)i.Key.Page, (long)i.Key.Slot, i.Value.Uid, (long)i.Value.Tid, (long)i.Value.Count, i.Value.Bound ? 1L : 0L,
            ToJson(i.Value.Basic), ToJson(i.Value.Random), .. Columns(i.Value.Up)]), "guild_id");
    }

    public Dictionary<(int Page, int Slot), Bag.Parcel> GuildBank(long id)
    {
        lock (_gate) if ((_pendingBanks.GetValueOrDefault(id) ?? _writingBanks.GetValueOrDefault(id)) is { } open) return new(open);
        // An item the client does not know stays in the list: leaving it out would delete it with the next change.
        lock (_reading)
            return Rows(_read, $"SELECT page, slot, {string.Join(", ", BankFields)} FROM guild_bank_items WHERE guild_id = @0", id).ToDictionary(r => ((int)(long)r[0]!, (int)(long)r[1]!),
                r => new Bag.Parcel(N(r[2]), (int)(long)r[3]!, (int)(long)r[4]!, r[5] is 1L, FromJson(r[6]), FromJson(r[7]), Upgraded(r, 8)));
    }

    void WriteBank(string account, Dictionary<int, Bag.Parcel> items) =>
        Sync("account_bank_items", account, ["slot"], BankFields, items.Select(i => (object?[])[(long)i.Key, i.Value.Uid, (long)i.Value.Tid, (long)i.Value.Count, i.Value.Bound ? 1L : 0L,
            ToJson(i.Value.Basic), ToJson(i.Value.Random), .. Columns(i.Value.Up)]), "account");

    public Dictionary<int, Bag.Parcel> AccountBank(string account)
    {
        lock (_gate) if ((_pendingShared.GetValueOrDefault(account) ?? _writingShared.GetValueOrDefault(account)) is { } open) return new(open);
        lock (_reading)
            return Rows(_read, $"SELECT slot, {string.Join(", ", BankFields)} FROM account_bank_items WHERE account = @0", account).ToDictionary(r => (int)(long)r[0]!,
                r => new Bag.Parcel(N(r[1]), (int)(long)r[2]!, (int)(long)r[3]!, r[4] is 1L, FromJson(r[5]), FromJson(r[6]), Upgraded(r, 7)));
    }

    // ---- homes ----

    void Leave(Home h) => Do(_write, "UPDATE homes SET island = 0 WHERE id = @0 AND (planet <> @1 OR island <> @2)", h.Id, (long)h.Planet, (long)h.Island);

    static readonly string[] HomeFields = ["account", "planet", "island", "name", "owner_id", "owner_name", "bought_at", "level", "land_level", "is_public", "music", "last_piece", "pond"];
    static readonly string[] PieceFields = ["object_id", "parent", "x", "y", "z", "w", "turn_x", "turn_y", "turn_z", "scale", "on_wall", "state", "is_model", "links"];

    void Write(Home h)
    {
        Do(_write, $"INSERT INTO homes (id, {string.Join(", ", HomeFields)}) VALUES (@0, @1, @2, @3, @4, (SELECT id FROM characters WHERE id = @5), {string.Join(", ", Enumerable.Range(6, HomeFields.Length - 5).Select(i => $"@{i}"))}) "
            + $"ON CONFLICT (id) DO UPDATE SET {string.Join(", ", HomeFields.Select(f => $"{f} = excluded.{f}"))}",
            h.Id, h.Account, (long)h.Planet, (long)h.Island, h.Name, h.Owner, h.OwnerName, Stamp(h.Bought), (long)h.Level, (long)h.Land, h.Public ? 1L : 0L, h.Music, h.LastPiece, PondText(h.Pond));
        static IEnumerable<object?[]> Of(string kind, IEnumerable<KeyValuePair<int, long>> all) => all.Select(s => new object?[] { kind, (long)s.Key, s.Value });
        Sync("home_stock", h.Id, ["kind", "id"], ["count"], [.. Of("resource", h.Resources), .. Of("facility", h.Facilities), .. Of("object", h.Objects), .. Of("essence", h.Essences),
            .. h.Recipes.Select(r => new object?[] { "recipe", (long)r, 1L })], "home_id");
        Sync("home_soils", h.Id, ["soil"], ["seed_id", "essence_id", "planted_ms", "watered", "watered_ms"],
            h.Soils.Select(s => new object?[] { (long)s.Key, (long)s.Value.Seed, (long)s.Value.Essence, s.Value.Planted, (long)s.Value.Watered, s.Value.WateredAt }), "home_id");
        var there = Rows(_write, "SELECT id FROM characters WHERE id IN (SELECT value FROM json_each(@0))", JsonSerializer.Serialize(h.Guests.Keys)).Select(r => (long)r[0]!).ToHashSet();
        Sync("home_guests", h.Id, ["character_id"], ["name", "class"], h.Guests.Where(g => there.Contains(g.Key)).Select(g => new object?[] { g.Key, g.Value.Name, g.Value.Vocation }), "home_id");
        Sync("home_furniture", h.Id, ["piece"], PieceFields, h.Pieces.Values.Select(p => new object?[] { p.Uid, (long)p.Object, p.Parent, p.X, p.Y, p.Z, p.W, p.Yaw, p.Pitch, p.Roll, p.Scale, p.Wall ? 1L : 0L, p.State, p.White ? 1L : 0L, p.Links }), "home_id");
        Sync("home_plans", h.Id, ["kind", "slot"], ["name", "saved_at", "pond", "pieces"],
            h.Plans.Select(p => new object?[] { (long)p.Key.Kind, (long)p.Key.Slot, p.Value.Name, Stamp(p.Value.Saved), PondText(p.Value.Pond), JsonSerializer.Serialize(p.Value.Pieces, Json) }), "home_id");
    }

    static string PondText(System.Collections.Immutable.ImmutableArray<long> pond) => pond.All(n => n == 0) ? "" : string.Concat(pond.Select(n => n.ToString("X16", CultureInfo.InvariantCulture)));
    static System.Collections.Immutable.ImmutableArray<long> PondFrom(object? text) => text is string { Length: HomeRules.WaterCells / 4 } s && s.All(char.IsAsciiHexDigit)
        ? [.. s.Chunk(16).Select(n => long.Parse(n, NumberStyles.HexNumber, CultureInfo.InvariantCulture))] : CloudriseReborn.Home.NoPond;

    public List<HomeEntry> HomeEntries()
    {
        lock (_reading)
            return [.. Rows(_read, "SELECT id, account, planet, island, name, owner_id, owner_name, level, is_public FROM homes ORDER BY id")
                .Select(r => new HomeEntry(N(r[0]), (string)r[1]!, (int)N(r[2]), (int)N(r[3]), (string)r[4]!, N(r[5]), (string)r[6]!, (int)N(r[7]), r[8] is 1L))];
    }

    public Home? Home(long id)
    {
        lock (_gate) if ((_pendingHomes.GetValueOrDefault(id) ?? _writingHomes.GetValueOrDefault(id)) is { } waiting) return waiting;
        lock (_reading)
        {
            if (Rows(_read, $"SELECT {string.Join(", ", HomeFields)} FROM homes WHERE id = @0", id) is not [var h]) return null;
            var pieces = Rows(_read, $"SELECT piece, {string.Join(", ", PieceFields)} FROM home_furniture WHERE home_id = @0", id).ToImmutableDictionary(r => N(r[0]), r => new Home.Piece(N(r[0]), (int)N(r[1]), N(r[2]),
                R(r[3]), R(r[4]), R(r[5]), R(r[6]), R(r[7]), R(r[8]), R(r[9]), R(r[10]), r[11] is 1L, (string)r[12]!, r[13] is 1L, (string)r[14]!));
            var stock = Rows(_read, "SELECT kind, id, count FROM home_stock WHERE home_id = @0", id).ToLookup(r => (string)r[0]!, r => KeyValuePair.Create((int)N(r[1]), N(r[2])));
            return new Home(id, (string)h[0]!, (int)N(h[1]), (int)N(h[2]), (string)h[3]!, N(h[4]), (string)h[5]!, Time(h[6]) ?? DateTime.UtcNow)
            {
                Level = Math.Clamp((int)N(h[7]), 1, HomeRules.LastLevel), Land = (int)N(h[8]), Public = h[9] is 1L, Music = (string)h[10]!, Pond = PondFrom(h[12]),
                Resources = ImmutableSortedDictionary.CreateRange(stock["resource"]), Facilities = ImmutableSortedDictionary.CreateRange(stock["facility"]),
                Objects = ImmutableSortedDictionary.CreateRange(stock["object"]), Essences = ImmutableSortedDictionary.CreateRange(stock["essence"]), Recipes = [.. stock["recipe"].Select(r => r.Key)],
                Soils = Rows(_read, "SELECT soil, seed_id, essence_id, planted_ms, watered, watered_ms FROM home_soils WHERE home_id = @0", id)
                    .ToImmutableSortedDictionary(r => (int)N(r[0]), r => new Home.Soil((int)N(r[1]), (int)N(r[2]), N(r[3]), (int)N(r[4]), N(r[5]))),
                Guests = Rows(_read, "SELECT character_id, name, class FROM home_guests WHERE home_id = @0", id).ToImmutableSortedDictionary(r => N(r[0]), r => new Home.Guest((string)r[1]!, N(r[2]))),
                Pieces = pieces, LastPiece = Math.Max(N(h[11]), pieces.Keys.DefaultIfEmpty().Max()),
                Plans = Rows(_read, "SELECT kind, slot, name, saved_at, pond, pieces FROM home_plans WHERE home_id = @0", id).Select(r => (Key: ((int)N(r[0]), (int)N(r[1])), Plan: PlanFrom(r)))
                    .Where(p => p.Plan is not null).ToImmutableDictionary(p => p.Key, p => p.Plan!),
            };
        }
    }

    static Home.Plan? PlanFrom(object?[] r)
    {
        try { return new((string)r[2]!, Time(r[3]) ?? DateTime.UtcNow, PondFrom(r[4]), [.. JsonSerializer.Deserialize<Home.Piece[]>((string)r[5]!, Json) ?? []]); }
        catch (JsonException e) { Program.Log("WARNING: a saved plan of a home cannot be read: " + e.Message); return null; }
    }

    static string Stamp(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    static DateTime? Time(object? text) => DateTime.TryParse(text as string, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t) ? t : null;

    /// <summary>Makes the rows of a character (or an account) the given ones. Only what is different is written.</summary>
    void Sync(string table, object owner, string[] keys, string[] values, IEnumerable<object?[]> rows, string by = "character_id")
    {
        string[] all = [.. keys, .. values];
        static string Id(IEnumerable<object?> key) => string.Join('\n', key);
        var old = Rows(_write, $"SELECT {string.Join(", ", all)} FROM {table} WHERE {by} = @0", owner).ToDictionary(r => Id(r.Take(keys.Length)));
        var insert = $"INSERT INTO {table} ({by}, {string.Join(", ", all)}) VALUES (@0, {string.Join(", ", all.Select((_, i) => $"@{i + 1}"))}) "
            + $"ON CONFLICT ({by}, {string.Join(", ", keys)}) DO {(values.Length == 0 ? "NOTHING" : "UPDATE SET " + string.Join(", ", values.Select(v => $"{v} = excluded.{v}")))}";
        foreach (var row in rows)
        {
            if (old.Remove(Id(row.Take(keys.Length)), out var before) && before.Zip(row).All(p => p.First is byte[] a && p.Second is byte[] b ? a.AsSpan().SequenceEqual(b) : Equals(p.First, p.Second))) continue;
            Do(_write, insert, [owner, .. row]);
        }
        foreach (var gone in old.Values)
            Do(_write, $"DELETE FROM {table} WHERE {by} = @0 AND {string.Join(" AND ", keys.Select((k, i) => $"{k} = @{i + 1}"))}", [owner, .. gone.Take(keys.Length)]);
    }

    // ---- reading ----

    /// <summary>The old files do not say whose they are, only this. It stands in the column until the account logs in.</summary>
    public static string Unnamed(string account) => "#" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account)))[..16];

    /// <summary>Accounts whose old file cannot be read. They must not start anew as if nothing had been there.</summary>
    readonly HashSet<string> _unreadable = [];

    public List<string> Names() { lock (_reading) return [.. Rows(_read, "SELECT name FROM characters").Select(r => (string)r[0]!)]; }

    public (string Name, string Account)? OwnerOf(long pid)
    {
        Change?[] open; // older first. Taken before reading: what is written in between is found in the file
        lock (_gate) open = [_writing.GetValueOrDefault(pid), _pending.GetValueOrDefault(pid)];
        (string Name, string Account)? found;
        lock (_reading) found = Rows(_read, "SELECT name, account FROM characters WHERE id = @0", pid).Select(r => ((string, string)?)((string)r[0]!, (string)r[1]!)).FirstOrDefault();
        foreach (var change in open.OfType<Change>())
            if (change.Gone) found = null;
            else if (change.Account is { } account && (change.Whole?["prop_base_name"] as string ?? found?.Name) is { } name) found = (name, account);
        return found;
    }

    public IEnumerable<string> CharacterAccounts(string name)
    {
        KeyValuePair<long, Change>[] open;
        lock (_gate) open = [.. _writing, .. _pending];
        Dictionary<long, (string Name, string Account)> characters;
        lock (_reading)
            characters = Rows(_read, "SELECT id, name, account FROM characters")
                .ToDictionary(r => (long)r[0]!, r => ((string)r[1]!, (string)r[2]!));
        foreach (var (pid, change) in open)
        {
            if (change.Gone) characters.Remove(pid);
            else if (change.Account is { } account)
            {
                if (change.Whole?["prop_base_name"] is string added) characters[pid] = (added, account);
                else if (characters.TryGetValue(pid, out var saved)) characters[pid] = (saved.Name, account);
            }
        }
        return characters.Values.Where(c => string.Equals(c.Name.Trim().Normalize(), name, StringComparison.OrdinalIgnoreCase)).Select(c => c.Account);
    }

    public long LastId() { lock (_reading) return Number(_read, "SELECT coalesce(max(id), 0) FROM characters"); }

    /// <summary>Small and upper case count as the same name, as for the accounts. For files whose owner is not known yet only the usual ways to write it can be tried.</summary>
    public bool HasCharacters(string account)
    {
        string exact = Unnamed(account), small = Unnamed(account.ToLowerInvariant());
        if (_unreadable.Contains(exact) || _unreadable.Contains(small)) return true;
        lock (_gate) if (_pending.Values.Concat(_writing.Values).Any(c => c.Whole is not null && string.Equals(c.Account, account, StringComparison.OrdinalIgnoreCase))) return true;
        lock (_reading) return Number(_read, "SELECT count(*) FROM characters WHERE account = @0 COLLATE NOCASE OR account IN (@1, @2)", account, exact, small) > 0;
    }

    public List<LuaTable> Load(string account)
    {
        if (_unreadable.Contains(Unnamed(account))) throw new InvalidDataException("the old save of this account is damaged");
        // First what is not written, then the file: whatever is written in between is in both.
        KeyValuePair<long, Change>[] open;
        lock (_gate) open = [.. _writing, .. _pending];
        List<LuaTable> list;
        lock (_reading)
        {
            using var t = _read.BeginTransaction(deferred: true);
            var rows = Rows(_read, "SELECT id, account, slot, name, class, level, experience, money, map, x, y, z, direction, equipment_set, may_fly, preferences FROM characters WHERE account IN (@0, @1) ORDER BY slot, id", account, Unnamed(account));
            list = [.. rows.Select(Actor)];
            foreach (var r in rows) if (!Equals(r[1], account)) Put((long)r[0]!, new(account));
        }
        foreach (var (pid, change) in open)
        {
            if (change.Gone) { list.RemoveAll(x => Equals(x["pid"], pid)); continue; }
            var actor = list.Find(x => Equals(x["pid"], pid));
            if (change.Whole is { } whole && change.Account == account && actor is null)
            {
                actor = new LuaTable();
                actor.Hash.AddRange(whole.Hash);
                list.Add(actor);
            }
            if (actor is null) continue;
            foreach (var (part, value) in new[] { (IStorage.ItemKey, change.Items), (IStorage.QuestKey, change.Quests), (IStorage.PlaceKey, change.Place),
                (IStorage.MallKey, change.Mall), (IStorage.MountKey, change.Mounts), (IStorage.PreferenceKey, change.Preferences), (IStorage.CraftKey, change.Craft), (IStorage.OnlineKey, change.Online), (IStorage.CollectionKey, change.Collections) })
                if (value is not null) Replace(actor, part, value);
            if (change.Items is { } bag) ShowLevel(actor, N(bag["level"]));
        }
        return list;
    }

    public LuaTable LoadAccount(string account)
    {
        lock (_gate) if ((_pendingAccounts.GetValueOrDefault(account) ?? _writingAccounts.GetValueOrDefault(account)) is { } open) return open;
        lock (_reading)
        {
            using var t = _read.BeginTransaction(deferred: true);
            LuaTable Of(string columns, string table) => new([.. Rows(_read, $"SELECT {columns} FROM {table} WHERE account = @0 ORDER BY {columns}", account).Select(r => (object?)new LuaTable(r))]);
            return new LuaTable().Set("coins", Rows(_read, "SELECT coins FROM account_shop WHERE account = @0", account).FirstOrDefault()?[0])
                .Set("exteriors", Of("exterior_id, price, bought_at", "account_exteriors")).Set("mounts", Of("mount_id, unlocked_at", "account_mounts"))
                .Set("portraits", Of("portrait_id", "account_portraits")).Set("collections", Of("collection_id, level, experience, since", "account_collections"));
        }
    }

    public List<Contact> Contacts(long pid)
    {
        List<KeyValuePair<(long Pid, long Other), string?>> open;
        lock (_gate) open = [.. _writingContacts.Concat(_pendingContacts).Where(c => c.Key.Pid == pid || c.Key.Other == pid)];
        Dictionary<(long, long), Contact> all;
        lock (_reading)
            all = Rows(_read, "SELECT character_id, contact_id, relation FROM character_contacts WHERE character_id = @0 UNION ALL SELECT character_id, contact_id, relation FROM character_contacts WHERE contact_id = @0", pid)
                .Select(r => new Contact((long)r[0]!, (long)r[1]!, (string)r[2]!)).ToDictionary(c => (c.Pid, c.Other));
        foreach (var (pair, relation) in open) if (relation is null) all.Remove(pair); else all[pair] = new(pair.Pid, pair.Other, relation);
        return [.. all.Values];
    }

    public long LastLetter()
    {
        long open;
        lock (_gate) open = _writingLetters.Keys.Concat(_pendingLetters.Keys).DefaultIfEmpty().Max();
        lock (_reading) return Math.Max(open, Number(_read, "SELECT coalesce(max(id), 0) FROM letters"));
    }

    public List<Letter> Letters(long recipient) => Letters("recipient_id", recipient, l => l.To == recipient);
    public Letter? Letter(long id) => Letters("id", id, l => l.Id == id).FirstOrDefault();

    List<Letter> Letters(string column, long value, Func<Letter, bool> wanted)
    {
        KeyValuePair<long, Letter?>[] open; // first what is not written, as in Load
        lock (_gate) open = [.. _writingLetters, .. _pendingLetters];
        Dictionary<long, Letter> all;
        lock (_reading)
        {
            using var t = _read.BeginTransaction(deferred: true);
            var items = Rows(_read, $"SELECT letter_id, slot, uid, item_id, count, bound, basic_values, random_values, strength_level, wear, enchant_item, gems FROM letter_items WHERE letter_id IN (SELECT id FROM letters WHERE {column} = @0)", value).ToLookup(r => (long)r[0]!);
            all = Rows(_read, $"SELECT id, recipient_id, sender_id, sender_name, kind, title, content, money, price, paid, read, sent_at, expires_at FROM letters WHERE {column} = @0", value).Select(r => new Letter(
                (long)r[0]!, (long)r[1]!, N(r[2]), (string)r[3]!, r[4] is "system", (string)r[5]!, (string)r[6]!, (long)r[7]!, (long)r[8]!, r[9] is 1L, r[10] is 1L, Time(r[11]) ?? DateTime.UtcNow, Time(r[12]) ?? DateTime.UtcNow.AddDays(30),
                items[(long)r[0]!].Where(i => Items.Of((int)(long)i[3]!) is not null).ToDictionary(i => (int)(long)i[1]!, i => new Bag.Parcel(N(i[2]), (int)(long)i[3]!, (int)(long)i[4]!, i[5] is 1L, FromJson(i[6]), FromJson(i[7]), Upgraded(i, 8)))))
                .ToDictionary(l => l.Id);
        }
        foreach (var (id, letter) in open) if (letter is null || !wanted(letter)) all.Remove(id); else all[id] = letter;
        return [.. all.Values];
    }

    /// <summary>May contain some that are gone already.</summary>
    public List<long> ExpiredLetters(DateTime now) { lock (_reading) return [.. Rows(_read, "SELECT id FROM letters WHERE expires_at <= @0 LIMIT 500", Stamp(now)).Select(r => (long)r[0]!)]; }

    public long LastLot()
    {
        long open;
        lock (_gate) open = _writingLots.Keys.Concat(_pendingLots.Keys).DefaultIfEmpty().Max();
        lock (_reading) return Math.Max(open, Number(_read, "SELECT coalesce(max(id), 0) FROM auctions"));
    }

    public List<Lot> Lots() => Lots(null);
    public Lot? Lot(long id) => Lots(id).FirstOrDefault();

    List<Lot> Lots(long? only)
    {
        KeyValuePair<long, Lot?>[] open; // first what is not written, as in Load
        lock (_gate) open = [.. _writingLots, .. _pendingLots];
        Dictionary<long, Lot> all;
        lock (_reading)
            all = Rows(_read, "SELECT id, seller_id, seller_name, item_id, count, uid, basic_values, random_values, start_price, buyout_price, deposit, bidder_id, bidder_name, bid, anonymous, created_at, ends_at, strength_level, wear, enchant_item, gems FROM auctions"
                    + (only is null ? "" : " WHERE id = @0"), only is null ? [] : [only])
                .Where(r => Items.Of((int)(long)r[3]!) is not null) // an item the client does not know stays in the file
                .Select(r => new Lot((long)r[0]!, (long)r[1]!, (string)r[2]!, new Bag.Parcel(N(r[5]), (int)(long)r[3]!, (int)(long)r[4]!, false, FromJson(r[6]), FromJson(r[7]), Upgraded(r, 17)),
                    (long)r[8]!, (long)r[9]!, (long)r[10]!, (long)r[11]!, (string)r[12]!, (long)r[13]!, r[14] is 1L, Time(r[15]) ?? DateTime.UtcNow, Time(r[16]) ?? DateTime.UtcNow.AddDays(1)))
                .ToDictionary(l => l.Id);
        foreach (var (id, lot) in open) if (lot is null) all.Remove(id); else if (only is null || id == only) all[id] = lot;
        return [.. all.Values];
    }

    /// <summary>What the file does not know yet. The later one of two counts.</summary>
    Dictionary<long, Guild?> UnwrittenGuilds()
    {
        lock (_gate)
        {
            var all = new Dictionary<long, Guild?>(_writingGuilds);
            foreach (var (id, guild) in _pendingGuilds) all[id] = guild;
            return all;
        }
    }

    public Guild? Guild(long id)
    {
        if (UnwrittenGuilds().TryGetValue(id, out var open)) return open;
        lock (_reading)
        {
            using var t = _read.BeginTransaction(deferred: true);
            if (Rows(_read, $"SELECT name, hobby, recruitment, notice, founded_at, {string.Join(", ", Grown)} FROM guilds WHERE id = @0", id).FirstOrDefault() is not { } g) return null;
            return new Guild(id, (string)g[0]!, (long)g[1]!, (string)g[2]!, (string)g[3]!, Time(g[4]) ?? DateTime.UtcNow,
                [.. Rows(_read, $"SELECT rank, name, position, usable, {string.Join(", ", Rights)} FROM guild_ranks WHERE guild_id = @0 ORDER BY rank", id)
                    .Select(r => new Guild.Rank((int)(long)r[0]!, (string)r[1]!, (int)(long)r[2]!, r[3] is 1L, r[4..].Select((v, i) => (long)v! << i + 1).Sum()))],
                [.. Rows(_read, "SELECT character_id, rank, memo, joined_at, week_points, seen_day FROM guild_members WHERE guild_id = @0 ORDER BY joined_at, character_id", id)
                    .Select(m => new Guild.Member((long)m[0]!, (int)(long)m[1]!, (string)m[2]!, Time(m[3]) ?? DateTime.UtcNow) { Points = (long)m[4]!, Seen = (string)m[5]! })],
                [.. Rows(_read, "SELECT character_id, applied_at FROM guild_applications WHERE guild_id = @0 ORDER BY applied_at, character_id", id)
                    .Select(a => new Guild.Asker((long)a[0]!, Time(a[1]) ?? DateTime.UtcNow))])
            {
                Level = (int)(long)g[5]!, Exp = (long)g[6]!, Tokens = (long)g[7]!, Day = (string)g[8]!, DayExp = (long)g[9]!, Week = (string)g[10]!, Activity = (long)g[11]!, Kind = (int)(long)g[12]!, NextKind = (int)(long)g[13]!,
                Abilities = [.. Rows(_read, "SELECT ability_id, bought_at, ends_at FROM guild_abilities WHERE guild_id = @0 ORDER BY ability_id", id).Select(a => new Guild.Ability((int)(long)a[0]!, Time(a[1]) ?? DateTime.UtcNow, Time(a[2])))],
                Votes = [.. Rows(_read, "SELECT character_id, ability_id FROM guild_ability_votes WHERE guild_id = @0", id).Select(v => new Guild.Vote((long)v[0]!, (int)(long)v[1]!))],
                Tasks = Rows(_read, "SELECT task_id, count FROM guild_tasks WHERE guild_id = @0", id).ToDictionary(t => (int)(long)t[0]!, t => (long)t[1]!),
                BankRights = [.. Rows(_read, "SELECT rank, page, may_store, may_take FROM guild_bank_rights WHERE guild_id = @0 ORDER BY rank, page", id).Select(r => new Guild.BankRight((int)(long)r[0]!, (int)(long)r[1]!, r[2] is 1L, r[3] is 1L))],
            };
        }
    }

    public (long Pid, long Value, string Name, int Class)? BestClaim(int mode, int source, long from, long below)
    {
        lock (_reading)
            return Rows(_read, "SELECT c.id, l.period, c.name, c.class FROM character_dungeon_loot l JOIN characters c ON c.id = l.character_id WHERE l.map = 0 AND l.difficulty = @0 AND l.source = @1 AND l.period >= @2 AND l.period < @3 ORDER BY l.period DESC, c.id LIMIT 1", mode, source, from, below)
                .Select(r => ((long, long, string, int)?)((long)r[0]!, (long)r[1]!, (string)r[2]!, (int)(long)r[3]!)).FirstOrDefault();
    }

    public long GuildOf(long pid)
    {
        var open = UnwrittenGuilds();
        if (open.Values.FirstOrDefault(g => g?.Members.Any(m => m.Pid == pid) == true) is { } found) return found.Id;
        long id;
        lock (_reading) id = Number(_read, "SELECT coalesce(max(guild_id), 0) FROM guild_members WHERE character_id = @0", pid);
        return open.ContainsKey(id) ? 0 : id;
    }

    public List<long> GuildsAskedBy(long pid)
    {
        var open = UnwrittenGuilds();
        List<long> all;
        lock (_reading) all = [.. Rows(_read, "SELECT guild_id FROM guild_applications WHERE character_id = @0", pid).Select(r => (long)r[0]!)];
        return [.. all.Where(id => !open.ContainsKey(id)), .. open.Values.OfType<Guild>().Where(g => g.Askers.Any(a => a.Pid == pid)).Select(g => g.Id)];
    }

    public List<GuildEntry> GuildEntries()
    {
        var open = UnwrittenGuilds();
        List<GuildEntry> all;
        lock (_reading)
            all = [.. Rows(_read, "SELECT g.id, g.name, g.hobby, g.recruitment, coalesce((SELECT c.name FROM guild_members m JOIN characters c ON c.id = m.character_id WHERE m.guild_id = g.id ORDER BY m.rank, m.joined_at LIMIT 1), ''), "
                + "(SELECT count(*) FROM guild_members m WHERE m.guild_id = g.id), g.level, (SELECT group_concat(a.ability_id) FROM guild_abilities a WHERE a.guild_id = g.id) FROM guilds g")
                .Select(r => new GuildEntry((long)r[0]!, (string)r[1]!, (long)r[2]!, (string)r[3]!, (string)r[4]!, (long)r[5]!, (long)r[6]!, [.. (r[7] as string ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)]))];
        all.RemoveAll(g => open.ContainsKey(g.Id));
        foreach (var g in open.Values.OfType<Guild>())
        {
            long leader = g.Members.OrderBy(m => m.Rank).FirstOrDefault()?.Pid ?? 0;
            all.Add(new(g.Id, g.Name, g.Hobby, g.Recruitment, People([leader]).GetValueOrDefault(leader)?.Name ?? "", g.Members.Count, g.Level, [.. g.Abilities.Select(a => a.Id)]));
        }
        return [.. all.OrderBy(g => g.Id)];
    }

    public long LastGuild()
    {
        long open = UnwrittenGuilds().Keys.DefaultIfEmpty().Max();
        lock (_reading) return Math.Max(open, Number(_read, "SELECT coalesce(max(id), 0) FROM guilds"));
    }

    const string PersonColumns = "SELECT id, name, class, level, (SELECT value FROM character_properties p WHERE p.character_id = c.id AND p.name = 'prop_sys_portrait'), saved_at FROM characters c ";
    static Person ToPerson(object?[] r) => new((long)r[0]!, (string)r[1]!, (long)r[2]!, (long)r[3]! + Uncounted, r[4] is long portrait ? portrait : 0,
        DateTime.TryParse((string)r[5]!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var seen) ? seen : DateTime.UnixEpoch);

    /// <summary>New and deleted characters that the file does not know yet. Everything else about somebody may be a moment old.</summary>
    Dictionary<long, Person?> Unwritten()
    {
        var all = new Dictionary<long, Person?>();
        lock (_gate)
            foreach (var (pid, c) in _writing.Concat(_pending))
                if (c.Gone) all[pid] = null;
                else if (c.Whole is { } w) all[pid] = new(pid, w["prop_base_name"] as string ?? "?", N(w["prop_base_vocation"]), c.Items is { } bag ? N(bag["level"]) : Levels.First, N(w["prop_sys_portrait"]), DateTime.UtcNow);
        return all;
    }

    public Dictionary<long, Person> People(IEnumerable<long> pids)
    {
        long[] wanted = [.. pids.Distinct()];
        var open = Unwritten();
        Dictionary<long, Person> found;
        lock (_reading) found = Rows(_read, PersonColumns + "WHERE id IN (SELECT value FROM json_each(@0))", JsonSerializer.Serialize(wanted)).Select(ToPerson).ToDictionary(p => p.Pid);
        foreach (long pid in wanted) if (open.TryGetValue(pid, out var p)) { if (p is null) found.Remove(pid); else found.TryAdd(pid, p); }
        return found;
    }

    public List<Person> Search(string name, int most)
    {
        var open = Unwritten();
        List<object?[]> names;
        lock (_reading) names = Rows(_read, "SELECT id, name FROM characters");
        // Not in SQL: it knows upper and lower case only for the letters A to Z.
        var all = names.Select(r => (Pid: (long)r[0]!, Name: (string)r[1]!)).Where(p => !open.ContainsKey(p.Pid)).Concat(open.Values.OfType<Person>().Select(p => (p.Pid, p.Name)));
        long[] best = [.. all.Where(p => p.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Name.Length == name.Length ? 0 : p.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) ? 1 : 2).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Pid)
            .Take(most).Select(p => p.Pid)];
        var people = People(best);
        return [.. best.Where(people.ContainsKey).Select(pid => people[pid])];
    }

    static void Replace(LuaTable t, string key, object? value) { t.Hash.RemoveAll(kv => Equals(kv.Key, key)); t.Set(key, value); }
    /// <summary>For the character selection.</summary>
    static void ShowLevel(LuaTable actor, long level) { if (level > Levels.First || actor["prop_base_lv"] is not null) Replace(actor, "prop_base_lv", level); }

    LuaTable Actor(object?[] r)
    {
        long pid = (long)r[0]!;
        List<object?[]> Of(string columns, string table) => Rows(_read, $"SELECT {columns} FROM {table} WHERE character_id = @0 ORDER BY {columns}", pid);
        var actor = new LuaTable().Set("prop_base_name", r[3]).Set("prop_base_vocation", r[4]);
        foreach (var p in Of("name, value", "character_properties")) if (!OwnColumn.Contains(p[0])) actor.Set(p[0]!, Rich(p[1]));
        actor.Set("pid", pid).Set("slot", r[2]);
        long level = (long)r[5]! + Uncounted;
        ShowLevel(actor, level);
        var quests = Of("quest_id, status, goals_reached", "character_quests");
        var items = Of("place, slot, uid, item_id, count, bound, basic_values, random_values, strength_level, wear, enchant_item, gems", "character_items").Select(i =>
        {
            var item = new LuaTable(i[..6]);
            var up = Upgraded(i, 8);
            bool better = up != CloudriseReborn.Upgrade.None;
            if (better || i[6] is not null || i[7] is not null || !Items.IsEquip((int)(long)i[3]!)) item.Array.AddRange([FromJson(i[6]), FromJson(i[7])]);
            if (better) item.Array.Add(up.Save()); // also of a piece that has no values of its own
            return (object?)item; // without values the bag draws new ones
        });
        if (Of("slot, exterior_id", "character_outfits") is { Count: > 0 } worn) actor.Set(IStorage.MallKey, new LuaTable([.. worn.Select(o => (object?)new LuaTable(o))]));
        if (Of("mount_id", "character_favourite_mounts") is var favourites && favourites.Count > 0 || r[14] is 1L)
            actor.Set(IStorage.MountKey, new LuaTable([.. favourites.Select(m => m[0])]).Set("flying", r[14]));
        if (Rich(r[15]) is LuaTable preferences) actor.Set(IStorage.PreferenceKey, preferences);
        LuaTable Lines(string columns, string table) => new([.. Of(columns, table).Select(o => (object?)new LuaTable(o))]);
        var (recipes, materials) = (Lines("recipe_id, crafted, next_at", "character_recipes"), Lines("material_id, count", "character_materials"));
        var life = Rows(_read, "SELECT life_level, life_exp FROM characters WHERE id = @0", pid)[0];
        if (recipes.Array.Count + materials.Array.Count > 0 || life[0] is not 1L || life[1] is not 0L)
            actor.Set(IStorage.CraftKey, new LuaTable().Set("recipes", recipes).Set("materials", materials).Set("life", new LuaTable(life)));
        if (Rows(_read, "SELECT online_ms FROM characters WHERE id = @0", pid) is [[long and > 0 and var online, ..], ..]) actor.Set(IStorage.OnlineKey, new LuaTable().Set("ms", online));
        if (Lines("collection_id, level, experience, since", "character_collections") is { Array.Count: > 0 } collected) actor.Set(IStorage.CollectionKey, collected);
        return actor.Set(IStorage.PlaceKey, new LuaTable(r[8..13]))
            .Set(IStorage.QuestKey, new LuaTable()
                .Set("seen", new LuaTable([.. Of("cutscene_id", "character_cutscenes").Select(row => row[0])]))
                .Set("biographies", Lines("biography_id, finished, running", "character_biographies"))
                .Set("round", new LuaTable([.. Of("quest_id", "character_biography_steps").Select(row => row[0])]))
                .Set("marks", Lines("biography_id, online_ms", "character_biography_marks"))
                .Set("reputations", Lines("faction_id, points", "character_reputations"))
                .Set("reputation_paid", Lines("kind, source_id", "character_reputation_rewards"))
                .Set("weekly", Lines("week, finished, last_day", "character_biography_weeks"))
                .Set("residence", new LuaTable([.. Of("task_id, day_number, progress, claimed", "character_residence_tasks").Select(row => (object?)new LuaTable(row))]))
                .Set("done", new LuaTable([.. quests.Where(q => q[1] is "done").Select(q => q[0])]))
                .Set("active", new LuaTable([.. quests.Where(q => q[1] is not "done").Select(q => (object?)new LuaTable(q[0], q[1] is "ready" ? 4L : 3L, q[2]))])))
            .Set(IStorage.ItemKey, new LuaTable().Set("money", r[7]).Set("level", level).Set("exp", r[6]).Set("set", r[13])
                .Set("sets", new LuaTable([.. Of("number, name, short_name", "character_equipment_sets").Select(s => (object?)new LuaTable(s[1], s[2]))]))
                .Set("items", new LuaTable([.. items]))
                .Set("claims", new LuaTable([.. Of("map, difficulty, source, period", "character_dungeon_loot").Select(w => (object?)new LuaTable(w[0], w[1], w[2], w[3]))]))
                .Set("waiting", new LuaTable([.. Of("position, item_id, count", "character_waiting_items").Select(w => (object?)new LuaTable(w[1], w[2]))])));
    }

    // ---- the files from before there was a database ----

    public bool IsImported(string file) { lock (_reading) return Number(_read, "SELECT count(*) FROM imported_files WHERE name = @0", file) > 0; }
    public void Unreadable(string owner) => _unreadable.Add(owner);
    public HashSet<long> Ids() { lock (_reading) return [.. Rows(_read, "SELECT id FROM characters").Select(r => (long)r[0]!)]; }

    /// <summary>All characters of an old file or none. Only at the start, before anything else is saved.</summary>
    public void Import(string file, string owner, List<LuaTable> actors)
    {
        Dictionary<long, Change> all = actors.ToDictionary(a => (long)a["pid"]!, a => Change.New(owner, a));
        lock (_gate)
        {
            while (Writing) Monitor.Wait(_gate);
            using var t = _write.BeginTransaction();
            foreach (var (pid, change) in all) Write(pid, change);
            Do(_write, "INSERT INTO imported_files (name, imported_at) VALUES (@0, @1)", file, Now);
            t.Commit();
        }
    }

    // ---- values ----

    static long N(object? v) => v switch { long n => n, double d => (long)d, _ => 0 };
    static double R(object? v) => v switch { double d => d, long n => n, _ => 0 };
    static List<object?> List(object? v) => (v as LuaTable)?.Array ?? [];
    static object? Plain(object? v) => v is long or double or string ? v : Pickle.Pack(v);
    static object? Rich(object? v)
    {
        if (v is not byte[] raw) return v;
        try { return Pickle.Unpack(raw).FirstOrDefault(); } catch (InvalidDataException) { return null; }
    }

    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static string? ToJson(object? values) => List(values) is { Count: > 0 } all ? JsonSerializer.Serialize(all.Select(Equips.Value.From).OfType<Equips.Value>(), Json) : null;
    static LuaTable FromJson(object? text)
    {
        if (text is not string s) return new();
        try { return new([.. (JsonSerializer.Deserialize<Equips.Value?[]>(s, Json) ?? []).Select(v => (object?)v?.Save())]); }
        catch (JsonException e) { Program.Log("WARNING: stats of an item in the database cannot be read: " + e.Message); return new(); }
    }

    // ---- for whoever works with the file, all SQL is here and in Accounts ----

    static SqliteCommand Command(SqliteConnection c, string sql, object?[] values)
    {
        var command = c.CreateCommand();
        command.CommandText = sql;
        foreach (var (i, v) in values.Index())
        {
            var p = command.CreateParameter();
            p.ParameterName = "@" + i;
            p.Value = v ?? DBNull.Value;
            command.Parameters.Add(p);
        }
        return command;
    }
    public static int Do(SqliteConnection c, string sql, params object?[] values) { using var command = Command(c, sql, values); return command.ExecuteNonQuery(); }
    public static long Number(SqliteConnection c, string sql, params object?[] values) { using var command = Command(c, sql, values); return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture); }
    public static List<object?[]> Rows(SqliteConnection c, string sql, params object?[] values)
    {
        using var command = Command(c, sql, values);
        using var r = command.ExecuteReader();
        var all = new List<object?[]>();
        while (r.Read())
        {
            var row = new object?[r.FieldCount];
            for (int i = 0; i < row.Length; i++) row[i] = r.IsDBNull(i) ? null : r.GetValue(i);
            all.Add(row);
        }
        return all;
    }
}
