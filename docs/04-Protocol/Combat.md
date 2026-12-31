# Combat messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 336 | Server | Full cooldown ends by skill replaces property 1395 |
| 406 | Server | Incremental cooldowns identified in client research, no server send |
| 548 | Server | Rejected cast with player ID, skill ID and cooldown end |
| 780 | Server | A shared cooldown: its number in `public_cd`, from when, until when. Without it the client only holds the skills of the group for 200 ms |
| 149, 460 | Server | All charges, some charges: `{[group] = {curr_layer, start_time, end_time}}`. Charges that do not come back by themselves have only `curr_layer` |
| 33 | Server | Actor and reason: "immune" over his head. The reasons are in combat/module/buff, such as 5562495510899039965 for nothing hurts him |
| 59, 60 | Server | Player, passive, level: a program has taught him a passive, or taken it away |
| 714, 467 | Both | The dance of map 1048: 714 `MoreThanDance_beili.StartNewGameDance(1, minutes, false, points that are enough, 0, number)` opens the window, `EndSequence` closes it. The numbers 14 to 17 and 24 to 27 say how many arrows a round has. 467 `scripts/common/dance_beili.lua` answers with `OnPlayerDanceEnd({nDanceIndex, bResult})`, also after `EndSequence`, and `OnBeatSuccess` for each one on the spot |
| 567 | Server | Start buff, owner, rays, custom values, duration, end ms, run_script_on_client, source, caster, stacks, template, instance |
| 612 | Server | End by owner and instance |
| 262, 602 | Server | Stack or timer delta, server refreshes with 567 |
| 112 | Client | Asks for a skill it does not begin by itself: skill, target or 0, chosen place or nil, own place with direction (Float4), values for the program, its time. Answer is frame 15 to everybody including the caster |
| 14 | Client | The button beside a bar of another body, no values |
| 96 | Client | End a buff by hand: its instance. Allowed for mounts, the boost, meals, the navigation and rows with `allow_manully_remove` |

`World.Cast.From` normally reads the skill at offset 165 in client frame 9, with offset 150 as a fallback for dodge. The body begins with skill i32, target i64, conditional vector, target point, direction, extra table and trailer. With the switch at body offset 12 clear, the position is that of the caster and programs resolve the target separately. With the switch set, the first vector is the chosen point. The extra table begins at offset 33 or 49. Both layouts are tested with synthetic frames. Frame 15 relays the validated cast. The server can rebuild it from the current position. Cooldown checks allow 300 ms of tolerance. Insufficient charges trigger a 460 update. 348 reports source, target, immune, missed, critical, focused (real booleans, without the last one the client writes that the target has seen through the blow), signed health delta, source kind and number, heal that was too much, qi, time and side of a hard blow, shields, golden shell, the skill it has broken off, process, effect and special number. Lua treats zero as true. Value 17 is the process and nil without one, the client adds up hits of one process when the effect has `combat_number_add`. Value 19 is `super_number` and must be false for ordinary skills, otherwise the client shows its huge special number, which ignores the critical flag. 149/460 set all/one charge groups (curr_layer, start_time, end_time in server ms). Buff duration zero means permanent. Field seven controls client scripts. addition_result 2 applies addition_params. duration_effects_type 11 changes a property. See [Control](Control.md) for the others and for control masks.

Resource IDs 1/4/5/6/8/10/12/13 mean health, Qi, KP, KP2, KP3, the bar of a boss, shield and extra Qi. A gain whose `property1` is 13, 14 or 1011 is a share of the maximum, 305 a share of the unit, 1012 a share of the shield of the target. cost_point_type 1/2/3/5 means fixed, percent maximum, percent remaining or base multiple. Client compute_result_system combines basic_value + attack × ratio1, weapon spread ±10%, skill multiplier, defense 303, type defense 799/800 and critical bonus. PvP uses pvpratio1, 801 and 1522. The steps are listed under [Combat](../03-Systems/Combat.md#what-a-blow-takes).

Effect `target_require` places the area: 1 position, 2 target, 3 owner.

Resource checks tolerate a shortfall of 10% of maximum Qi or one class point. Source kind in 348 is 1 skill, 2 buff, 3 passive, 5 thing or 6 projectile. Absorbed damage is a flat list of buff, caster and amount triples. resource 12 uses shield_buff_tid. condition_type1 6 excludes an existing buff, 2 requires one. Periodic effects use duration_effect_first and duration_effect_interval in milliseconds. Glyphs reference passive_skill_id and imp_func can be abs, per or overwrite.

## Another body

Frame 10 with property 2 (model) and 224 (row of `monster_action`) changes the body of a player, an empty text and 0 give him his own back. Property 423 is the list of the skills of the other bar by their places, 421 its row of `skill_transform`, 0 brings the usual bars back. The client then refuses every skill outside of 423 (error 3024236693918687399), except those whose row says `ignore_action_bar`. Properties 26 and 27 are the sets of moves of the usual body in peace and in a fight. The client knows those of a class by itself, some states of the Fox Mage and of class 8, the archers, put others in their place.

A frame 9 with the switch set carries two places: the chosen one first, then where the player stands. The time in its head is the next multiple of 16 ms after the press, and message 523 with that time counts at once.

## Threat and who is hostile

| ID | Starts at | Meaning |
|---|---|---|
| 743 | Server | Actor and its whole list `{[ID] = threat}`, for whoever just arrived |
| 248 | Server | Actor, ID and threat or nil: one joins or leaves. The client stops with an error if somebody joins twice |
| 111 | Server | Actor and changed values |
| 658 | Server | Reputation, list of `{orgid, repute_val, versus_val, show, unlock}`. A `versus_val` of -1 is hostile |

The own character has a list too, the enemies that fight it. The client derives red names, the threat meter and the bars of one's enemies from these. Threat follows damage × `threat_rate` × property 773 + 776 × `threat_rate_main`. Without 658 every enemy is neutral and skills with a target find none. The client computes 1221 from it and from 42 (`prop_npc_org`). Property 323 colors names, 0 yellow, otherwise red.

## Walking

A walking actor needs 974 above 0, and 18, 254, 256, 276, 277 and 1379 at 0. The client always takes the position in the head of frame 14. Flag 2 sets the direction of the legs (1322), always forward unless flag 8 lets the client work it out from where the actor looks (forward within 45 degrees, back beyond 135). Flag 4 means on the ground, 0x20 in the air (1321 becomes 3), which shows no steps. The speed of the move comes from 1325, and a change of it restarts an animation that did not begin. 253 decides whether the moves for a fight are used. A height outside the layers of the floor, see below, keeps the actor from walking.

The ground is a field of cells 25 units wide in layers 10 units high. The layer of an actor is its height divided by 10, rounded up. It stands only while that layer lies between the lowest and the highest of the floor. Above it falls. Below a thin floor it hangs in the air, never takes a step, and each frame 14 only sets its place. So `Floor.Stand` sends every height five units below the upper edge of the highest layer. Only residences (property 242) test the ground with a ray instead.

## Raising the fallen

Buff 1090004 on the fallen character, then 714 `RevivePanel.ActiveHelpRevive` with `{dwCD, szText}` shows the button for type 4. The skills spend `LB_POINT`, property 247 of at most 248, and the client subtracts it itself. Frame 10 sends the true values to each character. The RaidGrid panel shows itself with 245 and lets the green hearts fly in with 246, both only while the character is in a dungeon. 247 is what is left of 248, fewer than before sounds like one used up. How long the gold heart rests comes from buff 1090045. See [Blade Heart](../03-Systems/Programs.md#blade-heart).
