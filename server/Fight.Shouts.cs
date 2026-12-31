namespace CloudriseReborn;

/// <summary>What the programs of the shouts need, see <see cref="Shouts"/>.</summary>
sealed partial class Fight
{
    /// <summary>A program says something for a player: who, in which channel (0 nearby, 2 group, 6 guild) and what.</summary>
    public event Action<long, int, string>? Shouted;

    /// <summary>What a player wants to have said has changed, or he has just entered: his programs come and go, and read what they ask for.</summary>
    public void Speak(long pid, Dictionary<string, object?> notes, HashSet<int> speaking)
    {
        lock (_lock)
        {
            if (_stage is not { } stage || stage.Of(pid) is not { IsPlayer: true } who) return;
            foreach (var (name, value) in notes) who.Remember(name, value);
            foreach (int buff in Shouts.Speakers) // they stay when somebody falls: one of them only speaks then
                if (Combat.BuffOf(buff) is null && stage.Library.Buff(buff) is { } kind) Combat.Learn(buff, kind with { Outlives = true });
            foreach (int buff in Shouts.Speakers)
                if (!speaking.Contains(buff)) Buffs.Remove(pid, buff);
                else if (!Buffs.Has(pid, buff)) stage.Give(pid, buff, pid, 0);
        }
        Settle();
    }

    sealed partial class Stage
    {
        /// <summary>The skills the window of the shouts lists for a class. A program asks it for one of their numbers.</summary>
        sealed class SkillList(int vocation) : Lua.IThing
        {
            public object? this[object key] { get => key is long number && Shouts.SkillOf(vocation, (int)Math.Clamp(number, 0, 1000)) is > 0 and var skill ? (long)skill : null; set { } }
            public Lua.Native Method(string name) => _ => Lua.None;
            public object?[] Call(object?[] a) => Lua.None;
        }
    }
}
