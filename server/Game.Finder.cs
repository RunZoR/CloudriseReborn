namespace CloudriseReborn;

/// <summary>The group finder: what happens once <see cref="Finder"/> has found a group.</summary>
sealed partial class Game
{
    readonly Finder _finder;
    const string ByChance = "by chance"; // what a copy remembers if the search has chosen the dungeon

    bool FinderMessage(Connection c, int msg, object?[] a) => msg is Finder.Join or Finder.Cancel or Finder.Answer or Finder.Ask or Finder.Roles && _finder.Handle(c, msg, a);

    /// <summary>Everybody has accepted: one group for all, then one after the other into the same copy. The first one is the leader.</summary>
    async Task EnterTogether(Finder.Found group)
    {
        try
        {
            if (group.Into is null && !_teams.Gather(group.Players)) { foreach (var c in group.Players) await Tell(c, "Somebody has left, the group could not be put together", CancellationToken.None); return; }
            long team = group.Players[0].Team;
            foreach (var c in group.Players)
                try
                {
                    if (group.Into is { } fought) await Quiet(c, fought);
                    await With(c, CancellationToken.None, async () =>
                    {
                        if (!c.InWorld || c.Selected is null || c.Team != team) return;
                        long pid = Pid(c.Selected);
                        if (group.Into is { } running) { running.Seats[pid] = group.Places[pid]; running.See(Late(pid)); }
                        await EnterDungeon(c, group.Map, group.Difficulty, CancellationToken.None, true, into: group.Into);
                        if (group.ByChance) c.Place.Copy?.See(ByChance);
                        if (group.Into is null) foreach (var (who, role) in group.Places) c.Place.Copy?.Seats.TryAdd(who, role);
                        if (c.Place.Copy is null) await Tell(c, "Your group is in the dungeon. You can follow through its entrance", CancellationToken.None);
                    });
                }
                catch (Exception e) { c.Log("Entering with a found group: " + e.Message); } // one lost connection does not keep the others out
        }
        catch (Exception e) { Program.Log("Group finder: " + e); }
    }

    // ---- a group that has begun

    /// <summary>What a copy remembers of somebody who was not there from the beginning.</summary>
    static string Late(long pid) => $"late/{pid}";

    /// <summary>The search that fills up the group on this copy, null if there is none: only for groups of the finder that did not leave the choice to chance, in the dungeons the client has it for.</summary>
    static Dungeons.Queue? RefillOf(Instance? copy) => copy is { Matched: true, Closed: false, Book: > 0 } && !copy.HasSeen(ByChance) && Dungeons.QueueFor(copy.Book, copy.Difficulty) is { Refills: true } queue ? queue : null;

    /// <summary>Somebody is inside, and not everything is done yet.</summary>
    bool GoesOn(Instance copy) => !copy.Closed && Inside(copy).Length > 0 && (!IsCleared(copy) || copy.Progress is { Complete: false });

    /// <summary>"Add a member" beside the group, without values. The original showed it to everybody in the group. That only the leader decides is our own rule.</summary>
    async Task<bool> RefillButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (RefillOf(c.Place.Copy) is not { } queue) await Tell(c, "New members can only be looked for in a dungeon the group search has brought you to", stop);
        else if (!_teams.Leads(Pid(c.Selected!))) await Tell(c, "Only the leader of the group can look for new members", stop);
        else if (!Belongs(c, c.Place.Copy!) || !GoesOn(c.Place.Copy!)) await Tell(c, "There is nothing left to do in this dungeon", stop);
        else await Tell(c, _finder.Refill(c.Team, queue, c.Place.Copy!), stop);
        return true;
    }

    /// <summary>In some dungeons the first boss fights right where one comes in. Then there is no safe place, and whoever is brought in waits for the end of the fight.</summary>
    async Task Quiet(Connection c, Instance copy)
    {
        for (bool told = false; c.InWorld && !copy.Closed && _fight.IsInBattle(EntryOf(copy)); told = true)
        {
            if (!told) await Tell(c, "A boss fights at the entrance of the dungeon. You will be brought in afterwards", CancellationToken.None);
            await Task.Delay(500);
        }
    }

    /// <summary>
    /// Somebody of a found group signs up again for the dungeon the group is in, for example after a lost connection: it goes back there. One of them has no entrance of its own
    /// to come back through. If everybody is outside the leader may as well search anew for the whole group. Called with the lock of the finder held.
    /// </summary>
    bool ReturnsTo(Connection c, Dungeons.Queue queue, bool alone)
    {
        if (queue.Mixed || c.Team == 0 || c.Place.Copy is not null || _instances.Find(queue.Map, OwnerOf(c)) is not { Matched: true } copy || copy.Difficulty != queue.Difficulty || !alone && Inside(copy).Length == 0) return false;
        _ = Task.Run(async () =>
        {
            try { await Quiet(c, copy); await With(c, CancellationToken.None, async () => { if (c.InWorld && c.Selected is not null && c.Place.Copy is null && Belongs(c, copy)) await EnterDungeon(c, queue.Map, queue.Difficulty, CancellationToken.None, true, into: copy); }); }
            catch (Exception e) { c.Log("Back to the found group: " + e.Message); }
        });
        return true;
    }

    /// <summary>The others have left a group for good. What it had begun belongs to the one who remains, who may invite somebody else into it.</summary>
    void Inherit(long pid, long team)
    {
        foreach (var copy in _instances.Of($"group:{team}"))
        {
            if (_instances.Find(copy.Map, OwnerOf(pid)) is { } own) { if (Inside(own).Length > 0) continue; CloseCopy(own); }
            copy.Owner = OwnerOf(pid);
        }
    }
}
