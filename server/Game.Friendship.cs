namespace CloudriseReborn;

sealed partial class Game
{
    static async Task SendBook(Connection c, Friendship.Gain[] earned, bool open, CancellationToken stop)
    {
        var rows = new LuaTable();
        var memories = new LuaTable();
        long day = Loot.Period(1, DateTime.Now);
        foreach (int npc in Friendship.Data.Masters.Keys) rows.Set((long)npc, Friendship.Row(c.Items!, npc, earned, day));
        foreach (var g in earned) memories.Set((long)g.Id, new LuaTable().Set("repeat_num", 1));
        await c.Send(stop, 784, rows, memories, open);
    }

    static async Task RefreshFriendship(Connection c, bool arriving, CancellationToken stop)
    {
        if (c.Items is null || c.Quests is not { } s) return;
        var earned = Friendship.Earned(s);
        var added = earned.Where(g => !c.Memories.Contains(g.Id)).ToArray();
        if (!arriving && added.Length == 0 && earned.Length == c.Memories.Count) return;
        c.Memories = [.. earned.Select(g => g.Id)];
        await SendBook(c, earned, false, stop);
        if (arriving) { await c.Send(stop, 168, true); return; }
        foreach (var g in added)
        {
            int source = g.Sources.First(id => g.Story ? s.Told.ContainsKey(id) : s.Done.Contains(id));
            await c.Send(stop, 719, g.Npc, Friendship.Row(c.Items, g.Npc, earned, Loot.Period(1, DateTime.Now)), g.Points, g.Story ? 3 : 2, source);
        }
    }

    async Task<bool> FriendshipMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (27 or 188 or 63 or 479)) return false;
        if (!c.InWorld || c.Items is not { } bag || c.Quests is not { } s) return true;
        var earned = Friendship.Earned(s);
        if (msg == 27) { await SendBook(c, earned, a is [true], stop); return true; }
        if (a.ElementAtOrDefault(msg == 188 ? 1 : 0) is not long id || id is <= 0 or > int.MaxValue || !Friendship.Data.Masters.ContainsKey((int)id)) return true;
        int npc = (int)id;
        long day = Loot.Period(1, DateTime.Now);
        if (msg == 188 && a[0] is LuaTable gifts)
        {
            int gain = Friendship.Give(bag, npc, earned, gifts, day);
            if (gain == 0)
            {
                await Tell(c, "Choose up to three different gift stacks from your bag. Gifts require friendship level 3 and are limited to three per character of the book each day.", stop);
                return true;
            }
            Store(c, ItemKey, bag.Save());
            await ItemNews(c, stop);
            await c.Send(stop, 719, npc, Friendship.Row(bag, npc, earned, day), gain, 1, 0);
            await c.Send(stop, 268, npc, gain);
            await Biographies.Refresh(c, s, stop);
        }
        else if (msg == 63 && Friendship.Collect(bag, npc, earned))
        {
            Store(c, ItemKey, bag.Save());
            await ItemNews(c, stop);
            var row = Friendship.Row(bag, npc, earned, day);
            await c.Send(stop, 757, npc, row["received_reward"], row["acquired_memoirist"], row["picture_ids"]);
        }
        else if (msg == 63) await Tell(c, "There is no reward to take. If one is due, make room in your bag first.", stop);
        else if (msg == 479 && a is [_, long image] && image is > 0 and <= int.MaxValue && Friendship.Pictures(bag, npc).Contains((int)image))
        {
            bag.Claim(0, Bag.Portrait, npc, image);
            Store(c, ItemKey, bag.Save());
            await c.Send(stop, 342, npc, image);
        }
        return true;
    }
}
