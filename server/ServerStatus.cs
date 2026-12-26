using System.Text.Json;

namespace CloudriseReborn;

/// <summary>Local view of the running server for the starter. No extra TCP port or persistent state.</summary>
sealed record ServerStatus(int ProcessId, string Mode, string Address, int Port, int LoginPort, string ServerName, bool Registration)
{
    const string FileName = "server-status.json";
    public static ServerStatus Of(Config config) => new(Environment.ProcessId,
        config.Internet ? "internet" : config.Lan ? "lan" : config.Passwords ? "accounts" : "local",
        (config.Lan || config.Internet) && config.Address != "" ? config.Address : "127.0.0.1",
        config.Port, config.LoginAt, config.ServerName, config.Registration);

    public string Json() => JsonSerializer.Serialize(this);

    public static FileStream Claim(string dir) => SafeFile.Session(Path.Combine(dir, FileName));

    public void Publish(FileStream session)
    {
        JsonSerializer.Serialize(session, this);
        session.Flush();
    }

    public static ServerStatus? Read(string dir)
    {
        try
        {
            using var file = new FileStream(Path.Combine(dir, FileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length == 0) return null; // still starting
            var status = JsonSerializer.Deserialize<ServerStatus>(file) ?? throw new InvalidDataException("The server status is missing");
            try { using var process = System.Diagnostics.Process.GetProcessById(status.ProcessId); return process.HasExited ? null : status; }
            catch (ArgumentException) { return null; }
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }
}
