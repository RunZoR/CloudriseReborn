using Wire = CloudriseReborn.World;

namespace CloudriseReborn;

/// <summary>
/// Somebody whom a skill of a player puts somewhere and who stays there: the phantoms of a Berserker who protects, the flower of a healing Fox Mage, the doll of a Reaper. For the
/// client each is an NPC with a master. It runs a buff on it, and the program of that buff does everything: a phantom taunts enemies, tells its master that it is near (1025023) and
/// comes back to him as a shield. Which buff and how long comes from the scripts of the original server that the client brings along (combat/server/npc). Enemies cannot hurt them here:
/// in the original only a blow aimed at one of them did, circles never.
/// </summary>
sealed partial class Fight
{
    /// <summary>The buffs of these creatures and of a sharpening table. No program of a skill names them, so the export would not find them.</summary>
    public static readonly (string Kind, int Id)[] BuffsOfCreatures = [("buff", BuffOfPhantom), ("buff", BuffOfFlower), ("buff", Sharpened), ("buff", SharpenedByMaster)];
    const int BuffOfPhantom = 1025022, BuffOfFlower = 1081002;
    /// <summary>The same for what a place does: see <see cref="Haunts"/>, and water that hurts: the Yin Spring of 1028 takes a twentieth of the health each second, and with it twenty stacks of the rage of the last fight there (4210061, at 100 one
    /// loses one's mind, 4210041).</summary>
    public static readonly (string Kind, int Id)[] OfWaters = [("buff", 4210060), ("buff", 4210061), ("buff", 4210041), ("buff", 4210042), ("buff", Stoned)];

    sealed partial class Stage
    {
        const int Phantom = 10000114, Doll = 10000115, Flower = 8186, WayBack = 7754;
        /// <summary>How long each stays in milliseconds if nobody says otherwise, and the buff it carries from the first moment.</summary>
        static readonly Dictionary<int, (int Stays, int Buff)> Creatures = new() { [Phantom] = (25_000, BuffOfPhantom), [Doll] = (30_100, 0), [Flower] = (3_200, BuffOfFlower), [WayBack] = (1_800_000, 0) };
        const int MostCreatures = 8;
        /// <summary>The master of such a creature, null if it is none.</summary>
        public long? CreatureOf(long uid) => _figures.GetValueOrDefault(uid)?.Dummy is { Stands: true } it ? it.Owner.Uid : null;

        public Figure? CallCreature(Figure master, int tid, Spot at, double face, double stays = 0)
        {
            if (F.PlaceOf(master.Uid) is null) return null;
            while (master.Things.Where(d => d.Stands).ToArray() is { Length: >= MostCreatures } all) all[0].End();
            var place = new Spot(at.X, at.Y, Floor.At(master.Map, at.X, at.Y, at.Z), face);
            // The client knows it by its number. An export from before knows less of it, that is enough.
            var npc = Combat.Create(tid, place.At(master.Map)) ?? new Quests.Npc(tid, 0, (float)place.X, (float)place.Y, (float)place.Z, (float)face, [], master.Person?.Level ?? 1);
            var act = new DummyAct(this, master, tid, new Lua.Table { ["ID"] = (long)tid, ["run_script_on_client"] = true }, place, null, 0, null) { Beast = npc, Stands = true };
            act.Begin();
            var (usual, buff) = Creatures[tid];
            act.Last(stays > 0 ? stays : usual);
            if (buff > 0) Give(act.Body, buff, master.Uid, 1, 0);
            return act.Body;
        }

        public sealed partial class DummyAct
        {
            /// <summary>It does not walk and does nothing by itself.</summary>
            public bool Stands { get; init; }
            /// <summary>Its own health, 0 if no program has given it any. Then it has that of its master.</summary>
            public double OwnHealth { get; private set; }
            double _harmed;
            public double Most => OwnHealth > 0 ? OwnHealth : Owner.Real.Most;
            public double Health => Math.Max(0, Most - _harmed);

            /// <summary>Something hurts it. The puppet that stands for its master takes the blows meant for him (buff 1060082) until it breaks.</summary>
            public void Suffer(long from, double damage, int source, int effect, bool critical, bool buff)
            {
                if (Over || !Stands) return;
                _harmed += damage;
                S.F.Say(_scene, Owner.Real.Uid, Wire.HitMessage(from, Body.Uid, damage, source, effect, critical, buff));
                Tell(Wire.SyncUpdate, Wire.Health(Body.Uid, Health / Most, true));
                if (Health <= 0) Last(10);
            }

            public void Live(double health)
            {
                OwnHealth = Math.Max(1, health);
                Tell(Wire.SyncUpdate, Wire.Look(Body.Uid, 304, (long)OwnHealth));
            }
        }
    }
}
