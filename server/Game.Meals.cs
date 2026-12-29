namespace CloudriseReborn;

/// <summary>
/// Eating a dish: its buff, and until that ends the properties of the dish count for the character. Which buff, how long and which
/// properties in which range come from the client's tables. They are rolled at every meal, one meal counts at a time.
/// </summary>
sealed partial class Game
{
    /// <summary>A dish of the bag. False if the item is none.</summary>
    async Task<bool> Eat(Connection c, int place, int slot, CancellationToken stop)
    {
        if (c.Items is not { } bag || c.Selected is null || bag.At(place, slot)?.Tid is not { } tid || Cooking.MealOf(tid) is not { } meal) return false;
        if (!c.InWorld || bag.Level < meal.Level || !bag.Consume(place, slot, 1))
        {
            c.Log($"Dish {tid} cannot be eaten now");
            bag.Refuse(place, slot);
            await ItemNews(c, stop);
            return true;
        }
        _fight.Meal(Pid(c.Selected), meal.Buff);
        bag.Meal = Cooking.Roll(meal, Random.Shared);
        await ItemNews(c, stop);
        ShowOutfit(c, bag);
        c.Log($"Ate {tid}: {string.Join(", ", bag.Meal.Select(b => $"{b.Key} {b.Value:0.#}"))}");
        return true;
    }

    /// <summary>The buff of a meal has ended: its properties no longer count.</summary>
    async Task MealOver(long pid)
    {
        Connection? c;
        lock (_world) c = _online.GetValueOrDefault(pid);
        if (c is null) return;
        await c.Gate.WaitAsync();
        try
        {
            if (c.Items is not { } bag || c.Selected is null || Pid(c.Selected) != pid || bag.Meal.Count == 0 || _fight.Eaten(pid)) return;
            bag.Meal = new Dictionary<string, double>();
            ShowOutfit(c, bag);
        }
        catch (Exception e) { c.Log($"The end of a meal failed: {e.Message}"); }
        finally { c.Gate.Release(); }
    }
}
