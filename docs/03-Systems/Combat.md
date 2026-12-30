---
id: SYS-COMBAT
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 4acf495618c43c05b231112357dfbf7fff73b99c07b4c7e247ebcdc378683176
review_interval_days: 30
sources: [server/Fight.Hearts.cs, server/Combat.cs, server/Fight.cs, server/Fight.Enemies.cs, server/Game.Rescue.cs, server/Game.Inspect.cs, server/Game.Fight.cs, server/Resources.cs, server/Buffs.cs, server/Cooldowns.cs, server/Talents.cs, server/Game.Talents.cs, server/Content.Attacks.cs]
tests: [K03, K04, K05, K08, K09, K15, K17, K18]
---
# Combat

Known casts must pass Resources.Affords after talent cost adjustments. Allowed logs uncertain failures and permits administrators. Qi caps at 100 and recovers at 5% per second. Classes 0 and 8 only recover Qi out of combat. Automatic KP recovery uses five-second ticks. Class 1 gains one point only in its second mastery. Class 2 gains one except in combat with the first mastery. Class 7 gains 5% of maximum, or 10% out of combat with the second mastery. Other classes rely on skills. These rates are server assumptions. A rejected cast resynchronizes resources. Buff renewal retains ticks, oldest shield absorbs first. Skills and passives rise with the character level or a quest (`combat_skill_upgrade`), without a price. The damage grows with the level of a skill, passives and most glyphs only change a fight, while [skill programs](Programs.md) run. See [skill timing](Programs.md#cast-timing) for haste. [Travelling effects](Programs.md#travelling-effects) now account for their launch offset. Standalone projectile actors and changing the duration of a cast already in progress remain open.

Where the area of a skill lies comes from `target_require` of its effect: 2 is around the target, 1 at a chosen place, 3 at the attacker. The target must be within the range of the skill. Without a target the area lies at the attacker. A row of boxes that a program sends towards the target is one box as long as the range.

Without skill programs a blow of a player lands `sing_time` + `ie_time` + the delay of the effect (`fly_speed` below 0) after the start. Without a time a program starts the effect, so it counts as the launch. Measured against the programs this is 14 to 65 ms early for ordinary attacks. `cast_time` is left out: 1052007 lands about 480 ms early, since only its program knows the shorter cast. The time the message was on its way, from the client clock in frame 9, is taken off, at most 150 ms.

Attack matching uses skeleton, weapon and animation names. Export investigation matched 641/692 world enemies, fallback 2154. Delayed areas check position at impact. Test a fleeing target and enemy reset. Enemies and threat are described under [Enemies](Enemies.md). Talent effects were identified for 42 passives and 19 glyphs. Seven glyph points and full access are local rules.

Healing takes the [healing value](Equipment.md#values-by-mastery) of the equipment. Healers of classes 3, 4, 5, 7 and 10 raise the fallen with their second mastery. The fallen sees a button for 30 seconds and stands up on the spot with 35% health. Dungeon and raid bosses use the shared [Blade Heart allowance](Programs.md#blade-heart).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Combat.md)
