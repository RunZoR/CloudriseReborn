namespace CloudriseReborn;

sealed partial class Game
{
    bool PortraitMessage(Connection c, int msg, object?[] args)
    {
        if (msg != Portraits.Select) return false;
        if (!c.InWorld || !Holds(c) || c.Selected is not { } actor || c.Items is not { } bag || c.Mall?.Wallet is not { } wallet) return true;
        if (args is not [long icon and > 0 and <= ushort.MaxValue, long frame and >= 0 and <= ushort.MaxValue]
            || !CanSelect((int)icon, false) || !CanSelect((int)frame, true))
        {
            c.Log("Portrait selection refused");
            return true;
        }

        bool CanSelect(int id, bool frame) => Portraits.All.TryGetValue(id, out var entry) && entry.Frame == frame
            && Portraits.Fits(actor, id) && Portraits.Has(actor, wallet, id);

        long packed = Portraits.Pack((int)icon, (int)frame), pid = Pid(actor);
        if (Equals(actor[Portraits.Property], packed)) return true;
        lock (_world)
        {
            Portraits.Set(actor, packed);
            bag.ChoosePortrait(packed);
            var update = World.Portrait(pid, packed);
            c.Post(World.SyncUpdate, update);
            foreach (var viewer in Viewers(pid))
                if (viewer != c) viewer.Post(World.SyncUpdate, update);
        }
        Store(c, ItemKey, bag.Save());
        _friends.PortraitChanged(c, packed);
        _teams.PortraitChanged(c);
        return true;
    }

    internal static bool MayGetPortrait(Connection c, int id) => c.Selected is { } actor && c.Mall?.Wallet is { } wallet
        && Portraits.Fits(actor, id) && !Portraits.Has(actor, wallet, id);

    bool UsePortraitItem(Connection c, Bag bag, int portrait, int place, int slot)
    {
        if (c.Mall?.Wallet is not { } wallet) return false;
        lock (wallet.Gate)
        lock (_lock)
        {
            if (!Holds(c) || !MayGetPortrait(c, portrait) || bag.UseItem(place, slot) is null) return false;
            wallet.AddPortrait(portrait);
            using (_store.Together())
            {
                Store(c, ItemKey, bag.Save());
                SaveWallet(c);
            }
        }

        foreach (var sibling in SignedIn())
        {
            if (!sibling.InWorld || sibling.Mall?.Wallet != wallet || sibling.Selected is not { } actor || !Portraits.Fits(actor, portrait)
                || Portraits.IsDefault(actor, portrait)) continue;
            sibling.Post(World.SyncUpdate, World.PortraitList(Pid(actor), Portraits.List(actor, wallet)));
            sibling.Post(World.ScriptFrame, Pickle.Pack(Portraits.Unlocked, portrait));
        }
        return true;
    }
}
