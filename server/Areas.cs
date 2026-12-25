namespace CloudriseReborn;

/// <summary>
/// Some maps consist of several parts with their own picture, for example a path up a mountain. The client shows the part the
/// server names in property 227, otherwise it stays on the first picture and the player's arrow leaves it.
/// Where one part ends and the next begins was not found in the client's tables, so the rectangles of the pictures stand for it.
/// </summary>
static class Areas
{
    /// <summary>Number is what property 227 carries. Top is the largest y of the rectangle.</summary>
    public sealed record Part(int Number, double Left, double Top, double Width, double Height);

    static readonly Dictionary<int, Part[]> Data = Content.Load<Dictionary<int, Part[]>>("areas.json"); // smallest first

    /// <summary>The smallest part around the point, 0 for the map as a whole.</summary>
    public static int At(int map, double x, double y) =>
        Data.GetValueOrDefault(map)?.FirstOrDefault(p => x >= p.Left && x <= p.Left + p.Width && y <= p.Top && y >= p.Top - p.Height)?.Number ?? 0;
}
