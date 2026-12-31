namespace CloudriseReborn;

/// <summary>
/// The large lines that say what to do against the skills of a boss. They come from the files of the encounters. The original had none of them, players had a program of their own
/// for that, so only those see them who want to. The choice is kept with the character. Whoever has not chosen gets what server.json says (enemies.warnings).
/// What a boss says itself, and the lines the programs of the client show, are for everybody.
/// </summary>
sealed partial class Game
{
    const long Warnings = 1_000_000 + 59; // ours, beside the settings of the client. No property of the client has such a number

    static bool WantsWarnings(Connection c) => (c.Selected?[IStorage.PreferenceKey] as LuaTable)?[Warnings] as bool? ?? Config.Now.Enemies.Warnings;

    void Warn(int scene, long boss, string color, string text)
    {
        var frame = Pickle.Pack(World.Warning(color, text));
        lock (_world) foreach (var o in Viewers(boss, scene)) if (WantsWarnings(o)) o.Post(World.ScriptFrame, frame);
    }

    /// <summary>!warnings on and !warnings off, for every player.</summary>
    async Task<bool> WarningCommand(Connection c, string line, CancellationToken stop)
    {
        var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!w[0].Equals("!warnings", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Allowed(c, c.Watch.Lines.Take(), "too many chat lines")) return true;
        await With(c, stop, async () =>
        {
            if (!c.InWorld || c.Selected is null || !Holds(c)) return;
            string word = w.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
            if (word is "on" or "off") Keep(c, Warnings, word == "on");
            await Tell(c, word switch
            {
                "on" => "You see what to do against the skills of a boss. !warnings off hides it again",
                "off" => "No more lines about the skills of a boss",
                _ => $"The lines about the skills of a boss are {(WantsWarnings(c) ? "on" : "off")}. Use: !warnings on or !warnings off",
            }, stop);
        });
        return true;
    }
}
