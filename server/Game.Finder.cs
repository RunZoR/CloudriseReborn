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
            if (!_teams.Gather(group.Players)) { foreach (var c in group.Players) await Tell(c, "Somebody has left, the group could not be put together", CancellationToken.None); return; }
            long team = group.Players[0].Team;
            foreach (var c in group.Players)
                try
                {
                    await With(c, CancellationToken.None, async () =>
                    {
                        if (!c.InWorld || c.Selected is null || c.Team != team) return;
                        await EnterDungeon(c, group.Map, group.Difficulty, CancellationToken.None, true);
                        if (group.ByChance) c.Place.Copy?.See(ByChance);
                        if (c.Place.Copy is null) await Tell(c, "Your group is in the dungeon. You can follow through its entrance", CancellationToken.None);
                    });
                }
                catch (Exception e) { c.Log("Entering with a found group: " + e.Message); } // one lost connection does not keep the others out
        }
        catch (Exception e) { Program.Log("Group finder: " + e); }
    }
}
