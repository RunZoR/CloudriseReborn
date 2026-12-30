namespace CloudriseReborn;

/// <summary>The storage of an account: who sends what. The rules are in <see cref="SharedBank"/>.</summary>
sealed partial class Game
{
    async Task<bool> SharedBankMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg == SharedBank.Chosen && a.FirstOrDefault() is "npc") // an answer to somebody who asked: the warehouse keeper or the trader with several shops
        {
            if (!c.InWorld || c.Keeper is not { } keeper || At(a, 1) is not { } answer || !CanTalk(c, n => n.Uid == keeper.Uid)) return true;
            if (await Shops.AnswerArena(c, keeper.Uid, answer, stop)) return true;
            if (await SharedBank.Answer(c, answer, stop)) await _shared.Show(c, keeper.Uid, stop);
            return true;
        }
        if (msg is not (SharedBank.Put or SharedBank.Take or SharedBank.Move)) return false;
        if (!c.InWorld || c.Items is not { } bag || At(a, 0) is not { } which || At(a, 1) is not { } first || At(a, 2) is not { } second) return true;
        if (!Allowed(c, Shops.AtBank(c.Place), "using the shared storage from afar"))
        {
            await c.Send(stop, Guilds.Error, Guilds.TooFarAway);
            if (msg == SharedBank.Put && first == Bag.Pack && second is > 0 and < 1000) bag.Refuse(Bag.Pack, (int)second);
        }
        else if (msg == SharedBank.Put) _shared.Store(c, which, first, second, At(a, 3) ?? 0);
        else if (msg == SharedBank.Take) _shared.Retrieve(c, which, first, second, At(a, 3) ?? 0);
        else _shared.Shift(c, which, first, second);
        await ItemNews(c, stop);
        return true;
    }
}
