namespace CloudriseReborn;

/// <summary>
/// Trading: who sends what. The rules are in <see cref="Trades"/>.
/// These messages are handled without the gate of the player, because the swap needs the gates of both.
/// </summary>
sealed partial class Game
{
    async Task<bool> TradeMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 415 when At(a, 0) is { } pid: _trades.Ask(c, pid); break;
            case 81 when At(a, 0) is { } pid: _trades.Accept(c, pid); break;
            case 290 when At(a, 0) is { } pid: _trades.Reject(c, pid); break;
            case 512 when At(a, 0) is { } from and >= 0 && At(a, 1) is { } at: _trades.Push(c, (int)(from >> 16), (int)(from & 0xFFFF), at); break;
            case 164 when At(a, 0) is { } at: _trades.Pull(c, at); break;
            case 460 when At(a, 0) is { } money: _trades.SetMoney(c, money); break;
            case 43: _trades.SetLock(c, true); break;
            case 314: _trades.SetLock(c, false); break;
            case 243 when At(a, 1) is { } money:
                if (_trades.Confirm(c, a[0] as LuaTable, money) is { } agreed) await Swap(agreed, stop);
                break;
            case 505: _trades.Cancel(c); break;
            default:
                return false;
        }
        return true;
    }

    async Task Swap(Trades.Trade t, CancellationToken stop)
    {
        // Always in the same order, so two swaps cannot wait for each other.
        Connection[] both = [.. new[] { t.A.Conn, t.B.Conn }.OrderBy(o => o.Id)];
        foreach (var o in both) await o.Gate.WaitAsync(stop);
        try
        {
            if (!_trades.Finish(t)) return;
            using (_store.Together()) foreach (var o in both) await ItemNews(o, stop); // both or none
            Program.Log($"Handel zwischen {Pid(t.A.Conn.Selected!)} und {Pid(t.B.Conn.Selected!)}: "
                + $"{t.A.Items.Count} Gegenstände und {t.A.Money} Geld gegen {t.B.Items.Count} und {t.B.Money}");
        }
        finally { foreach (var o in both) o.Gate.Release(); }
    }

    async Task RunTrades(CancellationToken stop)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try { while (await clock.WaitForNextTickAsync(stop)) try { _trades.Tick(); } catch (Exception e) { Program.Log("Handel: " + e); } }
        catch (OperationCanceledException) { }
    }
}
