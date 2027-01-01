namespace CloudriseReborn;

/// <summary>
/// Healers raise the fallen. Their skill gives a buff (1090004), and its program on the original server asked the fallen player a moment later.
/// Whoever accepts stands up where it lies. Getting up by oneself is in Game.Windows.cs.
/// </summary>
sealed partial class Game
{
    const int ReviveByFriend = 4;          // helpReviveButton in addons/RevivePanel
    const int OfferLasts = 30_000;         // the buff lasts a second and a half longer
    internal static int OfferAfter { get => OwnOfferAfter.Now; set => OwnOfferAfter.Now = value; } // from the program of the buff
    static readonly Setting<int> OwnOfferAfter = new(1500);
    const double RescuedHealth = 0.35;     // our own number
    readonly System.Collections.Concurrent.ConcurrentDictionary<long, (string By, long Death, long Until)> _offers = []; // by the fallen player

    /// <summary>The others in the group see who raises whom, so that two healers do not raise the same one.</summary>
    void Rescuing(Connection c, long whom)
    {
        long me = Pid(c.Selected!);
        Connection? fallen;
        lock (_world) fallen = _online.GetValueOrDefault(whom);
        if (fallen is null || _fight.DeathOf(whom) is null) return;
        var line = Pickle.Pack(World.ChatMessage, 62L, "", $"{NameOf(c)} is raising {NameOf(fallen)}", null);
        foreach (var mate in _teams.Mates(me)) if (mate != c) mate.Post(World.ScriptFrame, line);
    }

    /// <summary>A Reaper brings a fallen friend to his side (1063012). Neither the friend's client nor those of the others find out about it by themselves.</summary>
    async Task Drag(long pid, Place to)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is null) return;
        await With(c, CancellationToken.None, () =>
        {
            if (!c.InWorld || c.Place.Scene != to.Scene || _fight.DeathOf(pid) is null) return Task.CompletedTask;
            c.Post(World.MoveToPosition, World.Shove(pid, c.Place, to, short.MaxValue, 0, true));
            c.Place = to;
            c.Watch.Steps.Fill();
            Moved(c);
            return Task.CompletedTask;
        });
    }

    const double HearsOfIt = 4000;

    /// <summary>Everybody of the group nearby reads who has made an enemy stop (combat_interface of the client, HitByCounterEffect), in yellow at the top and in the window for warnings.</summary>
    void Stopped(long pid, Enemy enemy)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c?.Selected is null) return;
        string text = $"{NameOf(c)} interrupted {(enemy.Run?.Plan.Name is { Length: > 0 } name ? name : "the enemy")}";
        foreach (var mate in _teams.Mates(pid).Append(c).Distinct())
            if (mate.Place.Scene == c.Place.Scene && Math.Abs(mate.Place.X - c.Place.X) + Math.Abs(mate.Place.Y - c.Place.Y) < HearsOfIt)
                foreach (long channel in (long[])[59, 64]) mate.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, channel, "", text, null));
    }

    /// <summary>A button appears in the window of the fallen player, with the name of who has raised it.</summary>
    async Task Offer(long pid, long from, long death)
    {
        await Task.Delay(OfferAfter);
        Connection? c, by;
        lock (_world) (c, by) = (_online.GetValueOrDefault(pid), _online.GetValueOrDefault(from));
        if (c is null) return;
        string name = by is null ? "" : NameOf(by);
        await c.Gate.WaitAsync();
        try
        {
            if (!StillFallen(c, pid, death)) return;
            _offers[pid] = (name, death, Environment.TickCount64 + OfferLasts);
            await c.Send(CancellationToken.None, World.InvokeClient, "RevivePanel", "ActiveHelpRevive", new LuaTable().Set("dwCD", OfferLasts / 1000).Set("szText", name));
            c.Log($"{name} offers to raise the character");
        }
        finally { c.Gate.Release(); }
    }
}
