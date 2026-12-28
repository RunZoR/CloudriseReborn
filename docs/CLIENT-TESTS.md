# Client test matrix

Read [test strategy](06-Testing/Strategy.md) first. Each ID owns its latest scoped outcome. Open means the described check still needs evidence. Partial covers only the observations stated. Record the date, build, setup, expectation, outcome and remaining limits when retesting. Use client-verified only for the full row. [Commands](COMMANDS.md) · [Quest coverage](QUESTS.md)

| ID | Result | Procedure | Evidence and limits |
|---|---|---|---|
| H01 | partial | Buy and rename, check silver, second character and both portals. Walk and jump beyond 20 seconds. | 2026-12-27 purchase, name, shared house, travel confirmed. 2026-12-28 empty plot on planet 101 island 1 held with 242 after relog, jump and about 50 m. Return portal facing and travel after the quarter turn, ponds and other islands open. |
| H02 | partial | Use !home resources, !home furniture, !home recipes and inspect board, storage, fields, bench and workshops. | Building windows and resource grant seen. Verify reachability. |
| H03 | partial | Cross each plot edge and check skill bar replacement, normal build button and !build separately. Press 3 (Select Buildings), rotate with Q/E and confirm a house with left click (15 then 444). Check bar restoration on exit. Place Yellow Tree 4, rotate, move, stack, remove support, check free stock and total ownership, pond corners, repeated edits, draining and invalid placements. | Owner confirmed toolbar transitions and rotation. Skills overlapped. Placement after 3 failed on Float4 decoding. Retest the new style and decoder in game. |
| H04 | open | Save, modify and restore blueprint. Apply template. Compare transforms and stock. Test partial blueprint restoration versus whole-prefab rejection. Save to two slots and load immediately. Repeat the same save and another load within 60 seconds on a non-admin account. Compare the panel with !blueprint. |  |
| H05 | open | Plant, water, !home grow, harvest, upgrade workshop, learn and craft. Compare supplies and actual stock. For watering wait five minutes from planting or the previous watering. | Earlier attempt locked before introduction. Retest after completion. |
| H06 | open | Operate doors and lamps, sit and stand. !leave then !home, relog and restart. Compare layout, name, resources, upgrades and crops. |  |
| H07 | open | Visit from a separate non-admin account B. Local administrators can bypass rule checks. Check live updates, deny editing even after a guest grant, revoke access, block visitors and confirm account isolation. |  |
| H08 | open | Disposable house last. Move, release, compare both charges with the configured prices. Check furniture and ownership. |  |
| H09 | partial | Complete 4875–4877. Check the eligible follow-up at Lou. Ctrl+J should list three tasks and preserve counts on reopening. For export 67 plant twice, harvest twice, produce three units, check a full bag and claim once each. Check relog and 06:00 reset. | Introduction through Lou confirmed 2026-12-27. Empty Ctrl+J reported despite recorded crafting progress. Retest initialization. |
| K01 | partial | Map 2 sprint, jump, Shift, glide, land and jump again. Map 5 wall cutscene, sound and controls. | Glide confirmed 2026-12-27. Double jump and dodge seen. Music after revised teleport open. |
| K02 | partial | Map 2 fish 2528, !fly on, Space, double forward or Shift. Check 1000115, stamina, braking, cooldown and B joining late. | Ground riding and flight in housing and map 2 seen. Boost absent in prior run. Retest. |
| K03 | partial | Map 2 or 5 !enemy. Evade an area before impact. Check chase, reset, health, skill variety, telegraphs and damage. | Basic combat with 615 on map 5 seen. New enemy patterns open. |
| K04 | open | Compare shield 1013069, 1022007 or 1043055 by class, absorb, damage and healing ticks, resource rejection and cooldowns. | Earlier buff 1034052 and charge refill seen separately. |
| K05 | partial | Swap mastery, change choices and glyphs, compare costs and cooldowns across five configurations and relog. | Contributor saw Bard choices and glyphs on 2026-12-26 and working skills after several map changes on 2026-12-27. Other classes limited. |
| K06 | partial | Drag, replace and clear shortcuts, item slots and mouse bindings. Switch mastery and restart. | Chat tabs, timestamps, HUD and populated bars persisted on map 3006. 2026-12-27 own keys, stars and bars were still there after a relog. Manual drag open. |
| K07 | partial | Die or use Unstuck. Check revive here, cooldown, travel point, timeout and controls after both paths. | Earlier automatic revive seen. 2026-12-28 window and standing up after a defeat in a dungeon confirmed. Green Open World Respawn Point visible while alive. Confirm intended behavior. |
| K09 | partial | !level 73, !unlock, !scripts on. Compare stacks, instant skills, cooldowns and costs of each class with the description, then !scripts off. | 2026-12-27 fire and ice stacks of a Bard confirmed. An instant skill was sometimes slow, revised since. Damage looks high. Other classes open. |
| K10 | partial | !scripts on, !dummy. Use skills that leave something on the ground (formation, notes) or call a helper (cauldron) and click it. Compare damage per second with the display. | 2026-12-27 post and damage per second confirmed. Things and helpers were missing, built since. |
| K11 | open | Map 2. Red names attack on their own, yellow ones only fight back, people in towns are left alone. |  |
| K12 | open | Lead enemies over slopes and around rocks and fences. They walk with moving legs, keep on the ground and find a way around. |  |
| K13 | open | Two clients in a dungeon, one a tank. The boss stays with the tank, a taunt brings it back, names and the threat meter agree. |  |
| K14 | partial | !level 73, N. Light a star, compare points and character values, change the configuration, relog. !astral reset. | 2026-12-27 window opens, the way lights up and stays after a relog. Whether the values count was not checked. The list to switch sets was empty, its names are sent since. |
| K15 | open | !level 73, !dungeon 1001 2, Gua Dazhuang, then !cast 4105014. Get hit by blows that push, lift or throw. Check moves, stars, the mouse picture, freeing oneself with both buttons, walking again. |  |
| K16 | open | Hit ordinary enemies with a stun, ice, a root and a hard blow. They show it, stop and lose their skill. |  |
| K17 | open | Use the skill of a class that makes invulnerable or unstoppable. Hits show a word instead of a number, stuns do nothing. |  |
| K18 | open | !level 73, !dungeon 1001 1. Use Power of Melody of the Bard or the skill of the same kind of another class in the first way of fighting. Everybody there gets a buff for 30 seconds and one that counts down eight minutes. Outside dungeons the client refuses it. Swords beside the group show what is left. |  |
| K08 | open | Two clients. Check green healing numbers, target of target, turns, landing, charge end, sight boundaries and late joins. |  |
| D01 | open | !level 40 then !dungeon 1028. Use portal, pick difficulty and check isolated copies with ungrouped B. |  |
| D02 | open | Walk to each boss. Check pack count, strength, placement, terrain and walls. |  |
| D03 | partial | Check boss animations, target shifts, area attacks and phases. Compare difficulty loot. !boss 23 on map 6 for world rewards. | 2026-12-28 world boss 23 stood on the ground and used different skills. Difficulties and loot open. |
| D04 | open | Check !leave, third death button, reentry, reset, disconnect and return position. |  |
| D05 | open | In isolated settings set dungeons.finderPlayers to 2. Two level 40 clients choose second difficulty 1028, solo then grouped. Check roles, reject, timeout and accept into same instance. |  |
| D06 | open | Temporarily set common loot chance to 100 in test data. Kill level 5+ enemies. Compare need, greed, pass, assignment, timers, chat and full bag. |  |
| D07 | open | Restore both test configurations and verify defaults after restart. |  |
| D08 | partial | !level 73, then !dungeon 1028 1, 1001 1 and 1003 2. Fight the bosses with an encounter file. Compare order, moves, helpers, phases (!phase 2) and times with server.log. | 2026-12-27 Wu Yeyu went through all phases with voice and helpers. 2026-12-28 Frostbitten Path seen: bubbles of Gua Dazhuang missing, bosses too slow or too far, revised since. |
| D11 | open | Red areas on the ground before a boss strikes, also lines and rings, at the place where it hits. Bosses hold their weapons. Bubbles, arrows and helpers appear where the damage is. |  |
| D09 | open | !dummy, then a boss. Empty the golden bar. It breaks, the boss falls, does nothing for eight seconds and gets up with a full one. Skills for a broken shell only work then. |  |
| D10 | partial | Compare large warnings (!announce), voice and music of a boss fight with its file, also with two clients. | 2026-12-27 voice and music confirmed. The line was too small and too short, enlarged since. |
| D12 | open | !level 73, !dungeon 1047 2, !boss 1. Let the Spiny Spider wrap you in its webs. A button appears beside the skill bars. Hold it, the webs come off one after the other. Then !boss 3 (Taotie): whoever its spittle hits gets one for a cover. |  |
| D13 | open | Dungeons beyond the first five, with !dungeon and !boss: 1034 5, 1033 4, 1009 4, 1050 4, 1064 3. Compare order, helpers, moves, damage and warnings with the note in each file. Hidden last bosses: 1028 7 and 1001 7 after the others, 1011 2 and 1022 7 at their own place. |  |
| B01 | open | Map 3006 gather, interrupt, convert to material, inspect teacher and table. |  |
| B02 | partial | !learn 6012, !material 4011 10, !material 2021 10, !money 5000. Check table costs and repeat cooking. | 2026-12-28 the workbench on map 3006 could not be opened because somebody stood inside it, spread since. Stew and two learned vegetable portions confirmed 2026-12-26 with supplied ingredients. Table open. |
| B03 | open | Use !life 11 and craft. Compare XP, material capacity and vendor scroll learning. |  |
| B04 | partial | !level 73, !kit and !npc 2044. Enhance and enchant. Check progress, value, binding and persistence through transfers. | 2026-12-27 the smith opens the window and a charm went onto the weapon. !kit gave too little material to strengthen, more since. |
| B05 | open | !wear 50. Compare repair one/all, icon, quoted cost, actual debit and broken equipment. |  |
| B06 | partial | Stack, split, move, sort, discard, expand, change sets and relog. Check invalid moves. | Bank deposit, withdrawal and sort on map 2, bag 24 to 32 and set switching seen. |
| S01 | open | Search, reject, accept, relog, level up, remove, ignore and retest chat, invites, trade and requests. |  |
| S02 | partial | Use courier, send offline with money or COD, pay, collect twice, full bag, return and delete. | 2026-12-28 the window opened at the courier on map 3006, but not on map 3, where he stood inside another NPC. Spread since, retest. |
| S03 | failed | Search, sort and filter at auctioneer. List, bid, buy, withdraw, expire and reconcile deposit, mail and fees. | 2026-12-28 the auctioneer on map 3 could not be used for the same reason as S02. Retest. |
| S04 | open | Create disposable guild, invite, apply, inspect ranks, notes, overhead name and chat. Transfer, leave and disband last. |  |
| S05 | open | !guild exp 100000, !guild tokens 1000 and !npc 7753. Check growth, tasks, skill 113 repair discount, page rights and simultaneous stack withdrawal. Restart. |  |
| S06 | partial | Join requests, readiness, slots, markers, map and loot. Cancel trades by rejection, distance, logout and map change. Test bound goods and full bags. | Two clients saw invite, leadership, party chat, disband and completed trade after unlock/relock. |
| S08 | open | Two clients. Ask for a duel from the menu, decline once, accept once. Check banner, circle, countdown, damage both ways, leaving the circle and the result. |  |
| S09 | open | Two clients in a dungeon. One falls, a healer raises him with the second mastery. Check the button, the light and the health afterwards. |  |
| S07 | partial | Map, world and whisper chat, duplicate names, delete only a disposable character and relog. | Local bubbles and moving peers seen. |
| W01 | partial | Check different class starts, wall scene, dialogue, counters, script substitutes, auto-start, submission and omitted goals. | See quest examples in system notes. |
| W02 | partial | Before accepting first map 5 quest compare both maps and filters. Check 379/546, travel points, submap borders, talk/camera/area placements and NPC 5597 on foot. | Minimap seen on map 5. Offers missing before position fix. Retest. |
| W03 | partial | Buy, equip and remove clothing, cape, hairstyle, weapon and mount. Compare preview, peer view, second character, unrelated account and sale expiry. | Purchases, wearing and account balance seen. |
| W04 | partial | Enable disposable banners in Settings. Upload, restart, click preview, disable, change price and restore settings. | Live price change confirmed. Raw PNG failed. Recheck Base64. |
| W05 | partial | Launcher This PC and Manage shop. Restart and compare character, money, position, gear, bars, shop and house. | Launcher, saved position, level and silver observed. Combined restart pending. |
| W06 | partial | Check !help, !who, !where, !tp, !summon, !announce and !kick. Ban only a disposable password account. | Some commands observed without individual coverage. |
| W07 | partial | !pet all, open the window, choose a look. It follows, stays after a map change and a relog and B sees it. | 2026-12-27 window, look and following confirmed. B open. |
| W08 | partial | !test through all cases. !hints on, then meet a boss. Each hint appears, closes and does not return after a relog. | 2026-12-27 guided test used for 22 cases, questions and answers work. Hints open. |
| W09 | open | Two clients. Open the details of the other player, check equipment, stars and an item linked in the chat. |  |
| W10 | partial | Map 5. Compare signs above givers and takers before, during and after a quest, and the glow of quest objects. | 2026-12-27 several givers showed their sign. NPC 8465 showed none for quest 3215 although the server sends it. |
| N01 | partial | Local -Accounts -Account TestAdmin. Register ordinary user. Verify movement, NPCs, trading, bank, combat and denied commands. Inspect Rule lines. | Valid ticket and invalid login tested. Ordinary player coverage open. |
| N02 | open | Authorized LAN session on two PCs with passwords. Check names, movement, chat and return to local default. |  |
| N03 | open | Authorized separate networks only. Check TLS tunnel, fingerprint, relog, Linux long packets and real multiplayer. | Loopback bot to WSL tested separately. |
| N04 | open | Fresh clone on another PC. Build, run self-tests, locate installed client and log in. |  |
