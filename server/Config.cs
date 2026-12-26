using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CloudriseReborn;

/// <summary>
/// What the owner of a server may want to change, from data/server.json. Without the file everything stays as it is here.
/// server.example.json in the project folder explains the entries. start.ps1 reads the same file, so both follow the same simple rules:
/// JSON, and lines that begin with // are comments.
/// </summary>
sealed record Config
{
    public const string FileName = "server.json";

    public string ServerName { get; init; } = "CloudriseReborn";
    public string RealmName { get; init; } = "CloudriseReborn";
    public int Port { get; init; } = 8001;
    public int LoginPort { get; init; } // 0: Port + 100
    public bool Lan { get; init; }
    [JsonIgnore] public bool Internet { get; init; } // only from the command line, never from the file
    public string Address { get; init; } = "";
    public bool Passwords { get; init; }
    public bool Registration { get; init; } = true;
    public int MaxPlayers { get; init; } = 1000;
    public Rate Rates { get; init; } = new();
    public Mall Shop { get; init; } = new();

    public sealed record Rate
    {
        public double Experience { get; init; } = 1;
        public double Money { get; init; } = 1;
        public double Drops { get; init; } = 1;
    }

    /// <summary>The shop window. The goods stand in their own file, see <see cref="CloudriseReborn.Mall"/>. The coins belong to the account and are only for the game.</summary>
    public sealed record Mall
    {
        public bool Enabled { get; init; } = true;
        public int StartCoins { get; init; } = 2000;
        public int QuestCoins { get; init; } = 5;
        public int EnemyCoins { get; init; }
    }

    /// <summary>What the running server uses.</summary>
    public static Config Now { get; set; } = new();

    [JsonIgnore] public int LoginAt => LoginPort == 0 ? Port + 100 : LoginPort;
    [JsonIgnore] public IPAddress ListenOn => !Lan && !Internet ? IPAddress.Loopback : Address == "" ? IPAddress.Any : IPAddress.Parse(Address);

    // A settings file must never open the server to other computers on its own.
    // Keep the password requirement of a configured LAN even on a local start.
    public Config ForStart(bool lan, bool accounts, bool internet = false) => lan && internet
        ? throw new InvalidDataException("--lan und --internet gehen nicht zugleich")
        : (this with
        {
            Lan = lan,
            Internet = internet,
            Address = lan || internet ? Address : "",
            Passwords = Passwords || Lan || lan || internet || accounts
        }).Checked();

    public long Money(long amount) => (long)Math.Round(amount * Rates.Money);

    static readonly JsonSerializerOptions Rules = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    /// <summary>Throws <see cref="InvalidDataException"/> with a text for the owner if something is wrong. A typing error must not go unnoticed.</summary>
    public static Config Parse(string text)
    {
        Config c;
        try { c = JsonSerializer.Deserialize<Config>(Regex.Replace(text, @"(?m)^\s*//.*$", ""), Rules) ?? throw new JsonException("leer"); }
        catch (JsonException e) { throw new InvalidDataException($"{FileName} ist nicht lesbar{(e.LineNumber is { } line ? $", Zeile {line + 1}" : "")}{(e.Path is { Length: > 2 } path ? $", Eintrag {path[2..]}" : "")}: {e.Message}"); }
        return c.Checked();
    }

    public Config Checked()
    {
        static void Need(bool ok, string what) { if (!ok) throw new InvalidDataException($"{FileName}: {what}"); }
        foreach (var (key, name) in new[] { ("serverName", ServerName), ("realmName", RealmName) })
            Need(name is { Length: >= 1 and <= 32 } && !string.IsNullOrWhiteSpace(name) && !name.Any(ch => char.IsControl(ch) || ":[]{}\"\\".Contains(ch)), $"{key} braucht 1 bis 32 Zeichen, ohne : [ ] {{ }} \" und \\");
        Need(Port is >= 1024 and <= 65535, "port muss zwischen 1024 und 65535 liegen");
        Need(LoginAt is >= 1024 and <= 65535 && LoginAt != Port, "loginPort muss zwischen 1024 und 65535 liegen und anders sein als port");
        Need(Address == "" || (Lan || Internet) && IPAddress.TryParse(Address, out var a) && a.ToString() == Address && Program.IsPrivate(a), "address muss eine Adresse aus dem Heimnetz sein und braucht lan: true");
        Need(MaxPlayers is >= 1 and <= 5000, "maxPlayers muss zwischen 1 und 5000 liegen");
        Need(Rates is not null && new[] { Rates.Experience, Rates.Money, Rates.Drops }.All(r => r is >= 0 and <= 100), "rates müssen zwischen 0 und 100 liegen");
        Need(Shop is not null && new[] { Shop.StartCoins, Shop.QuestCoins, Shop.EnemyCoins }.All(n => n is >= 0 and <= 1_000_000), "die Münzen unter shop müssen zwischen 0 und 1000000 liegen");
        return this;
    }

    public static Config Load(string dataDir)
    {
        var file = Path.Combine(dataDir, FileName);
        return File.Exists(file) ? Parse(File.ReadAllText(file)) : new();
    }
}
