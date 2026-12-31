namespace CloudriseReborn;

static class Friendship
{
    public sealed record Reward(int Level, int Picture, int Item);
    public sealed record Master(int[] Favourites, Reward[] Rewards);
    public sealed record Gain(int Id, int Npc, int Points, bool Story, int[] Sources);
    public sealed record Need(int Npc, int Level);
    public sealed record Book(int[] Levels, SortedDictionary<int, Master> Masters, SortedDictionary<int, int> Gifts, Gain[] Gains, SortedDictionary<int, Need[]> Needs);
    public static readonly Book Data = Content.Load<Book>("friendship.json");
    public const int Daily = 3;

    static bool Earned(Gain g, Quests.State s) => g.Story ? g.Sources.Any(s.Told.ContainsKey) : g.Sources.Any(s.Done.Contains);
    public static Gain[] Earned(Quests.State s) => [.. Data.Gains.Where(g => Earned(g, s))];

    public static (int Level, int Points) Progress(Bag bag, int npc, Gain[] earned)
    {
        long points = bag.MasterValue(Bag.Favour, npc) + earned.Where(g => g.Npc == npc).Sum(g => g.Points);
        int level = 1;
        while (level < Data.Levels.Length && points >= Data.Levels[level - 1])
        {
            points -= Data.Levels[level - 1];
            level++;
        }
        return (level, (int)Math.Min(points, Data.Levels[level - 1]));
    }

    // BIO-001 decides when to enforce these requirements.
    public static bool Meets(Bag bag, Quests.State s, int biography)
    {
        var earned = Earned(s);
        return Data.Needs.GetValueOrDefault(biography, []).All(n => Progress(bag, n.Npc, earned).Level >= n.Level);
    }

    static int Sent(Bag bag, int npc, long day) => bag.MasterValue(Bag.GiftDay, npc) >= day ? (int)bag.MasterValue(Bag.GiftCount, npc) : 0;

    public static int Give(Bag bag, int npc, Gain[] earned, LuaTable gifts, long day)
    {
        if (!Data.Masters.TryGetValue(npc, out var master) || gifts.Hash.Count != 0 || gifts.Array.Count is < 1 or > Daily
            || gifts.Array.Distinct().Count() != gifts.Array.Count) return 0;
        int sent = Sent(bag, npc, day);
        var (level, points) = Progress(bag, npc, earned);
        if (level < 3 || level == Data.Levels.Length || sent + gifts.Array.Count > Daily) return 0;
        var slots = new List<(int Place, int Slot, int Tid)>();
        int gain = 0;
        foreach (var value in gifts.Array)
        {
            if (value is not long uid || bag.GiftStack(uid) is not { } stack || !Data.Gifts.TryGetValue(stack.Tid, out int add)) return 0;
            slots.Add(stack);
            gain += master.Favourites.Contains(stack.Tid) ? 2 * add : add;
        }
        // Dispatch holds the connection gate. Validate the entire selection before taking anything.
        foreach (var stack in slots) bag.Remove(stack.Tid, 1, (stack.Place, stack.Slot));
        gain = Math.Min(gain, Data.Levels[(level - 1)..^1].Sum() - points);
        bag.Claim(0, Bag.Favour, npc, bag.MasterValue(Bag.Favour, npc) + gain);
        bag.Claim(0, Bag.GiftDay, npc, day);
        bag.Claim(0, Bag.GiftCount, npc, sent + slots.Count);
        return gain;
    }

    public static bool Collect(Bag bag, int npc, Gain[] earned)
    {
        long last = bag.MasterValue(Bag.ReturnedGift, npc);
        var next = Data.Masters[npc].Rewards.FirstOrDefault(r => r.Level > Math.Max(1, last));
        if (next is null || next.Level > Progress(bag, npc, earned).Level || bag.Waiting > 0) return false;
        if (next.Item != 0)
        {
            int before = bag.Count(next.Item);
            bag.Give(next.Item, 1, true);
            if (bag.Count(next.Item) == before) return false;
        }
        bag.Claim(0, Bag.ReturnedGift, npc, next.Level);
        return true;
    }

    public static int[] Pictures(Bag bag, int npc) => [.. Data.Masters[npc].Rewards
        .Where(r => r.Picture > 0 && r.Level <= Math.Max(1, bag.MasterValue(Bag.ReturnedGift, npc))).Select(r => r.Picture).Distinct()];

    public static LuaTable Row(Bag bag, int npc, Gain[] earned, long day)
    {
        var (level, points) = Progress(bag, npc, earned);
        var received = new LuaTable();
        foreach (var r in Data.Masters[npc].Rewards.Where(r => r.Level <= bag.MasterValue(Bag.ReturnedGift, npc))) received.Set((long)r.Level, true);
        var pictures = Pictures(bag, npc);
        long picture = bag.MasterValue(Bag.Portrait, npc);
        return new LuaTable().Set("npc_id", npc).Set("init", true).Set("favor_lv", level).Set("favor_val", points)
            .Set("daily_remain_send_gifts", Daily - Sent(bag, npc, day)).Set("can_be_invited_num_weekly", 0).Set("is_invited_daily", false)
            .Set("received_reward", received).Set("acquired_memoirist", new LuaTable([.. earned.Where(g => g.Npc == npc).Select(g => (object?)g.Id)]))
            .Set("picture_ids", new LuaTable([.. pictures.Cast<object?>()])).Set("picture_id", pictures.Contains((int)picture) ? picture : pictures[0]);
    }
}
