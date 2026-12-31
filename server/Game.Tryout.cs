using System.Globalization;
using System.Text;

namespace CloudriseReborn;

/// <summary>
/// !tryout: a place to press every skill of a class once, without an enemy and without having to describe what happened. Posts appear, energy never runs out, the player stays wounded so that healing shows. The server
/// writes down what each skill has done (see <see cref="Fight.Tryout"/>), says at once when one did nothing, and in the end what is left. The result goes to data/tryout.
/// </summary>
sealed partial class Game
{
    /// <summary>Buttons whose skill the client itself carries out, so that nothing can be seen on the server.</summary>
    static readonly HashSet<int> OwnMoves = [1000060, 1000061, Combat.SprintSkill];
    const int MostNames = 12;

    static int WayNow(Connection c) => (int)Combat.MasteryOf(c.Selected![IStorage.PreferenceKey] as LuaTable) + 1;

    /// <summary>What there is to press: the skills of this way of fighting that the character has learned, one for each button. The steps of a chain share one.</summary>
    int[][] KeysOf(Connection c)
    {
        var me = c.Selected!;
        int vocation = c.Items!.Vocation, way = WayNow(c);
        var learned = Combat.Learned(vocation, false, me[IStorage.PreferenceKey] as LuaTable);
        return [.. Combat.AllOf(vocation).Where(s => !s.Passive && (s.Mastery == 0 || s.Mastery == way) && learned[s.Id] is not null).GroupBy(s => s.Group > 0 ? s.Group : s.Id)
            .Select(g => g.Select(s => s.Id).Distinct().ToArray())];
    }

    async Task Tryout(Connection c, string word, CancellationToken stop)
    {
        long pid = Pid(c.Selected!);
        Task Say(string text) => Tell(c, text, stop);
        if (word is "off" or "end")
        {
            if (Report(c) is not { } file) { await Say("Nothing is being tried out. !tryout begins"); return; }
            _fight.TryOut(pid, false);
            _fight.TakeAway(c.TriesOn ?? c.Place.Scene);
            c.TriesOn = null;
            SendPartnerOff(pid);
            await Say($"Done, the result is in {file}");
            return;
        }
        if (_fight.Tries(pid, t => t) is null)
        {
            _fight.TryOut(pid, true);
            SetUpTryout(c);
            c.Log("Tryout begins");
            await Say("Press every skill on your bars once, also those on the mouse, and hold the ones that can be held. Your energy fills up by itself and you stay wounded, so that healing shows.");
            await Say("The friend beside you has little health and carries something bad: heal him, shield him, drive it out. !partner fall: he has to be raised.");
            await Say("!tryout tells what is left, !tryout off ends it. The server writes down what each skill has done by itself.");
            return;
        }
        if (!HasPartnerHere(c)) // he has gone elsewhere since
        {
            SetUpTryout(c);
            await Say("The posts and your friend are here again.");
        }
        var used = _fight.Tries(pid, t => t.Skills.Where(s => s.Value.Begun > 0).Select(s => s.Key).ToHashSet()) ?? [];
        var buttons = KeysOf(c);
        var left = buttons.Where(b => !b.Any(used.Contains)).ToArray();
        await Say($"{buttons.Length - left.Length} of {buttons.Length} skills tried{(left.Length == 0 ? ". That was all of them, !tryout off writes down the result" : ". Still to press:")}");
        foreach (var b in left.Take(MostNames)) Name(c, b[0]);
        if (left.Length > MostNames) await Say($"and {left.Length - MostNames} more");
        Report(c); // what there is so far, in case the game ends before
    }

    /// <summary>One post in front of him and two beside it, for what hits several, and a friend to heal. Those of the place before go.</summary>
    void SetUpTryout(Connection c)
    {
        if (c.TriesOn is { } before) _fight.TakeAway(before);
        c.TriesOn = c.Place.Scene;
        double turn = c.Place.Face * Math.PI / 180;
        foreach (double side in (double[])[0, -350, 350])
            if (Combat.Post(Levels.Last, c.Place with { X = c.Place.X + 350 * Math.Cos(turn) - side * Math.Sin(turn), Y = c.Place.Y + 350 * Math.Sin(turn) + side * Math.Cos(turn) }) is { } post)
            {
                var standing = _fight.Add(post, c.Place.Map, c.Place.Scene);
                foreach (var o in OnScene(standing.Scene)) Present(o, standing);
            }
        BringPartner(c);
    }

    /// <summary>A line with nothing but the name of a skill, in the language of the player.</summary>
    static void Name(Connection c, int skill)
    {
        if (c.Selected is { } me && Library.Open()?.Row("skill", skill)?["name"] is string name)
            c.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, 0L, World.PlayerLink(me), Wording(name), null));
    }

    void NothingHappened(long pid, int skill)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c?.Selected is not { } me || OwnMoves.Contains(skill)) return;
        c.Log($"Tryout: skill {skill} did nothing");
        c.Post(World.ScriptFrame, Pickle.Pack(World.ChatMessage, 0L, World.PlayerLink(me), "Server: this one did nothing that the server knows of:", null));
        Name(c, skill);
    }

    /// <summary>Every now and then, so that nobody has to end it before he leaves or takes another character.</summary>
    void WriteTryout(long pid)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is not null) WriteTryout(c);
    }

    void WriteTryout(Connection c)
    {
        try { if (c.Selected is not null && c.Items is not null) Report(c); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { c.Log($"The tryout could not be written: {e.Message}"); }
    }

    /// <summary>The player is about to fight in another way, which has a file of its own. What he has done so far belongs to the old one.</summary>
    void NextTryout(Connection c)
    {
        if (_fight.Tries(Pid(c.Selected!), t => t) is null) return;
        WriteTryout(c);
        _fight.TryOut(Pid(c.Selected!), true);
    }

    /// <summary>Writes the result. Null if nothing is being tried out.</summary>
    string? Report(Connection c)
    {
        var start = _fight.Tries(Pid(c.Selected!), t => (object)t.Start) as DateTime?;
        var lines = _fight.Tries(Pid(c.Selected!), t => t.Skills.OrderBy(s => s.Key).Select(s => (Id: s.Key, s.Value.Works, s.Value.Begun, Pressed: s.Value.Pressed > 0, Text: Told(s.Value))).ToArray());
        if (lines is null) return null;
        var library = Library.Open();
        string Named(int id) => $"{id} {(library?.Row("skill", id)?["name"] as string ?? "").Replace("L(\"", "").Replace("\")", "")}";
        var used = lines.Where(l => l.Begun > 0).Select(l => l.Id).ToHashSet();
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Class {c.Items!.Vocation}, way of fighting {WayNow(c)}, level {ShownLevel(c)}, {DateTime.Now:yyyy-MM-dd HH:mm}, export {Content.Version}");
        text.AppendLine().AppendLine("Did something:");
        foreach (var l in lines.Where(l => l.Works)) text.AppendLine($"  {Named(l.Id)}: {l.Text}");
        text.AppendLine().AppendLine("Did nothing:");
        foreach (var l in lines.Where(l => !l.Works && (l.Pressed || l.Begun > 0))) text.AppendLine($"  {Named(l.Id)}: {l.Text}{(l.Begun == 0 ? ", the server refused it" : "")}");
        text.AppendLine().AppendLine("Not pressed:");
        foreach (var b in KeysOf(c).Where(b => !b.Any(used.Contains))) text.AppendLine($"  {Named(b[0])}");
        string folder = Path.Combine(_dataDir, "tryout"), file = $"class{c.Items.Vocation}-way{WayNow(c)}-{start:MMdd-HHmm}.txt";
        Directory.CreateDirectory(folder);
        SafeFile.Write(Path.Combine(folder, file), Encoding.UTF8.GetBytes(text.ToString()));
        return $"data/tryout/{file}";
    }

    static string Told(Fight.Tryout.Tried t)
    {
        var parts = new List<string> { $"pressed {t.Pressed}, began {t.Begun}" };
        void Add(bool what, FormattableString text) { if (what) parts.Add(text.ToString(CultureInfo.InvariantCulture)); }
        Add(t.Hits > 0, $"{t.Hits} hits, {t.Damage:0} damage");
        Add(t.Heals > 0, $"{t.Heals} heals, {t.Healing:0} health");
        Add(t.Shield > 0, $"shield {t.Shield:0}");
        Add(t.Energy > 0, $"energy +{t.Energy:0.#}");
        Add(t.Points > 0, $"points +{t.Points:0.#}");
        Add(t.Buffs.Count > 0, $"buffs {string.Join(' ', t.Buffs.Order())}");
        Add(t.Things, $"something appears");
        Add(t.Moves, $"moves");
        Add(t.Holds, $"holds or knocks down");
        Add(t.Ends, $"ends a state");
        Add(t.Beast, $"commands the animal");
        return string.Join(", ", parts);
    }
}
