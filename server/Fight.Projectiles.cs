namespace CloudriseReborn;

sealed partial class Fight
{
    sealed partial class Stage
    {
        const int FlightStep = 50;       // ms between two looks at who is in the way
        const double Generous = 60;      // the swords of one skill fly side by side, the chosen target is hit by all of them (estimate)

        /// <summary>
        /// Something flies straight on, such as the swords of class 2, and hurts the enemies it touches (combat/process/base_projectile of the client).
        /// Walls, friends and what happens at the end of the way are left out, no class uses that.
        /// </summary>
        void Fly(SkillAct by, int tid, Spot? off, double turn, double pitch)
        {
            var owner = by.Owner;
            if (Row(owner.Real.Uid, "projectile", tid) is not { } row) { Tell($"projectile {tid} has no row"); return; }
            double Of(string name) => Lua.Number(row[name]) is { } n ? Lua.Real(n) : 0;
            var hurts = new List<(int Effect, bool Last)>();
            if ((row["effects"] as Lua.Table)?[2L] is Lua.Table touched)
                for (long i = 1; touched[i] is Lua.Table one; i++)
                    if (Lua.Number(one["id"]) is { } id) hurts.Add(((int)Lua.Real(id), Lua.True(one["remove_self_after_trigger"])));
            if (hurts.Count == 0 || Of("radius") <= 0) return;

            // Unlike Beside, x is ahead and y to the left here.
            var start = owner.Spot;
            double x = off?.X ?? 0, y = off?.Y ?? 0;
            var (s, c) = Math.SinCos(start.W * Math.PI / 180);
            (start.X, start.Y, start.Z) = (start.X + x * c - y * s, start.Y + x * s + y * c, start.Z + (off?.Z ?? 0));
            var (side, ahead) = Math.SinCos((start.W + turn) * Math.PI / 180);
            var (up, flat) = Math.SinCos(Math.Clamp(pitch, -89, 89) * Math.PI / 180);
            double speed = Of("speed"), life = Math.Clamp(Of("life_span"), 1, 60_000), radius = Of("radius");
            int scene = owner.Scene;
            long visit = owner.Real.Visit, born = Clock;
            double before = 0;
            HashSet<long> inside = [];
            Note(() => $"  projectile {tid} of {owner.Uid} from {start.X:0} {start.Y:0} {start.Z:0}, {start.W + turn:0} degrees");
            Look();

            void Look()
            {
                if (Closed || owner.Scene != scene || owner.Real.Visit != visit) return;
                double age = Math.Min(Clock - born, life), now = speed * age / 1000;
                var here = new Spot(start.X + ahead * flat * now, start.Y + side * flat * now, start.Z + up * now, start.W + turn);
                var met = new List<(double Way, Figure Who)>();
                foreach (var f in Near(owner, 2, here, (now - before) * flat + radius + Generous, 0))
                {
                    var at = f.Spot;
                    double dx = at.X - start.X, dy = at.Y - start.Y;
                    double way = Math.Clamp(dx * ahead + dy * side, before * flat, now * flat);
                    double beside = Math.Sqrt(Math.Pow(dx - way * ahead, 2) + Math.Pow(dy - way * side, 2));
                    double high = at.Z - (start.Z + up * (flat > 0 ? way / flat : 0));
                    if (beside <= radius + Body + (f.Uid == by.Target ? Generous : 0) && (f.Uid == by.Target || high >= Of("lower_deviation") - Body && high <= Of("upper_deviation") + Body)) met.Add((way, f));
                }
                before = now;
                var were = inside;
                inside = [.. met.Select(m => m.Who.Uid)];
                foreach (var (way, who) in met.OrderBy(m => m.Way))
                {
                    if (were.Contains(who.Uid)) continue;
                    bool last = false;
                    foreach (var (effect, ends) in hurts)
                    {
                        Launch(owner, effect, who, new(start.X + ahead * way, start.Y + side * way, start.Z + up * (flat > 0 ? way / flat : 0), start.W + turn), null, null, by);
                        last |= ends;
                    }
                    if (last) return;
                }
                if (age < life) Later(Math.Min(FlightStep, life - age), Look);
            }
        }
    }
}
