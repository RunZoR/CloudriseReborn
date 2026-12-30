using System.Buffers.Binary;

namespace CloudriseReborn;

static partial class SelfTest
{
    /// <summary>Skills from afar: the area lies around the target, not around the player.</summary>
    static async Task ReachRules()
    {
        const long pid = 1;
        var at = new Place(5, 0, 0, 0, 0);
        var stats = new Stats(4, Levels.First, []);
        var fight = new Fight((_, _, _, _) => { }, (_, _, _) => { }, (_, _) => { }, id => id == pid ? at : null, (_, _, _) => { }, _ => stats, _ => null, (_, _, _) => { }, (_, _, _) => { }, _ => [pid]) { OtherRules = new() { Attack = false, Stroll = false } };
        Enemy Put(long uid, float x, float y) => fight.Add(new(615, uid, x, y, 0, 0, []) { Size = 100_000 }, 5);
        Enemy near = Put(5_000_901, 250, 0), far = Put(5_000_902, 0, 1500), beside = Put(5_000_903, 150, 1500), away = Put(5_000_904, 0, -2600);
        async Task<bool[]> Use(int skill, long target)
        {
            var body = new byte[60];
            BinaryPrimitives.WriteInt32LittleEndian(body, skill);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), target);
            double[] had = [near.Hp, far.Hp, beside.Hp, away.Hp];
            fight.Cast(pid, at, new(skill, target, body));
            await Task.Delay(1100); // longer than the hit takes
            for (int i = 0; i < 30 && near.Hp == had[0] && far.Hp == had[1] && beside.Hp == had[2] && away.Hp == had[3]; i++) await Task.Delay(100); // on a computer that is busy
            return [near.Hp < had[0], far.Hp < had[1], beside.Hp < had[2], away.Hp < had[3]];
        }
        const int Orb = 1051005, Blades = 1032011; // a circle around the target, and boxes in a row towards it
        Expect(Combat.HitsOf(Orb) is { Range: 2000, Hits: [{ Shape: 2, Where: 2 }] } && Combat.HitsOf(Blades) is { Range: 2000, Hits: [{ Shape: 4, Where: 1 }] }, "Reichweite: die Tabelle sagt, wo der Bereich liegt");
        Expect(await Use(Orb, far.Npc.Uid) is [false, true, true, false], "Reichweite: ein Geschoss trifft das Ziel auf 15 Metern und wer daneben steht, aber niemanden beim Spieler");
        Expect(await Use(Orb, near.Npc.Uid) is [true, false, false, false], "Reichweite: aus der Nähe trifft es wie zuvor");
        Expect(await Use(Orb, away.Npc.Uid) is [false, false, false, false], "Reichweite: weiter als die Fähigkeit reicht, trifft nichts");
        Expect(await Use(Orb, 0) is [true, false, false, false], "Reichweite: ohne Ziel zählt, wer beim Spieler steht");
        Expect(await Use(Blades, far.Npc.Uid) is [false, true, _, false], "Reichweite: die Klingen fliegen bis zum Ziel, auch wenn der Spieler nicht genau hinsieht");
    }
}
