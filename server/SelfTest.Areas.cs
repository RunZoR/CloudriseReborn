namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>The parts of map 5: where the game begins, further up, and the way between the two while walking.</summary>
    static void MapParts()
    {
        Expect(Areas.At(5, 2366, -71735) == 1, "Teilkarte am Anfang");
        Expect(Areas.At(5, 13010, -60531) == 0x102, "Teilkarte des oberen Wegs");
        var yemo = Dungeons.All[1028].Stops;
        int Half(float[] at) => Areas.At(1028, at[0], at[1]);
        Expect(new[] { yemo[0].Enter, yemo[0].Bosses[0].Place, yemo[0].Gate }.Concat(yemo[0].Packs.SelectMany(p => p)).All(p => Half(p) == 0)
            && yemo[1..].SelectMany(s => s.Bosses.Select(b => b.Place).Append(s.Enter).Append(s.Gate).Concat(s.Packs.SelectMany(p => p))).All(p => Half(p) == 3), "Yemo: bis zum ersten Boss das eine Kartenbild, ab dem Palast das andere");
        Expect(Areas.At(5, -90000, 90000) == 0, "außerhalb aller Teilkarten");
    }
}
