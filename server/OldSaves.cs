namespace CloudriseReborn;

/// <summary>
/// Brings the characters from the time before the database into it, one file actors_&lt;hash&gt;.bin for each account. Every file is read once
/// and then left alone, so it stays as a copy of that day.
/// </summary>
static class OldSaves
{
    public static void Import(string dir, Database db)
    {
        // A file that is missing or damaged is replaced by the copy next to it, see SafeFile.
        var files = Directory.GetFiles(dir, "actors_*.bin").Union(Directory.GetFiles(dir, "actors_*.bin.bak").Select(f => f[..^4]))
            .Where(f => !db.IsImported(Path.GetFileName(f))).OrderBy(File.GetCreationTimeUtc).ToArray();
        if (files.Length == 0) return;
        // The file only says whose it is by a hash. Whoever is not known here gets the characters when logging in.
        string[] known = [];
        try { known = [.. new Accounts(dir).List().Select(a => a.Name)]; } catch (InvalidDataException e) { Program.Log("ACHTUNG: " + e.Message); }
        var owners = known.Append("local").DistinctBy(Database.Unnamed).ToDictionary(Database.Unnamed);
        var all = new List<(string File, string Owner, List<LuaTable> Actors)>();
        foreach (var f in files)
        {
            var owner = "#" + Path.GetFileNameWithoutExtension(f)["actors_".Length..];
            try { all.Add((f, owner, SafeFile.Read(f, raw => ((LuaTable)Pickle.Unpack(raw)[0]!).Array.Cast<LuaTable>().ToList()) ?? [])); }
            catch (InvalidDataException e)
            {
                db.Unreadable(owner);
                Program.Log("ACHTUNG: " + e.Message + ". Dieses Konto kann nicht spielen, die Datei bleibt unverändert.");
            }
        }
        // The id of a character is also its id in the world. Older versions counted per account, so two accounts could share one.
        var seen = db.Ids();
        long last = seen.Concat(all.SelectMany(x => x.Actors).Select(a => a["pid"] is long p ? p : 0)).Append(1000).Max();
        foreach (var (file, owner, actors) in all)
        {
            foreach (var a in actors)
            {
                if (a["pid"] is not long pid || !seen.Add(pid))
                {
                    a.Hash.RemoveAll(kv => Equals(kv.Key, "pid"));
                    a.Set("pid", ++last);
                    seen.Add(last);
                }
                Game.Complete(a);
            }
            db.Import(Path.GetFileName(file), owners.GetValueOrDefault(owner, owner), actors);
            Program.Log($"{Path.GetFileName(file)}: {actors.Count} Charaktere in die Datenbank übernommen, die Datei bleibt als Sicherung liegen");
        }
    }
}
