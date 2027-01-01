namespace CloudriseReborn;

/// <summary>Matches ingredients in the bag to recipes available in the cooking window.</summary>
static class Cooking
{
    // The client uses this kitchen template and adds one fuel item to the ingredient list.
    public const int Kitchen = 1992, Fuel = 16837324;
    public const int MaxIngredients = 4;

    public sealed record Dish(int Id, int[] Ingredients, int Money, int Chant, int Level, Crafting.Need[] Products);
    /// <summary>A property a dish can give, with the range of the client's table at the level of the dish.</summary>
    public sealed record Bonus(string Prop, double Min, double Max);
    /// <summary>A dish that does something: the buff of the client, how long it lasts, and Count of the Bonuses at random.</summary>
    public sealed record Meal(int Buff, int Time, int Level, int Count, Bonus[] Bonuses);
    public sealed record File(Dictionary<int, int[]> Categories, Dish[] Dishes, Dictionary<int, Meal> Meals);

    static readonly File Data = Content.Load<File>("cooking.json");
    // The six pigments stand in the same table of the client, but the numbers of their rows are pigment colours of treasure
    // fragments, not kinds of food. The client makes them in a window of its own, which is not built, so the kitchen leaves them out.
    static readonly Dish[] InKitchen = [.. Data.Dishes.Where(d => !d.Products.Any(p => p.Id is >= 16779297 and <= 16779302))];
    static readonly Lazy<Dictionary<int, Combat.Buff>> Buffs = new(() => Data.Meals.Values.DistinctBy(m => m.Buff).ToDictionary(m => m.Buff, m => new Combat.Buff(m.Time, 1, 0, true, [])));

    public static IReadOnlyDictionary<int, Meal> Meals => Data.Meals;
    public static IEnumerable<Dish> Dishes => InKitchen;
    public static IReadOnlyDictionary<int, int[]> Categories => Data.Categories;
    public static Meal? MealOf(int item) => Data.Meals.GetValueOrDefault(item);
    public static Combat.Buff? BuffOf(int tid) => Buffs.Value.GetValueOrDefault(tid);
    public static int[] MealBuffs => [.. Buffs.Value.Keys];

    /// <summary>What one portion gives: so many of the properties of the dish, each somewhere in its range.</summary>
    public static Dictionary<string, double> Roll(Meal meal, Random random)
    {
        var pool = meal.Bonuses.ToList();
        var got = new Dictionary<string, double>();
        for (int i = 0; i < meal.Count && pool.Count > 0; i++)
        {
            int at = random.Next(pool.Count);
            var b = pool[at];
            pool.RemoveAt(at);
            got[b.Prop] = got.GetValueOrDefault(b.Prop) + b.Min + random.NextDouble() * (b.Max - b.Min);
        }
        return got;
    }

    /// <summary>Reads the ingredient list, which may contain the same item on multiple lines.</summary>
    public static bool Read(object? value, out Dictionary<int, int> ingredients)
    {
        ingredients = [];
        if (value is not LuaTable { Array: { Count: >= 2 and <= MaxIngredients + 1 } lines }) return false;
        foreach (var line in lines)
        {
            if (line is not LuaTable row || row["tid"] is not long id || id is <= 0 or > int.MaxValue
                || row["number"] is not long count || count is < 1 or > MaxIngredients) return false;
            int item = (int)id;
            if (item != Fuel && !Data.Categories.ContainsKey(item)) return false;
            ingredients[item] = ingredients.GetValueOrDefault(item) + (int)count;
        }
        return ingredients.GetValueOrDefault(Fuel) == 1 && ingredients.Values.Sum() <= MaxIngredients + 1;
    }

    public static Dish? Match(IReadOnlyDictionary<int, int> ingredients)
    {
        int[] items = [.. ingredients.Where(i => i.Key != Fuel).SelectMany(i => Enumerable.Repeat(i.Key, i.Value))];
        int[] used = new int[items.Length];
        return InKitchen.FirstOrDefault(d => d.Ingredients.Length == items.Length && Fits(d.Ingredients, items, used, 0));
    }

    // An ingredient may be in several categories. Try each unused item for every slot so the order the player chose is irrelevant.
    static bool Fits(int[] recipe, int[] items, int[] used, int slot)
    {
        if (slot == recipe.Length) return true;
        for (int i = 0; i < items.Length; i++)
        {
            if (used[i] != 0 || items[i] != recipe[slot] && !Data.Categories[items[i]].Contains(recipe[slot])) continue;
            used[i] = 1;
            bool fits = Fits(recipe, items, used, slot + 1);
            used[i] = 0;
            if (fits) return true;
        }
        return false;
    }

    public static string? CannotCook(Dish dish, IReadOnlyDictionary<int, int> ingredients, Bag bag)
    {
        if (bag.Level < dish.Level) return "Your level is too low for this recipe.";
        if (bag.Money < dish.Money) return "You do not have enough silver.";
        if (ingredients.Any(i => bag.Count(i.Key) < i.Value)) return "You are missing ingredients or fuel.";
        return bag.CanHold(dish.Products) ? null : "Your bag is full.";
    }

    public static void Finish(Dish dish, IReadOnlyDictionary<int, int> ingredients, Bag bag, bool more = false)
    {
        foreach (var (id, count) in ingredients) bag.Remove(id, count);
        bag.Pay(-dish.Money);
        foreach (var product in dish.Products) bag.Give(product.Id, more ? product.Count + 1 : product.Count, product.Bound);
    }
}
