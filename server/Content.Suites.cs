namespace CloudriseReborn;

using Table = Dictionary<object, object?>;

/// <summary>The sets of equipment pieces, see <see cref="Suites"/>.</summary>
static partial class Content
{
    static void WriteSuites(Source from)
    {
        var file = SuiteContent(from.Tables);
        Write(Suites.FileName, file, true);
        Program.Log($"{file.Sets.Count} sets of equipment with {file.Pieces.Count} pieces, {file.Passives.Count} passives belong to them");
    }

    /// <summary>Only sets some piece belongs to. A few others have a bonus, but no table says what counts for them.</summary>
    public static Suites.File SuiteContent(Dictionary<string, Table> t)
    {
        // Not Items.IsEquip: the skills need this before the items are written, and that class reads their file
        var pieces = new SortedDictionary<int, int>();
        foreach (var i in t["items"].Values.OfType<Table>())
            if (Int(i, "tid") is var tid && tid >> 24 is 5 or 6 or 7 && Sub(i, "suite_ids")?.Values.OfType<long>().FirstOrDefault() is > 0 and var id) pieces[tid] = (int)(id >> 16);
        var sets = new SortedDictionary<int, Suites.Bonus[]>();
        foreach (int set in pieces.Values.Distinct())
        {
            // The client only reads the last entry of the list, which has all thresholds
            if (Sub(Sub(t["equipment_suite"], (long)set), "bonus") is not { Count: > 0 } all || Sub(all, all.Keys.OfType<long>().Max()) is not { } bonus) continue;
            sets[set] = [.. bonus.Values.OfType<Table>().Select(b => new Suites.Bonus(Int(b, "threshold"),
                (Sub(b, "pool") ?? []).Values.OfType<Table>().Where(p => Str(p, "prop") != "").ToDictionary(p => Str(p, "prop"), p => SizesOf(Sub(p, "num"))))).Where(b => b.Pieces > 0).OrderBy(b => b.Pieces)];
        }
        var named = sets.Values.SelectMany(s => s).SelectMany(b => b.Gives.Keys).ToHashSet();
        var passives = t["prop_passive"].Where(p => p.Key is string prop && prop.StartsWith(Suites.Special, StringComparison.Ordinal) && named.Contains(prop) && p.Value is long)
            .ToDictionary(p => (string)p.Key, p => (int)(long)p.Value!);
        return new(new(pieces), new(sets), passives);
    }

    /// <summary>The table names a size for each level from 0 on, most repeat the one before.</summary>
    static double[][] SizesOf(Table? sizes)
    {
        var steps = new List<double[]>();
        foreach (long level in (sizes ?? []).Keys.OfType<long>().Order())
            if (Num(sizes!, level) is var size && size != (steps.Count > 0 ? steps[^1][1] : 0)) steps.Add([level, size]);
        return [.. steps];
    }
}
