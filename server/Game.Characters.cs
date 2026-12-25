namespace CloudriseReborn;

/// <summary>Login, the characters of an account and the files they are kept in.</summary>
sealed partial class Game
{
    async Task<bool> CharacterMessage(Connection c, int msg, object?[] a, CancellationToken stop)
    {
        switch (msg)
        {
            case 402: // client reports "connected": server lists
                // The client shows the name from the second list, the group. The first one is only used if that is missing.
                await c.Send(stop, 495, new LuaTable().Set(ServerId, Config.Now.ServerName), new LuaTable().Set(ServerId, Config.Now.RealmName),
                    new LuaTable().Set(ServerId, new LuaTable().Set("rid", ServerId).Set("sid", ServerId).Set("gid", ServerId)),
                    new LuaTable(), ServerId, ServerId);
                break;
            case 292: // character list
                await SendActors(c, stop);
                break;
            case 304: // create character
                await Create(c, a.FirstOrDefault() as LuaTable, stop);
                break;
            case 166: // delete character
            {
                bool deleted = false;
                lock (_lock)
                {
                    var list = Load(c.Account);
                    if (a.FirstOrDefault() is long gone && !_holders.ContainsKey(gone) && list.Find(x => Pid(x) == gone) is { } actor)
                    {
                        list.Remove(actor);
                        Save(c.Account, list);
                        if (actor["prop_base_name"] is string name) CountName(name, -1);
                        deleted = true;
                    }
                    else c.Log("Charakter wird nicht gelöscht: unbekannt oder gerade im Spiel");
                }
                if (deleted) _teams.Forget((long)a[0]!);
                await SendActors(c, stop);
                break;
            }
            case 10:
            {
                var actor = Load(c.Account).Find(x => Equals(x["pid"], a.FirstOrDefault()));
                if (actor is null) { c.Log("Gewählter Charakter ist nicht gespeichert"); break; }
                if (c.Selected is not null) LeaveWorld(c); // it did not say that it leaves the character before
                while (true)
                {
                    Connection? same;
                    lock (_lock) if ((same = _holders.GetValueOrDefault(Pid(actor))) is null) { _holders[Pid(actor)] = c; break; }
                    OnDisconnect(same); // saves and lets go
                    same.Kick("der Charakter wurde ein zweites Mal angemeldet");
                }
                lock (_lock)
                {
                    // The other connection can no longer save. What it saved last is what counts.
                    actor = Load(c.Account).Find(x => Equals(x["pid"], a[0]));
                    if (actor is null) { _holders.Remove((long)a[0]!); break; }
                    c.Selected = actor;
                }
                await GoTo(c, Place.From(actor[PlaceKey] as LuaTable), stop);
                break;
            }
            default:
                return false;
        }
        return true;
    }

    /// <summary>Who logs in with this ticket. Null if nobody may.</summary>
    public (string Account, bool Admin)? Admit(string ticket, string account, System.Net.IPAddress from)
    {
        if (accounts is null) return System.Net.IPAddress.IsLoopback(from) ? (account.Length == 0 ? "local" : account, true) : null; // never for another computer, whatever the settings say
        return accounts.Redeem(ticket, account, from) is { } e ? (e.Name, e.Admin) : null;
    }

    public Task OnLogin(Connection c, CancellationToken stop)
    {
        lock (_world) _signedIn.Add(c);
        // 414 = PROTOG2C_SET_NET_CONNECTED
        return c.Send(stop, 414, (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow).TotalSeconds,
            new LuaTable().Set("times_remain", 0).Set("coins_remain", 0).Set("bind_coins_remain", 0).Set("cards_endtime", 0), Uid);
    }

    Task SendActors(Connection c, CancellationToken stop)
    {
        var list = Load(c.Account);
        foreach (var x in list) x.Hash.RemoveAll(kv => ServerKeys.Contains(kv.Key));
        return c.Send(stop, 228, list.LastOrDefault()?["pid"], new LuaTable(list.ToArray<object?>()), new LuaTable().Set("billing_gap", new LuaTable()));
    }

    async Task Create(Connection c, LuaTable? wish, CancellationToken stop)
    {
        if (wish?["prop_base_name"] is not string { Length: > 0 and <= 40 } name || name.Any(ch => char.IsControl(ch) || ch is '<' or '>') || string.IsNullOrWhiteSpace(name) || wish["prop_base_vocation"] is not long way || !Combat.IsClass(way))
        {
            c.Log("Erstellung ohne gültigen Namen oder Klasse abgelehnt");
            return;
        }
        var actor = new LuaTable();
        actor.Set("prop_base_name", name.Trim());
        foreach (var (k, v) in wish.Hash) if (k is not ("pid" or "slot" or "prop_base_name") && !ServerKeys.Contains(k)) actor.Set(k, v);
        try { Pickle.PackUpTo(MostActorData, actor); }
        catch (InvalidDataException) { c.Log("Erstellung mit zu vielen Daten abgelehnt"); return; }
        lock (_lock)
        {
            if (!_names.ContainsKey(NameKey(name)))
            {
                var list = Load(c.Account);
                if (list.Count >= MostActors) { c.Log("Erstellung abgelehnt: zu viele Charaktere"); return; }
                actor.Set("pid", NextPid()).Set("slot", (long)list.Count + 1);
                list.Add(actor);
                Save(c.Account, list);
                CountName(name, 1);
            }
        }
        if (actor["pid"] is null) await c.Send(stop, 270, 5391046069930669593L); // ActorCreate/CreatePanel: name already taken
        else await c.Send(stop, 628, actor);
    }

    // Older saves can have several owners. Keep the name reserved until the last one is deleted.
    readonly Dictionary<string, int> _names = new(StringComparer.OrdinalIgnoreCase);
    static string NameKey(string name) => name.Trim().Normalize();
    void CountName(string name, int change)
    {
        var key = NameKey(name);
        int count = _names.GetValueOrDefault(key) + change;
        if (count > 0) _names[key] = count; else _names.Remove(key);
    }

    IEnumerable<string> Files() => Directory.Exists(dataDir)
        ? Directory.GetFiles(dataDir, "actors_*.bin").Union(Directory.GetFiles(dataDir, "actors_*.bin.bak").Select(f => f[..^4]))
        : [];
    const int MostActors = 20, MostActorData = 0x10000;
    static List<LuaTable> Read(string file) => SafeFile.Read(file, raw => ((LuaTable)Pickle.Unpack(raw)[0]!).Array.Cast<LuaTable>().ToList()) ?? [];
    static long Pid(LuaTable actor) => actor["pid"] is long p ? p : 0;
    long _lastPid = 1000; // under _lock, see UniqueIds
    long NextPid() => ++_lastPid;

    /// <summary>The id of a character is also its id in the world. Older versions counted per account, so two accounts could share one.</summary>
    void UniqueIds()
    {
        var seen = new HashSet<long>();
        var all = new List<(string File, List<LuaTable> Actors)>();
        foreach (var f in Files().OrderBy(File.GetCreationTimeUtc))
            try { all.Add((f, Read(f))); }
            catch (InvalidDataException e) { Program.Log("ACHTUNG: " + e.Message + ". Dieses Konto kann nicht spielen, die Datei bleibt unverändert."); }
        _lastPid = all.SelectMany(x => x.Actors).Select(Pid).DefaultIfEmpty().Max() is var most && most > 1000 ? most : 1000;
        foreach (var (f, list) in all)
        {
            bool changed = false;
            foreach (var x in list)
            {
                if (seen.Add(Pid(x))) continue;
                x.Hash.RemoveAll(kv => Equals(kv.Key, "pid"));
                long pid = NextPid();
                x.Set("pid", pid);
                seen.Add(pid);
                changed = true;
            }
            if (!changed) continue;
            File.Copy(f, f + ".vor-kennungen.bak", true);
            SafeFile.Write(f, Pickle.Pack(new LuaTable(list.ToArray<object?>())));
        }
        foreach (var actor in all.SelectMany(x => x.Actors))
            if (actor["prop_base_name"] is string name) CountName(name, 1);
    }

    public bool HasCharacters(string account) => File.Exists(FileFor(account)) || File.Exists(FileFor(account) + ".bak");

    string FileFor(string account) =>
        Path.Combine(dataDir, "actors_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(account)))[..16] + ".bin");

    List<LuaTable> Load(string account)
    {
        lock (_lock)
        {
            var f = FileFor(account);
            return Read(f);
        }
    }

    void Save(string account, List<LuaTable> actors)
    {
        lock (_lock)
        {
            SafeFile.Write(FileFor(account), Pickle.Pack(new LuaTable(actors.ToArray<object?>())));
        }
    }
}
