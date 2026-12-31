namespace CloudriseReborn;

/// <summary>Takes a player to the parts of the story no road leads to, and back. See <see cref="Secluded"/>.</summary>
sealed partial class Game
{
    const long FirstWay = 5_000_000;      // apart from the other boxes: groups, trades, rock-paper-scissors, friends and guilds
    const int WayPatience = 60_000;
    long _lastWay = FirstWay;

    /// <summary>The window that asks the player, which quest it is for (0 for the way out) and where it leads.</summary>
    public sealed record Way(long Box, int Quest, Place To, long Until);

    /// <summary>Quests have gone on. If the next step of one is out of reach, the client's own window for a change of scene asks whether to go there.</summary>
    async Task OfferWay(Connection c, CancellationToken stop)
    {
        if (!c.InWorld || c.Quests is not { Moved.Count: > 0 } s) return;
        int[] moved = [.. s.Moved];
        s.Moved.Clear();
        foreach (int id in moved.SelectMany(id => s.Done.Contains(id) ? Secluded.After(s, id, c.Place.Map) : [id]))
            if (Secluded.WayOf(s, id, c.Place.Map, c.Before) is { } to && !(s.Biography != 0 && Biographies.Of(id) == s.Biography && Secluded.Is(to.Map))) // there it goes on by itself, see WatchBiography
            {
                await Offer(c, id, to, stop);
                return;
            }
        if (Secluded.IsOver(s, c.Place.Map)) await Offer(c, 0, Secluded.WayOut(c.Before, null), stop);
    }

    async Task Offer(Connection c, int quest, Place to, CancellationToken stop, bool asked = false)
    {
        long now = Environment.TickCount64;
        if (c.Way is { } open)
        {
            if (open.Quest == quest && open.To.Map == to.Map && now < open.Until - WayPatience / 2) return; // the window is still there
            await c.Send(stop, Trades.BoxGone, open.Box);
        }
        c.Way = new(Interlocked.Increment(ref _lastWay), quest, to, now + WayPatience);
        c.LastWay = asked ? to.Map : 0;
        // "Enter ...?" with the name of the map in the player's language (addons/MsgBox). Without "func" the client would never send the answer.
        await c.Send(stop, Trades.Box, new LuaTable(new LuaTable().Set("msg_id", c.Way.Box).Set("tag", "scene").Set("timeout", WayPatience).Set("func", true)
            .Set("pinfo", new LuaTable(Pid(c.Selected!), (long)to.Map))));
        c.Log($"Quest {quest}: asked whether to go to map {to.Map}, no road leads there");
    }

    /// <summary>The answer to one of these windows. False if the number belongs to another one.</summary>
    async Task<bool> WayAnswer(Connection c, long box, bool yes, CancellationToken stop)
    {
        if (box <= FirstWay) return false;
        if (c.Way is not { } way || way.Box != box) return true;
        c.Way = null;
        await c.Send(stop, Trades.BoxGone, box);
        if (!c.InWorld || c.Quests is not { } s) return true;
        if (!yes) { await Tell(c, "Type !story whenever you want to go there", stop); return true; }
        // The quest may have gone on in the meantime.
        if ((way.Quest == 0 ? way.To : Secluded.WayOf(s, way.Quest, c.Place.Map, c.Before)) is { } to) await Follow(c, to, stop);
        else await Tell(c, "Your quest does not need this way any more", stop);
        return true;
    }

    async Task Follow(Connection c, Place to, CancellationToken stop)
    {
        if (c.Lifting is not null || _fight.DeathOf(Pid(c.Selected!)) is not null) { await Tell(c, "Not possible right now", stop); return; }
        if (!Secluded.Is(to.Map)) (c.Before, c.Arrived) = (null, null);
        else
        {
            if (!Secluded.Is(c.Place.Map)) c.Before = LastingPlace(c);
            c.Arrived = to;
        }
        await GoTo(c, to, stop);
        SavePlace(c);
    }

    /// <summary>Whoever leaves such a place halfway can come back: by talking again to the one who sent him there.</summary>
    async Task<bool> WayAgain(Connection c, Quests.State s, long uid, CancellationToken stop)
    {
        if (Quests.On(c.Place.Map).FirstOrDefault(n => n.Uid == uid) is not { } npc) return false;
        foreach (int id in Secluded.Waiting(s, c.Place.Map).Where(id => Quests.Sends(id, npc.Tid, c.Place.Map)))
            if (Secluded.WayOf(s, id, c.Place.Map, c.Before) is { } to) { await Offer(c, id, to, stop); return true; }
        // Or at what leads there itself: a core, a stone or a master, as the texts of the quests say.
        if (Story.Gates.TryGetValue((c.Place.Map, npc.Tid), out int map))
            foreach (int id in Secluded.Waiting(s, c.Place.Map))
                if (Secluded.WayOf(s, id, c.Place.Map, c.Before) is { } to && to.Map == map) { await Offer(c, id, to, stop); return true; }
        return false;
    }

    /// <summary>Where a fallen player gets up on such a map: where he arrived.</summary>
    static Place? CampOf(Connection c) => !Secluded.Is(c.Place.Map) ? null : c.Arrived is { } a && a.Map == c.Place.Map ? a
        : c.Quests is { } s && s.Active.Keys.SelectMany(id => Secluded.Steps(s, id)).FirstOrDefault(p => p.Map == c.Place.Map) is { } step ? Secluded.Arrival(step) : null;

    /// <summary>
    /// "!story", for every player: asks again, for one place after the other if there are several. After the quests he has come those that begin at such a place. With nothing
    /// else to do it is the way out.
    /// </summary>
    async Task<bool> StoryCommand(Connection c, string line, CancellationToken stop)
    {
        if (!line.Trim().Equals("!story", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        await With(c, stop, async () =>
        {
            if (!c.InWorld || c.Selected is null || c.Quests is not { } s) return;
            var ways = Secluded.Waiting(s, c.Place.Map).Select(id => (Quest: id, To: Secluded.WayOf(s, id, c.Place.Map, c.Before))).Where(w => w.To is not null).DistinctBy(w => w.To!.Map).ToList();
            if (Secluded.Is(c.Place.Map) && Secluded.WayOut(c.Before, null) is var away && ways.All(w => w.To!.Map != away.Map)) ways.Add((0, away));
            if (ways.Count == 0) { await Tell(c, "All of your quests go on at places you can travel to", stop); return; }
            var (quest, to) = ways[(ways.FindIndex(w => w.To!.Map == c.LastWay) + 1) % ways.Count];
            if (c.Way is { } open) { await c.Send(stop, Trades.BoxGone, open.Box); c.Way = null; }
            await Offer(c, quest, to!, stop, asked: true);
        });
        return true;
    }
}
