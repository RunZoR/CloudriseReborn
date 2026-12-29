---
id: SYS-COMBAT
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 47ef4ec470615354053dbb4c8054db49fa298b0377ee20bb61beea862bb283f4
review_interval_days: 30
sources: [server/Combat.cs, server/Fight.cs, server/Fight.Enemies.cs, server/Game.Rescue.cs, server/Game.Inspect.cs, server/Game.Fight.cs, server/Resources.cs, server/Buffs.cs, server/Cooldowns.cs, server/Talents.cs, server/Game.Talents.cs, server/Content.Attacks.cs]
tests: [K03, K04, K05, K08, K19]
---
# Combat

Known casts must pass Resources.Affords after talent cost adjustments. Allowed logs uncertain failures and permits administrators. Qi caps at 100 and recovers at 5% per second. Classes 0 and 8 only recover Qi out of combat. Automatic KP recovery uses five-second ticks. Class 1 gains one point only in its second mastery. Class 2 gains one except in combat with the first mastery. Class 7 gains 5% of maximum, or 10% out of combat with the second mastery. Other classes rely on skills. These rates are server assumptions. A rejected cast resynchronizes resources. Buff renewal retains ticks, oldest shield absorbs first. Skills and passives rise with the character level or a quest (`combat_skill_upgrade`), without a price. By default every skill is there from the start with at least level 1 (custom rule). With `skillsByLevel` each one comes with its first level as in the original, those of a class that begins at level 10 there from the start, and extra skills come along with the one they belong to (`Combat.LevelsOf`). The damage grows with the level of a skill, passives and most glyphs only change a fight, while [skill programs](Programs.md) run. Haste remains incomplete.

Attack matching uses skeleton, weapon and animation names. Export investigation matched 641/692 world enemies, fallback 2154. Delayed areas check position at impact. Test a fleeing target and enemy reset. Enemies and threat are described under [Enemies](Enemies.md). Talent effects were identified for 42 passives and 19 glyphs. Seven glyph points and full access are local rules.

Areas follow the client's own reckoning: a body is a cylinder (radius and height from `model_avatar_configs`, 25 by 180 for a player), areas are circles, sectors, boxes, rings and parts of a ring with a lowest and highest point. How a buff meets another one is in its row: `stack_type` (0 per caster, 1 for all, 2 separate, 3 replaces, 4 only if longer), `is_resetable`, `mutex_group` and `buff_restrict_list_black`. Stuns, pushes and immunity are described under [Losing control](Control.md).

Healers of classes 3, 4, 5, 7 and 10 raise the fallen with their second mastery. The fallen sees a button for 30 seconds and stands up on the spot with 35% health. Raids of the original had a limit, here there is none.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Combat.md)
