namespace CloudriseReborn;

/// <summary>
/// What needs the yes of somebody else: a Fox Mage who wants to sit on the head of a friend, a wolf who offers his back, a Summoner whose rabbit somebody would like to have the looks of.
/// The client still carries these programs of the original server (combat/yf_ride, zf_ride, yf_pet_smsumpet). They ask with AddMessageBox, the client shows the question and calls
/// OnResponse with the answer (message 467).
/// </summary>
sealed partial class Fight
{
    /// <summary>The files whose questions a client may answer, by the kind of the question (addons/MsgBox).</summary>
    static readonly Dictionary<string, string> Questions = new() { ["yf_ride"] = "combat/yf_ride", ["zf_ride"] = "combat/zf_ride", ["yf_pet_smsumpet"] = "combat/yf_pet_smsumpet" };
    const double InviteReach = 800; // so far apart both may be, by the programs themselves
    const int Wolf = 1025065;

    /// <summary>A program puts a question to a player: whom, what kind, for how many milliseconds, and what the client writes into it.</summary>
    public Action<long, string, int, LuaTable>? Asks;
    readonly Dictionary<(long Asked, string Kind), (long By, long Until)> _asked = [];

    void Ask(long whom, string kind, int ms, Lua.Table? about, LuaTable told)
    {
        if (!Questions.ContainsKey(kind) || where(whom) is null || Lua.Number(about?[1L]) is not long by) return;
        ms = Math.Clamp(ms, 1000, 60_000);
        _asked[(whom, kind)] = (by, Environment.TickCount64 + ms);
        Asks?.Invoke(whom, kind, ms, told);
    }

    /// <summary>The answer of a player. False if nobody has asked him.</summary>
    public bool Answer(long pid, string kind, long by, bool yes)
    {
        bool ran;
        lock (_lock)
        {
            if (!_asked.TryGetValue((pid, kind), out var asked) || asked.By != by || _stage is not { } stage) return false;
            _asked.Remove((pid, kind));
            if (Environment.TickCount64 > asked.Until) return false;
            ran = stage.Run(Questions[kind], "OnResponse", pid, by, yes);
        }
        Settle();
        return ran;
    }

    /// <summary>A wolf offers his back to somebody beside him, from the menu of the other player. Null if it works, else why not.</summary>
    public string? OfferRide(long pid, long whom)
    {
        lock (_lock)
        {
            if (_stage is not { } stage) return "Riding together needs the programs of the client";
            if (!Buffs.Has(pid, Wolf)) return "Only a wolf can carry somebody";
            if (pid == whom || where(pid) is not { } at || where(whom) is not { } there || at.Scene != there.Scene || Math.Abs(at.X - there.X) > InviteReach || Math.Abs(at.Y - there.Y) > InviteReach) return "This player is too far away";
            stage.Run(Questions["zf_ride"], "OnInviteRide", pid, whom);
        }
        Settle();
        return null;
    }

    sealed partial class Stage
    {
        /// <summary>Lets a function of a file run for a player, who is its first value.</summary>
        public bool Run(string file, string function, long pid, params object?[] with)
        {
            if (Closed || World(file)?[function] is not Lua.Function does || Of(pid) is not { } who) return false;
            Safely(file, () => Call(does, file, [who, .. with]));
            return true;
        }

        /// <summary>AddMessageBox: whom, a message of the original server, what it is about, the kind of the question, for how long.</summary>
        void Question(object?[] a) => F.Ask(V(a, 0) is Figure f ? f.Uid : N(a, 0), T(a, 3), (int)N(a, 4, 10_000), V(a, 2) as Lua.Table, Wired(V(a, 2)) as LuaTable ?? new LuaTable());
    }
}
