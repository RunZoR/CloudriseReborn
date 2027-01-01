namespace CloudriseReborn;

/// <summary>
/// !partner: a friend to practise healing, shields, driving out and raising on. For the clients it is another player, in the looks of whoever has called it. On the server only the fight knows it: it has no connection,
/// nothing of it is saved, and it goes when its owner leaves the map.
/// </summary>
sealed partial class Game
{
    sealed record Partner(long Id, long Owner, Place At, LuaTable Look, World.Outfit Outfit);
    const long FirstPartner = 940_000_000; // far from the numbers of characters, and from those of everything else on a map
    const double PartnerHealth = 0.35;
    const string PartnerName = "Practice partner";
    long _lastPartner = FirstPartner;
    readonly Dictionary<long, Partner> _partners = []; // by the owner. Belongs to _world

    // These are called with _world held.
    Partner? PartnerOf(long id) => id > FirstPartner && _partners.Count > 0 ? _partners.Values.FirstOrDefault(p => p.Id == id) : null;
    IEnumerable<long> PartnersOn(int? scene) => _partners.Values.Where(p => scene is null || p.At.Scene == scene).Select(p => p.Id);
    /// <summary>Whom the skills for a group reach: the partner belongs to whoever has called it.</summary>
    long[] MatesOf(long pid)
    {
        long owner = PartnerOf(pid)?.Owner ?? _fight.AllyOf(pid)?.Owner ?? pid;
        long[] team = _online.GetValueOrDefault(owner) is { Team: not 0 } c ? [.. _online.Where(o => o.Value.Team == c.Team).Select(o => o.Key)] : [owner];
        team = [.. team, .. _fight.AlliesOf(team)];
        return _partners.Count == 0 ? team : [.. team, .. team.Where(_partners.ContainsKey).Select(p => _partners[p].Id)];
    }

    async Task CallPartner(Connection c, string word, CancellationToken stop)
    {
        long me = Pid(c.Selected!);
        switch (word)
        {
            case "off":
                await Tell(c, SendPartnerOff(me) ? "Your partner has gone" : "Nobody practises with you", stop);
                return;
            case "fall":
                long? falls;
                lock (_world) falls = _partners.GetValueOrDefault(me)?.Id;
                if (falls is { } id) _fight.Fall(id);
                await Tell(c, falls is null ? "Nobody practises with you. !partner calls somebody" : "Your partner has fallen. Raise him, or call another one with !partner", stop);
                return;
        }
        BringPartner(c);
        await Tell(c, "A friend with little health stands beside you. Heal him, shield him and drive out what he carries. Some time later he needs it again. !partner fall: he has to be raised. !partner off: he goes", stop);
    }

    /// <summary>Whether the partner stands close enough to practise with. He goes when his owner changes the map.</summary>
    bool HasPartnerHere(Connection c) { lock (_world) return _partners.TryGetValue(Pid(c.Selected!), out var p) && p.At.Scene == c.Place.Scene && Math.Pow(p.At.X - c.Place.X, 2) + Math.Pow(p.At.Y - c.Place.Y, 2) < 3000.0 * 3000; }

    /// <summary>Somebody appears to the left of the player and looks at him.</summary>
    void BringPartner(Connection c)
    {
        long me = Pid(c.Selected!);
        SendPartnerOff(me);
        double turn = c.Place.Face * Math.PI / 180, x = c.Place.X + 150 * Math.Cos(turn) - 250 * Math.Sin(turn), y = c.Place.Y + 150 * Math.Sin(turn) + 250 * Math.Cos(turn);
        var at = c.Place with { X = x, Y = y, Z = Floor.Stand(c.Place.Map, x, y, c.Place.Z), Face = Math.Atan2(c.Place.Y - y, c.Place.X - x) * 180 / Math.PI };
        var look = (LuaTable)Pickle.Unpack(Pickle.Pack(c.Selected!))[0]!; // a copy, the name is another one
        look.Set("prop_base_name", PartnerName);
        Partner partner;
        List<Connection> near = [];
        lock (_world)
        {
            partner = _partners[me] = new(++_lastPartner, me, at, look, c.Outfit);
            foreach (var o in _online.Values)
                if (o.InWorld && o.Place.Scene == at.Scene && Math.Pow(o.Place.X - at.X, 2) + Math.Pow(o.Place.Y - at.Y, 2) < ShowAt * ShowAt)
                {
                    o.Show(partner.Id);
                    o.Post(World.SyncEnter, World.Enter(partner.Id, look, at, partner.Outfit));
                    o.Post(World.SyncEnterFinish, World.EnterFinish(partner.Id));
                    near.Add(o);
                }
        }
        // The fight can take _world itself, so never call it from inside that lock.
        _fight.Know(partner.Id, new(PartnerName, c.Items!.Vocation, WayNow(c) - 1, c.Items.Level, c.Selected!["prop_base_skeleton"] is null or 1L ? 0 : 1, new Dictionary<long, int>(), new LuaTable(),
            Combat.LevelsOf(c.Items.Vocation, GrowthOf(c))));
        _fight.Ail(partner.Id, PartnerHealth);
        foreach (var o in near) _fight.Show(Pid(o.Selected!), partner.Id);
        c.Log($"A partner to practise with: {partner.Id}");
    }

    bool SendPartnerOff(long owner)
    {
        Partner? partner;
        lock (_world)
        {
            if (!_partners.Remove(owner, out partner)) return false;
            foreach (var o in _online.Values) if (o.Hide(partner.Id)) o.Post(World.SyncLeave, World.Leave([partner.Id]));
        }
        _fight.Dismiss(partner.Id);
        return true;
    }

    /// <summary>A partner takes the hand of whoever raises him at once, there is nobody to ask. False if it is a player.</summary>
    bool PartnerRises(long pid)
    {
        lock (_world) if (PartnerOf(pid) is null) return false;
        _ = Task.Run(async () => { await Task.Delay(OfferAfter); _fight.Rise(pid, RescuedHealth); });
        return true;
    }
}
