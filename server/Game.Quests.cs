namespace CloudriseReborn;

/// <summary>Talking to NPCs and quests.</summary>
sealed partial class Game
{
    async Task<bool> QuestMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 379 when c.Quests is { } q: // quests available on a map
                await Quests.SendAcceptable(c, q, stop, a.FirstOrDefault() as long?);
                break;
            case 11 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is long uid: // talk to an NPC
                if (!CanTalk(c, n => n.Uid == uid)) break;
                if (!await DungeonTalk(c, uid, stop) && !await Quests.Interact(c, q, uid, stop) && !await CraftTalk(c, uid, stop) && !GuildChest(c, uid)) c.Log("This NPC has nothing for the player right now");
                await SaveQuests(c, stop);
                break;
            case 307 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is long id: // accept a quest
                if (Quests.All.TryGetValue((int)id, out var offered) && !CanTalk(c, n => n.Tid == offered.AcceptNpc)) break;
                await Quests.Accept(c, q, (int)id, stop);
                await SaveQuests(c, stop);
                break;
            case 172 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is long id: // hand in a quest
                if (Quests.All.TryGetValue((int)id, out var done) && !CanTalk(c, n => n.Tid == done.SubmitNpc)) break;
                await Quests.Submit(c, q, (int)id, stop);
                await SaveQuests(c, stop);
                break;
            case 382 when c.Quests is { } q && a.Length > 1 && a[0] is long id && a[1] is long scene: // where to go
                await Quests.Trace(c, q, (int)id, scene, stop);
                break;
            default:
                return false;
        }
        return true;
    }

    async Task SaveQuests(Connection c, CancellationToken stop)
    {
        if (c.Quests is not null) Store(c, QuestKey, c.Quests.Save());
        for (; c.Quests is { JustDone: > 0 }; c.Quests.JustDone--) _guilds.QuestFinished(c);
        if (LearnToFly(c)) await c.SendFrame(World.SyncUpdate, World.MayFly(Pid(c.Selected!), c.Mounts!.MayFly), stop);
        await LearnFromQuests(c, stop);
        await ItemNews(c, stop); // a finished quest gives something
    }
}
