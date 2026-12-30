namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>Where NPCs and enemies stand, see Content.PlaceTheRest.</summary>
    static void Spots()
    {
        var npcs = Quests.All.Values.SelectMany(q => new[] { (q.Map, Tid: q.AcceptNpc), (Map: q.SubmitMap, Tid: q.SubmitNpc) }).Where(x => x.Tid != 0).Distinct()
            .Select(x => Quests.On(x.Map).First(n => n.Tid == x.Tid)).ToArray();
        var enemies = Quests.Enemies.Values.SelectMany(e => e).ToArray();
        string[] sources = ["scene", "dialog", "talk", "camera", "area", "guess", "hand", "guide", "bounty"];
        Expect(Quests.On(0).Length == 0 && npcs.Concat(enemies).All(n => sources.Contains(n.From) && float.IsFinite(n.X + n.Y + n.Z) && float.IsFinite(n.Face)), "jeder Ort hat eine Herkunft");
        Expect(npcs.All(n => n.From != "guess"), "wer Quests gibt oder annimmt, steht nach Daten des Clients");
        // Tried out in the game: these must not move by guessing
        Expect(new[] { 5595, 5597, 5612 }.All(tid => Quests.On(5).Any(n => n.Tid == tid && n.From == "scene")), "die ersten Quests stehen wie in den Sequenzen");
        Expect(npcs.Count(n => n.From == "talk") > 40 && enemies.Count(e => e.From is "scene" or "area") > 50, "Orte aus Gesprächsszenen und benannten Gebieten");
        Expect(Quests.All.Count > 3700, "die neuen Orte bringen ihre Quests mit");
    }
}
