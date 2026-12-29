namespace CloudriseReborn;

/// <summary>Guilds: who sends what. The rules are in <see cref="Guilds"/>.</summary>
sealed partial class Game
{
    const long Yes = 0, No = 1; // the client sends 0 for the button that accepts (modules/guild, ResponseInvite and ResponseAsk)

    async Task<bool> GuildMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (554 or 37 or 450 or 534 or 56 or 433 or 470 or 20 or 539 or 55 or 340 or 119 or 36 or 60 or 133 or 288 or 75 or 155 or 351 or 383 or 107 or 33 or 12 or 148 or 398 or 176)) return false;
        if (!c.InWorld || c.Items is null) return true;
        // An answer to an invitation (433) is not counted, it must never get lost. There are only as many as there are open invitations.
        if (msg != 433 && !Allowed(c, c.Watch.Guild.Take(), "too many requests about guilds")) { _guilds.TooFast(c); return true; }
        string text = a.FirstOrDefault() as string ?? "", second = a.ElementAtOrDefault(1) as string ?? "";
        if (text.Length > 1000 || second.Length > 1000) return true;
        switch (msg)
        {
            case 554 when text != "": // name, camp, hobby. The window sends camp 0, there are no camps here
                if (!Allowed(c, Shops.AtGuildOffice(c.Place), "founding a guild without a guild administrator")) { await c.Send(stop, Guilds.Error, Guilds.TooFarAway); break; }
                _guilds.Create(c, text, At(a, 2) ?? 0);
                await ItemNews(c, stop);
                break;
            case 37 when At(a, 0) is { } guild: _guilds.Apply(c, guild); break;
            case 450 when At(a, 0) is { } who && At(a, 1) is { } answer and (Yes or No): _guilds.AnswerApplicant(c, who, answer == Yes); break;
            case 534 when At(a, 0) is { } who: _guilds.Ask(c, who); break;
            case 56 when text != "": _guilds.Ask(c, text); break;
            case 433 when At(a, 0) is { } from && At(a, 1) is { } answer and (Yes or No) && At(a, 2) is { } box: _guilds.Answer(c, from, box, answer == Yes); break;
            case 470: _guilds.Leave(c); break;
            case 20 when At(a, 0) is { } who: _guilds.Kick(c, who); break;
            case 539 when At(a, 0) is { } who && At(a, 1) is { } rank: _guilds.SetRank(c, who, rank); break;
            case 55 when At(a, 0) is { } who && a.ElementAtOrDefault(1) is string: _guilds.SetMemo(c, who, second); break;
            case 340 when At(a, 0) is { } rank && a.ElementAtOrDefault(1) is LuaTable rights: _guilds.SetRights(c, rank, rights); break;
            case 119 when a is [LuaTable usable, LuaTable names, LuaTable positions, ..]: _guilds.SetRanks(c, usable, names, positions); break;
            case 36 when a.FirstOrDefault() is string: _guilds.SetRecruitment(c, text); break;
            case 60 when a.FirstOrDefault() is string: _guilds.SetNotice(c, text); break;
            case 133 when At(a, 0) is { } hobby: _guilds.SetHobby(c, hobby); break;
            case 288 when At(a, 0) is { } page: _guilds.ShowList(c, page, At(a, 1) ?? 7); break;
            case 75 when text != "": _guilds.Search(c, text); break;
            case 351 when At(a, 0) is { } ability: if (_guilds.BuyAbility(c, ability) is { } why) await Tell(c, why, stop); break;
            case 383 when At(a, 0) is { } ability && a.ElementAtOrDefault(1) is bool yes: _guilds.Vote(c, ability, yes); break;
            case 107 when At(a, 0) is { } kind: _guilds.SetNextKind(c, kind); break;
            case 33 when At(a, 0) is { } rank && a.ElementAtOrDefault(1) is LuaTable pages: _guilds.SetBankRights(c, rank, pages); break;
            case 12: _guilds.CloseBank(c); break;
            case 148 or 398 or 176 when !Allowed(c, Shops.AtGuildBank(c.Place), "using the guild bank from afar"):
                _guilds.TooFarFromBank(c);
                if (msg == 398 && At(a, 0) is Bag.Pack && At(a, 1) is > 0 and < 1000 and var held) { c.Items.Refuse(Bag.Pack, (int)held); await ItemNews(c, stop); }
                break;
            // Each time the client also says what it believes to be there. No amount means all of it.
            case 148 when At(a, 0) is { } page && At(a, 1) is { } slot && At(a, 2) is { } uid && At(a, 3) is { } seen && At(a, 4) is { } toPage && At(a, 5) is { } toSlot:
                _guilds.MoveInBank(c, page, slot, uid, seen, toPage, toSlot, At(a, 8) ?? 0);
                break;
            case 398 when At(a, 0) is >= 1 and < 100 and var place && At(a, 1) is >= 1 and < 1000 and var from && At(a, 2) is { } page && At(a, 3) is { } slot:
                _guilds.Store(c, (int)place, (int)from, page, slot, At(a, 6) ?? 0);
                await ItemNews(c, stop);
                break;
            case 176 when At(a, 0) is { } page && At(a, 1) is { } slot && At(a, 2) is { } uid && At(a, 3) is { } seen:
                _guilds.Retrieve(c, page, slot, uid, seen, At(a, 4) == Bag.Pack ? At(a, 5) ?? 0 : 0, At(a, 6) ?? 0);
                await ItemNews(c, stop);
                break;
            case 155 when At(a, 0) is { } leader: _guilds.HandOver(c, leader); break;
            default: c.Log($"Guild message {msg} makes no sense"); break;
        }
        return true;
    }

    /// <summary>The player clicks the chest of the guild bank. False if the NPC is none.</summary>
    bool GuildChest(Connection c, long uid)
    {
        if (!Shops.IsGuildBank(c.Place, uid)) return false;
        _guilds.OpenBank(c, uid);
        return true;
    }

    /// <summary>The one command every player may use: the client has no button for ending a guild. True if the line was for it.</summary>
    async Task<bool> GuildCommand(Connection c, string line, CancellationToken stop)
    {
        var w = line[1..].Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (w.Length == 0 || !w[0].Equals("guild", StringComparison.OrdinalIgnoreCase)) return false;
        if (!c.InWorld || c.Selected is null || line.Length > 500 || !Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        if (w.Length > 1 && w[1].ToLowerInvariant() is "exp" or "tokens" && MayCommand(c))
        {
            if (!long.TryParse(w.ElementAtOrDefault(2), out long n) || n is < 1 or > 2_000_000) await Tell(c, $"Use: !guild {w[1]} NUMBER", stop);
            else if (!_guilds.Give(c, w[1].Equals("exp", StringComparison.OrdinalIgnoreCase) ? n : 0, w[1].Equals("tokens", StringComparison.OrdinalIgnoreCase) ? n : 0)) await Tell(c, "You are not in a guild.", stop);
            return true;
        }
        string? answer = w.Length > 1 && w[1].Equals("disband", StringComparison.OrdinalIgnoreCase) ? _guilds.Dissolve(c, w.ElementAtOrDefault(2) ?? "") : "Use: !guild disband NAME, only for the leader. It cannot be undone.";
        if (answer is not null) await Tell(c, answer, stop);
        return true;
    }

    async Task RunGuilds(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try { while (await clock.WaitForNextTickAsync(stop)) try { _guilds.Tick(); } catch (Exception e) { Program.Log("Guilds: " + e); } }
        catch (OperationCanceledException) { }
    }
}
