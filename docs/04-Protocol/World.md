# World messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 772 | Server | Load map with pid, scene descriptor, position and 4706187382722034291 |
| 92 | Server | Own character moves to another map or place, before 772: loaded (true), map, `{x, y, z, facing}`. Not on the first entry |
| 330 | Server | Logged out |
| 97 | Client | Position x/y/z each frame |
| 262 | Client | Travel point ID, and true for the dive of a Reaper (1063004, then 1063005 from the server, see [Programs](../03-Systems/Programs.md)). From anybody else true changes nothing. The original server walked the player there: buff 10201 with the program that finds the way, any key of movement ends it with message 96, Alt+G begins again. On the same map the server does it too, with frame 14 to the own character and way 1, see [Movement](../03-Systems/Movement.md). Unknown points are logged without a 190 reply |
| 163 | Client | The button to leave one of the games (snowball fight, fight of the ducks) |
| 352 | Client | Unstuck, no arguments |
| 115 | Client | Chat channel, text, target. Only a whisper has a target: `{pid, name}` after a click on a player, `{name}` when typed, name as `Name@Server`. The player link in 378 also has guildID and guildName, 0 and empty without a guild, because the menu of the name offers a guild invitation only for guildID 0 |
| 159 | Client | Mode 1 and target ID update the selection. Hover mode 2 is ignored |

For a map change send 92, then 772. The client removes the other actors itself, keeps its own character, takes its buffs and passives and answers with frame 3 after loading. Send players and NPCs as on the first entry. Do not remove the own character with frame 9, otherwise skill icons and hints stay on the old one until the next login (confirmed 2026-12-27). `rebuildFigure` restores the old way. The kept character also stays dead: its figure leaves that state only when property 15 changes (asm_common, after_prop_base_dead), and frame 7 does not carry it. Send 15 = 0 after frame 8 to whoever had fallen. From 772 on the client holds back everything until frame 8, so answer every entry with it, also after a move within one map. The scene descriptor has scene_uid, scene_tid, scene_lv, scene_type, is_pvp, is_switch and is_load. Ignore old-map movement until frame 3. Chat 378 echoes channel, sender link, text and recipient. Channels 0–6 are vicinity, whisper, party, instance, map, world and guild. Escape special characters in links as decimal escapes. Property 185 tracks targets. For a pending lift, 289 starts a cutscene (name, ms, immediate, skippable) and 303 completes the lift even if skipped. The position handler also checks a 90-second timeout. Dungeons use the same pair for their cutscenes (cg_d55_01 to 04) and send the zones with 714 after 303. Stop message 153 is a client research lead.

## Position, rewards and chat

Position updates also drain queued defeats and loot. A defeat advances relevant quests, then awards share-weighted silver, shop coins when enabled and XP with the guild kill multiplier. Item changes go through ItemNews. The position handler requests a save after more than 30 seconds since the last one. Check this path before diagnosing missing delayed rewards.

Channel 3 requires a copy. Both 3 and 4 compare scene identity, so two parties in separate copies of one map do not share map chat. A whisper goes to the online character with the given pid, or without a pid to the name before the last `@`, ignoring case. The client does not know our server and writes its own word for unknown there. A missing receiver is answered with error 270 and 2418279538352872837 (ERR_CHAT_RECEIVER_OFFLINE). A muted account gets 270 with -3797719970702283149 (ERR_GM_ACCOUNT_CHAT_FORBIDDEN) and the time left as text for `{1}`, not seen in the real client yet. Both sides get 378 with the receiver's link. Ignored senders are filtered server-side. Party and guild messages use membership. Chat commands beginning with ! are dispatched separately.
