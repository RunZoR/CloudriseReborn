namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>The guided test in the game: !test, !yes, !no and !skip.</summary>
    static async Task Guided(Peer a, Peer b, string dir, Func<Peer, object?[], Task<(List<object?[]> Said, List<byte[]> Frames)>> send)
    {
        const string List = "// Bemerkung\nohne Titel\n# Eins | zwei\n!find qzx\n!test 2\nTu etwas.\r\n? Geht es?\n\n# Ohne Frage\nNichts\n# Zu zweit\n+\n? Geht das?\n# Drei\n? Und das?\n# Drei\n? doppelt\n";
        var read = Trials.Read(List);
        Expect(read.Length == 3 && read[0] is { Title: "Eins / zwei", Commands: ["!find qzx"], Words: ["Tu etwas."], Question: "Geht es?", Together: false } && read[1].Together && read[2] is { Question: "Und das?", Commands: [], Words: [] }, "Geführter Test: die Liste lesen");
        for (var up = new DirectoryInfo(AppContext.BaseDirectory); up is not null; up = up.Parent)
            if (Path.Combine(up.FullName, "docs", "GUIDED-TEST.txt") is var there && File.Exists(there))
            {
                var real = Trials.Read(File.ReadAllText(there));
                Expect(real.Length > 20 && real.All(t => t.Commands.All(Game.Knows) && t.Question.Length < 300 && t.Words.All(l => l.Length < 300)), "Geführter Test: die mitgelieferte Liste nennt nur Befehle, die es gibt");
                break;
            }

        File.WriteAllText(Path.Combine(dir, "tests.txt"), List);
        Trials.Open(dir);
        static string[] Lines(List<object?[]> said) => [.. said.Where(m => m is [(long)World.ChatMessage, 0L, ..]).Select(m => (m[3] as string ?? "").Replace("Server: ", ""))];
        async Task<string[]> Do(string line) => Lines((await send(a, [115, 0, line])).Said);
        // What is said a moment later
        async Task<string[]> Shown(string line)
        {
            var all = new List<string>(await Do(line));
            for (int i = 0; i < 60 && !all.Any(l => l.Contains("(!yes", StringComparison.Ordinal)); i++) { await Task.Delay(50); all.AddRange(Lines((await send(a, [])).Said)); }
            return [.. all];
        }
        Expect((await Do("!yes")).Any(l => l.StartsWith("No test is running", StringComparison.Ordinal)), "Geführter Test: ohne Test keine Antwort");
        var first = await Shown("!test");
        Expect(first.Contains("Test 1 of 3: Eins / zwei") && first.Contains("Tu etwas.") && first[^1].StartsWith("Geht es?", StringComparison.Ordinal) && first.Any(l => l.StartsWith("No item", StringComparison.Ordinal)), "Geführter Test: er bereitet vor, sagt, was zu tun ist, und fragt: " + string.Join(" / ", first));
        Expect((await Shown("!test")).Contains("Test 1 of 3: Eins / zwei"), "Geführter Test: noch einmal zeigen");
        Expect((await Do("!no  bleibt   hängen")).Any(l => l.Contains("number 2: Zu zweit", StringComparison.Ordinal)) && Trials.Results()["Eins / zwei"] is { Answer: "no", Note: "bleibt hängen" }, "Geführter Test: die Antwort steht in der Datei, danach kommt der nächste");
        Expect((await Shown("!test")).Contains("Test 2 of 3: Zu zweit") && (await Do("!skip")).Any(l => l.Contains("number 3: Drei", StringComparison.Ordinal)), "Geführter Test: überspringen");
        await Shown("!test");
        Expect((await Do("!ja")).Any(l => l.Contains("the last one", StringComparison.Ordinal)) && (await Do("!test")).Any(l => l.StartsWith("Nothing is open", StringComparison.Ordinal)), "Geführter Test: alle beantwortet");
        Expect(await Do("!test list") is [var one, var two, var three] && one == "1 Eins / zwei: no bleibt hängen" && two.StartsWith("2 Zu zweit (two players): skipped", StringComparison.Ordinal) && three.StartsWith("3 Drei: yes", StringComparison.Ordinal), "Geführter Test: die Liste mit den Antworten");
        File.SetLastWriteTime(Path.Combine(dir, "tests.txt"), DateTime.Now.AddMinutes(1));
        Expect((await Shown("!test")).Contains("Test 1 of 3: Eins / zwei") && (await Do("!no immer noch")).Any(l => l.Contains("number 1: Eins", StringComparison.Ordinal)), "Geführter Test: eine neue Liste fragt noch einmal nach allem, was nicht ging");
        File.SetLastWriteTime(Path.Combine(dir, "tests.txt"), DateTime.Now.AddMinutes(-1));
        Expect((await Shown("!test 1")).Contains("Test 1 of 3: Eins / zwei") && (await Do("!test 9")).Any(l => l.Contains("!test 1 to !test 3", StringComparison.Ordinal)) && (await Do("!yes")).Length > 0 && Trials.Results()["Eins / zwei"].Answer == "yes", "Geführter Test: einen wiederholen, die letzte Antwort zählt");
        Expect(Lines((await send(b, [115, 0, "!test"])).Said).All(l => !l.StartsWith("Test ", StringComparison.Ordinal)), "Geführter Test: nur für Verwalter");
        // A protection program lets nobody write to text files
        File.Move(Path.Combine(dir, "test-results.txt"), Path.Combine(dir, "earlier.txt"));
        Directory.CreateDirectory(Path.Combine(dir, "test-results.txt"));
        await Shown("!test 3");
        Expect((await Do("!no gesperrt")).Length > 0 && Trials.Results().GetValueOrDefault("Drei") is { Answer: "no", Note: "gesperrt" }, "Geführter Test: darf die Textdatei nicht geschrieben werden, steht die Antwort daneben");
        File.Delete(Path.Combine(dir, "tests.txt"));
        Expect((await Do("!test")).Any(l => l.StartsWith("There is no list", StringComparison.Ordinal)), "Geführter Test: ohne Liste");
    }
}
