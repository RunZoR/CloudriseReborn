using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CloudriseReborn;

/// <summary>Finds the installed game. No path is fixed in the code.</summary>
static partial class ClientFolder
{
    const string SteamAppId = "1418100", Remembered = "client-path.txt";

    public static bool IsClient(string? dir) => !string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, "bin64", "gujianol.exe")) && File.Exists(Path.Combine(dir, "data", "_index"));

    /// <summary>Order: argument, CLOUDRISE_CLIENT, the folder used last time, Steam. An explicit choice is never replaced by a guess.</summary>
    public static string? Find(string? argument, string dataDir)
    {
        var file = Path.Combine(dataDir, Remembered);
        string? dir = argument ?? Environment.GetEnvironmentVariable("CLOUDRISE_CLIENT");
        if (dir is null)
        {
            dir = File.Exists(file) ? File.ReadAllText(file).Trim() : null;
            if (!IsClient(dir)) dir = SteamLibraries().Select(InLibrary).FirstOrDefault(IsClient);
        }
        if (!IsClient(dir)) return null;
        dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir!));
        Directory.CreateDirectory(dataDir);
        if (!File.Exists(file) || File.ReadAllText(file) != dir) File.WriteAllText(file, dir);
        return dir;
    }

    static string? InLibrary(string library)
    {
        var manifest = Path.Combine(library, "steamapps", $"appmanifest_{SteamAppId}.acf");
        if (!File.Exists(manifest)) return null;
        var m = InstallDir().Match(File.ReadAllText(manifest));
        return m.Success ? Path.Combine(library, "steamapps", "common", m.Groups[1].Value) : null;
    }

    static IEnumerable<string> SteamLibraries()
    {
        if (!OperatingSystem.IsWindows()) yield break;
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is not string steam) yield break;
        yield return steam;
        var list = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(list)) yield break;
        foreach (Match m in LibraryPath().Matches(File.ReadAllText(list))) yield return m.Groups[1].Value.Replace(@"\\", @"\");
    }

    [GeneratedRegex("\"installdir\"\\s+\"([^\"]+)\"")] private static partial Regex InstallDir();
    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")] private static partial Regex LibraryPath();
}
