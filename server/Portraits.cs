namespace CloudriseReborn;

static class Portraits
{
    public const int Select = 4, Unlocked = 423, Active = 105, Owned = 394, Switch = 1049, AddSwitch = 2403;
    public const string Property = "prop_sys_portrait";

    public sealed record Entry(bool Frame, bool Hidden, int Vocations, int Bodies, int Camps)
    {
        public bool Fits(int vocation, int body) =>
            !Hidden && (Vocations & (1 << vocation)) != 0 && (Bodies & (body == 1 ? 2 : 12)) != 0 && (Camps & 1) != 0;
    }

    public sealed record File(SortedDictionary<int, Entry> All, SortedDictionary<int, SortedDictionary<int, int[]>> Defaults);
    static readonly Lazy<File> Data = new(() => Content.Load<File>("portraits.json"));
    public static IReadOnlyDictionary<int, Entry> All => Data.Value.All;

    public static long Pack(int icon, int frame) => ((long)icon << 16) | (uint)frame;
    public static void Set(LuaTable actor, long value)
    {
        actor.Hash.RemoveAll(kv => Equals(kv.Key, Property));
        actor.Set(Property, value);
    }

    static int Vocation(LuaTable actor) => actor["prop_base_vocation"] is long v and >= 0 and < 31 ? (int)v : 0;
    static int Body(LuaTable actor) => actor["prop_base_skeleton"] is long b and >= 1 and <= 3 ? (int)b : 1;
    static int[] Defaults(LuaTable actor) => Data.Value.Defaults.GetValueOrDefault(Vocation(actor))?.GetValueOrDefault(Body(actor)) ?? [];
    public static bool Fits(LuaTable actor, int id) => All.TryGetValue(id, out var entry) && entry.Fits(Vocation(actor), Body(actor));

    public static bool IsDefault(LuaTable actor, int id) => id == 0 || Defaults(actor).Contains(id);
    public static bool Has(LuaTable actor, Wallet wallet, int id) => IsDefault(actor, id) || wallet.HasPortrait(id);

    public static LuaTable List(LuaTable actor, Wallet? wallet)
    {
        var known = new LuaTable().Set(0L, true);
        foreach (int id in Defaults(actor).Concat(wallet?.PortraitIds ?? []).Distinct().Order())
            if (Fits(actor, id)) known.Set((long)id, true);
        return known;
    }

    public static long AtCreation(LuaTable actor)
    {
        var icons = Defaults(actor).Where(id => All.TryGetValue(id, out var p) && !p.Frame && Fits(actor, id)).ToArray();
        return actor[Property] is long value and >= 0 and <= uint.MaxValue && (value & 65535) == 0 && icons.Contains((int)(value >> 16))
            ? value : Pack(icons.FirstOrDefault(), 0);
    }
}
