namespace CloudriseReborn;

/// <summary>
/// Chat commands. Only the player commands below are handled before the administrator check.
/// A command answers only when nothing else shows what happened. The list in docs/COMMANDS.md belongs to <see cref="Help"/>.
/// </summary>
sealed partial class Game
{
    /// <summary>One line each for !help. No angle or square brackets: the client may read them as markup.</summary>
    static readonly (string Name, string Text)[] Help =
    [
        ("help", "!help (command): lists the commands"),
        ("guild", "!guild disband NAME: end your own guild for good. Every player may use this one"),
        ("leave", "!leave: leave the dungeon or the planet with the homes. Every player may use this one"),
        ("story", "!story: asks whether to go to the next part of a quest no road leads to, or out of there again. Every player may use this one"),
        ("compass", "!compass: use the treasure compass. At a Dragonstar it surveys your treasure maps of this place. Every player may use this one"),
        ("biography", "!biography: back to the place of the running biography if no travel point leads there. Every player may use this one"),
        ("story", "!story (number): back to a place of the main story if no travel point leads there. Every player may use this one"),
        ("hints", "!hints off: no more hints for beginners. !hints on: all of them again. Every player may use these"),
        ("warnings", "!warnings on: large lines say what to do against the skills of a boss. !warnings off: none of them. Every player may use these"),
        ("astral", "!astral: your Astral Points. !astral reset puts out all stars of the map in use. Every player may use these. For testing: !astral points N (player)"),
        ("build", "!build: open build mode on your own plot"),
        ("blueprint", "!blueprint: list slots, or use !blueprint save N, load N or name N TITLE on your plot"),
        ("relocate", "!relocate: open the relocation map next to the residence manager on the home planet"),
        ("who", "!who: players online"),
        ("where", "!where (player): map and position"),
        ("level", "!level N (player): set the level, 1 to 73"),
        ("item", "!item ID (count) (player): give items"),
        ("find", "!find TEXT: look for items by name, for their IDs"),
        ("gift", "!gift ID COUNT player: send items by letter, also to somebody who is offline"),
        ("money", "!money AMOUNT (player): give silver, a negative amount takes it away"),
        ("coins", "!coins AMOUNT (player): give shop coins, a negative amount takes them away"),
        ("heal", "!heal (player): full health, qi and class points, also for somebody who has fallen"),
        ("revive", "!revive (player or all): get up again on the spot, also in a dungeon, without the wait. all: you and your group"),
        ("master", "!master: open the window of the game master in the browser, with buttons for most of these commands"),
        ("ready", "!ready (player): level 73, a complete outfit, potions, silver and flying, everything a new character needs to come along"),
        ("gear", "!gear (LEVEL) (player): a complete outfit for the class and the chosen way of fighting, put on at once. LEVEL is that of the equipment, 10 to 285"),
        ("together", "!together ID DIFFICULTY: one group for everybody online and all of you into this dungeon"),
        ("again", "!again: the dungeon you are in begins again for everybody in it, in front of the same boss"),
        ("safe", "!safe (on or off) (player): whoever would fall gets the whole health back instead, for testing"),
        ("strength", "!strength PERCENT: how hard enemies and bosses hit, for small groups in large dungeons, until the server stops. For good it is enemies.damage in data/server.json"),
        ("kit", "!kit (player): what it takes to strengthen and enchant the weapon that is worn"),
        ("gems", "!gems (player): gems for the worn equipment with sockets, or a piece with sockets and gems for it"),
        ("wear", "!wear PERCENT (player): wear out what is worn, to try repairs"),
        ("fly", "!fly (on or off) (player): allow flying without the quest, off takes that back"),
        ("lantern", "!lantern (on, off or a spirit's ID) (player): give the Underworld Lantern without its quest, take that back, or travel to a spirit"),
        ("event", "!event: the Heroic Events that are open here. !event ID: open one and travel there. !event end: end all of this map"),
        ("collection", "!collection ID (player): give a collection, e.g. one a biography asks for. !collection find ID: travel to a hidden one"),
        ("treasure", "!treasure N (player): a treasure map of this place, N from 1 to 5. !treasure go: next to a surveyed one of this place"),
        ("pet", "!pet all, NUMBER or off (player): looks for the companion. Without a word it lists them"),
        ("unlock", "!unlock (player): everything a quest unlocks counts as unlocked, flying and levels of skills. !fly off takes it back"),
        ("quest", "!quest ID (player): everything before this quest counts as done and you stand in front of whoever gives it, for testing"),
        ("tp", "!tp player or city: online players take priority"),
        ("summon", "!summon player: bring a player to you"),
        ("map", "!map number or name: travel to a map, e.g. !map Cloudrise"),
        ("start", "!start: travel to the starting point"),
        ("npc", "!npc ID: travel to an NPC"),
        ("dungeon", "!dungeon (ID) (difficulty): list the dungeons, travel to an entrance, or enter at once"),
        ("boss", "!boss (NUMBER): list the bosses of the open world, or travel to one. Inside a dungeon those who stand there"),
        ("home", "!home: travel to your home, or to the planet where plots are sold. For testing: !home resources (N), furniture, recipes, level N, facilities N, grow"),
        ("announce", "!announce text: message to everybody"),
        ("kick", "!kick player: disconnect a player"),
        ("ban", "!ban player or account: lock the account and disconnect"),
        ("unban", "!unban account: unlock it"),
        ("mute", "!mute TIME player or account: no chat for that time, e.g. 30m, 2h or 7d. You can specify account:NAME or character:NAME. !mute alone lists who is muted"),
        ("unmute", "!unmute player or account: may write in the chat again"),
        ("reports", "!reports (NUMBER or player): open reports of players, one of them in full, or all about a player. !reports done NUMBER closes one"),
        ("grantadmin", "!grantadmin account or character: grant administrator rights. You can specify account:NAME or character:NAME"),
        ("revokeadmin", "!revokeadmin account or character: remove administrator rights. You can specify account:NAME or character:NAME"),
        ("test", "!test: a guided test of what is new. It prepares everything, says what to do and asks. Answer with !yes, !no WHAT HAPPENED or !skip. !test list shows all, !test NUMBER a certain one"),
        ("enemy", "!enemy ID: put an enemy here, for testing"),
        ("partner", "!partner: a friend with little health to practise healing, shields and driving out on. !partner fall: he has to be raised. !partner off: he goes"),
        ("tryout", "!tryout: posts to press every skill of your class at once, the server writes down what each one does. Again: what is left. !tryout off ends it"),
        ("own", "!own: the dungeons somebody has built himself. !own NAME: play one with your group. They are built in the window of the game master"),
        ("portal", "!portal: inside a dungeon, the portal after the closest boss opens where you stand from now on. !portal begin: the way to this boss begins here. !portal off: both as before"),
        ("dummy", "!dummy (LEVEL): put a post here to practise on, it tells the damage per second. !dummy off takes away everything you put on this map"),
        ("phase", "!phase NUMBER or NAME: let the boss you fight jump to a phase of its file, for testing"),
        ("cast", "!cast ID: the nearest enemy uses this skill against you at once, for testing"),
        ("slay", "!slay: the boss nearby, or else the nearest enemy, falls at once and leaves its loot, for testing"),
        ("voice", "!voice TEXT or event:/…: play a spoken line and list the others that fit, for testing"),
        ("music", "!music TEXT or event:/…: play music from the client and list the others that fit, for a boss file. !music off stops it"),
        ("buff", "!buff ID (SECONDS or off): give yourself a buff or take it away, for testing. !buff NAME lists those with this name"),
        ("light", "!light (NAME): the sets of light of this map, or switch everybody on it to one of them, for testing. !light off: the usual one"),
        ("scripts", "!scripts on, quiet, enemies or off: skills, buffs and passives of everybody (on, quiet), only those of the enemies or none follow the programs of the game, until the server stops. on and enemies also write to the log what they do"),
        ("skills", "!skills level or all: the skills of a class come with the level of the character as in the original, or all are there from the start, until the server stops. For good it is skillsByLevel in data/server.json"),
        ("learn", "!learn ID or all (player): learn a recipe, for testing"),
        ("material", "!material ID COUNT (player): put pocket materials, for testing"),
        ("reputation", "!reputation (FACTION POINTS) (player): your reputation, or give points with a faction, for testing. A negative number takes them away"),
        ("life", "!life LEVEL (player): set the profession level, for testing"),
    ];

    /// <summary>Whether there is a command with this name, for the list of the guided test.</summary>
    internal static bool Knows(string command) => Help.Any(h => command.TrimStart('!').Split(' ')[0].Equals(h.Name, StringComparison.OrdinalIgnoreCase));

    const int MostGiven = 1000, LongestBuff = 86_400; // seconds
    const long MostMoney = 1_000_000_000;

    /// <summary>The role counts as it is now, not as it was at the login.</summary>
    bool MayCommand(Connection c) => c.Admin && (accounts is null || accounts.Find(c.Account) is { Admin: true, Banned: false });

    async Task Command(Connection c, string line, CancellationToken stop)
    {
        if (await GuildCommand(c, line, stop) || await LeaveCommand(c, line, stop) || await CompassCommand(c, line, stop) || await StoryCommand(c, line, stop) || await BiographyCommand(c, line, stop) || await AstralCommand(c, line, stop) || await HintCommand(c, line, stop) || await WarningCommand(c, line, stop) || await TrialCommand(c, line, stop) || await ResidenceCommand(c, line, stop)) return;
        if (!MayCommand(c)) { c.Log("Command refused, the account is not an administrator"); return; }
        if (!c.InWorld || c.Selected is null || line.Length > 500) return;
        var w = line[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length == 0) return;
        c.Log($"Command from {c.Account}: {Pickle.Dump(line)}");
        string From(int i) => string.Join(' ', w.Skip(i));
        Task Say(string text) => Tell(c, text, stop);
        Task Usage(string name) => Say("Use: " + Help.First(h => h.Name == name).Text);
        bool Number(int i, out int n) { n = 0; return i < w.Length && int.TryParse(w[i], out n); }

        async Task ToMap(string name)
        {
            var ids = Travel.Named(name);
            if (ids.Length == 0) await Say("Unknown destination. Try !map Cloudrise or !map 14");
            else if (ids.Length > 1) await Say("Several destinations. Use !map with one of these numbers: " + string.Join(", ", ids));
            else if (Travel.Command($"!map {ids[0]}", c.Place.Map) is { } place)
                await With(c, stop, () => GoTo(c, place, stop));
        }

        if (await MasterCommand(c, w, stop)) return;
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
                    await Lift(t, level, stop);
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
            case "skills":
            {
                if (w.Length < 2 || w[1].ToLowerInvariant() is not ("level" or "all")) { await Usage("skills"); break; }
                Config.Now = Config.Now with { SkillsByLevel = w[1].Equals("level", StringComparison.OrdinalIgnoreCase) };
                foreach (var o in SignedIn().Where(o => o.InWorld))
                    await With(o, stop, async () =>
                    {
                        if (!o.InWorld || o.Selected is not { } them || o.Items is not { } theirs) return;
                        await SkillNews(o, stop);
                        o.Post(World.SyncUpdate, World.Bars(Pid(them), theirs.Vocation, them[IStorage.PreferenceKey] as LuaTable, GrowthOf(o)));
                    });
                await Say(Config.Now.SkillsByLevel ? "Skills come with the level of the character and with quests now" : "All skills of a class are there from the start now");
                break;
            }
            case "quest":
            {
                if (!Number(1, out int wantedQuest) || !Quests.All.TryGetValue(wantedQuest, out var opened)) { await (w.Length < 2 ? Usage("quest") : Say("There is no quest with this ID")); break; }
                await OnTarget(c, From(2), stop, async t =>
                {
                    if (t.Quests is not { } s || !s.Renew(wantedQuest)) { await Say("This quest belongs to another class"); return; }
                    if (t.Items!.Level < s.Level) t.Items.SetLevel(s.Level);
                    await SaveQuests(t, stop, arriving: true);
                    // One without a giver begins by itself on arrival, where the one before it ends.
                    var last = opened.Pre.Select(Quests.All.GetValueOrDefault).FirstOrDefault(q => q is { SubmitNpc: not 0 });
                    var giver = opened.AcceptNpc != 0 || last is null ? (opened.Map, Tid: opened.AcceptNpc) : (last.SubmitMap, Tid: last.SubmitNpc);
                    await GoTo(t, Secluded.Arrival(new(giver.Item1, [giver.Tid], opened.Goals.FirstOrDefault(g => g.Map == giver.Item1)?.Place, false)), stop);
                });
                break;
            }
            case "find":
            {
                if (w.Length < 2) { await Usage("find"); break; }
                const int Shown = 15;
                var (best, all) = Goods.Find(From(1), Shown);
                if (all == 0) { await Say("No item has that in its name"); break; }
                foreach (int id in best) await Say($"{id}{World.ItemLink(id)}");
                if (all > Shown) await Say($"{all - Shown} more. Another word makes the list shorter");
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
                    int now = Math.Clamp(craft.Has(kind) + Math.Clamp(count, -MostGiven, MostGiven), 0, material.CapacityAt(craft.Level));
                    if (now > 0) craft.Materials[kind] = now; else craft.Materials.Remove(kind);
                    Store(t, IStorage.CraftKey, craft.Save());
                    await Materials(t, [kind], stop);
                    await Say($"{NameOf(t)} now has {now} of material {kind}");
                });
                break;
            }
            case "reputation":
            {
                if (w.Length == 1)
                {
                    if (c.Quests?.Standing is { } own)
                        foreach (var some in Reputations.Factions.Keys.Where(id => own.PointsOf(id) != Reputations.Factions[id].Start).Select(id => $"{id}: level {Reputations.Levels[own.LevelOf(id) - 1].Shown}, {own.PointsOf(id) - Reputations.Factions[id].Start} points").DefaultIfEmpty("No reputation yet").Chunk(4))
                            await Say(string.Join(". ", some));
                    break;
                }
                if (!Number(1, out int faction) || !Reputations.Factions.ContainsKey(faction) || !Number(2, out int amount) || amount is < -100_000 or > 100_000) { await Usage("reputation"); break; }
                await OnTarget(c, From(3), stop, async t =>
                {
                    int added = await GainReputation(t, faction, amount, 0, stop);
                    await Say($"{NameOf(t)}: {added} points with faction {faction}, now level {(t.Quests is { } q ? Reputations.Levels[q.Standing.LevelOf(faction) - 1].Shown : 0)}");
                });
                break;
            }
            case "life":
            {
                if (!Number(1, out int step) || step < 1 || step > Crafting.TopLevel) { await Usage("life"); break; }
                await OnTarget(c, From(2), stop, async t =>
                {
                    var craft = Craft(t);
                    craft.SetLevel(step);
                    Store(t, IStorage.CraftKey, craft.Save());
                    await LifeNews(t, craft, stop);
                    await Say($"{NameOf(t)} now has profession level {craft.Level}");
                });
                break;
            }
            case "heal":
                await OnTarget(c, From(1), stop, async t =>
                {
                    Heal(t);
                    await Say($"{NameOf(t)} is healed");
                });
                break;
            case "revive" or "wiederbeleben":
            {
                if (From(1).Equals("all", StringComparison.OrdinalIgnoreCase))
                {
                    var raised = new List<string>();
                    foreach (var t in _teams.Mates(Pid(c.Selected!)).Append(c).Distinct())
                        await With(t, stop, async () => { if (await ReviveByCommand(t, stop)) raised.Add(NameOf(t)); });
                    await Say(raised.Count > 0 ? $"Back on their feet: {string.Join(", ", raised)}" : "Nobody in your group has fallen");
                    break;
                }
                await OnTarget(c, From(1), stop, async t =>
                {
                    if (!await ReviveByCommand(t, stop)) await Say($"{NameOf(t)} has not fallen");
                    else if (t != c) await Say($"{NameOf(t)} is back on their feet");
                });
                break;
            }
            case "kit":
                await OnTarget(c, From(1), stop, async t =>
                {
                    if (t.Items!.GiveKit() is not { } text) { await Say($"There is no weapon to strengthen for {NameOf(t)} at this level. Try !level 73"); return; }
                    await ItemNews(t, stop);
                    await Say(text);
                });
                break;
            case "gems":
                await OnTarget(c, From(1), stop, async t =>
                {
                    if (t.Items!.GiveGems() is not { } text) { await Say($"There is nothing with sockets for {NameOf(t)} at this level. Try !level 73"); return; }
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
            case "fly" or "unlock":
            {
                string word = w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
                bool on = word != "off";
                await OnTarget(c, From(word is "on" or "off" ? 2 : 1), stop, async t =>
                {
                    await AllowFlying(t, on, stop);
                    await Say(on ? $"{NameOf(t)} can fly now, on mounts and maps that allow it" : t.Mounts!.MayFly ? $"{NameOf(t)} still flies, the quest for it is done" : $"{NameOf(t)} needs the quest to fly again");
                });
                break;
            }
            case "treasure":
            {
                if (w.ElementAtOrDefault(1)?.ToLowerInvariant() == "go")
                {
                    if (c.Items?.Maps().FirstOrDefault(m => m.Open && m.Scene == c.Place.Map) is { } dig) await GoTo(c, new(dig.Scene, dig.Place[0] + 500, dig.Place[1], dig.Place[2], 180), stop);
                    else await Say("No surveyed treasure map of this place.");
                    break;
                }
                if (!Number(1, out int kind) || kind < 1 || kind > Treasures.Kinds.Length) { await Usage("treasure"); break; }
                await OnTarget(c, From(2), stop, async t =>
                {
                    if (Treasures.Draw(t.Items!, Treasures.Leads.Here, t.Place.Map, 1) is not [var scene]) { await Say($"No treasure map of this place for {NameOf(t)}: there are none, or enough."); return; }
                    t.Items!.AddMap(scene, kind - 1);
                    await NewTreasures(t, stop);
                });
                break;
            }
            case "lantern":
            {
                string word = w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
                if (int.TryParse(word, out int spirit))
                {
                    if (Spirits.All.FirstOrDefault(s => s.Tid == spirit) is { } s) await GoTo(c, new(s.Map, s.Place[0] - 600, s.Place[1], s.Place[2], 0), stop);
                    else await Say("Spirits: " + string.Join(", ", Spirits.All.GroupBy(x => Spirits.BodyOf(x.Map)).Select(g => $"map {g.Key}: {string.Join(" ", g.Select(x => x.Tid))}")));
                    break;
                }
                await OnTarget(c, From(word is "on" or "off" ? 2 : 1), stop, async t =>
                {
                    t.Items!.LanternGift = word != "off";
                    Store(t, ItemKey, t.Items.Save());
                    if (word != "off") await LightLantern(t, stop); else t.LanternTold = HasLantern(t);
                    await Say(HasLantern(t) ? $"{NameOf(t)} has the lantern" : $"{NameOf(t)} needs the quest for the lantern again");
                });
                break;
            }
            case "event":
            {
                string word = w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
                if (!Config.Now.Events.Enabled) await Say("Heroic Events are switched off in server.json.");
                else if (word == "end") { EndEvents(c.Place.Map); await Say("All events of this map are over."); }
                else if (int.TryParse(word, out int eventId) && HeroicEvents.Of(eventId) is { } chosen)
                {
                    OpenEvent(chosen);
                    if (c.Quests is { } mine && !HeroicEvents.IsOpen(chosen, mine)) await Say($"You cannot take part yet, it needs quest {string.Join(chosen.Any ? " or " : " and ", chosen.Pre)}. !quest helps.");
                    else if (c.Items is { } bag && !HeroicEvents.IsFor(chosen, bag.Level)) await Say("Your level is too low to take part. !level helps.");
                    await GoTo(c, new(chosen.Map, chosen.Place[0], chosen.Place[1], chosen.Place[2], 0), stop);
                }
                else await Say($"{EventsNow(c.Place.Map)} All: {string.Join(", ", HeroicEvents.All.GroupBy(e => e.Map).Select(g => $"map {g.Key}: {string.Join(" ", g.Select(e => e.Id))}"))}");
                break;
            }
            case "collection":
            {
                bool find = w.ElementAtOrDefault(1) == "find";
                if (!Number(find ? 2 : 1, out int id) || !Collectibles.All.TryGetValue(id, out var entry)) { await Usage("collection"); break; }
                if (find)
                {
                    if (Collectibles.Hidden.TryGetValue(id, out var spot)) await GoTo(c, new(spot.Map, spot.Place[0] - 200, spot.Place[1], spot.Place[2], 0), stop);
                    else await Say("Hidden collections: " + string.Join(", ", Collectibles.Hidden.Select(h => $"{h.Key} on map {h.Value.Map}")));
                    break;
                }
                await OnTarget(c, From(2), stop, async t =>
                {
                    if (t.Collected?.Add(id) != true) { await Say($"{NameOf(t)} has {entry.Name} already or cannot use it"); return; }
                    SaveCollections(t);
                    await TellCollected(t, id, 0, stop);
                    if (t.Quests is { } s) await Biographies.Refresh(t, s, stop);
                    await Say($"{NameOf(t)} has {entry.Name} now");
                });
                break;
            }
            case "pet":
                await OnTarget(c, From(2), stop, t => PetCommand(c, t, w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "", stop));
                break;
            case "astral":
                if (!w[1].Equals("points", StringComparison.OrdinalIgnoreCase) || !Number(2, out int points) || points is < 0 or > 10_000) { await Usage("astral"); break; }
                await OnTarget(c, From(3), stop, async t =>
                {
                    Keep(t, Astral.Key, Astral.WithBossPoints(t.Selected![IStorage.PreferenceKey] as LuaTable, points));
                    await StarNews(t, stop);
                    await Say($"{NameOf(t)} has {points} Astral Points for bosses now");
                });
                break;
            case "tp" or "goto":
            {
                if (w.Length < 2) { await Usage("tp"); break; }
                if (Find(From(1)) is not { } t) { await ToMap(From(1)); break; }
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
                    if (!t.InWorld) { await Say($"{NameOf(t)} is not on a map right now"); return; } // the client fails if a second map comes while it loads one
                    t.Guest = here.Copy;
                    await GoTo(t, here, stop);
                    await Say($"{NameOf(t)} is on the way");
                });
                break;
            }
            case "map" or "karte" when w.Length > 1 && !Number(1, out _):
                await ToMap(From(1));
                break;
            case "map" or "karte" or "start" or "npc":
                if (Travel.Command(line, c.Place.Map, c.Selected?["prop_base_vocation"] is long way ? (int)way : 0) is { } goal) await With(c, stop, () => GoTo(c, goal, stop));
                else await Say("Unknown map or NPC, or the map has no travel point");
                break;
            case "dungeon":
                if (w.Length < 2)
                {
                    foreach (var some in Dungeons.All.Chunk(4))
                        await Say(string.Join(", ", some.Select(d => $"{d.Key} (level {d.Value.Modes.Values.Min(m => m.Level) - Levels.First + 1}, difficulty {string.Join("/", d.Value.Modes.Select(m => Dungeons.Called(m.Key, m.Value)))})")));
                }
                else if (!Number(1, out int dungeon) || !Dungeons.All.TryGetValue(dungeon, out var wantedDungeon)) await Say("There is no dungeon with this ID. !dungeon lists all");
                else if (Number(2, out int difficulty)) await With(c, stop, () => EnterDungeon(c, dungeon, difficulty, stop, change: true)); // from one straight to the next
                else if (wantedDungeon.Door is not { } door) await Say("The entrance of this dungeon is not known. Add a difficulty to enter at once");
                else await With(c, stop, () => GoTo(c, new(door.Map, door.Place[0] + 150, door.Place[1], door.Place[2] + 20, 180), stop));
                break;
            case "boss" when Dungeons.All.ContainsKey(c.Place.Map): // inside a dungeon those who stand there, to look at a single fight
            {
                var bosses = _fight.On(c.Place.Scene).Where(e => e.Npc.Boss && e.CalledBy == 0).OrderBy(e => e.Npc.Uid).ToArray();
                if (bosses.Length == 0) await Say("No boss is left here");
                else if (!Number(1, out int chosen) || chosen < 1 || chosen > bosses.Length)
                    await Say(string.Join(", ", bosses.Select((e, i) => $"{i + 1}: {Choreography.Of(e.Npc.Tid, e.Npc.Fights)?.Name ?? $"NPC {e.Npc.Tid}"}")));
                else await With(c, stop, () => LiftTo(c, Visiting(c.Place, bosses[chosen - 1].Npc), stop));
                break;
            }
            case "boss":
                if (!Number(1, out int number))
                {
                    foreach (var some in WorldBosses.All.Chunk(6)) await Say(string.Join(", ", some.Select(b => $"{b.Number}: map {b.Map}, level {WorldBosses.LevelOf(b) - Levels.First + 1}")));
                    if (WorldBosses.OfTheWeek(DateTime.Now) is { } marked) await Say($"The map marks number {marked.Number} this week, {marked.Name}");
                }
                else if (WorldBosses.All.FirstOrDefault(b => b.Number == number) is not { } wantedBoss) await Say("There is no boss with this number. !boss lists all");
                else await With(c, stop, () => GoTo(c, new(wantedBoss.Map, wantedBoss.Place[0] + 300, wantedBoss.Place[1], wantedBoss.Place[2] + 50, 180), stop));
                break;
            case "home":
                await With(c, stop, () => HomeCommand(c, w, stop));
                break;
            case "announce":
            {
                if (w.Length < 2) { await Usage("announce"); break; }
                var text = "Server: " + line[(line.IndexOf(' ') + 1)..].Trim();
                // Channel 5 is the world channel.
                foreach (var o in SignedIn().Where(o => o.InWorld))
                {
                    await o.Send(stop, World.ChatMessage, 5L, World.PlayerLink(c.Selected!, c.Guild.Badge), text, null);
                    o.Post(World.ScriptFrame, Pickle.Pack(World.Warning("yellow", text))); // nobody reads the chat during a fight
                }
                break;
            }
            case "kick":
            {
                if (w.Length < 2) { await Usage("kick"); break; }
                if (await Target(c, From(1), stop) is not { } t) break;
                if (t == c) { await Say("That is you"); break; }
                var name = NameOf(t);
                t.Dismiss($"kicked by {c.Account}", Connection.TakenOut);
                await Say($"{name} is disconnected");
                break;
            }
            case "ban" or "unban":
                await Ban(c, w[0].Equals("ban", StringComparison.OrdinalIgnoreCase), From(1), stop);
                break;
            case "mute" or "unmute":
                bool mute = w[0].Equals("mute", StringComparison.OrdinalIgnoreCase);
                try { await MuteCommand(c, mute, w, From(mute ? 2 : 1), stop); }
                catch (IOException e) when (e.InnerException is Microsoft.Data.Sqlite.SqliteException) { await Say(e.Message); }
                break;
            case "reports":
                try { await ReportsCommand(c, w, From(1), stop); }
                catch (IOException e) when (e.InnerException is Microsoft.Data.Sqlite.SqliteException) { await Say(e.Message); }
                break;
            case "grantadmin" or "revokeadmin":
                await ChangeAdmin(c, w[0].Equals("grantadmin", StringComparison.OrdinalIgnoreCase), w.Length > 1 ? line[(line.IndexOf(' ') + 1)..].Trim() : "", stop);
                break;
            case "enemy" or "gegner":
                if (Combat.Create(Number(1, out int tid) ? tid : 615, c.Place) is { } enemy)
                {
                    var added = _fight.Add(enemy, c.Place.Map, c.Place.Scene);
                    foreach (var o in OnScene(added.Scene)) Present(o, added);
                }
                else await Say("There is no enemy with this ID");
                break;
            case "dummy":
                if (w.ElementAtOrDefault(1)?.Equals("off", StringComparison.OrdinalIgnoreCase) == true) { await Say($"{_fight.TakeAway(c.Place.Scene)} taken away"); break; }
                int strong = Number(1, out int asked) ? Math.Clamp(asked, 1, Levels.Last - Levels.First + 1) : ShownLevel(c);
                if (Combat.Post(strong + Levels.First - 1, c.Place) is not { } post) { await Say("The game has none"); break; }
                var standing = _fight.Add(post, c.Place.Map, c.Place.Scene);
                foreach (var o in OnScene(standing.Scene)) Present(o, standing);
                await Say($"A post of level {strong}. It tells your damage when you have stopped for a while");
                break;
            case "own":
                if (w.Length < 2) { await Say(OwnDungeons.All is { Count: > 0 } own ? $"Own dungeons: {string.Join(", ", own.Select(p => p.Name))}" : "Nobody has built a dungeon yet"); break; }
                if (await EnterSite([c, .. _teams.Mates(Pid(c.Selected!)).Where(m => m != c && m.InWorld && m.Selected is not null)], string.Join(' ', w[1..]), false, false, stop) is { Length: > 0 } why) await Say(why);
                break;
            case "portal":
                await Say(PlacePortal(c, w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? ""));
                break;
            case "partner":
                await CallPartner(c, w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "", stop);
                break;
            case "tryout":
                await Tryout(c, w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "", stop);
                break;
            case "tryoff" or "tryoutoff": // what people type for !tryout off
                await Tryout(c, "off", stop);
                break;
            case "phase":
                await Say(_fight.Skip(c.Place.Scene, From(1)) ?? "No boss with a file in data/bosses is fighting here");
                break;
            case "cast":
                if (Number(1, out int move)) await Say(_fight.Let(Pid(c.Selected!), move)); else await Usage("cast");
                break;
            case "slay":
                await Say(_fight.Slay(Pid(c.Selected!)));
                break;
            case "voice":
                if (From(1) is not { Length: > 2 } part) { await Usage("voice"); break; }
                var fits = Voices.Find(part);
                var sound = fits.Length > 0 ? fits[0].Sound : part;
                if (!sound.StartsWith("event:/", StringComparison.Ordinal)) { await Say("No spoken line fits"); break; }
                c.Post(World.ScriptFrame, Pickle.Pack(World.Voice(Pid(c.Selected!), sound)));
                await Say($"Playing {sound}");
                foreach (var (name, words) in fits.Take(12)) await Say($"{name}: {words}");
                break;
            case "music" or "musik":
            {
                if (w.Length < 2) { await Usage("music"); break; }
                string wish = From(1);
                if (wish.Equals("off", StringComparison.OrdinalIgnoreCase)) { c.Post(World.SyncUpdate, World.Music(Pid(c.Selected!), "")); await Say("The music of the area plays again"); break; }
                var pieces = Music.Find(wish);
                var piece = pieces.Length > 0 ? pieces[0] : wish;
                if (!Choreography.IsMusic(piece)) { await Say("No music with that in its name. !music bgm lists the first ones"); break; }
                c.Post(World.SyncUpdate, World.Music(Pid(c.Selected!), piece));
                await Say($"Playing {piece}");
                foreach (var other in pieces.Skip(1).Take(20)) await Say(other);
                if (pieces.Length > 21) await Say($"{pieces.Length - 21} more. A longer text makes the list shorter");
                break;
            }
            case "buff":
                if (Number(1, out int buff))
                {
                    if (w.ElementAtOrDefault(2)?.Equals("off", StringComparison.OrdinalIgnoreCase) == true) _fight.Strip(Pid(c.Selected!), buff);
                    else if (!_fight.Endow(Pid(c.Selected!), buff, time: Number(2, out int seconds) ? Math.Clamp(seconds, 0, LongestBuff) * 1000 : 0)) await Say("There is no buff with this ID, or something keeps it away");
                    break;
                }
                if (w.Length < 2) { await Usage("buff"); break; }
                var (called, howMany) = BuffNames.Find(From(1), 12);
                await Say(howMany == 0 ? "No buff has this name" : $"{howMany} buffs with this name{(howMany > called.Length ? $", the first {called.Length}" : "")}:");
                foreach (int one in called) await Say($"{one} {BuffNames.Of(one)!.Name}{(BuffNames.Of(one)!.Says is [{ Length: > 0 } says, ..] ? ": " + says : "")}");
                break;
            case "light":
                string[] lamps = Daylight.On(c.Place.Map)?.All ?? [];
                string lamp = w.ElementAtOrDefault(1)?.Equals("off", StringComparison.OrdinalIgnoreCase) == true ? Daylight.On(c.Place.Map)?.Day ?? "" : lamps.FirstOrDefault(l => l.Equals(From(1), StringComparison.OrdinalIgnoreCase)) ?? "";
                if (lamp == "") { await Say(lamps.Length == 0 ? "This map has a single light" : "The sets of light of this map: " + string.Join(", ", lamps)); break; }
                foreach (var o in OnScene(c.Place.Scene)) o.Post(World.ScriptFrame, Pickle.Pack(Daylight.Shines, lamp, Daylight.Fades));
                await Say($"The light is {lamp} now");
                break;
            case "scripts":
                string mode = w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
                bool players = mode is "on" or "quiet", enemies = mode is "on" or "quiet" or "enemies";
                if (!enemies && mode != "off")
                {
                    await Say($"The skills of the players follow {(_fight.HasPrograms ? "their programs" : "the tables")}, those of the enemies {(_fight.HasEnemyPrograms ? "their programs" : "the tables")}. {Help.First(h => h.Name == "scripts").Text}");
                    break;
                }
                if (!_fight.UsePrograms(players, trace: mode is "on" or "enemies", enemies: enemies)) { await Say("The programs are not there. They are read from the game when the server starts, server.log says why that failed"); break; }
                await Say(mode == "off" ? "The skills only do what the tables say" : players ? "Skills, buffs and passives of players and enemies follow the programs of the game now" : "Only the skills of the enemies follow the programs of the game now");
                break;
            default:
                await Say("Unknown command. !help lists all.");
                break;
        }
    }

    async Task ChangeAdmin(Connection c, bool grant, string who, CancellationToken stop)
    {
        Task Say(string text) => Tell(c, text, stop);
        if (accounts is null) { await Say("Administrator roles require accounts with passwords"); return; }
        if (who.Length == 0)
        {
            await Say("Use: " + Help.First(h => h.Name == (grant ? "grantadmin" : "revokeadmin")).Text);
            return;
        }
        if (await OneAccount(c, who, stop) is not { } account) return;
        var result = accounts.SetAdmin(account, grant, by: c.Account);
        if (result == Accounts.AdminChange.Changed && !grant)
            foreach (var online in SignedIn().Where(o => o.Account.Equals(account, StringComparison.OrdinalIgnoreCase)))
                online.DropAdmin();
        await Say(result switch
        {
            Accounts.AdminChange.NotAuthorized => "Your account is no longer an administrator",
            Accounts.AdminChange.NotFound => "No registered account for that name",
            Accounts.AdminChange.Banned => $"Account {account} is banned",
            Accounts.AdminChange.LastAdmin => $"Account {account} is the last administrator",
            Accounts.AdminChange.Unchanged => $"Account {account} already {(grant ? "has" : "does not have")} administrator rights",
            _ => grant ? $"Account {account} is now an administrator. Sign in again to use the role"
                : $"Account {account} is no longer an administrator",
        });
    }

    /// <summary>The account of this name or of the character of this name, also offline. Null after an answer if there is none or more than one. Only with passwords.</summary>
    async Task<string?> OneAccount(Connection c, string who, CancellationToken stop)
    {
        Task Say(string text) => Tell(c, text, stop);
        const string accountPrefix = "account:", characterPrefix = "character:";
        bool accountOnly = who.StartsWith(accountPrefix, StringComparison.OrdinalIgnoreCase);
        bool characterOnly = who.StartsWith(characterPrefix, StringComparison.OrdinalIgnoreCase);
        string name = (accountOnly ? who[accountPrefix.Length..] : characterOnly ? who[characterPrefix.Length..] : who).Trim();
        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!characterOnly && accounts!.Find(name) is { } direct) matches.Add(direct.Name);
        if (!accountOnly)
            lock (_lock)
                matches.UnionWith(_store.CharacterAccounts(NameKey(name)));
        if (matches.Count == 0) { await Say("No matching account or character"); return null; }
        if (matches.Count > 1) { await Say("That name matches several accounts. Use account:NAME to choose the account"); return null; }
        return matches.Single();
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
            foreach (var o in SignedIn().Where(o => o.Account.Equals(account, StringComparison.OrdinalIgnoreCase))) o.Dismiss($"banned by {c.Account}", Connection.Banned);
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

    /// <summary>A place some metres in front of a boss, closer if the ground ends there.</summary>
    static Place BeforeIt(Place now, Quests.Npc boss)
    {
        double way = boss.Face * Math.PI / 180;
        Place At(double far)
        {
            double x = boss.X + Math.Cos(way) * far, y = boss.Y + Math.Sin(way) * far;
            return now with { X = x, Y = y, Z = Floor.At(now.Map, x, y, boss.Z) + 20, Face = (boss.Face + 180) % 360 };
        }
        return new[] { 1200.0, 800, 500 }.Select(At).FirstOrDefault(p => Math.Abs(p.Z - boss.Z) < 300) ?? At(300);
    }

    static async Task With(Connection t, CancellationToken stop, Func<Task> act)
    {
        await t.Gate.WaitAsync(stop);
        try { await act(); }
        finally { t.Gate.Release(); }
    }

    /// <summary>An answer that only the administrator sees. Sent on the nearby channel, which the real client is known to show.</summary>
    static Task Tell(Connection c, string text, CancellationToken stop)
    {
        c.Heard?.Enqueue(text);
        return c.Selected is { } me ? c.Send(stop, World.ChatMessage, 0L, World.PlayerLink(me), "Server: " + text, null) : Task.CompletedTask;
    }
}
