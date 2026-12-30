namespace CloudriseReborn;

/// <summary>Portraits and titles, see <see cref="Honors"/>.</summary>
sealed partial class Game
{
    async Task<bool> HonorMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (Honors.UsePortrait or Honors.Wear or Honors.TakeOff)) return false;
        if (!c.InWorld || c.Selected is not { } actor || At(a, 0) is not { } first) return true;
        var mine = actor[IStorage.PreferenceKey] as LuaTable;
        var next = msg switch
        {
            Honors.UsePortrait => Honors.Show(mine, c.Items!.Vocation, first, At(a, 1) ?? 0),
            Honors.Wear => Honors.PutOn(mine, first),
            _ => Honors.PutOff(mine, first),
        };
        if (next is null) { c.Log($"Portrait or title {first} is not one of this character"); return true; }
        KeepHonors(c, next);
        long pid = Pid(c.Selected!);
        var frame = msg == Honors.UsePortrait ? World.Portrait(pid, Honors.Shown(next)) : World.Titles(pid, Honors.OnShow(next));
        lock (_world) foreach (var o in Viewers(pid)) o.Post(World.SyncUpdate, frame);
        return true;
    }

    void KeepHonors(Connection c, LuaTable next)
    {
        c.Selected = PlayerPreferences.With(PlayerPreferences.With(c.Selected!, IStorage.PreferenceKey, next), Honors.Actor, Honors.Shown(next));
        Store(c, IStorage.PreferenceKey, next);
    }

    /// <summary>A new portrait or title. False if the character has it already.</summary>
    async Task<bool> Honor(Connection c, int portrait, int title, CancellationToken stop)
    {
        if (c.Selected is not { } actor) return false;
        var mine = actor[IStorage.PreferenceKey] as LuaTable;
        if ((portrait != 0 ? Honors.AddPortrait(mine, c.Items!.Vocation, portrait) : Honors.AddTitle(mine, title)) is not { } next) return false;
        KeepHonors(c, next);
        if (portrait != 0) await c.Send(stop, Honors.NewPortrait, portrait); else await c.Send(stop, Honors.NewTitle, title, new LuaTable());
        c.Log(portrait != 0 ? $"New portrait {portrait}" : $"New title {title}");
        return true;
    }

    /// <summary>What the client has to know of the titles after a login.</summary>
    static async Task TellTitles(Connection c, CancellationToken stop)
    {
        if (Honors.Titles(c.Selected?[IStorage.PreferenceKey] as LuaTable) is { Hash.Count: > 0 } titles) await c.Send(stop, Honors.AllTitles, titles);
    }
}
