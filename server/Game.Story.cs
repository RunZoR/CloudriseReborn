namespace CloudriseReborn;

/// <summary>Plays the cutscenes of the quests, each one once for every character.</summary>
sealed partial class Game
{
    /// <summary>Called when something about the quests has changed, and while the player walks.</summary>
    async Task WatchStory(Connection c, CancellationToken stop)
    {
        if (c.Quests is not { } s || c.Selected is not { } actor || !c.InWorld || c.Lifting is not null) return;
        if (c.Telling is not null && c.Watching is var (_, until) && Environment.TickCount64 > until) await EndScene(c, stop); // a client that cannot play it never reports the end
        long pid = Pid(actor);
        if (c.Watching is not null || _fight.DeathOf(pid) is not null || _fight.IsFighting(pid)) return;
        if (Story.Due(s, c.Place) is not var (scene, quest)) { s.Finished.Clear(); return; }
        if (!Story.Journeys.ContainsKey(quest)) // a journey counts when it is over, see EndStory
        {
            s.Seen.Add(scene.Id);
            Store(c, QuestKey, s.Save());
        }
        c.Telling = (scene, quest);
        string name = scene.For(actor["prop_base_skeleton"] is long body ? body : 1);
        c.Watching = (name, Environment.TickCount64 + scene.Length + 5000);
        _fight.Spare(pid, scene.Length + 5000);
        c.Log($"→ Cutscene {name} for quest {quest}");
        await c.Send(stop, World.CutsceneStart, name, 0, true, true);
    }

    /// <summary>Watched or skipped: the player may be somewhere else now.</summary>
    async Task EndStory(Connection c, CancellationToken stop)
    {
        if (c.Telling is not var (scene, quest)) return;
        c.Telling = null;
        if (Story.Journeys.ContainsKey(quest) && c.Quests is { } s && s.Seen.Add(scene.Id)) Store(c, QuestKey, s.Save());
        // Some scenes of the first map switch its parts on and off themselves
        if (c.Place.Map == MausoleumDoor.Map) { c.TerraceHidden = true; await ShowMausoleum(c, stop); }
        if (scene.Lands is { } at) await LiftTo(c, new(c.Place.Map, at[0], at[1], at[2], at[3]), stop);
        else if (Story.JourneyOf(quest) is { } end) await GoTo(c, end, stop);
        else
        {
            await WatchMausoleum(c, stop); // it can take the player away from here
            await WatchStory(c, stop); // the next one, if a quest has two
            await WatchWay(c, stop);
        }
    }
}
