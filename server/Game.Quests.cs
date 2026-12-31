namespace CloudriseReborn;

/// <summary>Talking to NPCs and quests.</summary>
sealed partial class Game
{
    async Task<bool> QuestMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 379 when c.Quests is { } q: // quests available on a map
                if (c.InWorld && c.Place.Map == HomeRules.Map && a is [(long)HomeRules.Map]) await RefreshHomeLand(c, stop);
                await Quests.SendAcceptable(c, q, stop, a.FirstOrDefault() as long?);
                break;
            case 11 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is long uid: // talk to an NPC
                if (await ChestTalk(c, uid, stop) || await TreasureTalk(c, uid, stop) || _fight.Take(Pid(c.Selected!), uid) || !CanTalk(c, n => n.Uid == uid)) break;
                if (!await DungeonTalk(c, uid, stop) && !await HomeTalk(c, uid, stop) && !await Quests.Interact(c, q, uid, stop) && !await CraftTalk(c, uid, stop) && !await WayTalk(c, uid, stop) && !GuildChest(c, uid)) c.Log("This NPC has nothing for the player right now");
                await SaveQuests(c, stop);
                break;
            case 307 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is long id: // accept a quest
                if (Quests.All.TryGetValue((int)id, out var offered) && !CanTalk(c, n => n.Tid == offered.AcceptNpc)) break;
                await Quests.Accept(c, q, (int)id, stop);
                if (q.Active.Count > 0) await QuestListHint(c, stop);
                await SaveQuests(c, stop);
                break;
            case 172 when c.InWorld && a.FirstOrDefault() is long activity && Activities.Knows(activity): // from the window for practice, there is nobody to go to
                await HandInActivity(c, (int)activity, stop);
                break;
            case 172 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is long id: // hand in a quest
                if (Quests.All.TryGetValue((int)id, out var done) && !CanTalk(c, n => n.Tid == done.SubmitNpc)) break;
                bool intro = id == 4877 && !q.Done.Contains(4877);
                await Quests.Submit(c, q, (int)id, stop);
                if (intro && q.Done.Contains(4877)) await HomeIntro(c, stop);
                await SaveQuests(c, stop);
                break;
            case 382 when a.Length > 1 && a[0] is long activity && a[1] is long place && Activities.Knows(activity):
                await TraceActivity(c, (int)activity, place, stop);
                break;
            case 382 when c.Quests is { } q && a.Length > 1 && a[0] is long id && a[1] is long scene: // where to go
                await Quests.Trace(c, q, (int)id, scene, stop);
                break;
            case 323 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is long uid: // an NPC has appeared: which sign is above it?
                if (Quests.SignsAbove(q, c.Place.Map, [uid])[uid] is long and not 0 and var sign) await c.Send(stop, Quests.Sign, uid, sign);
                break;
            case 305 when c.InWorld && c.Quests is { } q && a.FirstOrDefault() is LuaTable { Array: var all }: // something about the quests has changed: the signs above all of them
                if (Quests.SignsAbove(q, c.Place.Map, all.OfType<long>()) is { Hash.Count: > 0 } signs) await c.Send(stop, Quests.Signs, signs);
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>Another number of the same person may be needed now. The new one comes first, so nobody is gone for a moment.</summary>
    static void ShowDoubles(Connection c)
    {
        if (!c.InWorld || c.Quests is not { } s) return;
        var all = Quests.DoublesFor(s, c.Place.Map, c.Sees).ToArray();
        foreach (var (npc, shown) in all) if (shown && !c.Sees(npc.Uid)) Present(c, npc);
        var gone = all.Where(d => !d.Shown && c.Hide(d.Npc.Uid)).Select(d => d.Npc.Uid).ToArray();
        if (gone.Length > 0) c.Post(World.SyncLeave, World.Leave(gone));
    }

    async Task SaveQuests(Connection c, CancellationToken stop, bool arriving = false)
    {
        if (c.Quests is not null)
        {
            await Biographies.Refresh(c, c.Quests, stop);
            if (await SettleReputation(c, stop)) await Biographies.Refresh(c, c.Quests, stop);
            Store(c, QuestKey, c.Quests.Save());
            await RefreshFriendship(c, arriving, stop);
        }
        if (c.Quests is { JustDone: > 0 }) await SkillNews(c, stop);
        for (; c.Quests is { JustDone: > 0 }; c.Quests.JustDone--) _guilds.QuestFinished(c);
        if (LearnToFly(c)) await c.SendFrame(World.SyncUpdate, World.MayFly(Pid(c.Selected!), c.Mounts!.MayFly), stop);
        await LearnFromQuests(c, stop);
        await TitlesFromQuests(c, stop);
        if (!arriving) await LightLantern(c, stop);
        await ItemNews(c, stop); // a finished quest gives something
        if (!arriving) ShowRespawnPoints(c); // a quest may need one, or no longer
        ShowDoubles(c);
        if (!arriving) ShowFigures(c);
        await WatchStory(c, stop);
        if (!arriving) await WatchWay(c, stop);
    }
}
