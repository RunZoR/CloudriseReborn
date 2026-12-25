namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>The parts of map 5: where the game begins, further up, and the way between the two while walking.</summary>
    static void MapParts()
    {
        Expect(Areas.At(5, 2366, -71735) == 1, "Teilkarte am Anfang");
        Expect(Areas.At(5, 13010, -60531) == 0x102, "Teilkarte des oberen Wegs");
        Expect(Areas.At(5, -90000, 90000) == 0, "außerhalb aller Teilkarten");
    }
}
