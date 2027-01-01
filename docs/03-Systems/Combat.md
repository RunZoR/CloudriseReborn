---
id: SYS-COMBAT
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 43fd8257062fe59b6db3c070e97dd9e87fdd049b522f24a7ef06d555c47d4f15
review_interval_days: 30
sources: [server/Fight.Hearts.cs, server/Fight.Rescue.cs, server/Combat.cs, server/Fight.cs, server/Fight.Enemies.cs, server/Game.Rescue.cs, server/Game.Inspect.cs, server/Game.Fight.cs, server/Resources.cs, server/Might.cs, server/Fight.Might.cs, server/Fight.Counter.cs, server/Fight.Haste.cs, server/Fight.Dress.cs, server/Fight.Beasts.cs, server/Groundwork.cs, server/Buffs.cs, server/Cooldowns.cs, server/Talents.cs, server/Game.Talents.cs, server/Content.Attacks.cs]
tests: [K03, K04, K05, K08, K09, K15, K17, K18, K55, K63, K64, K65, K66, K68, K69, K70, K71, K72, K75, K76, K77, K78, K81]
---
# Combat

Known casts must pass Resources.Affords after talent cost adjustments. Allowed logs uncertain failures and permits administrators. A rejected cast resynchronizes resources. Buff renewal retains ticks, oldest shield absorbs first. Skills and passives rise with the character level or a quest (`combat_skill_upgrade`), without a price. By default (`skillsByLevel`) each skill comes with its first level as in the original: most classes begin with the two on the mouse buttons and one to three more, those of a class that begins at level 10 there from the start, and extra skills come along with the one they belong to (`Combat.LevelsOf`). With `skillsByLevel` false every skill is there from the start with at least level 1 (custom rule). The damage grows with the level of a skill, passives and most glyphs only change a fight, while [skill programs](Programs.md) run.

## Energy

Who recovers when, how often and under which conditions follows the client script `combat/recovery` (`Resources.Rhythm`): classes 0 and 8 only outside of a fight, class 6 only by its attacks, the healers of class 7 every three seconds. How much comes at a time is in the passives of the way of fighting (`prop_num_add_mp_reg`), 5% for most. Bard, Summoner and the healers of class 5 have no such passive. For them 1% is assumed, and one point in five seconds for everybody who gets points by waiting. The Bard has 1000 of energy, the healers of classes 3, 4 and 5 have 10,000 and pay in units of a percent (cost kind 5), everybody else has 100. These sizes are inferred from costs and gains.

The Fox Mage has two kinds of points. In a fight the damage dealer saves up the one in her own body and the other as a fox, the healer gains 10% of hers every five seconds, 20% outside of a fight. The Bard has a third kind.

## What a skill uses up

Besides energy and points a skill can need effects its owner carries (`cost_buff_id`), and `cost_buff_number` says how many stacks it takes: five petals for 1081003, one blessing for 1051007. A number of 0 only asks whether the effect is there. The client checks that and takes the stacks away on its own side when the skill begins, the server does the same (`Stage.PayInBuffs`), for enemies as well.

## Cooldowns and charges

- **Its own cooldown** begins when the skill does, with a bar only when the bar is full. Whoever breaks it off before may try again at once.
- **Shared cooldowns** (`public_cd`): one skill makes a whole list of them wait, mostly for half a second to two seconds. The client holds them for 200 ms by itself and then waits for message 780. Items share one as well in the original, which is open.
- **Charges** come back one after another. With a `charge_time` of -1 they never do by themselves, other skills give them (`AddSkillCharge`). A skill with charges can rest between two of them, too.

## What stays with a player

A buff ends with a fall only if its row says so (`die_clean` 1). Runes, stances and the marks of a class stay. A change of the way of fighting takes away what does not belong to the new one, such as the runes of a Summoner who heals from now on (`Groundwork.LeftBehind`). A new session begins with the long ones of the last one, see below.

## What stays over a logout

The original kept nearly every buff when a player left (`combat/server/combat_system`, `combat_save_buffs`). The column `time_type` says how: 0 the time stands still, 1 it goes on, everything else ends. Here only what lasts a minute or longer is kept (`Fight.Carried`), with the settings of the character: a meal with its values, potions for half an hour, the fortune of the day, the wait for the next Blade Heart. Effects of a fight end, and so does the spirit of a Fox Mage, who calls it again with a skill.

## What comes with a way of fighting

The original gave everybody passives the skill book does not show when the way of fighting was chosen (`combat/server/mastery`, `Groundwork`). They say how fast energy comes back, which skills mastery strengthens, how much more threat a tank makes, how much stronger tanks and healers get by the pieces made for them (`Fight.Dress`), and how the last version balanced the classes. They only count while [skill programs](Programs.md) run.

## Haste

Haste shortens cooldowns, casts, channels, the ticks of lasting effects and the wait for energy to 1 / (1 + haste) of their time (`Fight.WaitOf`). Rows of the client say which ones: `permit_cd_accelerate` for cooldowns, `ignore_cast_acc` for casts, `duration_effect_*_acc` for ticks, `ie_first_acc` and `ie_interval_acc` for channels. It comes from equipment and from buffs. Ticks go by the haste of the moment. Without skill programs nobody is faster.

## What a blow takes

The client carries the reckoning of the original (`combat/compute_result_system`), `Fight.Might` follows it. Equipment, passives and buffs meet in layers that the names of the properties tell: ((own + add) × (1 + rat) + eadd) × (1 + erat) × (1 + sys), see `Might.Layers`. A blow then goes through these steps: basic value and up to two shares of attack, main attribute or healing (`property1`, `property2`), ±10%, everything its owner does more or less of, a whole or broken golden shell, armour by its kind (`effect_type` 2 physical, 3 magical, 1 and 4 none), what a tank keeps off, whether the target sees through it, and a critical hit.

- **Focus**: a blow finds its target with 80% plus the focus of the equipment, minus what the target has against it. Otherwise the target sees through it: 70% are missing, and nothing else of the blow takes effect, no flinching, no buff, no golden shell. Enemies see through nothing on their own.
- **Certain blows**: `forced_state` has a bit for never seen through (1), always (2) and never critical (4).
- **For one blow only**: `temp_prop1` and `temp_prop2` change a value, `change_value_on_target_buff` adds a share if the target has a buff of one's own.
- **Who is meant**: `target_type` (1 players, 2 enemies, 16 things, 32 and 4 the fallen), `condition_type1` and 2 (1 compares a property, 2 and 6 ask for a buff or that there is none, 3 leaves out the target itself).
- **Energy back**: `resource_recover_type` and `_value` give it to whoever hits.
- **Healing**: `target_relation` 4 is the whole group, 6 the own party of five in a raid, 7 the party of whoever is chosen. Critical heals are 1.6 times as much. The number shows all of a heal, also on somebody healthy, message 348 tells how much was too much.

The character window shows the values of the moment (`TellMight`). The part of a critical hit for healing and the 80% are assumed.

## Spirit beasts

`Fight.Beasts` has the companions of players: tiger and healer of the Summoner, and the spirit of the Fox Mage. The buff that calls one looks every second whether it is still there. Where a companion stands and when it strikes by itself was only on the original server and is estimated.

- 1083012 catches an ordinary enemy that is not much stronger, has no golden shell and belongs to nobody. Its effect takes the whole health of the target. The caught creature is kept with the settings of the character (`spirit`).
- 1083011 calls NPC 13265 in the shape of that creature for 15 minutes, 1083036 sends it away. It comes along to the next map, there its buff begins anew for the rest of the time.
- With passive 1082003 its buff 1080007 starts a wave every 1.5 seconds, shortened by haste, while its master fights: 12340168 harms, 12340169 heals up to ten within five metres. That is everything it does. Its blows are only seen, the original program takes the effects out of them as well.
- 1083013 sends it to an enemy, or to a friend if its master is a healer. Otherwise it goes for the target of its master or stays beside him.
- 1083037 asks a Summoner of the group for the looks of her rabbit, 1083522 asks somebody whether the little fox may sit on him, and a wolf offers his back from the menu of another player. The client shows the question and calls the program with the answer (`Fight.Together`, message 467).

## Breaking off what an enemy prepares

Every class except the healers has a skill whose effect has `is_counter`, some enemies have one too. It works on a cast with a bar and `cast_can_be_counter`, on a channel with `channeling_can_be_countered`, and between `flaw_start_time` and `flaw_end_time`, which 150 skills of enemies have. `counter_level` says how many such blows it takes, property 280 forbids it. The enemy flinches and goes on a second later, a player cannot use skills for four seconds (1090010). The group reads who it was (`Fight.Counter`).

Where the area of a skill lies comes from `target_require` of its effect: 2 is around the target, 1 at a chosen place, 3 at the attacker. The target must be within the range of the skill. Without a target the area lies at the attacker. A row of boxes that a program sends towards the target is one box as long as the range.

Without skill programs a blow of a player lands `sing_time` + `ie_time` + the delay of the effect (`fly_speed` below 0) after the start. Without a time a program starts the effect, so it counts as the launch. Measured against the programs this is 14 to 65 ms early for ordinary attacks. `cast_time` is left out: 1052007 lands about 480 ms early, since only its program knows the shorter cast. The time the message was on its way, from the client clock in frame 9, is taken off, at most 150 ms.

Attack matching uses skeleton, weapon and animation names. Export investigation matched 641/692 world enemies, fallback 2154. Delayed areas check position at impact. Test a fleeing target and enemy reset. Enemies and threat are described under [Enemies](Enemies.md). Talent effects were identified for 42 passives and 19 glyphs. Seven glyph points and full access are local rules.

Areas follow the client's own reckoning: a body is a cylinder (radius and height from `model_avatar_configs`, 25 by 180 for a player), areas are circles, sectors, boxes, rings and parts of a ring with a lowest and highest point. How a buff meets another one is in its row: `stack_type` (0 per caster, 1 for all, 2 separate, 3 replaces, 4 only if longer), `is_resetable`, `mutex_group` and `buff_restrict_list_black`. Stuns, pushes and immunity are described under [Losing control](Control.md).

The two mouse buttons begin with the attacks of the class (skills 10V1xxx and 10V2xxx) in each way of fighting, never with Blade Heart. The other skills fill the eight visible places of the first two bars. Only what an older version has put onto the mouse is replaced.

Buffs change health (`prop_num_erat_hp_max`), healing given and healing received. `Bag.Vigour` carries the share of additional health and is told once a second when it has changed. Others get properties 295, 296 and 331, the last one is the gear score over the name.

Healers of classes 3, 4, 5, 7 and 10 raise the fallen with their second mastery. The fallen sees a button for 30 seconds and stands up on the spot with 35% health. Fights against bosses in dungeons and raids use the shared [green hearts](Programs.md#blade-heart), elsewhere raising costs nothing. Two healers bend the rule: a healer of class 5 goes on as a spirit for twelve seconds after a deadly blow and then falls (passive 14, buff 1060052), and the Fox Mage lends a life for half a minute with a second skill (1083506). Whoever got one falls again and cannot get another for ten minutes.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Combat.md)
