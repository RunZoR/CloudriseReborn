namespace CloudriseReborn;

/// <summary>The Astral Essence: lighting stars, points for bosses, and what the stars give. Read from modules/galaxy and addons/Galaxy, see <see cref="Astral"/>.</summary>
sealed partial class Game
{
    async Task<bool> AstralMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        if (msg is not (Astral.Light or Astral.Look)) return false;
        if (!c.InWorld || c.Selected is not { } actor || c.Items is not { } bag || !Holds(c) || At(a, 0) is not { } what) return true;
        if (msg == Astral.Look)
        {
            LuaTable? theirs;
            int vocation;
            lock (_world) (theirs, vocation) = _online.GetValueOrDefault(what) is { InWorld: true, Items: { } own } o ? (o.Selected, own.Vocation) : (null, 0);
            if (theirs is not null) await c.Send(stop, Astral.Theirs, what, Astral.Whole(vocation, theirs[IStorage.PreferenceKey] as LuaTable));
            return true;
        }
        if (_fight.IsFighting(Pid(actor))) { await Tell(c, "Not possible during a fight", stop); return true; }
        var saved = actor[IStorage.PreferenceKey] as LuaTable;
        int mastery = (int)Combat.MasteryOf(saved) + 1, configuration = Combat.ConfigurationOf(saved, mastery);
        var lit = Astral.LitOn(bag.Vocation, saved, mastery, configuration);
        if (Astral.Way(bag.Vocation, mastery, lit, (int)Math.Clamp(what, 0, int.MaxValue), Astral.PointsOf(saved, bag.Level), bag.Level) is not { Count: > 0 } way)
        {
            await Tell(c, "Not enough Astral Points, or the star needs a higher level", stop);
            return true;
        }
        foreach (var (id, level) in way) lit[id] = level;
        Keep(c, Astral.Key, Astral.With(saved, mastery, configuration, lit));
        await c.Send(stop, Astral.Lit, new LuaTable([.. way.Select(s => (object?)new LuaTable().Set("id", (long)s.Id).Set("lv", (long)s.Level))]), configuration);
        await StarNews(c, stop);
        c.Log($"Stars lit: {string.Join(", ", way.Select(s => s.Id))}, {Astral.SpentNow(bag.Vocation, c.Selected[IStorage.PreferenceKey] as LuaTable)} points used");
        return true;
    }

    /// <summary>What the stars give and the way of fighting belong to the values of the character from now on. True if something has changed.</summary>
    static bool UseStars(Connection c)
    {
        if (c.Items is not { } bag) return false;
        var gains = Astral.Gains(bag.Vocation, c.Selected?[IStorage.PreferenceKey] as LuaTable);
        int mastery = (int)Combat.MasteryOf(c.Selected?[IStorage.PreferenceKey] as LuaTable);
        bool same = mastery == bag.Mastery && gains.Count == bag.Stars.Count && gains.All(g => bag.Stars.GetValueOrDefault(g.Key) == g.Value);
        (bag.Stars, bag.Mastery) = (gains, mastery);
        return !same;
    }

    static (int, int, int) AstralNow(Connection c) => c.Items is { } bag && c.Selected?[IStorage.PreferenceKey] is var saved
        ? (Astral.PointsOf(saved as LuaTable, bag.Level), Astral.SpentNow(bag.Vocation, saved as LuaTable), Astral.BossPoints(saved as LuaTable)) : default;

    /// <summary>After other stars, another way of fighting, a new level or a boss: the points, the values and the passives.</summary>
    async Task StarNews(Connection c, CancellationToken stop)
    {
        if (c.Selected is not { } actor || c.Items is not { } bag) return;
        if (AstralNow(c) is var now && now != c.AstralTold)
        {
            c.AstralTold = now;
            await c.SendFrame(World.SyncUpdate, World.AstralPoints(Pid(actor), bag.Vocation, bag.Level, actor[IStorage.PreferenceKey] as LuaTable), stop);
        }
        if (!UseStars(c)) return;
        ShowOutfit(c, bag);
        await Relearn(c, stop);
    }

    /// <summary>A boss of a dungeon has fallen. The first time it brings an Astral Point.</summary>
    async Task AstralVictory(Connection c, int tid, CancellationToken stop)
    {
        if (c.Place.Copy is not { } copy || !Dungeons.All.TryGetValue(copy.Map, out var dungeon) || c.Selected is not { } actor) return;
        int at = Array.FindIndex(dungeon.Stops, s => s.Bosses.Any(b => b.Tid == tid));
        if (at < 0 || Astral.Won(actor[IStorage.PreferenceKey] as LuaTable, copy.Map, at) is not { } next) return;
        Keep(c, Astral.Key, next);
        c.Log($"First victory over boss {at + 1} of dungeon {copy.Map}: one Astral Point");
        await StarNews(c, stop);
    }

    /// <summary>!astral, for every player: the points, and all stars of the configuration in use go out. In the original somebody in the towns did that.</summary>
    async Task<bool> AstralCommand(Connection c, string line, CancellationToken stop)
    {
        var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!w[0].Equals("!astral", StringComparison.OrdinalIgnoreCase) || w.Length > 1 && !w[1].Equals("reset", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        await With(c, stop, async () =>
        {
            if (!c.InWorld || c.Selected is not { } actor || c.Items is not { } bag || !Holds(c)) return;
            var saved = actor[IStorage.PreferenceKey] as LuaTable;
            if (w.Length > 1)
            {
                if (_fight.IsFighting(Pid(actor))) { await Tell(c, "Not possible during a fight", stop); return; }
                int mastery = (int)Combat.MasteryOf(saved) + 1;
                saved = Keep(c, Astral.Key, Astral.With(saved, mastery, Combat.ConfigurationOf(saved, mastery), null));
                await c.Send(stop, Astral.All, Astral.Whole(bag.Vocation, saved));
                await StarNews(c, stop);
            }
            await Tell(c, $"{Astral.PointsOf(saved, bag.Level)} Astral Points, {Astral.BossPoints(saved)} of them for bosses, {Astral.SpentNow(bag.Vocation, saved)} used. !astral reset puts out all stars of the map in use", stop);
        });
        return true;
    }
}
