using Table = System.Collections.Generic.Dictionary<object, object?>;

namespace CloudriseReborn;

static partial class Content
{
    static int PortraitOf(Dictionary<string, Table> tables, Table item) =>
        int.TryParse(Str(Sub(item, "effects"), "Effect_portrait"), out int id) && id is > 0 and <= ushort.MaxValue
            && Sub(tables["portraits"], (long)id) is { } row && row.GetValueOrDefault("is_hide") is not true ? id : 0;

    static void WritePortraits(Source source)
    {
        var all = new SortedDictionary<int, Portraits.Entry>();
        foreach (var row in source.Tables["portraits"].Values.OfType<Table>())
            all[Int(row, "ID")] = new(row.GetValueOrDefault("is_box") is true, row.GetValueOrDefault("is_hide") is true,
                Int(row, "vocation_restriction"), Int(row, "gender_restriction"), Int(row, "camp_restriction"));
        var defaults = new SortedDictionary<int, SortedDictionary<int, int[]>>();
        for (int vocation = 0; vocation < 31; vocation++)
            if (Sub(source.Tables["vocation_skel_templ"], (long)vocation) is { } bodies)
            {
                var byBody = new SortedDictionary<int, int[]>();
                for (int body = 1; body <= 3; body++)
                    if (Sub(bodies, (long)body) is { } row)
                        byBody[body] = Ints(Sub(row, "portrait_list"));
                defaults[vocation] = byBody;
            }
        Write("portraits.json", new Portraits.File(all, defaults), true);
    }
}
