# Changelog

Neueste Einträge oben. „Bestätigt“ heißt: am echten Client gesehen.

## 2026-12-31

- New: **Sorting equipment sets** The sets of equipment can now be moved up and down, are no longer switched in a fight and only take pieces your level allows.
  - EQP-005: message 337, order kept among the claims, level check for set places. The plans of the gear planner stay in the client. Self-test only, T59 open, no export or database step.

- New: **Firestone Grave of Dreams** Its four bosses now fight in their own way, with darkness, burning lines, stone slabs to break through and firestones that explode.
  - 2525: 1472, 1473, 1474 and 1475 on 2, 3 and 7. New phases with `quiet`, `wears`, `found` and `gloom`, `rooted`, steps with `alone`, `together`, `ring` and `as`, zones with `pair`, `grows`, `swells`, `first`, `meets`, `bursts`, `wakes`, `feeds` and `calls`. `prop_num_erat_ad` counts as attack now. Times partly from warning files of a player, many guessed. BOS-001, self-test only, check T51. Export 138, no database step.

- Fixed: **Way through the mausoleum** The enemies of the vision can be targeted, the phantom is a fight, and the hall now leads on to the swords.
  - QST-003, export 137, self-test only, W11 open. Property 23 is sent as false for enemies, `Goal.Hunt` for the phantom 5637, the vision lasts until 2955, `Game.Hall` is the way by the height map, and after 2955 the server takes the player to NPC 5615.

- Fixed: **Standing up at the travel point** After Unstuck or a defeat you stand up alive at the travel point instead of lying there unable to act.
  - `Fight.Arrived` sends `World.Risen` to the own client, which keeps its figure and its state "dead" from map to map. WIN-001, self-test only, K07 open. No export or storage change.

- Improved: **Closing the list of rewards** A left click on the small square below the list at the left edge closes it, confirmed in the game.
  - WIN-002 done, W23 client-verified for closing only. Documentation only.

- Improved: **List of rewards** The list at the left edge has settings of its own, right-click the small square below it to choose how far it fades.
  - WIN-002 records the owner's report. Default of `addons/Acquirement`: half visibility after 10 s. Documentation only, not tried in the client, W23 open.

- New: **Heavenly Gate Labyrinth** Its three bosses and the hidden spider now fight in their own way, with changing elements, a guard that answers blows and a trembling web.
  - 1022: 12605, 12606 and 12607 on 2, 3 and 7, 12608 on 3 and 7. New `shifts`, `parry`, `afterBlow` and zones with `hatches`, `carries`, `stays`, `crowded` and `worse`. The portal beside the last boss leads to the web of 12608. Times partly from warning files of a player, many guessed. BOS-001, self-test only, check T51. Export 136, no database step.

- New: **Quests talk** Quests now play their short talks after you accept, finish and hand them in, with the voices of the people around you.
  - New `Quests.Talks.cs`: message 643 for all quests, a queue for each player, property 3 as nickname of the speaker. `Quests.Acted` is gone. QST-004 step 3, self-test only except for quest 3605, no export or database step, W22 open.

- Improved: **Quieter server log** The server no longer fills its log with harmless requests of the game.
  - Client frames 5 (sync filter), 6 (places of distant actors, every 1.6 s) and 7 (their moves) are checked in `World.IsSightRequest` and accepted without an answer. Self-test only, no export or storage change.

- Fixed: **Blossoming Flowers** The Eternal Army Phantom and two enemies of the vision no longer stand in the water, so the main story goes on.
  - Places in `Content.InMausoleum` moved to the dry corridor, goals of 2946 and 2947 moved to their enemies. The height data counts water surfaces as floors. QST-003, self-test only, export 135, W11 open. The owner saw the acted talk of quest 3605 in the client (W20).

- Improved: **Biography requirements** Some side stories now ask for reputation, friendship, time played or a visit to a place before they start.
  - BIO-001 without collections and achievements. Factions 30, 47 and 49 stay waived. Self-test only, W21 open. Export 134, database step 26. One dungeon stroll check failed once in a complete run.

- New: **First acted talk** One side quest in the open world now plays its short talk after you accept it and when you reach its goal.
  - Message 643 for quest 3605 only, as a try. `Quest.Acts` from `quest_dialog`, `Quests.Acted`. QST-004 step 3, self-test only, W20 open. Export 133, no database step.

- New: **Friendship with story characters** Quests, biographies and gifts build friendships and unlock pictures in the Book of Aeons.
  - FRI-001, export 132, no database step. Self-test only. Check gift limits, points and pictures in W19.

- New: **Report and mute players** You can report a player from the menu of a name, and administrators can read the reports and mute somebody for a time.
  - New `Moderation.cs` and `Game.Moderation.cs`, commands `!reports`, `!mute` and `!unmute`, 467 `complaint.lua`, error -3797719970702283149. Reports go after 90 days and stay out of the log. `IStorage.OwnerOf` also knows a character that is not written yet. OPS-003, self-test only, check T63. Database step 25, no export change.

- New: **Portraits and frames** Unlock portraits and frames from vouchers and choose how your character appears to other players.
  - SOC-003. Account-wide unlocks and per-character choices. Export 131, database step 24. Server self-test only, real-client check T39 remains open.

- New: **Character online time** Each character now keeps its time spent online.
  - Counts after entering the world, including map loads. Earlier time is unavailable; biography conditions remain for BIO-001. Saved apart from the quests, so a second sign-in cannot touch quest progress. Self-test only, database step 23, W18 open.

- Fixed: **Server test timing** The dungeon checks now have their full time to finish.
  - The connection test keeps its 90-second limit, started after the choreography checks. The complete self-test passes.

- Fixed: **Nothing jumps over you** Arrows, toads and circling things in boss fights now hurt everybody in their way, and the Giant Frost Beast puts out every fire it reaches.
  - Moving zones were only checked at the end of each 200 ms beat, now along the whole way. The body of the boss counts at a fire. Two new checks, one steadier. BOS-001, self-test only, no export or database step.

- Fixed: **Main story leads on** The story now takes you to places without a travel point, `!story` brings you back there, and archers see the scenes they were missing.
  - QST-004 step 2, 37 of 41 known faults repaired. New `Game.StoryWays.cs`, `Story.Hidden` and `Story.Gates`. `WithHomeless` also for the scenes of the export, `Drop` keeps the order behind quests that are taken out. Export 130, no database step.

- New: **Rotting Grotto** Its three bosses and the hidden Yao'an now fight in their own way, with sticky silk, a deadly stroke to interrupt, a rolling pearl and frost swords.
  - 1012: 11479, 11477 and 11478 on 2, 3 and 7, 11480 on 3 and 7. New `channels`, `of`, `rolls`, `shakes` and zones with `has`. Times partly from warning files of a player, many guessed. Three checks of the boss group no longer depend on chance. BOS-001, self-test only, check T51. Export 129, no database step.

- Fixed: **Dangerous ground stays dangerous** Areas on the ground still hurt after somebody has interrupted the boss.
  - They were still shown but did nothing, since a stop ended everything the boss had begun. All encounter files, self-test only.

- Improved: **Main story played through** The whole main story is now checked automatically with every class, which found 41 places to repair next.
  - New self-test group `hauptgeschichte` with `KnownStoryFaults`, shared `Walker` with the biographies, `Quest.Main`. The check for a circle that takes somebody away no longer depends on the moment. QST-004 step 1, nothing repaired yet. Export 128, no database step.

- New: **Jubao Residence** Its three bosses and the hidden A Leng, A Jin and A Yin now fight in their own way, with water prisons, a spinning top, exploding mist and rolling toads.
  - 1041: 11563, 11560 and 11559 on 2, 3 and 7, 10646 to 10648 on 3 and 7, placed as skill 4101140 of the client says. New `jail`, `jails`, `near`, `steady`, `hunts`, `clears`, `mends`, zones with `box`, `row`, `low`, `reacts` and `into`. Times partly from warning files of a player, many guessed. BOS-001, self-test only, check T51. Export 127, no database step.

- New: **Wuyu Hummock Forest** Its three bosses and the hidden Baie now fight in their own way, with plague thralls, a hunting light, fading circles and a ground that splits.
  - 1040: 11137, 11455 and 11456 on 2, 3 and 7, 11141 on 3 and 7. New `or`, `safe`, `ifAll`, `spiral`, `taken`, `wounds`, zones with `circles`, `shoots`, `chases`, `ahead`, `bound` and `push`. Times partly from warning files of a player, many guessed. BOS-001, self-test only, check T51. Export 126, no database step.

- Improved: **Main story under review** Missing scenes and journeys of the main story are now collected so they can be brought back step by step.
  - New task QST-004 and client check W17. Records only, no server, export or storage change.

- New: **Jing Yao** The hidden enemy of Three-Legged Sea now waits in its own arena and jumps through rifts between four platforms, and you can follow it.
  - 1049: 13647 on 3 and 7, placed as skill 4101369 of the client says. New `rifts`, `rift`, `rises`, zones with `sends` and `drifts`. First casts from warning files of a player, repeats guessed. BOS-001, self-test only, check T51. Export 125, no database step.

- New: **Three-Legged Sea** Its three bosses now fight in their own way on all three difficulties, with cold to survive, a shield to break and a head that comes off.
  - 1049: 13644 to 13646 on 2, 3 and 7. New `cold`, `moods`, `guard`, `afterStop`, `prepares`, `quicker`, `stopped`, `to`, `cools`, `drains`, zones with `angle` and `melts`. Times partly from warning files of a player, many guessed. Jing Yao (13647) is still generic. BOS-001, self-test only, check T51. Export 124, no database step.

- Fixed: **Effects after a boss fight** Effects a boss gives you now end with the fight.
  - Buffs without a time (2104, 2105, 2235) stayed until defeat or logout. They go when their boss dies, resets or its copy closes. Self-test only.

- New: **Wild Demon Isle** Its four bosses now fight in their own way on all three difficulties, with buried players to free, flying blades and effects that split the group.
  - 1042: 13759 to 13762 on 2, 3 and 7. New fields `splits`, `swings`, `full`, `busy`, `dismiss`, `markStacks`, zones with `width`, `turns`, `stacks`, `frees`. Times partly from warning files of a player, many guessed, see the notes. BOS-001, self-test only, check T51. Export 123, no database step.

- Fixed: **Attacks to the back and sides** Enemy attacks that go backwards or sideways now hit there instead of in front.
  - `range_offset_w`, `_x` and `_y` of the client were ignored, about 110 skills of enemies. Self-test only.

- Improved: **Summoner animals confirmed** Golden Feather and Spirit Beaver were seen in the game, and movement looks better.
  - Reported by the owner. Stone Pylon shares its place with the beaver and needs glyph 572 switched off, it is not seen yet. K17 and K18 are partial. Records only, no server, export or storage change.

## 2026-12-30

- Fixed: **Animals of the summoners** Golden Feather, Stone Pylon and Spirit Beaver now send their animal and its attacks to the players.
  - The buff that carries the model went out under the number of the animal, which no client was registered to see, so it was dropped. The skills an animal uses are announced now, with the values their program needs. A test with the same rule of sight covers all three and fails without the fix. CMB-006, self-test only, retest K18. No export or storage change.

- Improved: **Smoother movement** Other players now run with real steps, and bosses follow someone who runs away more steadily.
  - Players on the ground were sent as figures in the air about ten times a second, which has no steps and starts the move anew each time. They now walk on the ground with a direction, and a new message only comes when they leave their way. In the test 1.6 seconds of running took 5 or 6 messages. Enemies aim ahead of a running target and no longer miss a beat, so a boss reached a player running in circles 6 times in 7 seconds instead of 2 at most. Self-test only, retest K17. No export or storage change.

- Improved: **Memory for Docker servers** The guide now says how much memory and time a server needs to prepare its game data.
  - Measured by the owner in a container: about 2 minutes, peak 5.63 GB. Guides, `compose.yaml` and the message for too little memory say 6 GB free instead of 5. Part of OPS-005. No export or storage change.

- Improved: **Docker server confirmed** The Docker version with a game pack now runs without faults on a real home server.
  - Reported by the owner for the image `test`, N05 is partial. An update across an export version, its time and its memory remain open. Records only, no server, export or storage change.

- New: **Test channel for Docker** Hosts can now try the newest changes before the evening release and keep their characters.
  - `release.yml` pushes the image `test` for every push to main, a release adds `latest` and the version to the same image. `CLOUDRISE_TAG` in `.env` chooses it in `compose.yaml`. No server, export or storage change.

- Fixed: **Clear reasons for a disconnect** The game now tells you why you were disconnected, quits at once and lets you try again after a refused character name.
  - Frame 1 with a reason for a second sign-in, !kick, !ban and 392, 270 for every refused 304. The connection is read until the client closes it, so that the reason is not lost. No export or storage change. Self-test only, not seen in the client.

- New: **Flight from the Heart Demon II** Its four bosses now fight in their own way, with circles to leave, damage to share and ice pillars to hide behind.
  - Eight encounter files for 14619, 14815, 14816 and 14620 on difficulties 2 and 3. Steps know zones, with, by and cover. Export 122, no database step. The map still has no known entrance. Self-test only, not seen in the client.

- Fixed: **Ring attacks of bosses** Attacks in the shape of a ring now hit all around the enemy and spare those who stand close inside.
  - Area 6 of the client's tables was taken for a box in front of the enemy. Self-test only.

- New: **Server updates without copying game data** Hosts make one pack from their game, and their Docker or Linux server then prepares the data for each new version by itself.
  - `pack.cmd` writes `game/game.pack` (about 6 GB), `--pack`, `--check-pack` and `CLOUDRISE_PACK` use it. `compose.yaml` mounts it and follows `latest`. Export from the pack equals that from the game. Videos are no longer searched for figures. Task OPS-005. No export or storage change. Not tried in a container with a real pack. The check of the image refuses an incomplete pack and a missing one.

- Improved: **Pace of the Heart Demon bosses** The four bosses now use their skills at times recorded by a player of the original game.
  - First casts and repeats of 14811 to 14814 from two public warning files of 2022. Repeats of skills seen once and the scorpions stay guessed. No export or storage change. Self-test only.

- New: **Flight from the Heart Demon I** Its four bosses now fight in their own way, with cocoons to destroy, sticky webs and a beast that swallows the tank.
  - Eight encounter files for 14811 to 14814 on difficulties 2 and 3. New fields mark, markLasts, idle and while. Skills 3007216 to 3007306 are exported with times and hits, export 121, no database step. All times are guessed. Self-test only, not seen in the client.

- New: **Titles** Earn titles from quests and merchants and wear one over your head and one beside your name.
  - Items with Effect_title can be used, messages 461, 242, 661, 751, 500 and 184, properties 175 and 436. 17 merchants sell one title each, quest 42 gives the one of its achievement. Titles that end are taken off by themselves. Kept with the claims of the bag, export 120, no database step. Self-test only, not seen in the client.

- Fixed: **Class symbol, Sword Intent and sword teleport** The symbol explaining your class is back, Cloud Dragon Strike uses up your swords until they return, and the second press takes you to your thrown sword.
  - prop_switch_kp (973) for the own figure, points of classes 1, 2 and 7 by combat/recovery with 2024 and choice 354, KP2 (769) of class 7, movement started only by the server for 1033019, 1083018, 1063022 and 1083514. Self-test with all of them. No export or storage change. Not seen in the client.

- New: **Treasure maps** Buy a treasure map, survey it with your compass at a Dragonstar and dig up the chest only you can see.
  - Shop 36 of the academy on 15 maps, collection 1508, script mysterious_treasure_map_event. Limits, compass levels and sale prices from the client, other prices, places and part of the contents are estimates. Maps are kept with the claims of the bag, export 119, no database step. Self-test only.

- New: **Daily sign-in at the Dragonstar Calendar** From level 15 you can sign in once a day for a box, a blessing and extra rewards.
  - The window's own messages now have answers: the list of rewards, the sign-in, the extra rewards after 3, 5, 7, 10 and 14 days and the bell for another blessing, which the merchant for attendance slips now sells. The blessings raise healing, cooking or personal loot. Export 118, no database step. Self-test only.

- Fixed: **Blossoming Flowers** The Eternal Army Phantom no longer stands in the water, it appears with its quest and vanishes once you touch it.
  - Quest 2944, NPC 5637. All seven figures of the mausoleum are sent only during the vision and cannot be hit or attack outside of it. The vision also begins within 15 m of a figure, not only at the door.
  - Self-test only, not seen in the client. No export or storage change.

- Improved: **More people can work side by side** Every contributor can now reserve three tasks at once.
  - The limit of the task locks counts per Git name instead of over all workers. Claims without a name are assigned by the author of their commit. Covered by the lock test.

- Fixed: **Several purchases in the coin shop** You can buy again right after a purchase without logging in anew.
  - Order 34 is answered with 667 instead of 306, which ends an exchange in the client and left the purchase window locked and the cart filled. The self-test buys twice in one login. No export or storage change. Not seen in the client.

- Fixed: **Remembered server is visible** Join now shows the invitation of your last server instead of an empty field.
  - Rebuilt from the saved address, ports and fingerprint. Files of the previous launcher take the fingerprint from the known servers and open on Join. Launcher self-test. No server, export or storage change.

- Improved: **The launcher remembers your entries** What you entered for hosting and joining is filled in again after a successful start or login.
  - Kept in data/launcher.json, with an account each for this PC, hosting and joining. Passwords are encrypted with the Windows data protection of the user, unticking deletes them. A saved password is only filled in for its own account and server. Launcher self-test and two launches with a replaced start script. No server, export or storage change.

- New: **Class lessons** The lessons in the skill book teach damage, protection and healing at a place of your own and give their rewards.
  - 100 lessons of ten classes from the client's table lesson, export 117. Finished lessons and rewards are kept with the claims of the bag, no database step. How a goal is counted, the place and shorter rests of skills are estimates. Self-test only.

- Fixed: **Interrupts and marks** Interrupting skills stop a boss again, and skills that need a mark or swords in the field do their damage.
  - Effects with is_counter break a cast and report it, areas with IFF 2 and relation 1 reach enemies, programs hand figures to buffs unchanged, a boss with a broken shell can be thrown up.
  - Practice posts keep a mark until it runs out. Self-test casts seven more follow-ups. No export or storage change. Not seen in the client.

- Improved: **Task board shows who is working on what** Contributors can reserve a task to avoid duplicate work.
  - Shared Git locks track active work across clones independently of task progress. The documentation checks exercise concurrent claims and recovery.

- Improved: **Cloudrise Token plans updated** A separate administrator command for Cloudrise Tokens is no longer planned.
  - Retired OPS-004 at the owner's request. No server, export or storage change.

- Improved: **Combat checks for marked targets** Follow-up attacks are now tested when the target carries the mark.
  - The first integration run missed 1013063 at 150 units. Wait up to three seconds for buff 1011084 instead of assuming it is present after 550 ms.

- Fixed: **Phantoms and ranged hits** Berserkers can strike with their phantom again and three skills now hit distant targets.
  - Skill 1023048 finds the phantom from 1023045. Valid cast bodies exposed missed hits for 1023046, 1033025 and 1083023. Only an explicit point overrides target selection. The spell test also checks other follow-ups and directional placement.

- New: **Puppets fight at your side** Two skills now call a puppet that strikes your enemy or takes the blows meant for you.
  - Skills 1063024 and 1063013 of class 5. Helpers called by programs have health and buffs of their own, message 156 carries notes on a buff.
  - Self-test covers both puppets and the follow-up 1063038. Not seen in the client. Handover to Codex in docs/STATUS.md.

- Fixed: **Weapons without attack** Many weapons and other pieces now give the attack, healing or vitality they always promised.
  - The client has values that are another one for each kind of fighter (table prop_mastery). They did nothing on 892 of 3208 weapons and on many other pieces, most enchantments included. Changing the mastery changes them. Healing uses the healing value now. Export 116, no database step. Self-test only.

- New: **Dismantling equipment** Equipment you no longer need can be taken apart and returns the material used to strengthen it.
  - From the bag or the window of the companion, which gains energy from it and from food. Nothing worn or offered, all or nothing with a full bag. Export 115, no database step. Self-test only.

- Fixed: **Damage from a distance** Skills of all classes hurt their target again from afar, flying swords included.
  - With skill programs, areas follow the client's rule for their centre, projectiles fly and hit, beams and rings have their shape, things appear at the target and called beasts stay. New self-test group with 823 casts. No export or storage change. Self-test only.

- New: **Writ of the Continents Trader** Jia Chi in Cloudrise now sells PvP equipment, the first set for money and better pieces for Writs of the Continents.
  - Four shops of version 2.1 at NPC 2073, chosen by a question. Prices are estimates, the PvP tier is not asked for. Nothing gives writs yet, that needs battlegrounds (PVP-004). Export 114, no database step. Self-test only.

- Improved: **Plan for Blossoming Flowers** The quest at the Eternal Army Phantom and the phantom in the water are now on the list of planned work.
  - Task QST-003, nothing repaired yet. No server, export or storage change.

- Fixed: **Crowds in Cloudrise** People no longer stand inside of each other, and nobody like Lilane or Kunwuzi is there twice.
  - On all maps. The client has several numbers for a person, now only the one a quest needs is shown, otherwise the usual one. People on the same spot of a cutscene step aside. The self-test reports crowds. No export or storage change.

- Improved: **Plan for Cloudrise Tokens** A command for administrators to give Cloudrise Tokens is now on the list of planned work.
  - Task OPS-004, nothing built yet. No server, export or storage change.

- Fixed: **Progress in dungeons** The window with the progress of a dungeon now lists its bosses and enemies with the percentage.
  - The lines of message 582 need numbered keys (TargetMonster1 to 8). The client dropped them and failed at every 301. Self-test only, no export or storage change.

- New: **Shared storage** All characters of an account now share a storage with 16 slots, just ask the warehouse keeper.
  - The client's own window, only for items that are not bound. The keeper asks which storage to open. Database step 22, no export change. Self-test only.

- Fixed: **Shots at interrupted bosses** Shots that were already on their way no longer vanish when somebody interrupts the boss or breaks its shell.
  - Travelling effects now watch the defeats of an enemy instead of the counter that also rises with interruptions. New steps in the self-test for interruption, protection and pushes during the flight. No export or storage change.

- New: **Daily and weekly activities** A dungeon of the day, bounties, spirits and biographies now give an extra reward after each reset, which you take from the window for practice.
  - Nine activities of the client with its levels, resets and rewards, forgotten rewards are paid at the next reset. Which one is up is an estimate. Export 112, no database step. Self-test only.

- Improved: **One release each evening** New versions of the server now come once a day with all changes instead of after every single one.
  - After 21:00 in Berlin, with the container. A late run of GitHub catches up, a day is never published twice.

- Improved: **Launcher without .NET** With the source code but without the .NET SDK, the launcher now fetches the finished server by itself.
  - `get-server.ps1` checks the SHA-256 of the download. With the SDK it still builds, a download from the releases is used as it is. Without internet the server already there is used. No export or storage change.

- New: **World bosses on the map** The map marks the world boss of the week, counts down to its return after a defeat and shows whether you already had its reward.
  - The client picks the boss of the week. Bosses return after 20 minutes instead of 30, spirits count down as well. Export 111, no database step. Self-test only.

- New: **Docker container** Every new version of the server is now also a ready container for hosts who use Docker.
  - `ghcr.io/runzor/cloudrisereborn`, not as root, with `compose.yaml` in the downloads. Game data comes from the host's own game. Only the own computer can connect until the ports are opened in `compose.yaml`. No export or storage change.

- New: **Spirit realm of the Underworld Lantern** The lantern now takes you into the spirit realm of ten maps, where you can hunt marked spirits for sandalwood notes, reputation and a mission twice a week.
  - 89 spirits with three difficulties. Levels and rewards from the client, places, health and the weekly reset are estimates. A quest in Huaixiu gives the lantern. Export 110, no database step. Self-test only.
- Fixed: **Enemies walk around obstacles again** On 26 maps enemies had lost their way around rocks and walls.
  - The export stopped reading exact heights after 90 seconds, which the places of the bounty bosses exceeded. The limit is 150 seconds now, and spirit realms share the heights of their open map. Self-test only.

- New: **Ready-made downloads** The finished server for Windows and Linux is now under Releases after every change, and nobody has to install .NET any more.
  - Built and started on GitHub before publishing, without any game data. The newest 20 releases stay. No export or storage change.

- New: **Bounties on the map** The world map and the minimap now show every boss with a bounty, its reward and when you can hunt it again.
  - All 91 bosses stand at the place and level the client gives, 41 of them were missing. Shares within a week follow the client. Everybody has the seal of the bounty hunters. Export 109, no database step. Self-test only.

- Improved: **Guild chest next to the guild manager** In Cloudrise the guild chest and the armour merchant now stand beside the guild manager.
  - The client names no place for these two. Export 108. Self-test only.

- New: **Merchants of the factions** Cities, factions and classes now sell clothes, weapon looks, bags and recipes to those with enough reputation.
  - Sixteen merchants at their original places, shown in the window of reputation too, and the shop for the currency of the calendar in Cloudrise. Levels and prices of clothes are estimates. Some recipe scrolls moved there from the food merchants. Export 107. Self-test only.

- Improved: **Merchants at their original places** Most merchants of Cloudrise are back where they stood in the original game.
  - Eight of ten there, two more on maps 2 and 13, from a table of the client. Two without a known place stay with the merchants for coins. Export 106. Self-test only.

- New: **Reputation with the factions** Chapters, biographies, bounties and dungeon bosses now earn you reputation, and what you have already finished counts too.
  - 34 factions in the client's own window. Three gem recipes of level 5 can be learned with enough of it. Points per dungeon boss are estimates, shops of the factions follow. Export 105, database step 21. Self-test only.

- Fixed: **Guild invitations from the chat** You can now invite players to your guild by clicking their name in the chat.
  - The link of a name lacked the guild, so the client left the entry out of its menu. Accepting an invitation was repaired on 2026-12-29. No export or storage change. Self-test only.

- New: **Advertise your group** Group leaders can now post what they are looking for, and other players can find the group, apply or join.
  - Works with the client's own window: sizes, durations and levels per goal, four filters, open groups, refusals and a change of leader. The minimum equipment is left out for now. Export 104, no storage change. Self-test only.

- Improved: **Merchants of Cloudrise together** All ordinary merchants of Cloudrise now stand next to those for Dew coins and world boss currencies.
  - Ten of them, with bank, mail, auction, guild and smith. Other maps are unchanged. Export 103. Self-test only.

- Fixed: **Gem boxes can be opened** Boxes with gems from dungeons and raids now give you one of their gems.
  - 69 kinds of boxes are read from their text in the client. Where the original let players choose, chance decides. Export 100. Self-test only.

- Fixed: **Lucky Soul Crystals have a use** Grocers now exchange the crystals of hard dungeons for a box with equipment.
  - Item levels 180 and 195, one crystal for one box. The client names the exchange, place and number are estimates. The self-test also checks that every class finds every slot at 17 item levels.

- New: **Hints for the first steps** New characters now get hints about walking, quests, mounts, fights and revival.
  - The client has them but waits for its server to begin them. They count per character, and an interrupted one comes again. Moments are estimates. Export 99. Self-test covers four of the eight.

- Improved: **Named dungeon portals** Seven dungeons and raids now show their own portal at the entrance.
  - Before, they used a generic one. All 22 older entrances were compared with client data and public sources without a contradiction. Export 98. Self-test only.

- New: **Entrances for four raids** Horror of Huaixiu, Waves of Tempest, Ice World and Ruins of Nuowu now have their portals in the world.
  - Two portals each, for normal and hard and for easy and extreme. A guide near the Raging River Ruins leads to the Ruins of Nuowu. Places follow client data and news of 2021, exact spots are estimates. Export 97. Self-test only.

- New: **Knockback, immunity and stealth** Skills can now push enemies away, protect you from all damage or hide you until you move or attack.
  - Enemies stop at walls and edges, bosses stay in place. Protection from control works against all or single kinds. Export 96. Self-test only.

- Fixed: **Dungeon progress in big pulls** Defeating many enemies at once no longer lowers the number needed for the last chest.
  - The once-a-second check could run between the deaths and their counting. It now gives way only if the shortage lasts for half a second. Self-test only.

- Fixed: **Delayed spell hits** Spells in flight now account for their launch position and cannot follow you into another instance.

- Improved: **Spell timing** Haste shortens eligible casts and repeating a spell no longer makes the first hit land early.

- Fixed: **Astral Essence selections** Your saved star map selections and names now load when you enter the world.

- Fixed: **Mastery changes** Switching paths now uses the new resource pool and keeps selected abilities on their own page.

- Fixed: **Quick revivals** A delayed defeat message can no longer reopen the revival window after you stand up.

## 2026-12-29

- New: **Blade Heart in boss fights** Your group can boost its critical chance without spending a revival.

- Improved: **Skill programs on by default** Skills and boss attacks now use their installed programs automatically when available.

- Improved: **Gua Dazhuang’s bubbles** With skill programs enabled, three bubbles fly toward you and the boss speaks when you interrupt his sweep.

- Improved: **Plan along the way of a player** The roadmap now leads from combat and leveling to dungeons, weekly goals, PvP and a living world.
  - Six phases and an operations track, at most three tasks and one play session under Now. 14 new tasks: BOS-001, BOS-002, LNT-001, TRM-001, TWR-001, CMP-001, GRP-004, PVP-006, EQP-005, SKL-001, MNT-001, OPS-001 to OPS-003. EXP-003 is about expeditions, not rooms. Dungeon routes and bosses are ticked off one by one. The documentation check compares the play sessions with the matrix.

- Improved: **Rock-paper-scissors check.** Win, draw and loss were confirmed in the game chat.

- Fixed: **Respawn marker.** The green respawn marker now appears only when you have fallen or a quest asks you to use it.

- Improved: **Original dungeon routes** The plan requires the original way into every dungeon and raid.
  Verify all 31 routes against version-specific sources and keep unknown ones open.

- Improved: **Gameplay roadmap** The plan now starts with class skills, combat timing, flight and playing together.
  Added 50 tasks with client checks, a focused queue and views by area and work state.

- New: **Merchants for Dew coins.** Five merchants in the hall on Buyunzhou take Dew coins and the currencies of the world bosses for recipes, clothes, enchantments and mounts.
  - Shops 51, 37, 11, 506 and 540 on map 14. Places, currencies and most goods from the client, a few goods from public notes, all prices are estimates (`merchants` in server.json). Items for clothes now fill the wardrobe. Export 94. Self-test only, see B09.
  - The merchants that are still missing are planned as task VND-001.

- New: **Loot in the open world.** Enemies outside of dungeons now drop packages with materials and equipment, and elites, bosses and world bosses are worth hunting.
  - Packages, bounties and world boss gifts from the client, resets and shares from public notes, chances are estimates under `field` in loot.json. World bosses pay once a week, their mounts are rare finds now. Experience and money three and ten times for elites and bosses. Export 93. Self-test only, see K20.

- Improved: **Stronger bosses in the open world.** Elite enemies and bosses outside of dungeons now have much more health, also in the main story.
  - Three and ten times, by the rank `prop_npc_intensity` of the client. Estimates, `enemies.elite` and `enemies.boss` in server.json. Export 92. Self-test only, see K19.

- Fixed: **Biographies to the end.** Two side stories that could get stuck or begin with their last chapter can now be played through.
  - Biography 69: a step for another class no longer opens the ones behind it. Biography 40: the secret enemy of 1028 stands there for its quest at difficulties without a secret encounter. New test group geschichten plays all 94. Self-test only, see W14.

- New: **Biographies.** Open the window with Ctrl+L and play dozens of side stories with their own rewards and cutscenes, as often as you like.
  - Table `biography`, messages 87, 490, 228, 226, 152, 335, 488, 419 and 730. One at a time, reward once, up to three of the day a week. Conditions the server does not have are waived. `!biography` leads back to places without a travel point. Export 91, database step 20. Estimates are in the note on quests. Self-test only, see W14.
  - Reputation, collections, achievements, friendship and time online are planned as tasks, BIO-001 then applies them here.
  - New rule for contributors: check public sources before building a new mechanic.

- Fixed: **Journey to the next map.** If you leave the game during the farewell scene of a map, the journey continues when you come back.
  - Scenes of quests 2956 and 943 count as seen only at their end and come again until a later quest is done. This also helps characters who finished them earlier. Self-test only, see W12.

- New: **Cutscenes of the story.** More than 130 cutscenes now play with their quests, and the bosses of 23 dungeons have their scenes too.
  - Quests from the client table `cutscene_replay`, places from the scene files, moments by our own rule. Each plays once per character. 2956 and 943 lead on to the next map. Nine scenes introduce the secret enemies. Export 90, database step 19. Self-test only, see W12 and D15.

- Improved: **Quests in the right place.** Places you have to reach now lie where the quest says, and 114 missing quests fill gaps in the story.
  - Order of evidence: named person, cutscene, named area, NPC, hint. Each is checked to be reachable on foot. Givers or takers without a known place are left out. Characters already past a new quest have it done. Self-test only, see W13.

- Improved: **100 percent is always possible.** If you cannot find the last enemies of a dungeon, they come to you where the last boss stood.
  - After three minutes without a defeat, up to four at a time, `progress.gatherMinutes` in loot.json. Never more enemies are asked for than still live. Self-test only, see D13.

- New: **Dungeon progress.** A window shows how far you are, and at 100 percent the last reward chest and, if you were fast enough, a secret enemy appear.
  - Lists of `pubquest_target`, messages 582, 208, 301 and 252. Bosses 18 percent each, 80 percent of the ordinary enemies, clock from the first fight. Leaving and entering again begins at the start if only enemies are missing. Estimates in loot.json. Self-test only, see D13.
  - Groups, starts and portal landings are checked against the exact heights and placed anew where they could not be reached. Enemies belong to a dungeon by title. Export 89.
  - Raids 1048, 1050, 1056 and 1057 have certain equipment, older raids after four bosses without any. Need before greed and leader assignment in raids with the piece numbers of the client, limits per class, more tokens, weekly practice, new pieces preferred. Older loot.json files take the defaults. See D14.

- Improved: **Personal dungeon loot.** Each player can open their own chest after the cutscene and face hidden bosses on higher difficulties.
  - Boss book rewards, class pools, separate completion rewards and personal resets. Export 88, database step 18. Estimates and remaining checks are in Loot, D11 and D12. The sprint test now moves away from enemies before checking the landing buff.

- Fixed: **Skills from a distance.** Ranged area skills now hit your target and the enemies around it from afar, no longer only what stands next to you.
  - The server put every circle around the attacker. `target_require` of the effect says where it lies: 2 around the target, 1 at a place, 3 at the attacker. Rows of boxes such as 1032011 are one box towards the target. Classes 2, 3, 4 and others were affected as long as skill programs are off. Export 87. Self-test only, see K18.

- Improved: **Smoother fights together.** Damage now lands with the swing of a skill instead of before it, and other players walk without tiny stops.
  - Skills without an effect time used a fixed 200 ms and ignored `sing_time` and the delay of an effect. The way of the message counts up to 150 ms. Others see a walk 1.5 instead of 1 step ahead. Export 86.
  - Measured in one session over the internet: round trip 10 to 13 ms, server nearly idle, so neither the line nor the protocol was the cause. Automated tests only, see K17.

- New: **Equipment from dungeons.** Dungeon bosses and their chests now give equipment that fits your class and level, better on harder difficulties.
  - The item level per difficulty comes from the client, one piece per started five members is our own rule `gear` in loot.json, also for older files. Boxes whose text promises a piece of an item level now open. Finds of bosses are logged. Export 85. Automated tests only, see D11.

- Fixed: **Progress bars close again.** The bar for opening a chest, gathering or crafting now disappears when you are done or walk away.
  - Message 544 needs a boolean, the type and the ID. The client ignored the 0 sent before. Walking away or falling now ends the action at once. Automated tests only, see D11.

- Improved: **Dungeon exits appear after victory.** The portals out of a dungeon now show up once all its bosses are defeated, until then `!leave` brings you out.
  - In all dungeons, at the start and next to the last bosses, for each copy. Automated tests only, see D04.
  - The check for enemies going home read between two steps of the fight and failed now and then, it waits for both now.

- New: **Revive command.** Administrators can now bring fallen players, themselves or their whole group back to their feet on the spot, even inside dungeons.
  - `!revive`, `!revive NAME` and `!revive all`. The wait of "Revive here" is neither checked nor restarted. `!heal` no longer shows a fallen player as healthy. Self-test only, see K16.

- Fixed: **Minimap in Yemo City.** After the portal behind Wu Yeyu the minimap now shows the palace, so your arrow is on the map again.
  - The client has a picture for each half and shows the one named in property 227. Pictures whose names end with a number were skipped. Also for 1002 and 2525. Export 84. Automated tests only, see D12.

- Fixed: **Damage numbers.** Normal hits now show their own damage number and can be told apart from critical hits.
  - Message 348 sent 0 for `super_number` and the process, which Lua reads as true. The damage itself was always taken. Not seen in the real client yet, see K15.

- New: **A real way through the dungeons.** You no longer start in front of the first boss, enemies wait along the way, and Yemo City has its cutscenes and changes with them.
  - Start and groups follow the client's waypoint net and patrol paths, in dungeons that have them. `groups` in server.json now counts for each 100 meters of way.
  - Yemo City: soldiers of Hezhao instead of pirates, on foot from Mengdu to the last fight, four cutscenes, zones for banners and dragon. Start place and moments of the cutscenes are inferred. After a defeat one returns to the last defeated boss. Export 83. Not seen in the real client yet, see D02 and D12.

- New: **Food effects and more recipes.** Eating a special dish now strengthens your character for a while, and more recipe scrolls can be obtained.
  Meals roll their values from the client tables. Food merchants sell the reputation scrolls (crafting.reputationRecipes), profession levels 4, 7 and 10 mail one. Export 82. Not yet seen in the real client.

- New: **Reward chests in dungeons.** Defeated dungeon bosses now leave a chest with loot, and another one waits after the last boss.
  - Chests, looks and lists come from the client, place, opening time and one find per party are our own rules. Bosses without a chest now always drop from their list. New rule `boss` in loot.json. Not seen in the real client yet, see D11.

- Improved: **Steadier server checks.** The automatic checks no longer fail when the computer is busy.
  - The part spiel may take 120 instead of 60 seconds, its fixed waits alone need about 57.

- New: **Gems for your equipment.** Put gems into the sockets of weapons and jewellery and get stronger.

  Sockets, limits and values from the client, stored in a new column of the database. They stay in the piece in trade, letters, the auction house, the guild bank and buyback. Values against monsters do not count in duels. Senior gems are refused because their effects are unknown. `!gems` helps with testing. Automated tests only, not seen in the client yet.

- New: **Gems and strengthening stones at the grocer.** Grocers now sell simple gems and stones that you could not get before.

  Our own rule, `gear.sellSupplies` in server.json switches it off. The prices are the client's.

- Fixed: **Start and end of duels.** The ghost figure of your opponent now goes away when the duel begins.
  Messages 483 and 347 name the opponent first instead of the banner. Read from the client scripts, not yet seen in the client.

- Fixed: **Whispers.** Private messages now reach the other player, and you are told when that player is not online.
  - The client names the receiver as a table with pid and `Name@Server`, or only the name when typed.
  - An absent receiver is answered with the client's own error text. Covered by the self-test, retest S07 in the client.

- Fixed: **Mausoleum on the starting map.** The large dark building no longer covers the sword terrace and only appears during the vision quests that take place inside it.
  - Shown and hidden through message 714 `DesignFunction.SetSceneZoneListVisible`, by quests 2941 to 2948. The enemies and the goal of these quests have hand-set places on its floor. Export 79. Not seen in the real client yet, see W11.

- Fixed: **Guild invitations.** Accepting an invitation or an application now lets the player join instead of turning them away.

- Fixed: **Rock-paper-scissors result.** The chat now tells both players and everyone nearby who has won.

- New: **Admin roles in chat.** Administrators can grant and revoke admin rights by account or character name.

## 2026-12-28

- Improved: **Respawn marker checks.** The checks now cover when the marker should appear and disappear.

- Improved: **Quest marker checks.** Quest offers cleared from the map after acceptance, and the quest giver's sign appeared above their head.

- Improved: **Residence portal check.** The new position and angle were confirmed on the first island.

- Improved: **Residence portal placement.** The island travel portal now sits slightly farther along the rock face at a new angle.

- Improved: **Residence portal facing.** The island travel portal has been turned on every island while the Cloudrise portal stays in place.

- Improved: **Island travel directions.** The Cloudrise and residence portals now face slightly different directions on every island.

- Improved: **Island portal alignment.** Both travel portals now turn another 45 degrees on every island.

- Fixed: **Island portals.** The island travel portal now stands beside the Cloudrise portal and both face the same way.

- Fixed: **Furniture crafting progress.** The workshop now receives the completion signal for each piece.

- Improved: **Dated changelog.** Changes are grouped by day.

- Improved: **Boss encounter checks.** We now check the mounted charge separately from the return to melee range.
  Verify the destination and stop frame before evaluating the server steps.

- Fixed: **Building placement on the plot.** The server now reads the position sent when you confirm a building.
  Handle typed vectors and switch the local shortcut style alongside the build board. Real-client retest pending.

- Improved: **Island one return portal.** The portal to Cloudrise now faces a quarter turn from its previous direction.

- Improved: **Blueprints and ponds.** Saving a layout now leaves other slots and loading available.
  Refresh personal slots after scene setup, support chat commands and ignore invalid water operations.

- Improved: **Residence task tracking.** Reopening the residence overview refreshes your daily tasks and rewards.
  Request client initialization and offer eligible follow-ups at Lou before travel.

- Improved: **Building on your own plot.** The building toolbar is now limited to your own square and switches back when you step off.
  Guest access permits visits only. Check the transition in the client.

- Improved: **Residence building controls.** Builders now get the building toolbar when they arrive on their island.
  Enter view mode before switching to build and restore controls on permission loss. Client verification pending.
- New: **Boss fights of the first dungeons.** The bosses of Frostbitten Path, Nightmare Temple of Mercy, Chou Prison, Raging River Ruins and Yemo City use their own skills in order, call helpers, change phases and warn before dangerous moves.
  Encounter files in `bosses`, own ones in `data/bosses`. Times from recorded fights or guessed, each file says which. Bosses have a usual attack of their own, shooters keep their distance and a rush is one even glide. `!phase`, `!voice` and `!music` help while building.
  Wu Yeyu was seen in the client in all phases, the revised versions are open.

- New: **Golden shell.** Hits wear down the golden bar of a boss, and when it breaks he falls and lies there for eight seconds.
  3000 per player, a rule of our own. Practice posts have one too. Self-test and client scripts without a picture.

- New: **Skills work like in the original.** Stacks, instant skills, passives and special stars follow the programs that your own game carries.
  Turn it on with `!scripts on` or `skillPrograms` in `server.json`. Read from the installed executable at the first start, none of it is part of the project. Fire and ice stacks of a Bard were seen in the client.

- New: **Things on the ground.** Formations, bursting notes and the cauldron of the Bard appear and do what they should.
  Part of the skill programs, for all classes. Not yet seen in the client.

- New: **Duels.** Challenge another player from his menu and fight until one of you would fall.
  Strength 15%, at most 12% of the health per hit, five minutes. Rules of our own. Not yet seen in the client.

- New: **Tanks hold enemies.** Enemies follow whoever has the most threat, and a taunt brings them back.
  Healing counts half, hits of a tank five times. The client shows its threat list. Not yet seen in the client.

- New: **Astral Essence.** Open the star map and light stars that make your character stronger.
  24 points from levels, 74 more from first victories over dungeon bosses. `!astral reset` frees them. Seen in the client, switching saved sets is missing.

- New: **Companions.** Choose a look for your companion, and it follows you.
  Looks come from items, `!pet all` unlocks them for testing. Seen in the client. Feeding and skills are missing.

- New: **Healers raise the fallen.** A fallen player gets a button with the name of the healer and stands up on the spot.
  30 seconds to accept, 35% health. With a party in a dungeon the window waits five minutes. Not yet seen in the client.

- New: **Practice post.** Hit a post that never falls and read your damage per second.
  `!dummy`, seen in the client.

- New: **Guided test.** Administrators can type `!test` and are led through everything that is new.
  Cases in `docs/GUIDED-TEST.txt`, answers in `data/test-results.txt`. After an update it asks again for what did not work. Used in the client.

- New: **Look at other players.** See their equipment, skills, glyphs and stars, and click items they show in the chat.
  Not yet seen in the client.

- New: **Signs above quest givers.** An exclamation mark shows who has a quest, a question mark who takes a finished one.
  Seen in the client. One giver on map 5 still shows none.

- New: **Hints for beginners.** The hints of the original appear again, each as often as before.
  `!hints off` and `!hints on`. Not yet seen in the client.

- New: **A smith for your equipment.** He stands with the merchants and strengthens what you wear.
  `!npc 2044`, `!kit` for testing. The window was seen in the client.

- New: **Music and voices in boss fights.** Bosses speak, and a fight can have its own music.
  Named in the encounter files, words and sounds come from the installed client. Heard in the client.

- New: **Search for items.** `!find` looks for items by name in English, German or Chinese.
  Seen in the client.

- Improved: **Enemies walk.** They run on their feet, go around rocks and fences and walk home again.
  Exact heights and ways around every enemy (`ground.bin`, `walk.bin`). The game data is read once more on the next start.

- Improved: **Enemies notice players.** Those with a red name attack on their own, those with a yellow one only fight back.
  Sight from the client's table or by faction. `enemies` in `server.json` changes it.

- Improved: **Room in towns.** Merchants and other people stand next to each other instead of inside each other.
  Only those whose place is guessed. Enemies with a guessed place stand outside of towns.

- Improved: **Skills grow with you.** Skills and passives rise with your level or with a quest.
  Rules of `combat_skill_upgrade`, without a price. `!unlock` helps characters raised by command.

- Fixed: **Flying and boost.** Flying uses its own moves, and the boost really is faster.
  The client needs property 232 together with 1321. Seen in the client.

- Fixed: **Skills with a target.** Enemies count as hostile, so skills no longer ask for a target first.
  Reputation list 658 on every map. Seen in the client.

- Fixed: **Skill icons after a map change.** Icons and hints no longer stand still until the next login.
  The client keeps its own character (92). Seen in the client. `rebuildFigure` restores the old way.

- Fixed: **Own keys stay.** Changed keys, held keys and names of configurations are saved for each character.
  Seen in the client.

- Fixed: **Locked windows.** Crafting, materials, dungeon search, star map and companions open now.
  The client waits for switches that the server never sent.

- Fixed: **Ready check and other windows.** The answer "ready" counts, and the windows for guild, hints and dungeon search no longer stop with an error.
  Checked with the scripts of the client.

- Improved: **Housing and party guides.** Learn how blueprints handle missing furniture, how to check daily rewards and how parties share loot.
  Checked commands, configuration, packet references and client test criteria against the server implementation.

- Improved: **Project guides.** The new English dashboard shows which features have been tested in the game and what still needs checking.
  Open docs as an Obsidian vault or browse the linked pages on GitHub.

- Fixed: **Residence ground collision.** You can walk and jump on the grass of your building plot without falling through.
  The local player now uses client-side collision on the housing map. Verified on island 1 with an empty plot.

## 2026-12-27

- Fixed: **Residence fall recovery.** Falling through a building plot reloads the character at the island’s regular arrival point.
  The ground collision itself is still under investigation.

- Fixed: **Residence build and garden actions.** The build shortcut calls the exported client function, and an outdated watering window no longer changes the current plot.
  Residence task progress is saved with planting, harvesting or crafting. The server logs each fall rescue with the island and position.

- Fixed: **Lou's travel map.** Lou opens the travel map for homeowners on the housing planet.
  Players without a plot still get the purchase map. Use `!relocate` near Lou to open the moving window.
- New: **Residence quests.** After the introduction, plant, harvest and craft to earn rewards in the Residence window.
  Three tasks per character reset at 06:00 server time. Targets and rewards come from the client.
- New: **Build mode shortcut.** Use `!build` on an island where you have building permission.
  The client still checks whether building is possible at the current position.

- Improved: **Cloudrise housing entrance.** The portal to the housing islands has moved to the spot marked in Cloudrise.
  The manager and the arrival point for return trips stay in place.

- Improved: **Cloudrise return portal.** The return portal on each housing island now uses a spot marked in game.
  The island transfer portal stays in place. The new spot still needs a client check.

- Improved: **Server update warning.** The launcher warns you when joining a running server would leave newer server code unused.
  The command-line starter also checks source timestamps against the local Release build. Restarting remains manual.

- New: **Travel by city name.** Administrators can use `!tp Cloudrise` or `!map Cloudrise` to reach the city.
  English and German map names come from the client. Online players take priority with `!tp`.

- Fixed: **Residence window.** Workshops now report their upgrade level and eligible owners start the introduction when arriving on their island.
  Moved the Cloudrise portal closer to the arrival point. Reload island data once after the map opens. Ground collision and portal access still need a client check.
- Improved: **Gliding.** Shift during a sprint jump now asks the game to glide for up to three seconds.
  Uses the glide skill and reduced gravity. Visual behavior needs a client check.

- Fixed: **Home in the Clouds.** You can now start the housing guide with Ctrl+J and turn it in at the Residence Manager.
  The manager in Cloudrise opens travel, and separate Cloudrise portals offer a return trip. Added the crafting switch and a fallback for falls beneath the building plot. Self-test only.
- Fixed: **Quest markers.** Available quests now include the quest giver's location for the world map and minimap.
  Includes the name, icon and availability. Client display still needs checking.
- Improved: **Movement skills.** Landing after a sprint dive now enables a follow-up jump for one second.
  Flight boost controls are also listed as learned. Boost activation still needs a client test.

- Improved: **Follow-up client testing.** The reported issues have been narrowed down.
  Documentation only. Recorded repeated tutorial acceptance failure, ground location, portal dialog, flight on map 2, slow-fall behavior and the persistent respawn marker. No server changes.

- Improved: **Client test results.** The first housing and movement checks are now recorded.
  Documentation only. Buying and naming a plot, shared account ownership, island travel and flight were observed. Tutorial acceptance, crafting access, ground collision, the return journey, flight boost, slow falling and available quests on the world map remain under investigation. No server changes.

- Improved: **Test checklist for housing, friends and mail.** All three features can be tested from the current main branch.
  The old friends and mail branches matched earlier snapshots already in main and were removed after a local backup. The game client checks are still pending.

- Improved: **Project instructions.** The repository guidelines are clearer and more concise.
  Documentation only; the rules protecting local data and client contents remain unchanged.

- Improved: **Repository maintenance.** The client test guide now explains how to start from a clean checkout.
  Old merged branches were removed after verification; the server files were unchanged and the full self-test passed.

- Improved: **Client testing guide.** A checklist helps testers verify recently added features in the game.
  Documentation only; the guide separates known gaps from features waiting for a real client test.

- Fixed: **Housing input validation.** Invalid furniture and crafting identifiers no longer resolve to other valid items, and damaged layouts cannot hang the server during a move or removal.
  The self-test covers oversized identifiers and a cyclic saved layout. All eight self-test parts passed; not yet tested in the game client.
- New: **Your own home.** Buy an island on one of many planets, travel there and give it a name.
  The administrator stands in the middle of a planet and on map 14, next to a portal. One home for each account; the first plot costs 200,000 silver, the next one after giving it back 50,000 (`housing` in `server.json`).
  Database version 15, backed up before the update. The game data is read once more on the next start. Read from the client's scripts, tested with the self-test only, like the three entries below. `!home` brings an administrator to the own home and has test help.
- New: **Furniture.** Put up, turn, move and remove furniture on your island, also on top of other pieces, and make a pond.
  The server checks what you own, how much fits and where it stands. Taking a piece away always takes along what stands on it, everything goes back into the store. Five blueprints keep whole layouts, prefabs keep groups of pieces.
- New: **Growing and making at home.** Plant fields and veins, use the harvest to extend your home and its workshops, and make furniture from recipes.
  Costs, limits and recipes are the ones of the game. Watering helps the plant and gives the helper a little, ten times a day.
- New: **Visiting homes.** Travel to other players, sit down, switch lamps and doors, or build together with players you allow it.
  A home can be closed for visitors.
- New: **Group finder for dungeons.** Sign up at a dungeon entrance, alone or with your group, and the server finds the other players.
  Everybody names the roles they can take and accepts the found group, then all of them enter the dungeon together. Works for the difficulties for which the game client offers it. The client asks for 10 players, or 20 for the large dungeons; `finderPlayers` under `dungeons` in `server.json` makes it fewer.
  Missing: filling up groups that are already inside, and the required gear score. The game data is read once more on the next start. Tested with the self-test only.
- New: **More enemies in dungeons.** Groups of ordinary enemies now wait on the way to the bosses in 19 dungeons.
  Which enemies belong to a dungeon is concluded from the game data, where they stand is our own choice. `groups` and `groupSize` under `dungeons` in `server.json` set how many there are. Tested with the self-test only.
- New: **Bosses use their own skills.** Dungeon bosses fight with the skills of the dungeon book, get more dangerous at half health and need a real fight.
  Skills, difficulties and descriptions come from the game data, joined by name: 80 of the 96 dungeon bosses have such skills. Phases, pauses, strength and health are our own rules (`bosses.health` in `server.json`). A boss goes for whoever hurts it most, and stuns do not work on it. Scripted events of single bosses are not built. The game data is read once more on the next start. Tested with the self-test only.
- New: **World bosses.** 15 bosses now stand in the open world and leave a reward for everybody who fought them.
  Places and items come from the client. They return 30 minutes after their defeat (`bosses.returnMinutes`), `bosses.world` turns them off. Administrators travel to them with `!boss`. Tested with the self-test only.
- New: **Enemies fight with their own attacks.** Wolves bite, swordsmen strike and bosses use heavy blows and area attacks that you can step out of.
  Skills, areas and times come from the game data, 641 of the 692 enemies in the world and the dungeon bosses have attacks of their own. How often each kind comes and how hard it hits is our own choice. Some attacks put effects on you. An enemy without anybody left to fight goes home and heals. The game data is read once more on the next start. Tested with the self-test only.
- New: **Damage and healing over time, and shields.** Lasting effects now tick, and shields take damage before your health does.
  Values and times come from the game data, the oldest shield is used up first. Effects that need another effect on the target check for it. Tested with the self-test only.
- Improved: **Talents and glyphs work in fights.** Chosen passives and glyphs change cooldowns, costs, damage and areas where the game data says how.
  42 passives of the skill choices and 19 glyphs have such values, the others worked through scripts of the original server and still do nothing. Only the way of fighting and the configuration in use count. A skill from a choice has to be chosen. Tested with the self-test only.
- Improved: **Skills need enough qi.** The server refuses a skill when qi or class points are clearly missing.
  A small difference to what the client counts is tolerated. Tested with the self-test only.
- New: **Profession levels.** Learning recipes and crafting now raises your profession level, and your material pocket grows with it.
  Twelve levels with the thresholds and pocket sizes of the client, saved for each character (database version 14). A new character starts at level 1, so a basic material now holds 48 instead of 60 until you level up.
  `!life LEVEL` sets the level for testing. Tested with the self-test only.
- New: **Recipes for sale.** The food merchants now sell recipe scrolls.
  The goods of the client's recipe shop and quest food shop; which merchant sells them is our choice. Scrolls that the client only lists as drops or reputation rewards are still missing. The game data is read once more on the next start.
- Improved: **Dungeon loot by difficulty.** Bosses now drop from the list of the difficulty you chose.
  Where the game lists nothing for a difficulty, the next easier list counts. The game data is read once more on the next start. Tested with the self-test only.

## 2026-12-26

- New: **Skill choices, glyphs and ways of fighting.** Pick your skills and glyphs in the skill book and switch between the two ways of fighting of your class.
  Also the five configurations and skills for the mouse buttons. Everything is saved for each character. In the game client a bard switched the way of fighting, chose skills and put in glyphs; the configurations are tested with the self-test only.
  Skills stay at level 1, passive skills and glyphs do not change the damage yet, and seven glyph points for everybody are our own rule. The game data is read once more on the next start.
- Fixed: **Start after an update.** The server starts even if Windows does not let it replace the note about the game data.
  The note in `data/content` now has a name of its own for each version instead of `source.txt`.
- New: **Learned cooking recipes.** Learn recipes from scrolls and use them at a kitchen.
  The cook can choose a portion count, and the server checks each portion separately at the kitchen. Two portions from a learned recipe were tested in the game client.
- New: **Cooking at a kitchen.** Combine ingredients and fuel at a kitchen to make dishes.
  The server checks the ingredients and bag space before cooking and again when it finishes.
  The vegetable stew worked in the game client. The self-test also waits for the friendship fixtures to be written and accepts rare gathering drops.
- New: **Loot rolls and leader assignment.** Groups can roll "need or greed" for good finds, or the leader hands them out.
  The leader picks the mode and the quality in the group window; with everybody for themselves nothing changes. Who does not answer in time passes,
  and an unassigned find goes to somebody who can use it. `rollSeconds` and `assignSeconds` in `data/loot.json` set the times. Read from the client's scripts, tested with the self-test only.
- New: **Guild levels and abilities.** Guilds gain experience and guild tokens, and buy abilities with them.
  Levels, prices and tasks come from the game's own tables. Working: more members (up to 200 with all of them), more bank pages, more experience from enemies, free letters between members, more from gathering, a shorter wait for reviving on the spot and cheaper repairs. Abilities without an effect on this server cannot be bought. Members can recommend weekly abilities.
  `guild` in `server.json` sets how fast guilds grow. Database version 13, backed up before the update. The game data is read once more on the next start. Administrators try it with `!guild exp` and `!guild tokens`. Read from the client's scripts, tested with the self-test only.
- New: **Guild tasks.** Signing in, finished quests and new members bring the guild experience and tokens every week.
  A new week begins on Thursday at 6:00. Tasks for dungeons, arenas and the like do not count yet. Tested with the self-test only.
- New: **Guild bank.** Members share items in a chest, and the leader decides which rank may store and take them.
  60 slots a page, further pages come with guild abilities. The chest stands near the merchants. Bound items cannot go in, and a guild can only be disbanded when its bank is empty. Tested with several test players at once, not yet in the game.
- New: **Dungeons.** Enter 22 dungeons through their portals in the world; every group gets a dungeon of its own.
  Talk to the portal, choose a difficulty and enter, alone or with a group as the game asks for. A portal inside leads on once the boss next to it is defeated.
  `!leave`, the portal at the beginning, travel points and the window after a defeat lead out. Logging out, a lost connection or a restart put you in front of the entrance.
  The leader resets a dungeon that everybody has left. Whoever leaves the group is brought out after a minute, an empty dungeon stays for 10 minutes (`dungeons` in `server.json`).
  Administrators have `!dungeon`. Bosses still fight like ordinary enemies, and arrival points are our own choice. The game data is read once more on the next start. Tested with the self-test only.
- New: **Strengthen and enchant equipment.** Use materials and silver to make weapons and armour stronger, or put an enchantment on them.
  Prices, materials, limits and bonuses are the ones the game shows. Upgraded pieces are bound and keep everything in letters, auctions and trades. The chance to succeed (100 %) and the binding can be changed under `gear` in `server.json`.
  Administrators try it with `!kit`. Database version 12 (three new columns for items), backed up before the update. The game data is read once more on the next start. Read from the client's scripts, tested with the self-test only. Gems, refining and appraising are still missing.
- New: **Wear and repair.** Being defeated by an enemy wears out your equipment, and merchants repair it for silver.
  5 % for each defeat, a rule of this server (`gear.wearOnDeath`). At 0 % a piece gives no more stats until it is repaired. "Unstuck" costs nothing. The repair price is the one the game shows. Administrators try it with `!wear`. Tested with the self-test only.
- Improved: **Playing together.** You see whom other players and enemies are targeting, and jumps and charged skills of other players end properly.
  The place after a jump is told once more, so nobody stays hanging where a jump ended. Players who come into sight later learn the targets as well. Read from the client's program and scripts, tested with the self-test only.
- New: **Healing numbers.** Healing skills show how much they restore, for everybody in sight.
  Only what was really missing counts. Potions and natural recovery show no number. Tested with the self-test only.
- Improved: **Levels of friends and guild members.** A new level appears in both lists at once.
  Before, it took a map change. Tested with the self-test only.
- New: **Professions.** Gather raw goods, learn recipes and craft at a crafting table.
  Clothing, talismans, medicine, dyes, gems and the recipes of the cooking group, with materials, prices and levels from the game's own tables. Gathering spots are on eleven maps, among them the start map of the fox mages; a crafting table and recipe teachers stand near the travel point of every map.
  Where they stand, how long gathering takes, how much it gives and when a spot is ready again are server rules (`crafting` in `server.json`). Database version 11 (`character_recipes`, `character_materials`), backed up before the update. The game data is read once more on the next start. Administrators test with `!learn` and `!material`. Tested with the self-test only.
- New: **Guilds.** Talk to a guild administrator to found a guild with its own ranks, guild chat, notice and member list.
  A guild administrator stands near the travel point of every map. Founding needs level 15 and 10000 silver, joining needs level 10, and there is room for 50 members.
  Invite players who are online or accept applications, also from players who are offline. The leader names the ranks, chooses their rights and can hand the guild to a deputy.
  Ignored players cannot invite you. The leader ends the guild with `!guild disband NAME` and cannot be deleted before. Database version 10 (`guilds`, `guild_ranks`, `guild_members`, `guild_applications`), backed up before the update.
  The game data is read once more on the next start. Guild levels, bank, tasks and land are still missing. Read from the client's scripts, tested with the self-test only.
- New: **Auction house.** Sell items to other players and bid or buy at the auctioneer; purchases and earnings arrive by mail.
  Listings of 12, 24 or 48 hours with deposit and tax as the game shows them, bids, buyout, cancel, search. Works while the seller or bidder is offline.
  Tested with the self-test only, not yet seen in the game.
- New: **Mail.** Talk to a mail carrier to send letters with items and silver, also to players who are offline.
  A mail carrier stands near the travel point of every map. You can ask for payment on delivery, send letters back and delete them. Postage is 30 silver per letter or per item in it, up to 8 items, 30 letters a day per account.
  What nobody takes within 30 days goes back to the sender. Ignored players cannot write to you. Items and money are saved in one step with the letter. Database version 8 (`letters`, `letter_items`), backed up before the update.
  The game data is read once more on the next start. Administrators send items with `!gift`. Read from the client's scripts, tested with the self-test only.
- Improved: **Quest NPCs and enemies.** Many NPCs stand in better places now, and over 100 more quests can be played.
  Places missing from the cutscenes now come from where the player stands in the talk scene, from camera positions or from the named
  area the client files an NPC under. Enemies a cutscene shows stand there; others move into their named area if it is close to the quest.
  Start maps and map 2 keep their enemies. Every place records its source. Tested with the self-test only.
- New: **Loot from enemies.** Bosses can drop items the game itself lists for them, and other enemies sometimes leave a healing potion.
  A group gets one roll per enemy, one member receives the find and the others are told. With a full bag the loot waits, at most 20 stacks. Chances and amounts are server rules in the new data/loot.json, rates.drops still applies. The game data is read once more on the next start. Tested with the self-test only.
- New: **Friends and ignore list.** Find players, become friends, see who is online and block messages, invitations and trades from people you ignore.
  Requests also reach players who are offline and wait there for up to 30 days. At most 200 friends and 200 ignored players. Database version 7 (`character_contacts`), backed up before the update. Read from the client's scripts, tested with the self-test only. Notes, friend groups and mood texts are still missing.
- New: **Choose how to revive.** When you fall, stand up on the spot or return to the travel point of the map.
  On the spot works once every three minutes. Without a choice you return to the travel point after one minute (it was five seconds). Also after "Unstuck". Tested with the self-test only.
- New: **Gestures.** Use 29 gestures from the Emotion page of the Skills window, and players nearby can see them.
  Laughing, sitting, dancing and more. Gestures that have to be unlocked and those whose server part is unknown stay off. The game data is read once more on the next start. Tested with the self-test only.
- New: **Rock-paper-scissors.** Select another player, pick the gesture and play a round together.
  Both have to stand within 10 metres. Walking away takes the invitation back. Tested with the self-test only.
- Improved: **Window buttons.** More buttons in the game windows can now be made to work, one after the other.
  They share message 467. The server only answers functions on its own list, checks the values and logs the rest ("Window button … is not answered yet").
- New: **Saved settings and quickbars.** Your interface settings, chat tabs and quickbar layout follow your character when you log in again.
  Existing characters keep the default layout until they make changes. The database backs itself up before the update. Loading after a restart was seen in the game (map 3006), dragging skills onto the bar is only covered by the self-test.
- Fixed: **Taking off with the space bar.** On flying mounts the space bar should now lift you up instead of ending in an error message.
  The client leaves the results of its buff scripts to the server. It now sends free movement (234), gravity (1330) and the jump and dodge switches (976 to 979, 981) while riding. Read from the scripts and the machine code, tested with the self-test only.
- Improved: **Shop management comes with the server.** The server window and the launcher now show its link.
  It starts and stops with the server and only listens on 127.0.0.1. Off with "shopPage": false in server.json. A service whose output goes into a log prints no link. Tested with the self-test and a local server.
- Improved: **English commit messages.** New changes are easier to follow in the Git history.
- New: **Stuck recovery.** Use the system menu to recover when your character gets stuck.
  Confirming the option knocks out the character and revives it after five seconds at the map's return point. Verified in the game on map 3006 and with the self-test.
- Fixed: **Music after the cliff video.** The area music should keep playing when you arrive at the top.
  Only message 772 is sent, the own actor stays (`LiftTo`). Read from the client scripts, tested with the self-test only.
- Fixed: **Flying.** Flying mounts should now take off on maps that allow it.
  The server never told the client to run the scripts of a buff (seventh value of message 567, `run_script_on_client` in the table `buff`), and flying happens in such a script (1090064). It now sends the value of the table for every buff, so other effects such as the sprint run their scripts too. Read from the client's scripts, tested with the self-test only.
- New: **Learning to fly.** You learn to fly in the main story, with the quest that gives you your flying sword.
  Quests 4891 or 3978, 4293 and 4288, by class. Characters who have done theirs already can fly at once. `!fly on` allows it without the quest, for administrators. Database version 5 (`may_fly`). Tested with the self-test only.
- Fixed: **Stuck after the cliff video.** You now arrive on open ground and can walk on.
  Arrival moved from the end of the cutscene to a waypoint node (`Travel.Lifts`). Cause assumed from the log, not confirmed in the client.
- Fixed: **Slow fall after sprinting.** A dodge no longer ends your sprint, and other players can now see you dodge.
  The dodge message carries the skill at byte 150, not 165 (`World.Cast`). Tested with the self-test only.
- Fixed: **First quest for every class.** Lyyf, Yifang and Lingying now start on their own first map, and the bow class gets the first quests on map 5.
  New characters appear at their class's birth place from vocation_templ (`travel.json`). The map of the bow class (3007) is gone from the client. A character of these classes without any quest moves there at the next login. Tested with the self-test only.
- New: **Shop settings.** Server owners can open or close the shop and set its coins in the shop management.
  Kept in data/shop-settings.json, counts without a restart. The two advertising areas of the shop front page can be prepared there too (pictures and goods), but are off until their pictures have been seen to work in the game. Tested with the self-test and in the browser.

- Fixed: **Clothes in the character selection.** Your characters now wear their equipment and shop clothes there too.
  Message 228 now has `prop_sys_equips` and the switches for each part, as the client's selection reads them. Read from the client's scripts, tested with the self-test only.
- Improved: **Shop coins and purchases for the whole account.** All your characters now share the shop coins, clothes and mounts.
  Every account gets the starting coins once. What a character wears and its favourite mounts stay its own, and clothes still have to fit body and class.
  Existing coins are combined: the starting coins count once, spending is taken from them first, earned coins stay. Nothing bought is lost. The database is backed up and updated at the next start (version 4). Tested with the self-test and a copy of a real database.
- Fixed: **Shop pictures.** Weapons in the shop window now have their picture instead of "???".
  The cards need another picture name (`qin040a_000`, not `wpn_qin040a_000`), found in the data at export time (`Content.cs`). Items the client has no large picture for are marked "no preview picture" in the shop management and left out of the example list.
- Fixed: **Opening the shop management.** It now starts while the game server is running, and a reload, a bookmark or a second start opens the page again.
- Fixed: **Taking off on flying mounts.** The game no longer answers "not learned" when you stand still on a mount and press Space.
  The client looks for the mount's jump (1000036) and landing (1000040) among the learned skills, `Combat.cs` did not list them. The boost needs no entry. Tested with the self-test only.
- Improved: **One update a day.** Changelog news now arrives here once a day, in the evening.
- Improved: **English launcher.** The start window, its error messages and the server window at the start are now in English.
  Also the start scripts, the login and the account commands. Messages the server writes while people play come separately. Tested with the self-tests and a server on one PC.
- Fixed: **Message about reading the game data.** The server now says why it reads the game data again, for example after an update.
  It already read the data only when needed, but the text always spoke of the first start, and several updates in a row needed new data (`Content.cs`).
- Fixed: **Faster sprint and slow fall.** Sprinting now makes you as fast as it should, which also makes the slow fall possible.
  Sprint, jump, then press Shift in the air. The server gives buff 1090002 (`Fight.Sprint.cs`). Tested with the self-test only.
- New: **Cutscene at the cliff.** In the first quest, the scene with Haocang now starts when you reach the edge, and you can skip it.
  Messages 289 and 303.
- Improved: **English server messages.** The shop management now opens in English, and the server log of the running game and the settings template are English.
  German stays selectable on the shop page. Text changes only, tested with the self-test. Launcher, start scripts and start-up messages follow separately.
- New: **Flying boost.** Double-tap forward or press Shift while flying forward to speed up for a while.
  49 of the 57 flying mounts have it. It uses up energy, which comes back afterwards, and needs a short rest (`Fight.Mounts.cs`). Rules read from the client's scripts, the maximum energy is a guess. Tested with the self-test only.
- Improved: **The cliff in the first quest.** Walk up to the edge and you are taken to Haocang on the platform above.
  The video that belongs there does not play yet.
- New: **Shop management in the browser.** Server owners can browse all items with pictures and decide what the shop sells, at which price and in which month.
  Start with `shop.cmd` or the launcher. It only listens on the own PC, and the running server takes changes over. Tested with the self-test and in the browser.
- Fixed: **Stiff mounts.** Mounts now move when they stand, walk, run and turn.
  All 96 mounts. The server named the wrong set of moves (message 542, `Content.cs`). It also no longer sends the flying speed, which made the client drop the switches for moves in the air.
  Found in the logs of the first test in the real game, where riding on the ground worked.
- New: **One invitation to join.** Hosts copy one line from the launcher, and players paste it to join.
  It holds address, ports and fingerprint (`cloudrise:address:port:login port:fingerprint`). The launcher remembers the last server. The README now starts with the launcher and explains the fingerprint.
- Fixed: **LAN and internet buttons in the launcher.** They no longer do nothing while a local server is running: the launcher says what to do and continues when that server has stopped.
  They were disabled without looking like it. A new account is now preselected when the account has no password yet. Tested with a server on one PC and a stand-in for the game.
- New: dash (Shift), double jump and triple jump (Space again in the air) for all classes. The server now switches these moves on for your character. Dash and double jump work in the game.
- Characters and accounts are now stored in an SQLite database (`data/players.db`) that you can open and edit yourself, for example with DB Browser for SQLite. Existing characters and accounts are taken over automatically at the first start, the old files stay as a backup. How to edit it safely: docs/DATABASE.md. Tested with the self-test and in the game.
- New admin commands in the chat line: set level, give items and silver, heal, teleport to players or summon them, announce, kick, ban and unban. Type `!help` in the game or read docs/COMMANDS.md.

## 2026-12-25

- Fixed: **Hairstyles in the world.** Characters with certain hairstyles no longer turn into a black bald head once they enter the game.
  Affected characters do not need to be created again. The server dropped appearance data containing '|' (`World.cs`).
- New: **Mounts.** Use a mount item to unlock it, then ride or fly it from Skills > Mounts.
  Speeds and flying come from the client's data, some maps do not allow flying. Others see you ride. A hit, a combat skill or death ends the ride, a map change does not.
  The shop window has mounts too, hosts add them in `data/shop.json` with `mount` instead of `exterior`. Riding works in the game, flying not yet.
- New: **Sprint and sitting.** Double-tap forward outside of combat to sprint, and your character can now sit down to rest.
  All classes, and a second attempt at the double jump without a dash.
- New: **Slow fall.** While sprinting, press Shift in the air to float down.
  The server switches the move on. Tested with the self-test only.
- New: **Shop window.** Spend shop coins on clothes, hairstyles, pendants and weapon looks. Every character starts with 2000 coins.
  What you buy stays with the character, and others see what you wear. Quests give a few coins, admins can give more with `!coins`. The coins only exist in the game, there is no real money.
  Hosts choose goods, prices, limited offers and rewards in `data/shop.json` and `data/server.json`, or turn the shop off. Mounts are not in the shop yet.
- Improved: **Server log.** It now shows the skills an administrator uses, to find out why the double jump does not work yet.
  With the raw bytes, `Game.Fight.cs`.
- Fixed: **Minimap on multi-level maps.** The minimap now switches to the level you are on, so your arrow should stay in the middle.
  For example on the mountain at the start.
- Accounts used on the server's own PC without a password can no longer be claimed by other players, whatever the spelling. Only the host can give them a password. Please update before hosting for others.
- New: internet mode. Start a server that anyone can join with "Internet eröffnen" in the launcher, `start.cmd -Internet`, or `--internet` on Linux. Login and game are encrypted and passwords are always required. Without this choice the server stays on your own PC. The guide covers ports, firewall, admins, backups and joining: docs/HOSTING.md (English) and docs/HOSTING.de.md (German). Tested with a test player only, not yet with the real game or players from other networks, so start small.
- New: the server runs on Linux without a window and without the game installed. Tested on Ubuntu 24.04.
- Second security review of accounts, login and network code, with stricter limits for guessing passwords, for what a single player can demand of the server, and for what is passed on to other players. If you host for others, please update.
- New: a start window. Double-click `launcher.cmd` to play on your own PC, open a LAN game or join one, without typing commands. The window is in German for now.

- CloudriseReborn is now public on GitHub, licensed under the AGPL-3.0.
- The project is now licensed under the AGPL-3.0. If you run a modified server for others, you have to share its source code too.

- Our Discord server is set up. New changelog entries are now posted here automatically.

- Der Server heißt jetzt CloudriseReborn: Projekt, EXE (`CloudriseReborn.exe`), Namensraum, Zertifikatsname, READMEs und die Vorgabe für Server- und Realmname (bisher „Localhost“). Die Umgebungsvariable für den Spielordner heißt `CLOUDRISE_CLIENT`. Spielstände bleiben unverändert. Ältere Einträge hier nennen noch die alten Namen.

- Der Selbsttest bricht gesperrte Handelsangebote durch Abstand und Abmelden ab. Er prüft für beide Figuren, dass ihre Gegenstände wieder frei und ihre Silberguthaben erhalten sind.
- Server und Konsolenbefehle koordinieren Zugriffe auf die Kontodatei über eine gemeinsame Sperrdatei. Nach einem Passwortwechsel sind ältere Tickets ungültig. Eine serverseitige Funktion legt neue Verwalterkonten an und erhält vorhandene Konten.
- Der lokale Befehl `--create-admin` legt neue Verwalterkonten an. Bei umgeleiteter Eingabe liest er das Passwort aus der Standardeingabe als UTF-8.
- Der Starter fragt den laufenden Server nach Betriebsart, Adresse und Ports. Dazu hält der Server eine lokale Statusdatei ohne Zugangsdaten offen und sperrt seinen Datenordner gegen einen zweiten Server. Kein zusätzlicher Netzwerkport.
- Der Selbsttest prüft die Bitte um Gruppenaufnahme samt Ablehnung und Annahme mit drei Spielern. Antworten ohne gültigen Wert lassen die Bitte offen.
- Lokale Kontoverwaltung über `--list-accounts`, `--grant-admin` und `--revoke-admin`. Die Liste zeigt Name, Rolle und Erstellungszeit. Das letzte Verwalterkonto behält seine Rolle.
- LAN erfordert jetzt ausdrücklich `start.cmd -Lan` oder `SoloServer.exe --lan`. Mit `lan: true` allein bleibt der Server lokal und verlangt ein Passwort. Das Startskript meldet abweichende Einstellungen eines bereits laufenden Servers.
- Spieler erscheinen bis 100 Meter und verschwinden jenseits von 120 Metern. Umgebungschat, Bewegungen und Kampfmeldungen zu Spielern folgen der Sichtweite. Beim Wiedersehen kommen Ausrüstung, Buffs, Tempo und laufende Kampfwerte mit. Auch Drehungen im Stand werden übertragen. Bei Sprüngen wird die Höhe nicht mehr über die Landung hinaus vorausberechnet. Nur im Selbsttest geprüft, darunter 50 gleichzeitige Testspieler auf einer Karte.
- Neue Charakternamen sind über alle Konten hinweg eindeutig. Bei einem belegten Namen meldet der Server den Fehler an den Client. Bestehende Figuren behalten ihre Namen. Nur im Selbsttest geprüft.
- Handel zwischen Spielern (`server/Trades.cs`): anfragen, annehmen, Gegenstände und Geld hineinlegen, sperren, bestätigen, abbrechen. Getauscht wird in einem Schritt, wenn beide denselben Stand bestätigt haben. Angebotene Gegenstände sind gesperrt, Kartenwechsel und Abmelden brechen ab. Am Client bestätigt: anfragen, annehmen, Gegenstand und Geld, sperren, bestätigen, Tausch. Abbrechen und Kartenwechsel nur im Selbsttest.
- Ziele, die der Server nicht prüfen kann (Gegenstand benutzen, Minispiel, Schritt mit nur der Karte), entfallen bei Quests mit Abgabe-NPC: Man nimmt sie an und gibt sie ab (363 Quests, Liste in `docs/QUESTS.md`). Geladen sind 3721, spielbar 3713. Nur im Selbsttest geprüft.
- Einstellungen in `data/server.json`: Name von Server und Realm, Ports, LAN, Passwörter, eigene Anmeldung, Zahl der Verbindungen, Raten für Erfahrung, Geld und Beute. Ohne die Datei gilt die bisherige Vorgabe.
  Vorlage mit Erklärungen: `server.example.json`. Tippfehler meldet der Server beim Start. Der Client zeigt den Servernamen im Fenstertitel und in der Charakterauswahl (bestätigt), den Realmnamen haben wir noch nirgends gesehen.
- **Konten mit Passwort.** Mit `-Lan` immer, sonst mit `-Konten`. `login.ps1` meldet sich verschlüsselt (TLS) an und bekommt ein Ticket, das einmal, drei Minuten lang und nur vom selben Rechner gilt.
  Gespeichert wird nur ein PBKDF2-Hash. Neue Spieler legen ihr Konto mit `-NeuesKonto` an. Am echten Client bestätigt: Anmeldung mit Passwort und Ticket, Abweisung ohne Ticket mit Meldung.
- Behoben: Die Regel „nur Fähigkeiten der eigenen Klasse“ hätte bei gewöhnlichen Spielern jeden Sprung abgelehnt (1000011). Am echten Client aufgefallen.
- **Schutz gegen böswillige Nachrichten.** Eine einzelne kleine Nachricht konnte den Server bisher beenden (endlos verschachtelte Objekte). Das und weitere Fälle sind behoben. Grenzen für Datenmenge, Nachrichten
  und Verbindungen, 15 Sekunden Zeit bis zur Anmeldung.
- **Der Server glaubt dem Client weniger:** Tempo, Entfernung zu NPCs, Fähigkeiten der eigenen Klasse, Menge im Chat. Testbefehle nur noch für Verwalter. Ohne Passwörter ist jeder Verwalter, dann steht nur „Regel: …“ im Protokoll.
- Behoben: Wer den Charakter wechselte, ohne den alten zu verlassen, konnte dessen Tasche mitnehmen. Ein Charakter lässt sich nicht mehr zweimal zugleich spielen und nicht löschen, solange er im Spiel ist.
- Speichern übersteht Absturz und Stromausfall, die vorige Fassung bleibt als `.bak`. Bei jedem Start entsteht eine Kopie in `data/backup`, die letzten zehn bleiben. `server.log` wird bei 50 MB beiseitegelegt.
- Der Selbsttest hat zwei Teile, die gleichzeitig laufen.
- Ziele, die der Server nicht prüfen kann (Gegenstand benutzen, Minispiel, Schritt mit nur der Karte), entfallen bei Quests mit Abgabe-NPC: Man nimmt sie an und gibt sie ab (333 Quests, Liste in `docs/QUESTS.md`). Ist sonst nichts zu tun und nennt der Text einen Kampf oder eine Instanz, bleibt die Quest weg (30). Geladen sind 3691, spielbar 3684. Nur im Selbsttest geprüft.
- Quests ganz ohne NPC, aber mit Zielen, werden geladen: Sie beginnen nach der Quest davor und enden von selbst, auch beim nächsten Eintritt für schon weiter gespielte Figuren. Geladen sind 3343 statt 2940, spielbar laut Selbsttest 3337. Nur im Selbsttest geprüft.
- Quests ohne Auftraggeber und ohne Vorgänger bietet jetzt der NPC an, der sie abnimmt (vorher begannen sie nie). Laut Selbsttest sind damit 2934 statt 1721 Quests spielbar. Nur im Selbsttest geprüft.
- Quests mit eigenem Ablauf: 516 sind neu geladen, dazu 6 gewöhnliche, deren Ort jetzt bekannt ist. Ein Schritt gilt als erfüllt, wenn man den genannten NPC anspricht oder den genannten Ort erreicht.
  Laut Selbsttest sind jetzt 1721 statt 1415 Quests spielbar, geladen sind 2940 statt 2418. Bestätigt an 3583 (NPC ansprechen) und 2573 (Ort erreichen).
- Nimmt der NPC eines Schritts die Quest auch ab, öffnet sich das Abgabefenster gleich nach dem Ansprechen.
- Höhen unter null im Wegenetz werden richtig gelesen. Auf Karten wie Jiangdu stehen Gegner und Questobjekte dadurch auf begehbarem Boden.
- Gruppen (`server/Teams.cs`): einladen, beitreten, austreten, entfernen, Leitung, Plätze, Einstellungen, Bereitschaft, Zeichen über Zielen, Standorte auf der Karte und Gruppenchat. Die Gruppe bleibt über Kartenwechsel und Abmelden bestehen, aber nicht über einen Neustart des Servers. Mitglieder in der Nähe teilen sich Geld, Erfahrung und Questzähler. Der Testspieler `Bot` nimmt Einladungen an. Mit zwei Clients bestätigt: Einladung, Gruppenfenster, Chat, Zeichen, Leitung, Kartenwechsel, Austritt.
- Servercode für Parallelarbeit geteilt: `Game` und `SelfTest` haben je Thema eine Datei, `Content` je Ausgabedatei eine Methode. Das Verhalten ist gleich geblieben. Der Selbsttest darf jetzt 60 statt 20 Sekunden dauern.
- `docs/PLAN.md`: Plan für alle kommenden Aufgaben. Werkzeug `nachrichten.js` zeigt die Nachrichten eines Client-Moduls.
- Aufladbare Fähigkeiten: Der Server zählt die Ladungen mit, lehnt ohne Ladung ab und stellt den Stand nach einem Kartenwechsel wieder her.
- Feste Regeln für jedes KI-Programm oben in `AGENTS.md`: erst lesen, immer committen. `QWEN.md` und `GEMINI.md` verweisen darauf.
- Buffs: 147 Fähigkeiten geben sie, mit Dauer, Stapeln und Anzeige. Schutz, Rüstung brechen, Angriff, Tempo, Heilung, Verlangsamen, Festhalten und Betäuben wirken. Testbefehl `!buff <Nummer>`.
- Schaden: Grundwert der Fähigkeit und Verteidigung der Gegner zählen jetzt mit, in der Reihenfolge der originalen Formel.
- Quests, die einem Räuber oder Tier etwas abnehmen lassen: Diese NPCs sind jetzt Gegner statt Figuren zum Anklicken.
- Qi und Klassenpunkte: Fähigkeiten kosten und geben, was in den Tabellen steht, beides erholt sich mit der Zeit. Heilende Fähigkeiten
  wirken auf einen selbst, das Ziel oder die Umgebung.
- Abklingzeiten: Der Server lehnt Fähigkeiten ab, die noch nicht bereit sind, und stellt laufende Abklingzeiten nach einem Kartenwechsel
  wieder her. Fähigkeiten mit Ladungen und Verkürzung durch Tempo fehlen noch.
- Bank: Auf jeder Karte mit Reisepunkt steht ein Lagerverwalter. Einlagern, abholen und sortieren bestätigt, bis zu acht Erweiterungen nur im
  Selbsttest. Zugriff nur beim Lagerverwalter. Inhalt wird gespeichert.
- Erfahrung und Stufen. Punkte je Stufe und Mindeststufe jeder Quest stammen aus dem Client, die Stufen reichen dort von 37 („Beginner 1“)
  bis 109. Quests und Gegner geben Erfahrung, Lebenspunkte und Angriff wachsen mit der Stufe, höhere Quests öffnen sich beim Aufstieg.
  Bestätigt: Anzeige der Belohnung, „XP received“, Balken, Animation beim Aufstieg. Wie viel es gibt, ist eine eigene Regel.
- Gegner haben die Stufe der Quest, die nach ihnen fragt, mit passenden Lebenspunkten und Schaden.
- Alte Charaktere bekommen die Erfahrung ihrer erledigten Quests einmal nachgetragen.
- Läden: Auf jeder Karte mit Reisepunkt stehen vier Händler (Waffen, Rüstung, Essen, Gemischtwaren) mit den Waren und Preisen aus den
  Client-Tabellen. Kaufen, verkaufen, zurückkaufen und die Symbole auf der Karte: bestätigt. Die Standorte sind eigene Werte.
- Chatbefehl `!stufe <1 bis 73>` zum Testen. `!gegner` stellt den Gegner jetzt vor die Figur statt immer nach Osten.
- Ausrüstung hat Werte, gezogen nach den Regeln und Tabellen des Clients. Daraus entstehen Lebenspunkte, Angriff, kritische Treffer und
  Schutz, und der Kampf rechnet damit. Wie die Werte umgerechnet werden, ist eine eigene Regel. Anzeige und Anlegen per Rechtsklick bestätigt.
- Lebenspunkte und Schaden der Gegner stammen aus der Client-Tabelle `fight_npc_prop`.
- Tasche: 47112 Gegenstände aus den Client-Tabellen. Bekommen, benutzen (Trank), Waffe ablegen und die Tasche mit einem Beutel von 24 auf
  32 Plätze erweitern: bestätigt. Verschieben, Stapeln, Teilen und Wegwerfen sind nur im Selbsttest geprüft.
- Questbelohnungen: Geld und Gegenstände, für 513 Quests stehen Gegenstände in den Tabellen. Bestätigt an Quest 3588.
  Der Betrag (500 Silber je Quest) ist ein eigener Wert.
- Sechs Ausrüstungssets. Umschalten bestätigt, Umbenennen ungeprüft.
- Besiegte Gegner geben Geld (bestätigt) und manchmal Gegenstände (nur im Selbsttest). Betrag und Häufigkeit sind eigene Werte.
- Chatbefehl `!item <Vorlage> [Anzahl]` zum Testen.
- Tasche, Geld und Sets werden mit dem Charakter gespeichert. Alte Speicherstände bekommen die Startausrüstung.
- Analyse: 58 große Client-Skripte fehlten bisher, weil sie im Client in Stücke geteilt sind. Jetzt lesbar, darunter Gegenstände,
  Gruppen und Housing.
- Schadenszahlen erscheinen, auch auf der eigenen Figur. Der Server schickte „immun“ statt „nicht immun“. Bestätigt.
- Gegner schlagen mit sichtbarer Bewegung zu. Bestätigt an einem Gegner. Jeder zehnte Treffer ist kritisch und macht 50 % mehr Schaden (eigene Werte).
- Gegner und Questobjekte stehen auf begehbaren Punkten aus dem Wegenetz des Clients, Gegner etwa 12 Meter vom NPC der Quest entfernt.
  Neun Karten haben kein lesbares Wegenetz, dort bleibt die Schätzung ohne Boden.
- 54 Karten ohne Umgebung im Client (Szene „test“ oder fehlender Ordner) und ihre 231 Quests sind entfernt. Dort war nur Himmel zu sehen.
  Es bleiben 2418 Quests, 1415 davon laut Selbsttest erreichbar, und 391 Gegner auf 55 Karten.
- Kampf: Figuren tragen die Startausrüstung samt Waffe, kennen alle Fähigkeiten ihrer Klasse auf Stufe 1 und haben sie in der Leiste.
  Der Server berechnet Treffer nach Form und Reichweite aus den Client-Tabellen. Gegner verlieren Lebenspunkte, sterben, kehren nach
  15 Sekunden zurück, verfolgen Angreifer und schlagen zurück. Bestätigt. Angriffswert, Lebenspunkte und Zeiten sind eigene Werte.
- Fällt eine Figur, steht sie nach 5 Sekunden am Reisepunkt der Karte wieder auf.
- Quests mit Gegnern: zunächst 2649 Quests, dazu 462 Gegner auf 64 Karten. Wer mitgekämpft hat,
  bekommt den Fortschritt. Standorte der Gegner sind geschätzt.
- Chatbefehl `!gegner <Vorlage>` stellt zum Testen einen Gegner vor die Figur.
- Questziele: Orte erreichen, Objekte benutzen und bestimmte NPCs ansprechen. Damit sind 2338 Quests geladen (vorher 1190), laut
  Selbsttest sind 1204 davon erreichbar. Bestätigt mit Quest 1137 (Objekt) und 1120 (Ort) auf Karte 2, einzeln geprüft ist sonst keine.
  Standorte der Objekte und Grenzen der Orte stehen nicht im Client und sind geschätzt, siehe `docs/STAND.md`.
- Teilfortschritt von Quests wird gespeichert. Alte Speicherstände bleiben lesbar.
- Mehrspieler: Spieler auf derselben Karte sehen einander mit richtigem Aussehen, Bewegungen und Chat (Umgebung, Karte, Welt,
  Flüstern). Aussehen, Umgebungschat und flüssige Bewegung am Client bestätigt, die anderen Kanäle nur im Selbsttest.
- Kennungen der Charaktere sind jetzt über alle Konten eindeutig. Alte Speicherstände werden beim Start angepasst, mit Sicherung.
- Meldet sich ein Charakter ein zweites Mal an, wird die erste Verbindung getrennt.
- LAN-Betrieb mit `start.cmd -Lan` (Server: `--lan`), Mitspieler mit `start.cmd -Server <Adresse> -Account <Name>`. Nur Adressen aus
  privaten Netzen. Vorgabe bleibt 127.0.0.1. Noch nicht mit einem zweiten PC geprüft.
- Alle Nachrichten an einen Client laufen durch eine Warteschlange. Vorher konnten sich Zeitabgleich und andere Nachrichten vermischen.
- Testspieler ohne Spielfenster: `SoloServer --bot --account <Name>` läuft am Startort im Kreis.
- 1190 Gesprächsquests auf 61 Karten samt ihrer 670 NPCs aus den Client-Tabellen geladen, vorher fünf. Laut Selbsttest sind
  577 davon erreichbar, die übrigen hängen an Vorgängern, die noch fehlen. Belohnungen gibt es noch nicht.
  Bestätigt mit Quest 921 auf Karte 14, die anderen sind einzeln nicht geprüft.
- Alle fünf Startquests (2932 bis 2936) am Client durchgespielt, die Folgequest 2955 beginnt von selbst. Bestätigt.
- Kartenwechsel mit `!karte 3` und zurück, gespeicherte Position nach einem Neustart und übersetzte NPC-Namen. Bestätigt.
- Chatbefehl `!npc <Vorlage>` bringt die Figur zu einem NPC, zum Testen.
- README auf Englisch (`README.md`) und Deutsch (`README.de.md`). Ziel ist ein Mehrspieler-Server, auch fürs LAN und Internet.
- `start.cmd` baut und startet alles in einem Schritt. Der Spielordner wird über Steam gefunden oder erfragt.
- Spieldaten liegen nicht mehr im Projekt. Der Server erzeugt sie beim ersten Start aus dem eigenen Client
  (`data/content`). Inhalt gegen die alten Dateien geprüft: gleich, nur die zwei geschätzten Objektplätze weichen um wenige Einheiten ab.
- README mit Anleitung für andere und Hinweis auf das inoffizielle Fanprojekt.
- Kartenwechsel: Der Server entfernt vorher alle Akteure (Rahmentyp 9). Vorher blieb die Figur an den alten Koordinaten und
  fiel vom Himmel.
- Befehl `!map <Nummer>` als zweite Schreibweise für `!karte`.
- Gespeicherte Position: beim Verlassen, beim Verbindungsabbruch und alle 30 Sekunden.
- Kartenwechsel über die Reisepunkte der Karte (Nachricht 262) und über Chatbefehle `!karte <Nummer>` und
  `!start`. Alle 334 Reisepunkte gelten als freigeschaltet. Nur im Selbsttest geprüft.
- NPCs und Quests erscheinen nur noch auf ihrer eigenen Karte.
- Analyse-Werkzeuge liegen jetzt im Projekt (`analyse/werkzeuge`).
- Projekt unter Git-Versionierung gestellt.
- `AGENTS.md`, `docs/` und dieses Changelog angelegt.

- Quests: Alle 6712 Quests des Clients nach benötigten Systemen gezählt (`analyse/quests-uebersicht.json`).
- NPCs stehen an den Orten aus den Zwischensequenzen statt an von Hand gewählten Stellen. NPC-Namen werden als
  übersetzbarer Text geschickt. Beides noch nicht bestätigt.
- Erste fünf Quests (2932 bis 2936) mit Dialog, Annahme, Fortschritt, Abgabe und Speicherung.
  2932 und 2933 bestätigt.
- Lauftempo von 600 auf 100 gesetzt (Prozentwert). Bestätigt.
- Graues Bild und fehlende Lebenspunkte behoben: Maximum (304) und Anteil (300) schicken. Bestätigt.
- Lesbare Listings aller Client-Skripte erzeugt (`analyse/skripte`).
- Eintritt in die Spielwelt auf Karte 5. Bestätigt.
- Charakter erstellen, auflisten, auswählen. Bestätigt.
- Erster Prototyp: Begrüßung, Verschlüsselung, Kompression, Anmeldung. Der Client verbindet sich über
  Umgebungsvariablen mit `127.0.0.1:8001`, ohne geänderte Client-Datei. Bestätigt.
