using System.Text.Json;

namespace CloudriseReborn;

/// <summary>
/// The bosses of the open world. Who, where and the items they leave come from the client's table world_boss. The original let them appear at certain
/// hours, here they always stand there and come back some time after their defeat (bosses in server.json).
/// </summary>
static class WorldBosses
{
    public sealed record Gift(int Item, int Count);
    public sealed record Boss(int Number, int Tid, int Map, float[] Place, Dictionary<string, JsonElement> Template, Gift[] Gifts, Gift[] Rare, long Money);
    /// <summary>A boss with a bounty (赤羽金令). Kind: 0 for one player, 1 for a group, 2 for a raid. Name is what the client files it under.
    /// Experience is for the seal, see <see cref="Seal"/>.</summary>
    public sealed record Bounty(int Map, int Tid, int Kind, string Name, int Level, float[] Place, Gift[] Gifts, int Reputation, int Experience);
    /// <summary>SealLevels: how much experience each level of the seal needs in all, from 0 for the first.</summary>
    public sealed record File(Boss[] Bosses, Bounty[] Bounties, int[] SealLevels);

    /// <summary>The seal of the bounty hunters, a "collection" of the client. Only with it the maps show the bosses.</summary>
    public const int Seal = 1035;
    public static int SealLevel(long experience) => Math.Max(1, Data.SealLevels.Count(e => e <= experience));
    public static long MostExperience => Data.SealLevels[^1];

    static readonly File Data = Content.Load<File>("bosses.json");
    public static IReadOnlyList<Boss> All => Data.Bosses;

    static readonly Dictionary<int, Bounty> Wanted = Data.Bounties.ToDictionary(b => b.Tid);
    public static IReadOnlyCollection<Bounty> Bounties => Wanted.Values;
    public static Bounty? BountyOf(int map, int tid) => Wanted.GetValueOrDefault(tid) is { } b && b.Map == map ? b : null;
    public static Boss? ByUid(long uid) => uid > FirstUid ? All.FirstOrDefault(b => FirstUid + b.Number == uid) : null;

    const long FirstUid = 7_000_000;
    // Our own rule: made for about five players.
    const double Health = 40;
    /// <summary>The level of equipment those of the last maps are made for (activity_world_boss in the client's level_define). They are as strong as the bosses of dungeons.</summary>
    public const int LastGear = 195;

    /// <summary>As strong as the strongest enemy the quests of the map ask for.</summary>
    public static int LevelOf(Boss b) => Quests.Enemies.GetValueOrDefault(b.Map, []).Select(e => e.Level).DefaultIfEmpty(Levels.First).Max();

    public static IEnumerable<(int Map, Quests.Npc Npc)> Standing => !Config.Now.Bosses.World ? [] : All.Select(b => (b.Map,
        Strong(new Quests.Npc(b.Tid, FirstUid + b.Number, b.Place[0], b.Place[1], b.Place[2], b.Place[3], b.Template, LevelOf(b), "table") { Boss = true, Size = Health * Config.Now.Bosses.Health })));

    static Quests.Npc Strong(Quests.Npc n) => n.Level < Levels.Last ? n
        : n with { Size = Dungeons.GroupHealth * Config.Now.Bosses.Health * Combat.Fighter(LastGear)[1] / Stats.EnemyHealth(n.Level), Foe = Stats.Fitting(n.Level, LastGear) };

    /// <summary>What everybody who fought it gets.</summary>
    public static Gift[] GiftsOf(long uid) => ByUid(uid)?.Gifts.Where(g => Items.Of(g.Item) is not null).ToArray() ?? [];
}
