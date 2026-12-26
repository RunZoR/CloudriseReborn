namespace CloudriseReborn;

/// <summary>
/// Commands typed into the chat line, for administrators only, except !guild and !leave. The right is checked here for every single command.
/// A command answers only when nothing else shows what happened. The list in docs/COMMANDS.md belongs to <see cref="Help"/>.
/// </summary>
sealed partial class Game
{
    /// <summary>One line each for !help. No angle or square brackets: the client may read them as markup.</summary>
    static readonly (string Name, string Text)[] Help =
    [
        ("help", "!help (command): lists the commands"),
        ("guild", "!guild disband NAME: end your own guild for good. Every player may use this one"),
        ("leave", "!leave: leave the dungeon. Every player may use this one"),
        ("who", "!who: players online"),
        ("where", "!where (player): map and position"),
        ("level", "!level N (player): set the level, 1 to 73"),
        ("item", "!item ID (count) (player): give items"),
        ("gift", "!gift ID COUNT player: send items by letter, also to somebody who is offline"),
        ("money", "!money AMOUNT (player): give silver, a negative amount takes it away"),
        ("coins", "!coins AMOUNT (player): give shop coins, a negative amount takes them away"),
        ("heal", "!heal (player): full health, qi and class points"),
        ("kit", "!kit (player): what it takes to strengthen and enchant the weapon that is worn"),
        ("wear", "!wear PERCENT (player): wear out what is worn, to try repairs"),
        ("fly", "!fly (on or off) (player): allow flying without the quest, off takes that back"),
        ("tp", "!tp player: travel to a player"),
        ("summon", "!summon player: bring a player to you"),
        ("map", "!map N: travel to a map"),
        ("start", "!start: travel to the starting point"),
        ("npc", "!npc ID: travel to an NPC"),
        ("dungeon", "!dungeon (ID) (difficulty): list the dungeons, travel to an entrance, or enter at once"),
        ("announce", "!announce text: message to everybody"),
        ("kick", "!kick player: disconnect a player"),
        ("ban", "!ban player or account: lock the account and disconnect"),
        ("unban", "!unban account: unlock it"),
        ("enemy", "!enemy ID: put an enemy here, for testing"),
        ("buff", "!buff ID: give yourself a buff, for testing"),
        ("learn", "!learn ID or all (player): learn a recipe, for testing"),
        ("material", "!material ID COUNT (player): put pocket materials, for testing"),
    ];

    const int MostGiven = 1000;
    const long MostMoney = 1_000_000_000;

    /// <summary>The role counts as it is now, not as it was at the login.</summary>
    bool MayCommand(Connection c) => c.Admin && (accounts is null || accounts.Find(c.Account) is { Admin: true, Banned: false });

    async Task Command(Connection c, string line, CancellationToken stop)
    {
        if (await GuildCommand(c, line, stop) || await LeaveCommand(c, line, stop)) return;
        if (!MayCommand(c)) { c.Log("Command refused, the account is not an administrator"); return; }
        if (!c.InWorld || c.Selected is null || line.Length > 500) return;
        var w = line[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length == 0) return;
        c.Log($"Command from {c.Account}: {Pickle.Dump(line)}");
        string From(int i) => string.Join(' ', w.Skip(i));
        Task Say(string text) => Tell(c, text, stop);
        Task Usage(string name) => Say("Use: " + Help.First(h => h.Name == name).Text);
        bool Number(int i, out int n) { n = 0; return i < w.Length && int.TryParse(w[i], out n); }

        switch (w[0].ToLowerInvariant())
        {
            case "help" or "hilfe":
                var wanted = Help.Where(h => w.Length < 2 || h.Name.Equals(w[1].TrimStart('!'), StringComparison.OrdinalIgnoreCase)).ToArray();
                if (wanted.Length == 0) { await Say("Unknown command. !help lists all."); break; }
                foreach (var (_, text) in wanted) await Say(text);
                break;
            case "who":
                var playing = SignedIn().Where(o => o.Selected is not null).Select(o => $"{NameOf(o)} (level {ShownLevel(o)}, map {o.Place.Map})").Order().ToArray();
                await Say($"{playing.Length} online");
                foreach (var some in playing.Take(40).Chunk(4)) await Say(string.Join(", ", some));
                break;
            case "where":
            {
                if (await Target(c, From(1), stop) is not { } t) break;
                await Say(FormattableString.Invariant($"{NameOf(t)}: map {t.Place.Map}, x {t.Place.X:0}, y {t.Place.Y:0}, z {t.Place.Z:0}"));
                break;
            }
            case "level" or "stufe":
            {
                if (!Number(1, out int level) || level < 1 || level > Levels.Last - Levels.First + 1) { await Usage("level"); break; }
                await OnTarget(c, From(2), stop, async t =>
                {
                    t.Items!.SetLevel(Levels.First - 1 + level);
                    await ItemNews(t, stop);
                    if (t != c) await Say($"{NameOf(t)} is now level {level}");
                });
                break;
            }
            case "item":
            {
                if (!Number(1, out int kind) || Items.Of(kind) is null) { await (w.Length < 2 ? Usage("item") : Say("There is no item with this ID")); break; }
                bool counted = Number(2, out int count);
                count = counted ? Math.Clamp(count, 1, MostGiven) : 1;
                await OnTarget(c, From(counted ? 3 : 2), stop, async t =>
                {
                    t.Items!.Give(kind, count);
                    await ItemNews(t, stop);
                    if (t != c) await Say($"{NameOf(t)} got {count} of item {kind}");
                });
                break;
            }
            case "gift":
            {
                if (w.Length < 4 || !Number(1, out int kind) || !Number(2, out int count) || count < 1) { await Usage("gift"); break; }
                if (Items.Of(kind) is not { } what) { await Say("There is no item with this ID"); break; }
                if (_mail.Find(From(3)) is not { } to) { await Say($"There is no player named {From(3)}"); break; }
                count = Math.Min(count, 100);
                int stack = Math.Max(1, what.Stack);
                Bag.Parcel[] parcels = [.. Enumerable.Range(0, (count + stack - 1) / stack).Select(i => Bag.Parcel.New(kind, Math.Min(stack, count - i * stack)))];
                if (_mail.FromServer(to.Pid, Config.Now.ServerName, "A gift for you", "Something for you is in this letter.", 0, parcels)) await Say($"A letter to {to.Name} is on its way");
                break;
            }
            case "money":
            {
                if (w.Length < 2 || !long.TryParse(w[1], out long amount)) { await Usage("money"); break; }
                amount = Math.Clamp(amount, -MostMoney, MostMoney);
                await OnTarget(c, From(2), stop, async t =>
                {
                    t.Items!.Pay(amount);
                    await ItemNews(t, stop);
                    if (t != c) await Say($"{NameOf(t)} now has {t.Items.Money} silver");
                });
                break;
            }
            case "coins":
            {
                if (w.Length < 2 || !long.TryParse(w[1], out long amount)) { await Usage("coins"); break; }
                amount = Math.Clamp(amount, -Mall.MostCoins, Mall.MostCoins);
                await OnTarget(c, From(2), stop, async t =>
                {
                    t.Mall!.Pay(amount);
                    await MallNews(t, stop);
                    await Say($"{NameOf(t)} now has {t.Mall.Coins} shop coins, shared by all characters of the account");
                });
                break;
            }
            case "learn":
            {
                bool all = w.ElementAtOrDefault(1) is "all";
                if (!all && (!Number(1, out int recipe) || Crafting.Of(recipe) is null)) { await (w.Length < 2 ? Usage("learn") : Say("There is no recipe with this ID")); break; }
                await OnTarget(c, From(2), stop, async t =>
                {
                    var craft = Craft(t);
                    int[] due = [.. (all ? Crafting.Recipes.Select(r => r.Key) : [int.Parse(w[1])]).Where(id => !craft.Learned.ContainsKey(id))];
                    foreach (int id in due) craft.Learned[id] = (0, 0);
                    Store(t, IStorage.CraftKey, craft.Save());
                    foreach (int id in due) await t.Send(stop, RecipeLearned, id);
                    await Say($"{NameOf(t)} learned {due.Length}");
                });
                break;
            }
            case "material":
            {
                if (!Number(1, out int kind) || Crafting.MaterialOf(kind) is not { } material || !Number(2, out int count)) { await Usage("material"); break; }
                await OnTarget(c, From(3), stop, async t =>
                {
                    var craft = Craft(t);
                    int now = Math.Clamp(craft.Has(kind) + Math.Clamp(count, -MostGiven, MostGiven), 0, material.Capacity);
                    if (now > 0) craft.Materials[kind] = now; else craft.Materials.Remove(kind);
                    Store(t, IStorage.CraftKey, craft.Save());
                    await Materials(t, [kind], stop);
                    await Say($"{NameOf(t)} now has {now} of material {kind}");
                });
                break;
            }
            case "heal":
                await OnTarget(c, From(1), stop, async t =>
                {
                    _fight.Restore(Pid(t.Selected!));
                    await Say($"{NameOf(t)} is healed");
                });
                break;
            case "kit":
                await OnTarget(c, From(1), stop, async t =>
                {
                    if (t.Items!.GiveKit() is not { } text) { await Say($"There is no weapon to strengthen for {NameOf(t)} at this level. Try !level 73"); return; }
                    await ItemNews(t, stop);
                    await Say(text);
                });
                break;
            case "wear":
            {
                if (!Number(1, out int percent) || percent is < 1 or > 100) { await Usage("wear"); break; }
                await OnTarget(c, From(2), stop, async t =>
                {
                    t.Items!.WearOut(percent);
                    await ItemNews(t, stop);
                    if (t != c) await Say($"The equipment of {NameOf(t)} is worn by {percent} % more");
                });
                break;
            }
            case "fly":
            {
                string word = w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
                bool on = word != "off";
                await OnTarget(c, From(word is "on" or "off" ? 2 : 1), stop, async t =>
                {
                    t.Mounts!.Gift = on;
                    SaveMounts(t);
                    if (LearnToFly(t)) await t.SendFrame(World.SyncUpdate, World.MayFly(Pid(t.Selected!), t.Mounts.MayFly), stop);
                    await Say(on ? $"{NameOf(t)} can fly now, on mounts and maps that allow it" : t.Mounts.MayFly ? $"{NameOf(t)} still flies, the quest for it is done" : $"{NameOf(t)} needs the quest to fly again");
                });
                break;
            }
            case "tp" or "goto":
            {
                if (w.Length < 2) { await Usage("tp"); break; }
                if (await Target(c, From(1), stop) is not { } t) break;
                if (t == c) { await Say("That is you"); break; }
                if (!t.InWorld) { await Say($"{NameOf(t)} is not on a map right now"); break; }
                await With(c, stop, () => { c.Guest = t.Place.Copy; return GoTo(c, t.Place, stop); });
                break;
            }
            case "summon":
            {
                if (w.Length < 2) { await Usage("summon"); break; }
                var here = c.Place;
                await OnTarget(c, From(1), stop, async t =>
                {
                    if (t == c) { await Say("That is you"); return; }
                    t.Guest = here.Copy;
                    await GoTo(t, here, stop);
                    await Say($"{NameOf(t)} is on the way");
                });
                break;
            }
            case "map" or "karte" or "start" or "npc":
                if (Travel.Command(line, c.Place.Map, c.Selected?["prop_base_vocation"] is long way ? (int)way : 0) is { } goal) await With(c, stop, () => GoTo(c, goal, stop));
                else await Say("Unknown map or NPC, or the map has no travel point");
                break;
            case "dungeon":
                if (w.Length < 2)
                {
                    foreach (var some in Dungeons.All.Chunk(4))
                        await Say(string.Join(", ", some.Select(d => $"{d.Key} (level {d.Value.Modes.Values.Min(m => m.Level) - Levels.First + 1}, difficulty {string.Join("/", d.Value.Modes.Keys)})")));
                }
                else if (!Number(1, out int dungeon) || !Dungeons.All.TryGetValue(dungeon, out var wantedDungeon)) await Say("There is no dungeon with this ID. !dungeon lists all");
                else if (Number(2, out int difficulty)) await With(c, stop, () => EnterDungeon(c, dungeon, difficulty, stop));
                else if (wantedDungeon.Door is not { } door) await Say("The entrance of this dungeon is not known. Add a difficulty to enter at once");
                else await With(c, stop, () => GoTo(c, new(door.Map, door.Place[0] + 150, door.Place[1], door.Place[2] + 20, 180), stop));
                break;
            case "announce":
            {
                if (w.Length < 2) { await Usage("announce"); break; }
                var text = "Server: " + line[(line.IndexOf(' ') + 1)..].Trim();
                // Channel 5 is the world channel.
                foreach (var o in SignedIn().Where(o => o.InWorld)) await o.Send(stop, World.ChatMessage, 5L, World.PlayerLink(c.Selected!), text, null);
                break;
            }
            case "kick":
            {
                if (w.Length < 2) { await Usage("kick"); break; }
                if (await Target(c, From(1), stop) is not { } t) break;
                if (t == c) { await Say("That is you"); break; }
                var name = NameOf(t);
                t.Kick($"kicked by {c.Account}");
                await Say($"{name} is disconnected");
                break;
            }
            case "ban" or "unban":
                await Ban(c, w[0].Equals("ban", StringComparison.OrdinalIgnoreCase), From(1), stop);
                break;
            case "enemy" or "gegner":
                if (Combat.Create(Number(1, out int tid) ? tid : 615, c.Place) is { } enemy)
                {
                    var added = _fight.Add(enemy, c.Place.Map, c.Place.Scene);
                    foreach (var o in OnScene(added.Scene)) Present(o, added);
                }
                else await Say("There is no enemy with this ID");
                break;
            case "buff":
                if (Number(1, out int buff)) _fight.Give(Pid(c.Selected!), buff);
                else await Usage("buff");
                break;
            default:
                await Say("Unknown command. !help lists all.");
                break;
        }
    }

    async Task Ban(Connection c, bool ban, string who, CancellationToken stop)
    {
        Task Say(string text) => Tell(c, text, stop);
        if (accounts is null) { await Say("Bans need accounts with passwords (start with -Accounts or -Lan)"); return; }
        if (who.Length == 0) { await Say("Use: " + Help.First(h => h.Name == (ban ? "ban" : "unban")).Text); return; }
        // A player who is online may be named by the character, anybody else by the account.
        var account = (ban ? Find(who)?.Account : null) ?? who;
        var result = accounts.SetBanned(account, ban);
        await Say(result switch
        {
            Accounts.BanChange.NotFound => $"There is no player or account {account}",
            Accounts.BanChange.IsAdmin => $"{account} is an administrator. Remove that role first.",
            Accounts.BanChange.Unchanged => $"Account {account} is already {(ban ? "banned" : "unlocked")}",
            _ => $"Account {account} is {(ban ? "banned" : "unlocked")}",
        });
        if (ban && result is Accounts.BanChange.Changed or Accounts.BanChange.Unchanged)
            foreach (var o in SignedIn().Where(o => o.Account.Equals(account, StringComparison.OrdinalIgnoreCase))) o.Kick($"banned by {c.Account}");
    }

    static string NameOf(Connection o) => o.Selected?["prop_base_name"] as string ?? o.Account;
    static int ShownLevel(Connection o) => (o.Items?.Level ?? Levels.First) - Levels.First + 1;
    Connection? Find(string name) => SignedIn().FirstOrDefault(o => o.Selected?["prop_base_name"] is string n && NameKey(n).Equals(NameKey(name), StringComparison.OrdinalIgnoreCase));

    /// <summary>A player who is online, by the name of the character. No name means oneself.</summary>
    async Task<Connection?> Target(Connection c, string name, CancellationToken stop)
    {
        if (name.Length == 0) return c;
        if (Find(name) is { } found) return found;
        await Tell(c, $"No player named {name} is online", stop);
        return null;
    }

    /// <summary>Changes a player's things, while nothing else does.</summary>
    async Task OnTarget(Connection c, string name, CancellationToken stop, Func<Connection, Task> change)
    {
        if (await Target(c, name, stop) is not { } t) return;
        await With(t, stop, async () =>
        {
            if (t.InWorld && t.Selected is not null && t.Items is not null) await change(t);
            else await Tell(c, $"{NameOf(t)} is not on a map right now", stop);
        });
    }

    static async Task With(Connection t, CancellationToken stop, Func<Task> act)
    {
        await t.Gate.WaitAsync(stop);
        try { await act(); }
        finally { t.Gate.Release(); }
    }

    /// <summary>An answer that only the administrator sees. Sent on the nearby channel, which the real client is known to show.</summary>
    static Task Tell(Connection c, string text, CancellationToken stop) =>
        c.Selected is { } me ? c.Send(stop, World.ChatMessage, 0L, World.PlayerLink(me), "Server: " + text, null) : Task.CompletedTask;
}
