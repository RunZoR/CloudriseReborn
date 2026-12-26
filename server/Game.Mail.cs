namespace CloudriseReborn;

/// <summary>Letters: who sends what. The rules are in <see cref="Mail"/>.</summary>
sealed partial class Game
{
    async Task<bool> MailMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (363 or 165 or 296 or 218 or 190 or 98 or 50 or 44 or 130)) return false;
        if (!c.InWorld || c.Items is null) return true;
        if (msg == 363) { _mail.ShowList(c); return true; }
        if (msg == 165) { if (At(a, 0) is { } wanted) _mail.Read(c, wanted); return true; }
        // Reading works everywhere, everything else only at a mail carrier.
        if (!Allowed(c, Shops.AtPost(c.Place), "mail without a mail carrier")) { await c.Send(stop, Mail.Error, Mail.PostmanAway); return true; }
        if (_fight.LifeOf(Pid(c.Selected!)) <= 0) return true;
        if (msg == 296) { if (Draft(a) is { } draft) _mail.Send(c, draft); else c.Log("Letter refused, it is not complete"); }
        else if (At(a, 0) is { } id)
            switch (msg)
            {
                case 218: _mail.Pay(c, id); break;
                case 190: _mail.TakeItem(c, id, At(a, 1) ?? 0); break;
                case 98: _mail.TakeMoney(c, id); break;
                case 50: _mail.SendBack(c, id); break;
                case 44: _mail.Delete(c, id); break;
                case 130: break; // asks for a mail carrier to come, only for letters the client reads far away from one
            }
        await ItemNews(c, stop);
        return true;
    }

    /// <summary>recipient, title, text, money inside, price, {[1..8]={slot, uid, count, place}}, paper. Null if it makes no sense.</summary>
    static Mail.Draft? Draft(object?[] a)
    {
        static long? Whole(object? v) => v is null ? 0 : Num(v) is { } n && Math.Abs(n) < 1e15 && n == Math.Floor(n) ? (long)n : null;
        if (a.ElementAtOrDefault(0) is not string to || a.ElementAtOrDefault(1) is not string title || a.ElementAtOrDefault(2) is not (string or null)
            || Whole(a.ElementAtOrDefault(3)) is not { } money || Whole(a.ElementAtOrDefault(4)) is not { } price || a.ElementAtOrDefault(5) is not (LuaTable or null)) return null;
        var items = new List<Bag.Offer>();
        if (a.ElementAtOrDefault(5) is LuaTable t)
            foreach (var x in t.Array.Concat(t.Hash.Select(kv => kv.Value)))
            {
                if (x is null) continue;
                // Only whole stacks out of the bag. Bag.Send compares them with what is really there.
                if (x is not LuaTable { Array: [long slot and > 0 and < 1000, long uid, long count and > 0 and <= int.MaxValue, (long)Bag.Pack, ..] }) return null;
                items.Add(new((int)slot, uid, (int)count));
            }
        return new(to, title, a.ElementAtOrDefault(2) as string ?? "", money, price, [.. items]);
    }

    /// <summary>Saves the bag at once. False if this connection does not play the character any more.</summary>
    bool Keep(Connection c)
    {
        lock (_lock)
        {
            if (!Holds(c) || c.Items is not { } bag) return false;
            _store.Save(Pid(c.Selected!), ItemKey, bag.Save());
            return true;
        }
    }

    async Task RunMail(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try { do try { _mail.Tick(); } catch (Exception e) { Program.Log("Mail: " + e); } while (await clock.WaitForNextTickAsync(stop)); }
        catch (OperationCanceledException) { }
    }
}
