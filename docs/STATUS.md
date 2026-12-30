# Current status

[Dashboard](00-Home/Dashboard.md) · [Roadmap](ROADMAP.md) · [Test evidence](CLIENT-TESTS.md) · [Handover policy](09-Handover/README.md)

**2026-12-30 path of equipment.** [EQP-004](05-Development/Tasks/EQP-004.md): all ten classes find every slot at each of 17 item levels from 15 to 270, the self-test checks it. The crystals from the last chest of five hard dungeons had no use. Grocers now exchange one for a box with a piece of item level 180 or 195, as the client describes it. Place and number are estimates. The Arcane Codex, the original window for such exchanges, is missing. Self-test only, no export or storage change. Check [T30](CLIENT-TESTS.md), see [Equipment](03-Systems/Equipment.md#from-the-first-piece-to-the-best).

**2026-12-30 hints for beginners.** [TUT-001](05-Development/Tasks/TUT-001.md): about 165 hints of the client were never begun, because its server did that. Eight now come by themselves: walking, accepting and handing in quests, the list of quests, mounts, threat, red names and revival. Interrupted ones come again, finished ones do not, per character. The moments are estimates. Four of them are covered by the self-test, the other four are not tested. Export 99, no storage change. Check [T34](CLIENT-TESTS.md) with a new character, see [Practice](03-Systems/Practice.md#who-begins-a-hint). `!hints off` ends all of them.

**2026-12-30 raid entrances.** [DNG-001](05-Development/Tasks/DNG-001.md) found the original way into Horror of Huaixiu, Waves of Tempest, Ice World and Ruins of Nuowu in client data and news of 2021. Their eight portals stand on maps 2521, 6, 2526 and 7, a guide on map 6 leads to the last ones. Exact spots are estimates within a few meters. Only Flight from the Heart Demon II (1064) has no known entrance. Self-test only, export 97, no storage change. Check [T06](CLIENT-TESTS.md), see [Dungeons](03-Systems/Dungeons.md#entrances).

**2026-12-30 pushing, immunity and stealth.** [CMB-005](05-Development/Tasks/CMB-005.md) moves enemies along known ground, stops attacks and control on protected targets and hides players until a step or an attack. Export 96 reads the game data once more, no storage change. Self-test only. Bosses are never pushed and short pushes are left out, both estimates. Blinking and pushes by enemies remain open. Check [T03](CLIENT-TESTS.md) with two clients, see [Programs](03-Systems/Programs.md#pushing-immunity-and-stealth).

**2026-12-30 dungeon progress.** The number of ordinary enemies needed could drop when many fell at once, so the last chest came too early. It also failed the self-test now and then. The shortage must now last for half a second. Self-test only, see [Dungeons](03-Systems/Dungeons.md). No export or storage change.

**2026-12-30 travelling effects.** [CMB-004](05-Development/Tasks/CMB-004.md) uses the launch offset for travel time and checks scene and enemy identity at impact. Self-test only. Elevation is estimated. Standalone projectiles and collision along a path remain open. Check [T02](CLIENT-TESTS.md). No export or storage change.

**2026-12-30 cast timing.** [CMB-004](05-Development/Tasks/CMB-004.md) applies haste at cast start and queues a close repeat without advancing damage. Self-test only. The conversion is estimated. Check [T02](CLIENT-TESTS.md) for timing on two clients. Mid-cast changes, channels and cooldown acceleration remain open. No export or storage change.

**2026-12-30 Astral Essence.** [AST-001](05-Development/Tasks/AST-001.md) moved to phase one. Map entry now initializes both selectors after sending the star maps. Empty names allow localized labels. Server tests cover separate distributions, points, health, names, reset and reconnect. Retest [K14](CLIENT-TESTS.md) in the client. No export or storage change.

**2026-12-30 mastery checks.** [CMB-003](05-Development/Tasks/CMB-003.md) covers 19 available pages across ten classes. Class 8 now includes shared skills in its default layout. Inactive choices no longer grant casts. New passives see the new resource pool. Self-test only. Check rotations, saved layouts and the missing second page of class 8 in [T01](CLIENT-TESTS.md). No export or storage change.

**2026-12-30 revival review.** The server checks the current death before showing the marker and window under the same connection gate as revival. Test rapid revival after enemy damage in [K07](CLIENT-TESTS.md). No new client evidence.

**2026-12-29 Blade Heart.** [CMB-002](05-Development/Tasks/CMB-002.md) separates the group buff and rescue points for each dungeon boss attempt. Export 95, no storage change. Self-test only. Check both kinds in [K09](CLIENT-TESTS.md). Small parties, training difficulty and spending at cast start are estimates. Critical chance and initial cast haste work in the self-test. Mastery and penetration remain open. See [Programs](03-Systems/Programs.md#blade-heart).

**2026-12-29 skill programs.** New and unconfigured servers start with [skill programs](03-Systems/Programs.md) enabled. Explicit false remains an override. The first run exposed duplicate movement handling on landing and mount braking. Dedicated handlers now keep control of movement and gesture duration. The shield test uses a timed shield of the test class because the previous cross-class skill requires a passive and a buff. Check K09, K10 and D08 after a normal startup.

**2026-12-29 boss programs.** [CMB-001](05-Development/Tasks/CMB-001.md) now runs Bubble and Sweep for Gua Dazhuang with skill programs enabled. Self-test only. Check [D08](CLIENT-TESTS.md) for movement, overlapping damage and interruption audio before extending this to other bosses. Mode 7 ground effects remain open. No export or storage change.

**2026-12-29 dungeon access.** [DNG-001](05-Development/Tasks/DNG-001.md) requires the original route for every map. The 22 entrances from the boss book were compared on 2026-12-30 with client data and public sources, nothing contradicts them. For ten only client data exists. Seven now use the portal with their own name, export 98. Self-test only, runs in the client remain ([T06](CLIENT-TESTS.md)). No substitute access.

**2026-12-29 planning update.** The [roadmap](ROADMAP.md) now has six phases along the way of a player and an operations track. Start with the three tasks and the play session under [Now](05-Development/Task-Board.md#now). Unconfirmed cases are bundled into [play sessions](06-Testing/Play-Sessions.md). New tasks cover the 81 of 96 bosses without their own fight, the lantern hunt, dungeons with rising difficulty, factions, load, reports and mutes. Whether some of these systems were active in version 2.1 is open and noted in the task. T01–T63 describe planned checks. No new client evidence. Retest mail before auctions on map 3 (S02 partial, S03 failed). Housing remains closed except for reported bugs.

Five merchants on map 14 take Dew coins and the world boss currencies since 2026-12-29. Places, currencies and most goods come from the client, all prices are estimates (`merchants` in server.json). The original also asked for reputation, which is waived. Titles, portraits, name cards, music and the week-long vials are left out because the server lacks their effects. Self-test only, export 94, no database step. The merchants still missing are planned in [VND-001](05-Development/Tasks/VND-001.md). Check [B09](CLIENT-TESTS.md), see [Vendors](03-Systems/Vendors.md).

Enemies outside of dungeons leave packages with food or materials and green or blue equipment since 2026-12-29, elites and bosses more often and with more experience and money. Bounty bosses give Dew coins, world bosses pay once a week and their mounts are rare. Contents, bounties and gifts come from the client, resets and shares from public notes. All chances are estimates, `field` in loot.json. Self-test only, export 93, no database step. Check [K20](CLIENT-TESTS.md), see [Loot](03-Systems/Loot.md).

Elite enemies outside of dungeons have three times and bosses ten times the health of ordinary ones since 2026-12-29, also in the main story. Estimates, `elite` and `boss` under `enemies` in server.json. Self-test only, export 92. Check [K19](CLIENT-TESTS.md), see [Enemies](03-Systems/Enemies.md).

Biographies, the side stories of the client, start from their window (Ctrl+L) since 2026-12-29. 94 of them with 822 of 902 quests can be played, one at a time and again. The reward comes once, up to three of the day in a week give extra. 45 of their cutscenes play. Reputation, collections, achievements, friendship and time online are waived as conditions because the server has none of them. They are on the [task board](05-Development/Task-Board.md), and BIO-001 applies them to the biographies afterwards. Moments of the scenes, what stays after giving up, which three come when and their reward are estimates. On 13 maps without a travel point the server takes the player there. A test plays all 94 over the connection with every talk, fight and scene, two blocked ones were repaired. Self-test only, database step 20. Check [W14](CLIENT-TESTS.md), see [Quests](03-Systems/Quests.md).

All quests and cutscenes were reviewed on 2026-12-29. 114 missing quests came in, 184 places to reach moved to where names or cutscenes of the client put them, 135 cutscenes of the story play with their quests and scenes of 23 dungeons with their bosses. The moments of the scenes, two journeys between maps and most places of objects and enemies stay estimates. A journey to the next map that was missed by leaving during its scene comes again. Self-test only, export 90, database step 19. Check [W12, W13 and D15](CLIENT-TESTS.md). See [Quests](03-Systems/Quests.md).

Dungeons count progress in the client's own window. The last chest needs 100 percent (all bosses and 80 percent of the ordinary enemies), the secret enemy also needs it in 30 or 45 minutes. Unreachable groups of enemies were placed anew, and missing enemies that nobody finds come to the last arena after three minutes, so 100 percent is always possible. Raids of 2.1 give everybody equipment from every boss, older ones after four bosses without any, and raid groups can roll or let the leader assign. Weights, share, guarantee and token numbers are estimates in loot.json. Self-test only, export 89, no database step. Check [D13 and D14](CLIENT-TESTS.md). Map 1064 and most raids have no known ordinary enemies, five raids no height data, see [Dungeons](03-Systems/Dungeons.md).

Dungeon rewards now follow the boss book and each participant opens a separate chest after the cutscene. Two earlier Yemo openings finished during scene 02. Ten maps can stage the unplaced secret encounters in the last arena. Database step 18. Retest [D11 and D12](CLIENT-TESTS.md) with two clients. Chances, quantities, secret encounter timing and positions are estimates. Some named boxes still use the tier fallback. Fourteen source lists lack an active encounter or mode. See [Loot](03-Systems/Loot.md).

Area skills from afar only hit what stood next to the attacker, because the server put every circle around the attacker. In the dungeon runs of 2026-12-29 the bosses lost only about a fifth to a quarter of what the casts of both players would have done if all had hit. Such skills now strike around their target. Self-test only, export 87, retest in the client, see [K18](CLIENT-TESTS.md). The server does not log damage, so the share of one player in a group cannot be told afterwards.

On 2026-12-29 the owner noticed a slight lag over the internet when players attack enemies in a dungeon. Round trip was 10 to 13 ms, the server used about 2% of one core in a ten-second sample, and in a small copy with two connections it answered within 1 ms. What did not fit was the moment of the damage: 50 to 200 ms, with a cast 640 ms, before the skill programs deal it. It now follows the swing, and others see a walk 1.5 steps ahead. Whether this was what the owner saw is open, retest [K17](CLIENT-TESTS.md). Export 86. Cast time before the swing is still not counted, because its haste is only known with [skill programs](03-Systems/Programs.md).

Bars for opening, gathering and crafting now close, the old end message was ignored by the client. Self-test only, retest [D11](CLIENT-TESTS.md). Export 85.

Administrators can raise a fallen player, themselves or their group on the spot with `!revive`, also in a dungeon and while "Revive here" still waits. Self-test only, it is open whether the client lets a fallen character type, see [K16](CLIENT-TESTS.md).

Dishes with an effect now give their buff and rolled values, food merchants sell the reputation recipe scrolls and three profession levels send a scroll by mail. The self-test covers it, the real client has not, see [B08](CLIENT-TESTS.md). Export 82.

Administrators on password-protected servers can grant and revoke account roles in chat using account or character names. The protection self-test covers both changes, ambiguous names and the last active administrator. Real-client verification remains open in [W06](CLIENT-TESTS.md).

Whispers never arrived in a real session on 2026-12-29 because the client names the receiver in a table. The server now reads it, finds typed names and reports an absent receiver. The self-test sends the same shapes. Retest in the client, see [S07](CLIENT-TESTS.md).

Accepting a guild invitation declined it, and applications were decided the wrong way round. Both answers now follow the client scripts and the self-test uses the same values. Retest in the client, see [S04](CLIENT-TESTS.md).

Only critical hits seemed to do damage. A measurement with all ten classes on practice posts showed that normal hits take health as well, but the hit message made the client show every skill hit as a huge special number and add up earlier ones. Fixed and covered by the self-test. Retest in the client, see [K15](CLIENT-TESTS.md).

The green marker of the respawn points on maps 2 and 14 was always there. It now shows only while the character is fallen, or while quest 847 or 4258 asks to use the point. One real client showed it correctly on both maps on 2026-12-29, the quests are self-test only, see [K07](CLIENT-TESTS.md). The client text calls the point "can be activated", so the original probably showed it until it was used once, see [WIN-001](05-Development/Tasks/WIN-001.md).

Rock-paper-scissors now tells the result in the chat. One real client showed the correct line for a win, a draw and a loss against a scripted opponent on 2026-12-29. A second real client, a bystander and the other chat tabs remain open, see [S10](CLIENT-TESTS.md).

The mausoleum on map 5 stays hidden after the opening scene and replaces the sword terrace while a vision quest (2941 to 2948) is active. Its quest enemies stand on its floor, export 79. The self-test walks through the whole chain. Visibility, floor and lighting in the real client are unverified, see [W11](CLIENT-TESTS.md).

**Housing closed on 2026-12-28.** The owner accepted the final residence portal alignment on island 1 with export 78. Automated checks covered the relative placement on all 20 islands. Travel after this adjustment and visuals on other islands remain outside that confirmation. Reopen housing only for reported bugs. Keep unverified cases in the [matrix](CLIENT-TESTS.md). Resume non-housing work from the [roadmap](ROADMAP.md).

Earlier reports for future investigation include shortcut overlap, placement after selecting buildings, blueprint UI, empty Ctrl+J and a lingering workshop bar. No matching blueprint request was seen. The placement decoder and task initialization changed since the reports.

The ground held on planet 101, island 1 in the 2026-12-28 real-client comparison. Other islands, visitors, ponds and placed objects are outside that result. See [Housing](03-Systems/Housing.md) and [wire sequence](04-Protocol/Housing.md). The regular server may be older than the checkout. Verify the running build before drawing conclusions. Export version alone cannot identify it.

The 2026-12-28 documentation review used a separate Release build. Configuration validation and all eight self-test groups passed. No new client session. H05: repeated furniture crafting worked but the progress bar stayed visible. The new type 8 progress messages still need in-game confirmation. See [open work](05-Development/Task-Board.md).

On 2026-12-28 the owner saw quest offers on the map, accepted them and saw their offer markers disappear. The sign over NPC 8465 also appeared. Comparison of both map views, filters and broader NPC coverage remain open in [W02 and W10](CLIENT-TESTS.md).

The 2026-12-28 contribution adds boss encounters from files, golden shells, skill programs of the installed client, threat, walking enemies, duels, the star map, companions and a guided test. All ten self-test groups passed. One Bard saw much of it in the client on 2026-12-26 to 28 and reported faults that are fixed since, so repeat `!test` before relying on the revised parts, it asks again for everything that failed. Start with [boss programs](05-Development/Tasks/CMB-001.md) for the next step. Two-client cases K13, S08, S09 and W09 have never been seen. Export 78 reads the game data once more and takes one to two minutes.

Since 2026-12-29 the start and end of a duel name the opponent instead of the banner, as the client scripts expect. Self-test only, check it with S08.

The rider test now measures the rush up to its stop frame. The previous fixed window included a later walk back into range. Repeat D08 in the client.

Since 2026-12-29 gems can be put into sockets, and every stone for strengthening has a source. Export 80 and one more database step. Automated tests only, nobody has seen it in the client: repeat `!test` or B07. Senior gems remain refused and 73 gems of higher levels have no source yet, see [Equipment](03-Systems/Equipment.md).

On 2026-12-29 the owner reported for Yemo City (1028) an arrival in front of the boss, missing enemies and missing cutscenes. One now walks to the bosses past soldiers, four cutscenes play and the map changes with them. Dungeons with a usable waypoint net got a start farther away and enemies along the way as well. Start place, moments of the cutscenes and meaning of the map parts are inferred, export 83. On the same day two clients started at the new place and played the first three cutscenes. The minimap showed the wrong half after the first portal and is revised with export 84. At the owner's wish the portals out appear only when all bosses are defeated, in every dungeon (D04). The rest is self-test only, check D02 and D12. See [Dungeons](03-Systems/Dungeons.md).

The changelog groups changes by Berlin calendar date. Documentation checks reject undated, repeated or out-of-order day headings.

The English vault replaces the previous project notes. Use Git history for past states. Read `09-Handover/ACTIVE.md` if present on this branch. No session diary is required.
