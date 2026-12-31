namespace CloudriseReborn;

/// <summary>
/// Some steps of quests are a fight with somebody who stands there in peace for everybody else: the master of a class who tests his pupil, or a friend with whom one has fallen out.
/// The script of such a quest called an opponent. Those scripts are gone, so he comes when somebody with that step is on the map, and leaves when nobody needs him any more.
/// </summary>
sealed partial class Game
{
    /// <summary>Called when a player arrives on a map, before he sees who is there, and while he walks.</summary>
    void CallRivals(Connection c, bool arrives = false)
    {
        int map = c.Place.Map;
        if (c.Place.Copy is not null || !Quests.Rivals.TryGetValue(map, out var here)) { c.Foes = []; return; }
        c.Foes = c.Quests is { } s ? [.. Secluded.Foes(s, map)] : [];
        var others = OnScene(map); // each keeps a list of his own, only his own thread may look into his quests
        foreach (var npc in here)
            if (c.Foes.Contains(npc.Tid) || others.Any(o => o.Foes.Contains(npc.Tid)))
            {
                if (!_fight.Comes(npc, map, out var rival)) continue;
                foreach (var o in others) if (o != c || !arrives) Present(o, rival);
                Program.Log($"NPC {npc.Tid} comes on map {map}, a quest asks for a fight with him");
            }
            else if (_fight.Goes(npc.Uid)) Program.Log($"NPC {npc.Tid} leaves map {map}");
    }
}
