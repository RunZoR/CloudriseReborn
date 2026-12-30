# Combat messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 336 | Server | Full cooldown ends by skill replaces property 1395 |
| 406 | Server | Incremental cooldowns identified in client research, no server send |
| 548 | Server | Rejected cast with player ID, skill ID and cooldown end |
| 567 | Server | Start buff, owner, rays, custom values, duration, end ms, run_script_on_client, source, caster, stacks, template, instance |
| 612 | Server | End by owner and instance |
| 262, 602 | Server | Stack or timer delta, server refreshes with 567 |

`World.Cast.From` normally reads the skill at offset 165 in client frame 9, with offset 150 as a fallback for dodge. The body begins with skill i32, target i64, conditional vector, target point, direction, extra table and trailer. With the switch at body offset 12 clear, the position describes the caster. Skill programs resolve the target separately. With the switch set, the first vector is treated as the chosen point (inferred). The extra table begins at offset 33 or 49 respectively. Both layouts are tested with synthetic frames. Frame 15 relays the validated cast. The server can rebuild it from the current position. Cooldown checks allow 300 ms of tolerance. Insufficient charges trigger a 460 update. 348 reports source, target, real boolean flags, signed health delta and effect. Lua treats zero as true. Value 17 is the process and nil without one. The client adds up hits of one process when the effect has `combat_number_add`. Value 19 is `super_number` and must be false for ordinary skills, otherwise the client shows its huge special number, which ignores the critical flag. 149/460 set all/one charge groups (curr_layer, start_time, end_time in server ms). Buff duration zero means permanent. Field seven controls client scripts. addition_result 2 applies addition_params. duration_effects_type 11 changes a property. Control masks include 1/32 slow, 2/64 stun, 4 freeze, 8/128 root and 16/256 silence.

Resource IDs 1/4/5/6/12 mean health, Qi, KP, KP2 and shield. cost_point_type 1/2/3/5 means fixed, percent maximum, percent remaining or base multiple. Client compute_result_system combines basic_value + attack × ratio1, weapon spread ±10%, skill multiplier, defense 303, type defense 799/800 and critical bonus. PvP uses pvpratio1, 801 and 1522. The server approximates defense and critical damage.

Effect `target_require` places the area: 1 position, 2 target, 3 owner.

Resource checks tolerate a shortfall of 10% of maximum Qi or one class point. Source kind in 348 is 1 skill or 2 buff. Absorbed damage is a flat list of buff, caster and amount triples. resource 12 uses shield_buff_tid. condition_type1 6 excludes an existing buff, 2 requires one. Periodic effects use duration_effect_first and duration_effect_interval in milliseconds. Glyphs reference passive_skill_id and imp_func can be abs, per or overwrite.

## Threat and who is hostile

| ID | Starts at | Meaning |
|---|---|---|
| 743 | Server | Actor and its whole list `{[ID] = threat}`, for whoever just arrived |
| 248 | Server | Actor, ID and threat or nil: one joins or leaves. The client stops with an error if somebody joins twice |
| 111 | Server | Actor and changed values |
| 658 | Server | Reputation, list of `{orgid, repute_val, versus_val, show, unlock}`. A `versus_val` of -1 is hostile |

The own character has a list too, the enemies that fight it. The client derives red names, the threat meter and the bars of one's enemies from these. Threat follows damage × `threat_rate` × property 773 + 776 × `threat_rate_main`. Without 658 every enemy is neutral and skills with a target find none. The client computes 1221 from it and from 42 (`prop_npc_org`). Property 323 colors names, 0 yellow, otherwise red.

## Walking

A walking actor needs 974 above 0, and 18, 254, 256, 276, 277 and 1379 at 0. The client always takes the position in the head of frame 14. Flag 2 sets the direction of the legs (1322), always forward unless flag 8 lets the client work it out from where the actor looks (forward within 45 degrees, back beyond 135). Flag 4 means on the ground, 0x20 in the air (1321 becomes 3), which shows no steps. The speed of the move comes from 1325, and a change of it restarts an animation that did not begin. 253 decides whether the moves for a fight are used. A height that does not fit the ground makes the actor fall instead of walk.

## Raising the fallen

Buff 1090004 on the fallen character, then 714 `RevivePanel.ActiveHelpRevive` with `{dwCD, szText}` shows the button for type 4. The skills spend `LB_POINT`, property 247 of at most 248, and the client subtracts it itself. Frame 10 sends the authoritative values to each character. The RaidGrid panel watches booleans 245 (damage ready) and 246 (rescue display active) and integers 247 and 248 (rescues left and maximum). Both switches go off on reset. See [Blade Heart](../03-Systems/Programs.md#blade-heart).
