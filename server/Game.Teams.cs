namespace CloudriseReborn;

/// <summary>Groups: who sends what. The rules are in <see cref="Teams"/>.</summary>
sealed partial class Game
{
    Task<bool> TeamMessage(Connection c, int msg, object?[] a, CancellationToken stop) => Task.FromResult(c.InWorld && TeamMessage(c, msg, a));

    bool TeamMessage(Connection c, int msg, object?[] a)
    {
        switch (msg)
        {
            case 195 when At(a, 0) is { } target: // "group" in the menu of a player
                Connection? other;
                lock (_world) other = _online.GetValueOrDefault(target);
                _teams.Ask(c, other);
                break;
            case 24 when At(a, 0) is { } box: _teams.Answer(c, box, At(a, 1) == 0); break; // invitation: 0 yes, 1 no
            case 508 when At(a, 0) is { } asker && At(a, 1) is 0 or 1:
                _teams.AnswerAsker(c, asker, At(a, 1) == 0); break; // somebody wants to join: 0 yes, 1 no
            case 131: _teams.Exit(c); break;
            case 9: _teams.Dissolve(c); break;
            case 420 when At(a, 0) is { } member: _teams.Kick(c, member); break;
            case 125 when At(a, 0) is { } leader: _teams.ChangeLeader(c, leader); break;
            case 455 when At(a, 0) is { } who && At(a, 1) is { } place: _teams.Swap(c, who, place); break;
            case 263 when At(a, 0) is { } way and >= 1 and <= 3: _teams.Set(c, "disp", way); break;
            case 111 when At(a, 0) is { } grade and >= 0 and <= 6: _teams.Set(c, "roll", grade); break;
            case 181 when At(a, 0) is { } drop and >= 1 and <= 2: _teams.Set(c, "drop_type", drop); break;
            case 187 when a.FirstOrDefault() is bool locked: _teams.Set(c, "is_locked", locked); break;
            case 403 when a.FirstOrDefault() is bool ban: _teams.Set(c, "ban_ob", ban); break;
            case 506 when At(a, 0) is { } role and >= 0 and <= 1: _teams.SetRole(c, role); break;
            case 186: _teams.AskReady(c); break;
            case 393 when a.FirstOrDefault() is null or string: _teams.SayReady(c, a.FirstOrDefault() as string); break;
            case 377 when a is [LuaTable at, ..]:
                if (c.Watch.Addons.Take()) _teams.Ring(c, at);
                break;
            case 473 when a is [string { Length: > 0 and <= 64 } addon, LuaTable what, ..] && PlayerPreferences.IsSettings(what, 2048):
                if (c.Watch.Addons.Take()) _teams.Relay(c, addon, what);
                break;
            case 331 when At(a, 0) is { } sign: _teams.Mark(c, sign, a.ElementAtOrDefault(1) as LuaTable); break;
            case 425 or 269 when a.Length >= 3 && a[2] is null or string && (msg == 269 || At(a, 0) is not null): // advertise the group, change that, or without a goal end it
                if (c.Watch.Contacts.Take()) Hear(c, _teams.List(c, At(a, 0), At(a, 1), a[2] as string, At(a, 3) ?? 0, a.ElementAtOrDefault(4) is true, At(a, 5) ?? 0, OldEnough));
                break;
            case 405 when At(a, 0) is { } goal: if (c.Watch.Listings.Take()) _teams.SendListings(c, goal); break;
            case 139 when At(a, 0) is { } team && a.ElementAtOrDefault(1) is null or string && At(a, 2) is null or 0 or 1:
                if (c.Watch.Contacts.Take()) Hear(c, _teams.Apply(c, team, a.ElementAtOrDefault(1) as string, At(a, 2), OldEnough));
                break;
            case 283: _teams.Again(c); break;
            case 356 when At(a, 0) == 300 && At(a, 2) is { } mate: _teams.Where(c, mate); break; // meant for another game server: message 300, own id, member
            default: return false;
        }
        return true;
    }

    /// <summary>The classes in a group make everybody in it a little stronger. More health than before is told here, whatever buff it comes from.</summary>
    void Band()
    {
        Connection[] all;
        lock (_world) all = [.. _online.Values];
        foreach (var c in all)
        {
            if (c.Selected is not { } actor || c.Items is not { } bag || !c.InWorld) continue;
            long pid = Pid(actor);
            double more = Math.Round(1 + _fight.Band(pid, _teams.Classes(pid)), 4);
            if (more == bag.Vigour) continue;
            bag.Vigour = more;
            var outfit = World.Outfit.From(bag, c.Mall, c.Selected?[IStorage.PreferenceKey] as LuaTable);
            var frame = World.Vigour(pid, outfit.Stats.Health, _fight.LifeOf(pid));
            lock (_world)
            {
                c.Outfit = outfit;
                foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, frame);
            }
        }
    }
    static bool OldEnough(Connection c, int level) => Allowed(c, (c.Items?.Level ?? 0) >= level, "level too low for an advertised group");
    static void Hear(Connection c, string? refused) { if (refused is not null) _ = Tell(c, refused, CancellationToken.None); }

    async Task RunTeams(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try { while (await clock.WaitForNextTickAsync(stop)) try { _teams.Tick(); _finder.Tick(); SettleDrops(); Band(); Regrow(); } catch (Exception e) { Program.Log("Teams: " + e); } }
        catch (OperationCanceledException) { }
    }
}
