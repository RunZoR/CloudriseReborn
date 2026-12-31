namespace CloudriseReborn;

/// <summary>Questions one player puts to another one through a program, see <see cref="Fight.Asks"/>.</summary>
sealed partial class Game
{
    long _lastQuestion = 4_500_000; // apart from the boxes of groups, trades, friends and guilds below and the ways above

    /// <summary>Shows a player a question of one of these kinds. The client has the words for it (addons/MsgBox) and only needs who asks.</summary>
    void Question(long whom, string kind, int ms, LuaTable about)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(whom);
        c?.Post(World.ScriptFrame, Pickle.Pack([(long)Trades.Box, new LuaTable(new LuaTable().Set("msg_id", Interlocked.Increment(ref _lastQuestion)).Set("tag", kind).Set("timeout", (long)ms).Set("func", true).Set("pinfo", about))]));
    }

    /// <summary>The answer: who has asked, and whether the player agrees.</summary>
    Task<bool> AnswerButton(Connection c, string kind, object?[] values)
    {
        if (values is not [long by, bool yes, ..]) return Task.FromResult(false);
        if (!_fight.Answer(Pid(c.Selected!), kind, by, yes)) c.Log($"An answer to a question nobody has asked ({kind})");
        return Task.FromResult(true);
    }

    /// <summary>"Invite to ride together" in the menu of another player, for somebody in the shape of a wolf.</summary>
    async Task<bool> RideButton(Connection c, object?[] values, CancellationToken stop)
    {
        if (values is not [long whom, ..]) return false;
        if (_fight.OfferRide(Pid(c.Selected!), whom) is { } why) await Tell(c, why, stop);
        return true;
    }
}
