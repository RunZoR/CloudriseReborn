using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// The shop window of the game with its own currency, the shop coins. They are earned in the game or given by an administrator, never bought.
/// What is for sale stands in data/shop.json, which belongs to the owner of the server. What can be worn at all comes from the client's tables.
/// </summary>
sealed class Mall
{
    public const string FileName = "shop.json";
    public const long MostCoins = 1_000_000_000;

    /// <summary>A piece of clothing. Klass: 1 weapon, 2 hair, 3 to 5 clothes, 6 to 8 pendants, 9 cloak, 10 robe, 11 footprint. Bodies and Classes have one bit each.</summary>
    public sealed record Exterior(int Klass, int Quality, int Bodies, int Classes, string Name, string Icon, string? Male, string? Female, string? Small, int Suite, bool Sold)
    {
        /// <summary>Per body the name of the picture for the card of the shop window, empty where the client has none.</summary>
        public string[]? Cards { get; init; }
        public string? Card(int body) => Cards?.ElementAtOrDefault(body - 1) is { Length: > 0 } card ? card : null;
        public bool HasCards => new[] { 1, 2, 3 }.All(b => (Bodies >> b & 1) == 0 || Card(b) is not null);
        public bool Fits(int body, int vocation) => (Bodies >> body & 1) == 1 && (Classes >> vocation & 1) == 1;
        public string IconFor(int body) => (body switch { 1 => Male, 2 => Female, _ => Small }) ?? Icon;
        /// <summary>The tab of the window: outfits, hair, pendants, weapons, robes, footprints.</summary>
        [JsonIgnore] public int Tab => Klass switch { 1 => 8, 2 => 2, >= 3 and <= 5 => 1, >= 6 and <= 9 => 3, 10 => 9, _ => 10 };
    }

    static readonly Lazy<Dictionary<int, Exterior>> _all = new(() => Content.Load<Dictionary<int, Exterior>>("exteriors.json"));
    public static Dictionary<int, Exterior> All => _all.Value;

    /// <summary>The slots of the wardrobe, from modules/exterior.</summary>
    public static bool Goes(int slot, int klass) => slot switch { >= 24 and <= 29 => klass == slot - 23, 30 or 31 => klass == 7, >= 32 and <= 35 => klass == slot - 24, _ => false };

    /// <summary>One entry of the file, either clothing or a mount. The two are counted separately, so the number of the good moves mounts out of the way. All times are UTC.</summary>
    public sealed record Good
    {
        public int Exterior { get; init; }
        public int Mount { get; init; }
        [JsonIgnore] public int Id => Mount != 0 ? MountGoods + Mount : Exterior;
        public int Price { get; init; }
        public int SalePrice { get; init; }          // 0: none
        public string SaleFrom { get; init; } = "";
        public string SaleUntil { get; init; } = "";
        public string From { get; init; } = "";
        public string Until { get; init; } = "";
        public bool Home { get; init; }              // also on the first page
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool Active { get; init; } = true; // false must not be left out, it would read as true
        public string Note { get; init; } = "";      // only for the owner

        static bool Within(string from, string until, DateTime now) => (Time(from) is not { } a || a <= now) && (Time(until) is not { } b || now < b);
        public bool IsOver(DateTime now) => !Active || Time(Until) <= now;
        public bool IsOnSale(DateTime now) => Active && Within(From, Until, now);
        public int PriceAt(DateTime now) => SalePrice > 0 && Within(SaleFrom, SaleUntil, now) ? SalePrice : Price;
    }

    static readonly string[] Formats = ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd"];
    static DateTime? Time(string text) => DateTime.TryParseExact(text, Formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t) ? t : null;
    static string Long(DateTime t) => t.ToString(Formats[0], CultureInfo.InvariantCulture);

    readonly List<Good> _goods;
    readonly Dictionary<int, Good> _byId;
    Mall(List<Good> goods) { _goods = goods; _byId = goods.ToDictionary(g => g.Id); }
    public IReadOnlyList<Good> Goods => _goods;

    // ---- the file ----

    static readonly JsonSerializerOptions Rules = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Without the file an example is made from the clothes of the client. With a mistake in it the shop stays empty and the game goes on.</summary>
    public static Mall Load(string dataDir)
    {
        var file = Path.Combine(dataDir, FileName);
        try
        {
            if (!File.Exists(file)) SafeFile.Write(file, Encoding.UTF8.GetBytes(Example(DateTime.UtcNow)));
            return Parse(File.ReadAllText(file));
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Program.Log("ACHTUNG: Der Shop bleibt leer. " + e.Message);
            return new([]);
        }
    }

    public static Mall Parse(string text)
    {
        List<Good> goods;
        try { goods = JsonSerializer.Deserialize<List<Good>>(Regex.Replace(text, @"(?m)^\s*//.*$", ""), Rules) ?? throw new JsonException("leer"); }
        catch (JsonException e) { throw new InvalidDataException($"{FileName} ist nicht lesbar{(e.LineNumber is { } line ? $", Zeile {line + 1}" : "")}: {e.Message}"); }
        var seen = new HashSet<int>();
        foreach (var g in goods)
        {
            void Need(bool ok, string what) { if (!ok) throw new InvalidDataException($"{FileName}, {(g?.Mount > 0 ? $"mount {g.Mount}" : $"exterior {g?.Exterior}")}: {what}"); }
            Need(g is not null, "leerer Eintrag");
            Need(g!.Mount == 0 || g.Exterior == 0, "exterior und mount gehören nicht in denselben Eintrag");
            Need(g.Mount != 0 ? Mounts.All.TryGetValue(g.Mount, out var m) && m.Open : All.ContainsKey(g.Exterior), "gibt es im Client nicht");
            Need(seen.Add(g.Id), "steht zweimal da");
            Need(g.Price is >= 1 and <= 1_000_000, "price muss zwischen 1 und 1000000 liegen");
            Need(g.SalePrice >= 0 && g.SalePrice < g.Price, "salePrice muss kleiner sein als price");
            foreach (var t in new[] { g.SaleFrom, g.SaleUntil, g.From, g.Until }) Need(t == "" || t is not null && Time(t) is not null, "Zeiten bitte so: 2026-12-31 18:00");
        }
        return new(goods);
    }

    /// <summary>The newest pieces of each kind for each body and class, so that no tab is empty. The prices are ours.</summary>
    static string Example(DateTime now)
    {
        var picked = new Dictionary<int, Good>();
        void Take(IEnumerable<KeyValuePair<int, Exterior>> some, int count, int home = 0, int sale = 0) => Put(false, some.Select(e => (e.Key, e.Value.Quality, e.Value.Name)), count, home, sale);
        void Put(bool mounts, IEnumerable<(int Id, int Quality, string Name)> some, int count, int home, int sale)
        {
            int n = 0;
            foreach (var (id, quality, name) in some.OrderByDescending(e => e.Id).Take(count))
            {
                int price = quality switch { >= 6 => 1000, 5 => 600, _ => 300 };
                picked.TryAdd(mounts ? MountGoods + id : id, new()
                {
                    Exterior = mounts ? 0 : id, Mount = mounts ? id : 0, Price = price, Home = n < home, Note = Regex.Match(name, "\"(.*)\"") is { Success: true } m ? m.Groups[1].Value : "",
                    SalePrice = n < sale ? price * 3 / 4 : 0, SaleUntil = n < sale ? Long(now.Date.AddDays(30)) : "",
                });
                n++;
            }
        }
        var sold = All.Where(e => e.Value.Sold && e.Value.HasCards).ToArray();
        for (int body = 1; body <= 3; body++)
        {
            var mine = sold.Where(e => e.Value.Bodies == 1 << body).ToArray();
            var clothes = mine.Where(e => e.Value.Klass is >= 3 and <= 5).OrderByDescending(e => e.Key).Take(12).ToArray();
            var suites = clothes.Select(e => e.Value.Suite).Where(s => s != 0).ToHashSet();
            Take(clothes, 12, 3, 2);
            Take(mine.Where(e => e.Value.Klass == 2 && suites.Contains(e.Value.Suite)), 12, 2);
            Take(mine.Where(e => e.Value.Klass == 2), 6);
            Take(mine.Where(e => e.Value.Klass == 9), 3, 1);
            Take(mine.Where(e => e.Value.Klass == 10), 2);
        }
        foreach (var kind in sold.Where(e => e.Value.Klass == 1).GroupBy(e => e.Value.Classes)) Take(kind, 2, 1);
        foreach (int klass in new[] { 6, 7, 8, 11 }) Take(sold.Where(e => e.Value.Klass == klass), klass == 11 ? 3 : 8, 1);
        foreach (bool flies in new[] { true, false })
            Put(true, Mounts.All.Where(m => m.Value is { Listed: true, Open: true, Card: true } && m.Value.Flies == flies).Select(m => (m.Key, m.Value.Quality, m.Value.Name)), 8, 1, 1);
        return Write(picked.Values);
    }

    /// <summary>The whole file for these goods, with the header that explains it. Also what the management page saves.</summary>
    public static string Write(IEnumerable<Good> goods) => """
            // Waren im Shopfenster. Goods in the shop window. Am einfachsten im Browser: shop.cmd. Easiest in the browser: shop.cmd.
            // Der laufende Server liest die Datei nach jeder Änderung neu. The running server reads the file again after every change.
            // Diese Datei löschen, dann entsteht beim nächsten Start wieder das Beispiel. Delete this file to get the example back.
            //
            // exterior   Nummer der Kleidung im Client, jede nur einmal. Number of the clothing in the client, each only once.
            // mount      Statt exterior: Nummer eines Mounts im Client. Instead of exterior: number of a mount in the client.
            // price      Preis in Shop-Münzen, ab 1. Price in shop coins, from 1.
            // salePrice  Angebotspreis, dazu saleFrom und saleUntil. Reduced price, with saleFrom and saleUntil.
            // from, until  Nur in dieser Zeit im Verkauf. Only sold in this time.
            // home       true: auch auf der Startseite. Also on the first page.
            // active     false: nicht verkaufen. Do not sell.
            // note       Nur für dich, das Spiel zeigt seinen eigenen Namen. For you only.
            // Zeiten in UTC, so: "2026-12-31 18:00". Alles außer exterior oder mount und price darf fehlen. All but exterior or mount and price may be left out.
            // Eigene Kommentare gehen beim Speichern im Browser verloren. Own comments are lost when the page in the browser saves.
            [

            """ + string.Join(",\n", goods.OrderBy(TabOf).ThenByDescending(g => g.Id).Select(g => "  " + Regex.Replace(JsonSerializer.Serialize(g, Rules), ",\"(\\w+\":(\"\"|null)|active\":true)", ""))) + "\n]\n";

    /// <summary>The goods of a running server: the file is read again when it has changed. A file with a mistake changes nothing.</summary>
    public sealed class Live
    {
        readonly string _file;
        readonly Lock _gate = new();
        Mall _now;
        (DateTime, long) _stamp;

        public Live(string dataDir)
        {
            _file = Path.Combine(dataDir, FileName);
            _now = Load(dataDir);
            _stamp = Stamp();
        }

        (DateTime, long) Stamp() => new FileInfo(_file) is { Exists: true } f ? (f.LastWriteTimeUtc, f.Length) : default;

        public Mall Now
        {
            get
            {
                lock (_gate)
                {
                    var stamp = Stamp();
                    if (stamp == default || stamp == _stamp) return _now;
                    try
                    {
                        _now = Parse(File.ReadAllText(_file));
                        Program.Log($"Shop: {FileName} neu gelesen, {_now.Goods.Count} Waren");
                    }
                    catch (InvalidDataException e) { Program.Log("ACHTUNG: Die Waren bleiben wie zuvor. " + e.Message); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return _now; } // being written, next time
                    _stamp = stamp;
                    return _now;
                }
            }
        }
    }

    // ---- what the client gets and asks ----

    const int MountTab = 5, MountGoods = 1_000_000;
    public static int TabOf(Good g) => g.Mount != 0 ? MountTab : All[g.Exterior].Tab;

    /// <summary>The goods of message 778. The client reads some fields as text and stops at a good without a number or price.</summary>
    public LuaTable List(int body, DateTime now)
    {
        var all = new LuaTable();
        int sort = 0;
        foreach (var g in _goods)
        {
            sort++;
            if (g.IsOver(now)) continue;
            var (icon, name) = g.Mount != 0 ? (Mounts.All[g.Mount].Icon, Mounts.All[g.Mount].Name) : (All[g.Exterior].Card(body) ?? All[g.Exterior].IconFor(body), All[g.Exterior].Name);
            var t = new LuaTable().Set("id", g.Id).Set("icon", icon).Set("name", new LText(name)).Set("tips", "").Set("class", TabOf(g)).Set("class2", -1)
                .Set("customID", g.Mount != 0 ? g.Mount : g.Exterior).Set("item_class", 0).Set("BuyMoneyType", 1).Set("price", g.Price).Set("discount_price", -1).Set("price_desc", "").Set("disable_bind", 1)
                .Set("max_count", 1).Set("limit_count", 1).Set("can_present", 0).Set("can_pay", 0).Set("marks", "").Set("relate_ids", "").Set("discount_count", -1).Set("sort", sort);
            if (g.Home) t.Set("home_sort", sort);
            void Date(string field, string text) { if (Time(text) is { } at) t.Set(field, Long(at)); }
            Date("show_date_start", g.From);
            Date("show_date_end", g.Until);
            if (g.SalePrice > 0 && Time(g.SaleUntil) is var end && !(end <= now))
            {
                // The client takes the reduced price at once, whatever the first day is.
                if (g.PriceAt(now) == g.SalePrice) { t.Hash.RemoveAll(kv => Equals(kv.Key, "discount_price")); t.Set("discount_price", g.SalePrice); Date("discount_date_start", g.SaleFrom); Date("discount_date_end", g.SaleUntil); }
            }
            all.Set((long)g.Id, t);
        }
        return all;
    }

    // Codes the client has a text for, from modules/shoppingmall
    public const int Fine = 0, TooLittle = 2, Unknown = 4, NoGifts = 20, NotSold = 22, WrongPrice = 23, TooMany = 24, NoBound = 25, Empty = 101, Closed = 110, DoesNotFit = 306, Owned = 308, WrongSum = 1015;

    /// <summary>Checks an order as a whole. Nothing of what the client says about prices counts, it only has to agree with ours.</summary>
    public int Check(State s, Mounts.State mounts, long pay, long bound, object? list, object? coupon, object? gift, DateTime now, out List<(Good Good, int Price)> bought)
    {
        bought = [];
        if (gift is not null) return NoGifts;
        if (bound != 0) return NoBound;
        if (coupon is LuaTable or string { Length: > 0 }) return Unknown;
        if (list is not LuaTable { Array: { Count: > 0 } wishes }) return Empty;
        if (wishes.Count > 50) return TooMany;
        long sum = 0;
        foreach (var w in wishes)
        {
            if (w is not LuaTable o || o["id"] is not long id || id is < 1 or > int.MaxValue || !_byId.TryGetValue((int)id, out var good)) return Unknown;
            if (!good.IsOnSale(now)) return NotSold;
            if (o["num"] is not 1L || bought.Any(b => b.Good.Id == id)) return TooMany;
            if (good.Mount != 0 ? mounts.Has(good.Mount) : s.Has(good.Exterior)) return Owned;
            if (!(good.Mount != 0 ? mounts.Fits(good.Mount) : All[good.Exterior].Fits(s.Body, s.Vocation))) return DoesNotFit;
            int price = good.PriceAt(now);
            if (o["price"] is not (long or double) || Convert.ToDouble(o["price"], CultureInfo.InvariantCulture) != price) return WrongPrice;
            sum += price;
            bought.Add((good, price));
        }
        if (sum != pay) return WrongSum;
        return sum > s.Coins ? TooLittle : Fine;
    }

    /// <summary>What a character has: coins and clothes. Only its own connection changes it, under its gate.</summary>
    public sealed class State(int body, int vocation)
    {
        sealed record Piece(int Price, string At) { public int Slot; }
        readonly SortedDictionary<int, Piece> _owned = [];

        public int Body => body;
        public int Vocation => vocation;
        public long Coins { get; private set; }
        public bool Changed; // coins the client does not know of yet
        public bool Has(int id) => _owned.ContainsKey(id);

        public void Pay(long amount)
        {
            long now = Math.Clamp(Coins + amount, 0, MostCoins);
            if (now == Coins) return;
            Coins = now;
            Changed = true;
        }

        public void Buy(int id, int price)
        {
            if (price < 0 || price > Coins || !_owned.TryAdd(id, new(price, Database.Now))) throw new InvalidOperationException("Kauf ohne Prüfung");
            Pay(-price);
        }

        static bool CanWear(int id, int slot, int body, int vocation) => All.TryGetValue(id, out var x) && Goes(slot, x.Klass) && x.Fits(body, vocation);

        public bool Wear(int slot, int id)
        {
            if (!_owned.TryGetValue(id, out var piece) || !CanWear(id, slot, body, vocation)) return false;
            TakeOff(slot);
            piece.Slot = slot;
            return true;
        }

        public bool TakeOff(int slot)
        {
            var worn = _owned.Values.FirstOrDefault(p => p.Slot == slot && slot != 0);
            if (worn is null) return false;
            worn.Slot = 0;
            return true;
        }

        public IEnumerable<(int Slot, int Id)> Worn => _owned.Where(o => o.Value.Slot != 0).Select(o => (o.Value.Slot, o.Key));

        /// <summary>Owned for good, as the client keeps it.</summary>
        public static LuaTable Record() => new LuaTable().Set("formal_act", true).Set("act_uids", new LuaTable()).Set("rubbing_info", new LuaTable());

        /// <summary>The three values of message 102. What the client does not know would only confuse it.</summary>
        public object?[] Wardrobe()
        {
            LuaTable owned = new(), worn = new();
            foreach (int id in _owned.Keys.Where(All.ContainsKey)) owned.Set((long)id, Record());
            foreach (var (slot, id) in Worn) worn.Set((long)slot, id);
            return [owned, new LuaTable(), worn];
        }

        /// <summary>How often each good was bought, for messages 778 and 745. A mount from an item counts too.</summary>
        public LuaTable Counts(Mounts.State mounts)
        {
            var t = new LuaTable();
            foreach (int id in _owned.Keys.Concat(mounts.Ids.Select(m => MountGoods + m))) t.Set((long)id, 1);
            return t;
        }

        public LuaTable Save() => new LuaTable().Set("coins", Coins)
            .Set("owned", new LuaTable([.. _owned.Select(o => (object?)new LuaTable((long)o.Key, (long)o.Value.Price, o.Value.At, (long)o.Value.Slot))]));

        /// <summary>Null: the character has never been here since there is a shop, and gets the starting coins.</summary>
        public static State From(LuaTable? saved, int body, int vocation)
        {
            var s = new State(body, vocation) { Coins = Config.Now.Shop.StartCoins };
            if (saved is null) return s;
            s.Coins = saved["coins"] is long c ? Math.Clamp(c, 0, MostCoins) : 0;
            foreach (var o in (saved["owned"] as LuaTable)?.Array.OfType<LuaTable>() ?? [])
            {
                if (o.Array is not [long id, long price, string at, long slot]) continue;
                int part = (int)slot, tid = (int)id;
                s._owned[tid] = new((int)price, at) { Slot = CanWear(tid, part, body, vocation) && !s.Worn.Any(w => w.Slot == part) ? part : 0 };
            }
            return s;
        }
    }
}
