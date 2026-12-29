namespace CloudriseReborn;

sealed partial class Fight
{
    /// <summary>True only when the program takes responsibility for the hits.</summary>
    internal bool BossSkill(Enemy enemy, Combat.Attack attack, long target, Place aim)
    {
        lock (_lock) return _stage?.BossSkill(enemy, attack, target, aim) == true;
    }

    sealed partial class Stage
    {
        sealed record Volley(Enemy Boss, long Life, Choreography.Run Run, Combat.Attack Attack, Combat.Hit Hit, long Target)
        {
            public bool Live => !Boss.Dead && Boss.Life == Life && Boss.Run == Run;
        }
        readonly Dictionary<DummyAct, Volley> _bubbles = [];

        public void Interrupt(Enemy e)
        {
            if (_figures.GetValueOrDefault(e.Npc.Uid)?.Using is { Tid: 4105011 } sweep)
                Safely(sweep.Program, () => sweep.Finish(2));
        }

        public bool BossSkill(Enemy e, Combat.Attack attack, long target, Place aim)
        {
            if (e.Npc.Tid != 9009 || attack.Skill is not (4105011 or 4105014) || e.Run is not { } run) return false;
            return Safely("boss skill", () =>
            {
                if (Library.Bosses is not { } rows || rows.Row("skill", attack.Skill) is not { } row ||
                    Of(e.Npc.Uid) is not { } owner || owner.Enemy != e || Of(target) is not { } victim || victim.Scene != e.Scene) return false;
                var skill = new SkillAct(this, owner, attack.Skill, row.Copy(true), target, victim.Spot, new());
                long life = e.Life;
                if (attack.Skill == 4105011)
                {
                    // Sweep keeps all its table hits. Its server program only reacts to the end.
                    owner.Using = skill;
                    Later(attack.Lasts, () =>
                    {
                        if (skill.Over) return;
                        if (owner.Enemy == e && e.Run == run && !e.Dead && e.Life == life) skill.Finish(1);
                        else skill.End();
                    });
                    return false;
                }
                // Bubble starts with a non-damaging effect. Only the moving actors launch its damage effect.
                if (Combat.HitsOf(attack.Skill)?.Hits is not [var hit] || rows.Row("effect", 890066) is not { } effect ||
                    rows.Row("dummy", 4105001) is null || World("combat/effect/890066")?["OnEffectStart"] is null ||
                    World("combat/dummy/4105001")?["OnDummyStart"] is null) return false;
                var volley = new Volley(e, life, run, attack, hit, target);
                Later(attack.Sing, () =>
                {
                    if (!volley.Live || owner.Enemy != e || F.Buffs.IsHelpless(e.Npc.Uid)) return;
                    var start = new EffectAct(this, owner, 890066, effect.Copy(true), victim, null, null, skill);
                    owner.Using = skill;
                    try { start.Says("OnEffectStart", start, start.It, owner, start.Target, start.At); }
                    finally { skill.End(); start.End(); }
                    var shots = owner.Things.Where(d => d.Source == start).ToArray();
                    if (shots.Length == 3 && shots.All(d => d.Waits("AdjustDirectionTimer")))
                    {
                        foreach (var shot in shots) _bubbles[shot] = volley;
                        return;
                    }
                    foreach (var shot in shots) shot.End();
                    Later(hit.Time, () => { if (volley.Live && owner.Enemy == e) F.Land(e, life, target, aim, aim, attack, hit, null, F._fell); });
                });
                return true;
            });
        }

        void Impact(DummyAct bubble, int id, Spot? at)
        {
            if (!_bubbles.Remove(bubble, out var v) || !v.Live || v.Hit.Id != id || bubble.Owner.Enemy != v.Boss) return;
            var place = (at ?? bubble.Spot).At(v.Boss.Map);
            F.Land(v.Boss, v.Life, v.Target, place, place, v.Attack, v.Hit, null, F._fell);
        }

        void BossLine(Figure owner, object?[] args)
        {
            if (owner.Enemy is not { Npc.Tid: 9009, Run: { } run } e || args.OfType<string>().Select(Voices.Event).FirstOrDefault(s => s != null) is not { } sound) return;
            var (text, _) = Voices.Of(sound);
            if (text != "") F.Say(e.Scene, owner.Uid, CloudriseReborn.World.Speech(owner.Uid, run.Plan.Name, text));
            F.Say(e.Scene, owner.Uid, CloudriseReborn.World.Voice(owner.Uid, sound));
        }
    }
}
