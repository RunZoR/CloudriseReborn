namespace CloudriseReborn;

static partial class SelfTest
{
    static void FriendshipRules()
    {
        var data = Friendship.Data;
        Expect(data.Masters.Count == 10 && data.Gains.Length > 300 && data.Levels.All(p => p > 0)
            && data.Masters.Values.All(m => m.Rewards.First().Picture > 0 && m.Rewards.All(r => r.Item == 0 || Items.Of(r.Item) != null)), "Friendship: installed tables");
        var s = new Quests.State(1);
        var bag = Bag.From(null, 1);
        Expect(!Friendship.Meets(bag, s, 103), "Friendship: both conditions of biography 103");
        s.Done.UnionWith(Quests.All.Keys);
        foreach (int id in Biographies.List.Keys) s.Told[id] = 2;
        var earned = Friendship.Earned(Quests.State.From(s.Save(), 1));
        Expect(Friendship.Meets(bag, s, 103) && earned.Length == data.Gains.Length && earned.DistinctBy(g => g.Id).Count() == earned.Length, "Friendship: existing progress and no repeat points");
        const int tea = 16780186;
        bag.Give(tea, 6);
        long uid = (long)bag.RecordAt(Bag.Pack, 1)!["uid"]!;
        var gift = new LuaTable(uid);
        Expect(Friendship.Give(bag, 1, [], gift, 100) == 0, "Friendship: gifts start at level three");
        bag.Held.Add(uid);
        Expect(Friendship.Give(bag, 1, earned, gift, 100) == 0, "Friendship: a trade holds its stack");
        bag.Held.Clear();
        Expect(Friendship.Give(bag, 1, earned, new LuaTable(uid, uid), 100) == 0 && Friendship.Give(bag, 1, earned, new LuaTable(uid, -1L), 100) == 0 && bag.Count(tea) == 6, "Friendship: reject a bad selection in full");
        for (int i = 0; i < 3; i++) Expect(Friendship.Give(bag, 1, earned, gift, 100) == 30, "Friendship: a favourite");
        Expect(Friendship.Collect(bag, 1, earned) && Friendship.Collect(bag, 1, earned), "Friendship: collect levels two and four");
        bag = Bag.From(bag.Save(), 1);
        Expect(!Friendship.Collect(bag, 1, earned) && Friendship.Pictures(bag, 1).Length == 3 && bag.Count(16780325) == 1, "Friendship: no repeated reward");
        Expect(Friendship.Give(bag, 1, earned, gift, 100) == 0 && bag.Count(tea) == 3 && bag.MasterValue(Bag.Favour, 1) == 90
            && Friendship.Give(bag, 1, earned, gift, 101) == 30 && Bag.From(null, 1).MasterValue(Bag.Favour, 1) == 0, "Friendship: saved daily limit, reset and separate characters");
    }
}
