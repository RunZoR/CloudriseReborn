# Changelog

Neueste Einträge oben. „Bestätigt“ heißt: am echten Client gesehen.

## 2027-01-02

- Improved: **Quest marker checks** Automated tests now check where quest offers appear and when they disappear after acceptance.
  - QST-001 compares the positions and submaps in requested lists and checks updates during the opening quests.

- Improved: **Heroic Event checks** Automated tests now check shared progress after each enemy falls.
  - OPS-006 waits for each listed enemy to appear and checks both runs of the daily event with its regular goal.

- Improved: **Tested player limit** New servers now allow up to 300 simultaneous connections by default.
  - OPS-001: All eight half-hour local load tests finished without disconnects. Explicit limits still apply. The test does not predict internet performance.

## 2027-01-01

- Improved: **Longer multiplayer checks** Fifty simulated players stayed connected for half an hour while moving, trading and duelling.
  - OPS-001: Added an isolated load test with response times, process use and pending database changes. The player limit stays unchanged.

- Fixed: **The story goes on after An Ominous Message** The person who gives the next quest stands in the open now and can be talked to.
  - PRG-001: NPC 20049 (quests 844 and 5591) stood in the middle of a named area, where the waypoint net of maps 1 and 22 has a gap. Places taken from an area are now the nearest spot of the net. Export 148, no database step. Self-test only, W17 open.
- Fixed: **Story no longer stands still after a fight** Summoners get out of a fight again, so scenes and journeys of the story go on.
  - PRG-001: Buffs on a removed thing of the table `dummy` were never ended, so 1051029 to 1051031 went on casting 1054003 to 1054005. Walking beasts forget fallen targets and those more than 50 m from their master. Scene 116 and the journey to NPC 5615 after 2955 had waited for that. Self-test only, no export or database step, W11 and K18 open.
- Improved: **Quest objects appear when they are needed** Things you only need for a quest show up with its step and vanish after use.
  - PRG-001: Targets of TargetGear that nobody else needs, per player, also after giving up and after a new entry. Message 73 still names all of a map. Self-test only, W17 open.

- Improved: **Learn your skills step by step** New characters begin with their basic attacks and learn further skills by level and quests, as in the original.
  - `skillsByLevel` is true by default. Levels come from the client table for upgrades. Lower-level characters lose skills until they reach them, arranged bars stay. False in server.json keeps all skills from the start. The self-test uses the old rule except for its own checks. No export or storage change, self-test only, K55 open.

- Improved: **Server update checks.** The server retries a failed game data refresh on the next start.
  - OPS-005: The full integration self-test passed on retry after a dungeon boss reset check failed once.
- Improved: **More reliable spirit hunt and lesson checks**
  - OPS-006: The lantern test checks rewards and respawns after a controlled defeat. Lesson 36 targets the training figure by its NPC template. Server self-tests only, no export or storage change.

- Improved: **Cast and projectile diagnostics** The combat self-test reports cast and flight times separately.

- Improved: **Heart Demon dungeon guide** now documents the two finder difficulties.

- Improved: **Combat test notes** now include delays seen under load.
  Record intermittent lantern and lesson failures during integration.

- Improved: **Combat timing checks** now cover spells that travel after casting.
  Test instant and interrupted attacks alongside cast and flight times at two distances and two haste values.

- New: **Heroic Events** Public events open in the world on six maps, and everybody who helps with one is rewarded once a day.
  - EXP-004: 58 events of the client table areaquest, messages 108, 308, 10, 621, 513, 346, 453, 699, 194 and 676. Shared counters, joining midway, leaving and returning, a lost connection, expiry. Figures, places, times, chances and rewards are estimates, `events` in server.json. The daily activity of the events can be completed. `!event` for administrators. Map 32 and events without a visible figure are missing. Export 147, no database step, self-test group ereignisse, T14 open. The check of Shunwang's head no longer depends on how far away the head lands.

- New: **Companions for dungeons** In ten small dungeons you can take up to two figures of the story along, who protect, heal or fight beside you.
  - DNG-002: fourth value of 467 PlayerEnterDungens, values `player.Fightnpc` by 744. Three figures with eight roles in all from `fightnpc_list`, strength from `fight_npc_prop` up to the level of the dungeon. No loot, progress or place in the group, boss health by players only. New settings `dungeons.companions`, new self-test group helfer. The check of GRP-003 for a chest waits for a dungeon scene that has just begun. Export 146, no database step, self-test only, T07 open.

- New: **Find a replacement in a dungeon** When somebody leaves a group from the group search, its leader can look for a new member, and the last one of a group keeps the dungeon.
  - GRP-003: 467 ReplenishPlayer, third value of 528, group type 1 for the leader while a place is free. Small dungeons on normal and hard by `arena_queue.is_replenish`. No entry into a running boss fight, no reward for earlier bosses. Invited members are no longer refused as too small a group. New self-test group nachruecken. Export 145, no database step, self-test only, T36 open.

- Fixed: **No pigments from food** The kitchen no longer turns food into pigments, and this version of the game has no way to dye clothing.
  - DYE-001: pigment rows use treasure-fragment colours, not food categories, and are left out when matching; dishes unchanged. No dyeing window, message or look value in the installed client, the Chinese dyeing of April 2022 is not in it. No export or storage change, self-test only, T21 open.

- Improved: **A clearer plan for what comes next** Systems the original no longer had were taken off the list, and companions for dungeons come next.
  - TWR-001, EXP-003, EXP-005, EVT-003 and PET-002 closed, MNT-001 blocked, EVT-004, CMP-001 and GLD-002 trimmed. Evidence in docs/01-Project/Version-Scope.md. Documentation only.

- Improved: **Memory Box stays closed** The original had closed the Memory Box before this version of the game, so it is not part of this server.
  - TRM-001: closed in the Western version with 2.0 by its notes, entry hidden in the menu of the installed client. Notes of 2.1 unread, the PDF no longer loads. Quests 5004, 6605 and 5006 stay for now. Documentation only, T54 open.

- New: **The companion's pearl** Finishing the quest about companions now gives a pearl that brings a little more loot and speed.
  - PET-001: collection 1796 by quests 1123, 940, 626 and 5567, class 10 by level. Loot chance, sprint and automatic travel 5% each. Skills, feeding and energy were removed in version 2.0.5 and are not built, 189 and 527 are refused without a cost. Energy and looks stay. New self-test group begleiter. No export or database step, self-test only, T22 open.

- Improved: **Steadier checks before each update** The server's own test no longer reports faults that only came from a busy computer.
  - OPS-006: 64 pool threads kept ready in the self-test (delay at the start 2.4 s before, 43 ms after), `Setting` for values that each group changes for itself, waiting for events instead of fixed times, `Closes` after a logout. Changed checks still fail with the rules broken on purpose. No export or storage change.

- Fixed: **Exploring counts in the right places** Every named area now counts where it really lies, so more maps can be explored completely.
  - EXP-002: areas are found by layer, the cave of map 15 has a reach, shortened city names are recognized. Biographies 25, 34, 58 and 59 ask for their achievement now. Bound rewards waiting for room stay bound after a new login. Export 144, no database step, self-test only, T12 open.

## 2026-12-31

- New: **Fish book** Your catches and their weights now appear in the fish book, and the fishing equipment set gives its bonuses.
  - FSH-002: `Game.FishBook.cs`, custom values 744, weekly record by click, set values of EQP-051 (bait kept, second catch, shorter wait through property 887). Weights are estimates. No export or database step. Self-test only, check T19.

- Improved: **A plan for steadier tests** The checks that fail now and then on a busy computer are to be found and corrected together.
  - OPS-006 is on the task board. Documentation only, no server, export or storage change.

- Fixed: **A steadier check of a full bag** The server's own test of fishing no longer depends on which fish bites.
  - "Fishing: a full bag costs neither bait nor spot" failed when chance drew the same item twice, which rightly went onto its stack in the full bag. The first one is taken out before. Test only, no server, export or storage change.

- Fixed: **A steadier check of warmth** The server's own test no longer reports a fault when a busy computer looks away for a moment in a boss fight.
  - "Senses: everybody begins warm" looked every 50 ms for a value that lasts half a second. With all groups starting, it came after 1258 of 1500 allowed ms and up to 1054 ms passed between two looks. The check reads what the clients are told first now. Test only, no server, export or storage change.

- Improved: **Biographies ask for achievements** Some side stories now open only after you have earned the achievement they name.
  - BIO-001: biographies 47, 53, 77, 85 and 92 check theirs. One that cannot be earned on this server stays waived, worked out from the data. Running and finished biographies stay open. Export 143, no database step, self-test only, W21 open.

- Fixed: **A steadier check of threat** The server's own test no longer reports a fault when a busy computer starts a fight a moment late.
  - "Bedrohung: die Werte kommen nach" struck twice after fixed waits. With the clock of the fight 2.5 seconds late the old check fails and the new one passes: it waits for the first news before the second blow. Test only, no server, export or storage change.

- New: **Set bonuses** Wearing several pieces of the same equipment set now gives the bonus its description promises.
  - EQP-051: `Suites`, `suites.json` (66 sets, 1066 pieces, 44 passives), `Bag.OfSuites`, `Game.SuiteNews`. Average item level rounded down, `Bag.Most` respected, special effects as passives up to level 72, gathering and treasure maps included, `CheckHitEvent` for passives. Export 142, no database step. Self-test only, B13 open.

- New: **Fishing** Buy a rod and bait in Cloudrise, cast your line and stop the ring in time to catch fish.
  - FSH-001: programs of skill 50 and the rods, message 524, own spots with a weekly limit, water from the height data, shop 39. Chances, prices and places are estimates. Export 141, no database step, self-test only, T18 open.

- Fixed: **A steadier check of ground areas** The server's own test no longer reports a fault when a busy computer lets an area strike a moment late.
  - "A ground area samples its occupants at impact" waited a fixed 350 ms for a hit due after 200 ms. It waits for the hit now, up to two seconds, and then still checks that nobody else was struck. Test only, no server, export or storage change.

- New: **Collections** Books, curios and toys you find or get from quests are kept in the window for collections, and some biographies ask for them.
  - COL-001: `Collectibles`, `collections.json` (1227 entries), hidden places in `Content.Collectibles.cs`, messages 277, 558, 261 and 53, `Biographies.Allows` checks `LimitCollection`, `!collection`. Export 140, database step 27 (`character_collections`, `account_collections`). Self-test only, W72 open.

- Fixed: **Collected portraits kept** Players who come from the contributor's version keep the portraits and frames they had, now for all characters of their account.
  - The rest of pull request 7 is compared and joined. Portraits were built twice: main's stay, because unlocks count for the account and restrictions and starter images come from the client tables. What the other line kept under `honors` moves on entering (`Honors.OldPortraits`, `MovePortraits`), also a shown picture that was free there. A slow check of rifts may take 28 seconds. The check of the stolen soul allows the nearest place of the body. SOC-003, self-test only, no export or database change.

- Improved: **Switching equipment sets** Sets of equipment are no longer switched in a fight or while fallen and only take pieces your level allows.
  - EQP-005: check on message 127 and on set places. The plans of the gear planner stay in the client. Self-test only, T59 open, no export or database step.

- Improved: **Classes, bosses and dungeons** A contributor's work on class skills, boss fights, dungeons and new windows is now part of the server.
  - Pull request 7 joined. Portraits and the choice for grocers, movement of players and downloads stay as before. Fixed on the way: a player who is being moved can only go about that far, `trustPlayers` counts for nobody in internet mode, a kick from the window of the game master names its reason, quest places far below the fall limit of their map can be stayed at, and a boss without the programs no longer stands still for a minute after a skill that leaves an effect. Export 139, database step 26. Self-test only.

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

- New: **Shouts for your skills.** In the skill window you can write lines your character says by itself, for a skill, when it falls or when somebody joins your group.
  - K93, `addons/TeamShout`. The client still has the programs of the original server for it (450223 to 450226, 450234, 450235, 450241, 450242), they run here with what they asked for: text, names, list of skills (`Shouts`, `Fight.Shouts.cs`, `Game.Shouts.cs`, `Content.Shouts.cs`).
  - Six moments no program waits for come from the server: logging in and out, joining a group or a guild, and others doing so. `Teams.Grew`, `Guilds.Grew`. Lines carry `[teamshout]`, so everybody can hide them in the settings of the chat.
  - Export 134 (`shouts.json`, eight more buffs in `rows.bin`), saved among the settings of a character, no database step. Self-test only.
- Improved: **One way to hidden places.** Cores, stones and masters that lead to a hidden part of your story now ask whether you want to go there again.
  - Joined with main up to 584907c. Main and this line had both built the way to maps without a travel point. Kept is `Secluded`, which is for all quests, with `Story.Gates` of main. `!story` asks for one place after the other.
  - From main: time online for each character, scenes of the first classes for class 8, the order behind quests that are left out, moving things in pieces of 1 m. Export 133, database step 23. Self-test only.
- Fixed: **Nothing jumps over you.** Fast things that roll or fly across the arena now hit everybody they pass, not only those near the places where the server looked.
  - `Roam` strikes at every place between two of its steps, at least once per radius. Seen with the toads of 1041, 7 m a second and 1 m wide.
  - Joined with main up to d19c306: 1012 and 1041 for a server without programs are in `bosses/plain`, the main story plays through with the 41 known faults only (`hauptgeschichte`), A Yin and the others of 1041 wait at their own place (skill 4101140). Export 132, no database step. Self-test only.
- Improved: **Boss fights without programs** A server that runs without the skill programs of the game now has full fights in three more dungeons.
  - Joined with main up to ab17c9d. Its files for 1040, 1042 and 1049 are in `bosses/plain` and count where `enemies.programs` is off, the files in `bosses` count everywhere else. `rises` of those files is `breaks` here, because `rises` already meant something else.
  - Kept from main for every server: areas that are turned or shifted (`range_offset`), effects without an end go when the fight of their boss is over, the place of 13647 behind the last arena, and the fields of the three dungeons (`Fight.Rifts.cs`, `Fight.Senses.cs`, `Fight.Roaming.cs`).
  - Whoever is alone and sent to another platform is fetched after 12 seconds, not at once. Export 131, no database step. `SelfTest.Plain.cs`, self-test only.
- Improved: **Less traffic with many players.** Messages that wait leave together. With twenty players in a raid the server needs about a third less upload.
  - `Connection.Write`. Every frame was a packet of its own, and most of them are shorter than what a packet costs. Nothing waits longer than before, only what is in the queue already goes along.
  - Measured with 20 bots who run and strike without a pause on map 1048: 1091 to 710 kB a second over the loopback for all of them in both directions, a third of one processor core, 480 messages a second for each client. No export or storage change. Self-test and bots only.
- New: **Build dungeons of your own.** In the window of the game master you put bosses, enemies, walls, portals and chests where you stand, and play the result with your group.
  - W71, tab "Own dungeons", `!own` in the chat. `OwnDungeons`, `Game.Builder.cs` and `Fight.Lines.cs`. Asked for by a player who tests here. The original had nothing like it, and nothing changes for whoever does not use it.
  - A dungeon has parts. When all enemies of one have fallen and its switches are pulled its walls of light open, its portal and its chests appear, and the next begins. Groups can walk to and fro or come only when their part begins. It can begin empty on any map or with everything a dungeon has on this server.
  - Bosses and enemies are as strong as in their own dungeon at the chosen difficulty, a chest has the loot and the limits of its boss. No daily task, achievement or progress counts there.
  - "Entrance here" puts a portal with the name of the dungeon into the open world. Everybody can go in through it, each group into a copy of its own.
  - Each is one file in `data/dungeons`, which can be given to others. Whoever builds stands on a copy where nothing fights, every step is saved at once. A deleted one keeps its file with the ending `.removed`.
  - What the rules of the original dungeons ask for goes by `Instance.Book` now, which is 0 on such a copy. No export or storage change. Self-test only, the page was tried in Chrome.
- Fixed: **Reapers and Spellswords take their friends along.** A Reaper brings a fallen friend to his side and dives to a travel point of the map. A Spellsword brings whoever stands around her to her marker.
  - K91, K92, `Fight.Journeys.cs`. The big test of all skills left 26 without any effect. These three were missing, the others only need a state that test does not have, except for the merchant 1014014.
  - 1063012: bit 32 of `target_type` stands for fallen players. Effects found only those who stand. The fallen one lies at the new place for everybody (message 15) and still has to be raised.
  - 1063004: 262 comes with `true` when a Reaper picks a travel point. The server now begins 1063005 with the place, so its bar, its conditions and its three minutes of rest count. Before, any client that sent `true` was there at once.
  - 1033069 and 1053062: `BlinkToPositionWithBlackScreen` for players. Whoever is farther away than 100 m or gets the black picture changes the place like with a travel point.
  - Export 130 brings the row of 1063005. Without it a Reaper travels at once as before. Self-test only.
- Improved: **Every dungeon was walked to its end.** A bot played all dungeons and raids on every difficulty, defeated every boss and found the chest and the way out.
  - Two parts of the self-test that only run when asked for (`SelfTest.Rounds.cs`): `--selftest rundgang` walks through all 92 combinations of dungeon and difficulty in about two minutes, `--selftest kaempfe` fights all 330 fights with the programs and files of the bosses, all of them won. Both take maps behind a colon: `rundgang:1003,1028`.
  - They tell whether something hangs, such as a boss who never comes, a phase without an end or a way out that stays away. How hard a fight is and whether it is like the original they do not know.
- Fixed: **Whoever Madam Bei Li charms can dance free.** The window with the arrows opens, and a few rounds on the beat break her spell. Before, nobody could stop dancing.
  - Map 1048, D96, `Fight.Dance.cs`. The program of 3333283 calls two functions of `scripts/common/dance_beili.lua`, which only the original server had. The buff has no end of its own, so everybody stayed charmed and her deadly song could not be stopped.
  - 714 `MoreThanDance_beili.StartNewGameDance` starts it, the client counts the points itself and answers with 467 `OnPlayerDanceEnd`. Six points are enough (guessed). Whoever fails goes over to her side (3333284), as the journal says, and healers get a button to wake others (1314).
  - `Stage.Served` names what the programs ask of scripts of the original server. No export or storage change. Self-test only.
- Fixed: **The giant's slabs wait for him.** They no longer vanish just before the storm when a broken shell has held him up.
  - Map 2525, D87. A program gives them 80 seconds, and our bosses fall behind the recorded times by a broken shell. Those a program needs again (`shatters`) stay half as long again.
  - On extreme Yi Jiatuo really takes in his pools now, 15 % more damage for each (4210254 also asks for Mona, who is gone by then). Counters for achievements that a program keeps on the boss himself begin at 0 as well (4101283).
  - All 108 bosses of dungeons and raids were played on each of their difficulties, 330 fights against five players who strike without a pause and never fall. Every boss can be defeated. Only Cen Ying on hard and extreme stays out of reach when somebody destroys every sign.
- Improved: **Que Gui's doubles strike together with him.** They change places with him and attack when he does, and one that falls hurts everybody. Find the real one.
  - Map 1064, D93. The programs know him and the doubles as quegui_1, quegui_2 and so on and keep a list of nine places. 3007283 calls them, 3007289, 3007290, 3007292 and 3007293 send all to the edge or to the middle and give each double the buff that says which blow comes next, 3007288 sends them back. The blow of their death (3007284) is half as strong as in the table, our own choice.
  - A step that waits for a buff (`when`) and is done beside something else (`aside`) comes the moment the buff is there, also while its owner is busy.
- Improved: **The thralls protect their master.** As long as a Plague Thrall stands the Hundred-Eyed Envoy is hard to hurt.
  - Map 1040, D94. The program of 4101137 gives him 1364, 1365 or 1366 from a list, so the export had never taken these three along. The file names them now (`shelteredBy`), and he loses the one of a thrall that falls. How much they protect shows with the next export (129).
  - Counters for achievements in the programs begin at 0.
- Fixed: **Two attacks that never came.** The Silver Scorpion Envoy fires orbs from a ball of dark qi again, and Stone Faces send fire across the arena.
  - Maps 1010 and 2525, D95. The programs of 4104016 and 4101113 look for a ball and four faces by name and do nothing without them. Places nobody sees carry these names now (`unseen`), where they really stood is guessed.
- Fixed: **Nobody protects the last of three.** Once both slaves have fallen the Undead Daoist loses the protection that let nothing through.
  - Map 1010, D83. The protection (3002069, 3333313) goes to the weakest of the three every half minute and takes 99 % of the damage. Alone he was always the weakest. The fight has a second part now that begins without it. Found by playing every raid and dungeon boss on every difficulty.
- New: **Yuanji takes everybody into her mirror.** Half of you lose a phantom there. Strike those of the others, your own throws every blow back.
  - Map 1033, second boss, D91. 510 hides her, 512 takes the phantoms (12461 to 12468, one for each class), and with each that falls she loses health: from 70 % to 40 %, on hard and extreme twice, from 75 % and from 52.5 %. 511 brings everybody back, on hard and extreme with mirrors that repeat her beams. The numbers stand in the program of 3333154.
  - A boss can now step out of reach himself. A buff that holds somebody and makes him invulnerable drove itself out at once.
- Improved: **Mona strikes back.** The more of her servants stand, the more of your damage comes back to you.
  - Map 1028, D92. New field `thorns`, 2 % for each servant and at most 3 % of all health with one blow, both guessed. On extreme Yi Jiatuo takes in his pools (4210254).
- New: **Xingzhi plants four banners.** Once his vanguards have fallen, four banners hunt, draw, curse and burn the group until they are destroyed.
  - Map 1033, last boss, D90. 643 calls 13120 to 13123 around the middle, each uses its own skill (792, 794, 793, 861). The curse of the soul takes life for 40 seconds, and if the cursed one falls everybody else is hit. After the landing he has the curse and the beam himself (870, 694).
  - He leaves the ground at 80 % of his health, as the journal says, no longer after 38 seconds. Export 129 for the row of 643, no storage change. Self-test only.
- New: **Eight signs stand around Cen Ying.** Destroy the one that belongs to her blessing and she loses it. A wrong one gives her another.
  - Map 1050, D89. The program of 4003437 calls a sign (14169 to 14176) at each of the eight formation stones and gives her a blessing, on hard two at once. There each one also takes 40 % of the damage she suffers, so without the signs nobody could hurt her after the second change. Which sign belongs to which blessing stands in the file (`swaps`).
  - The programs look for the stones by their names. Their number is not known yet, so places no client hears of stand in for them (`unseen`). Players cannot travel from stone to stone yet, she can.
  - Three more functions for programs: `UnSetAllBindings` (somebody lets go of everybody), `IsInTriggers` and `IsJumping`. Self-test only.
- New: **The Heart Demon plays his three games.** He steals your soul, sends a claw after each of you, and calls a blood moon.
  - Map 1057, D84. One game after each quarter of his health, in the order of the dungeon journal. Soul: 4003570 (hard 4003735) leaves everybody one point of life while his body lies at the edge. Ten fragments fill Full Soul Power (4109371), then it finds back into the body. Claws: 4003571 gives everybody two skills for a minute. Concentration parries the claw, only Consciousness Ward helps against Baizu, who takes all health otherwise (14340460). Moon: four mutants (4003601, hard 4003666).
  - What the programs needed for it: `SetHP` for players, their body as property 6, the looks and the name of a player for his copy (`CloneEquips`, property 223 with the table the client makes of a player), and a helper called on behalf of a player hunts that one.
  - Helpers a program calls are as strong as those of a file. In raids they had the health of an ordinary dungeon.
  - Missing: the puddle each mutant leaves and what the moon takes from those outside. Self-test only.
- New: **Shunwang loses his head.** Interrupt his great spell and it falls off. Pick it up and carry it away from him while he bleeds.
  - Map 1049, D85. The program of 4101405 throws the head (13769) somewhere, he lies there for seven seconds, runs to it (4101403) and has it back when he lands on it. The part without a head begins and ends with buff 2036 (`untilWith`, `untilWithout`) in place of a guessed time. Whoever uses the head carries it (`carried`, buff 1802) and can throw it to somebody or put it down.
- New: **The giant's slabs rise as a ring.** Break one of the eight slabs that fall from the sky. Its gap is the only place the storm spares.
  - Map 2525, third boss, D87. 4101104 lets eight slabs (1487) fall, 4101105 raises those still whole half a minute later, and each blows everybody in its direction away. The programs count all eight, so a broken one stays hidden (`shatters`, buff 3324016) until the next fall gives it health again.
  - `Random` with two whole numbers gave a fraction to the programs, so names such as wanhuo_stone3 were looked up as wanhuo_stone3.0 and nobody was found. An enemy also answers for its place now (property 16), things that circle need it.
- Improved: **Tendrils grow where a seed falls.** The Rain Flower sends seeds to the branches beside her, and a new tendril grows on each empty one.
  - Map 1009, first boss, D88. The program of 4106022 needs two branches (1392) called zuoshou and youshou. They stand at her sides, where exactly is guessed. When a tendril falls its branch is free again (`clears`, buff 4109005). A phase that waits for helpers no longer counts those who only stand there (`idle`) or whom a program has yet to call (`by`).
  - Those who run at the group in the fight against Madam Bei Li (1048) come at the recorded time, 50.7 seconds and every 61.3 (1165). Its row comes with export 128.
- Fixed: **Bosses finish what they have begun.** Turning beams, storms and other long spells no longer break off after eight seconds.
  - A boss without `lasts` in its file went on after eight seconds and so ended the program of the skill. Now he waits for its end, up to two minutes, unless the next part of the fight begins. Recorded fights show the same gaps.
  - A rush strikes everybody on its way. Its box counted from where the boss was in the middle of it, so those in front of him were missed (4003692, 4003373, 4003291, 4003467 and others). D86.
  - Haocang (1034) ends his charges with Airstrike and Overcoming (4003193, 4003194).

- Improved: **The Undead Daoist fights with his two slaves.** Whoever his dark ball hits is hunted, and the Slave of Fire bursts into flames after three dark puddles.
  - His four skills were in the client all along (3002067 to 3002070), the old note said they were not. The programs of the three know each other by name, so the files give them their names. Charred Bones, protection, puddles and the skills of the Slave of Darkness come at recorded times. Map 1010, D83.
  - The same for Fei Chi, Shi Dao, Ismael, Huo Dou, Chiya and the Mistblade Demon beside Eyang: of Huo Dou and Chiya the healthier one gets angry when the other falls ten percent behind.
  - A program can aim a skill at somebody without turning the enemy to him (slot 3 of `SetTarget` and `GetTarget`), and let an enemy hunt somebody until it lets go (slot 4). The server knew only one target, so a protection for a friend reached nobody and a hunt ended after two seconds. `target` of a step can also be "of" and the number of a helper: whom that one goes for.
  - Recordings showed skills some files did not have: the Dark Plume Demon carries somebody away (4003351) and lies on the ground in his own way while his shell is broken (4003339, new field `breaks`), Tao Pianxian turns two beams around her (4109065) and her snakes send one each, the phantoms of map 1050 call warriors, Eyang strikes the ground (4003477). The names still missing are listed in Bosses. No storage change. Self-test only.

- New: **Helpers and enemies of dungeons use their own skills.** Spiders, priests, scorpions and many more fight as the dungeon book describes them, some burst when they fall.
  - The book names a skill of a helper or an ordinary enemy as "somebody: skill". The export now looks for that name in the same folder of the table `npcs` and joins the skill by its short name (`Content.AddBosses`). In the tables at hand that gives 81 of them skills of their own, before they had those any body can make. What the book calls the usual attack is their usual attack.
  - A skill for the moment of their death comes with the last blow, then they fall (`Combat.PartingOf`, `partings` in `combat.json`). Export 127, no storage change. Self-test only. D82.

- New: **Elixirs heal and strengthen.** The page Elixirs of the skill book has a healing elixir for everybody that fills up at a Dragonstar, and the items for the others fill them.
  - `Elixirs`, `Game.Elixirs.cs`, `Content.Elixirs.cs`. The supply is property 407, a use is message 85 with the collection of the elixir (17xx) and rests by message 454, the items name theirs in `Effect_medicine_charge`. What each does is a buff with a program of the client (10001 to 10053), which hears how strong it is (`GetMedicineBuffCoef` in `combat/extra_global_interface.share`).
  - The supply is kept among the preferences of a character, no storage change. Export 127, new file `elixirs.json`. Self-test only. W70.

- Improved: **The week's activities say what they are about.** The arenas, Battle of the Continents, Hidden Treasures, the Cloudrise Knight and five others show their description in the window.
  - The window takes the text from the first quest of an activity, and for those the server has nothing for it got none. They come as templates only, without a quest for the character and without a reward (`Activities.OnlyDescribed`). Export 127, no storage change. W65.

- Fixed: **Two bosses can be defeated again.** Tao Pianxian and the Firestarter Grave Guardian no longer stay out of reach for good, and her dreams follow the original.
  - The end of buff 4108082 gives her 4108083 at once. The file had put an ordinary part between them, in which nothing could hurt her for two minutes. Now the parts follow the programs, and her snakes (1291, 1292), eggs (1285) and ghouls (1296) have files of their own.
  - 1472 on map 2525 hid in the darkness (3333035, 3333025) and never came out of it. Without the fires, which are not built, it ends by the clock.
  - New fields of a boss file: `stacks`, `untilWithout`, `takes`, and `wakes` and `passes` in `seeks`. All 205 fights were played to the end by five bots with the programs of the client, these two were the only ones that hung. No storage change. D79.

- New: **Bosses curl up, block and change the place.** The Giant Frost Beast hibernates before its shell breaks, Devil's Bones moves between four platforms, Beiluo strikes back.
  - The programs of the client decide it, the files only give the buff that carries them: 2029, 2072, 4109375, 4109248, 4109312, 3333140, 1444. They hear now when a boss loses health or shell (properties 1458 and 284) and can set the shell (282, 284). What had stood in the steps as well is gone, so nothing comes twice: 4101185, 4101189, 4101211, 4101240, 4101369, 4101414, 1150.
  - A skill marked `instant_skill` that a program lets a boss use runs beside what he does. A part of a fight can end while he is busy. Self-test only. Export 126, no storage change. D80, D81.

- Fixed: **A breath of life stays a breath of life.** The Spring Plague General in map 1011 leaves everybody one point of health instead of killing the whole group.
  - An amount that a program puts into an effect without a property was added to a full blow (4201046, effect 620065). No export or storage change. D81.

- Improved: **Bosses keep the times of the original.** In most dungeons and raids they use their skills in the order and at the times of recorded fights.
  - First casts and repeats come from public warning files of 2021 and 2022 for the Captain's Assistant of the client, one for each difficulty, by one player (hkurosagi). Only their times are used, the files are not in the repository. 98 of 108 bosses have some, each step says `recorded` or `time guessed`.
  - Phases that turned out to follow the clock do so now: the lightning of 11267 after two minutes, horses and arrows of 331, frenzy of 378, sand and stones, the tremor of Wu Yeyu. A repeat is the average of what was measured, the original drew from groups of skills. Self-test only. No export or storage change. T51, T52.

- New: **Every boss has his own fight.** On the highest difficulty of the raids, and in Clash over Divine Waters, all bosses use their own skills now.
  - Without a file for its number and difficulty a boss falls back to a pattern, without a word. That was so on difficulty 6 of 1033, 1034, 1050, 1056 and 1057 and on 5 of 1007, 1016 and 1017. The second boss of 1040 is 11455 (Miemeng) since the export takes him from the dungeon book, his file still had the number of his minion 11454.
  - New files for 14923, 14909, 14891 and 14892. The self-test fails if a boss has no file on one of its difficulties. No export or storage change. T51, T52.

- New: **Ghosts, souls and a growing cold.** Horror of Huaixiu and Waves in a Tempest have the parts of the original fights.
  - Horror of Huaixiu (1007, 1008): her golden shell holds while her ghosts live, then she calls the souls from the middle of the place for a minute, loses a quarter of her health and takes twice as much. Twice, then she rages. Ghost 313, vampire 320, soul 323 and talisman 322 have files of their own.
  - Waves in a Tempest (1013, 1017): the shared cold from 70 % of his health on, thorns and a cold that grows from 40 % on, a blow that breaks the armour of the tank, frost when he gets up again on hard and extreme.
  - New fields of a boss file: `farFrom`, `rises`, `seeks`, `untilFallen`, `untilBroken`, `loses`. What asks for no move of a boss (helpers, buffs, warnings, `aside`) no longer waits until a long skill of his is over, in all fights.
  - A program can reach what its effect has put down (`GetAdditionDummy`, `GetAdditionNpc`), so the balls of the second boss of 1010 (4104012) jump at somebody instead of at himself.
  - The course follows the dungeon journal and public guides of 2021, times say `recorded` or `time guessed`. The lantern of 1007 on extreme is missing. Self-test only. Export 126, no storage change. D77, D78.

- Fixed: **A piece in several sets.** The tick beside a worn ring or weapon puts it into the other set of equipment, where it used to do the opposite.
  - The third value of message 231 says what the tick was before the click (`addons/Avatar/EquipSolution`), so false adds and true removes. The log of an evening showed seven clicks with false and nothing kept. Now tested over the wire (`Carrying`). No export or storage change. B51.

- Fixed: **The sword skill plays its scene.** When your great skill meets a broken golden body, you see your character call the sword, for about five seconds and with its own view.
  - The program of the great skill lets the player use the sword skill of his class only on the server (`effect/6630093` starts 1043119 for the Bard). The server did it, with its damage, but told nobody. It now sends frame 15 to everybody who sees him, himself included. That covers the sword skills of Spearmaster, Berserker, Bard, Summoner, Reaper, class 6 and class 10, and other skills only the server starts, such as the follow-up of the Berserker (1023005).
  - Which calls only the server makes is found in the programs themselves (`Lua.Sides.cs`): the server follows each function as a client would, where `IsServer` says no and `IsClient` yes. A skill the client starts by itself is not announced, or it would begin twice. 409 of 938 such calls are for the server alone.
  - The mark for the great skill is on the bar only (`ActionBar`, `Recommend`). Buff 4190, which also shook the screen and showed the skill in its middle, belongs to the Emperor's Sword and is not given any more. No export or storage change. Self-test only, K83.

- Fixed: **The practice friend comes along.** Trying out your skills on another map brings the posts and the friend to heal to where you stand.
  - `!tryout` stays on until `!tryout off`, but posts and friend stayed on the map where it had begun, and typing it again only told what was left. It sets them up again now (`SetUpTryout`) if the friend is not within 30 m. No export or storage change. Self-test only, K82.

- New: **Two switches in Chou Prison.** A gate keeps you from Li Xiaotang until both switches of the prison are pulled, and stronger patrols guard them.
  - `Barriers.cs` and `Game.Barriers.cs`: switch 364 and iron gate 365 are the client's, their places are the owner's (30 December 2026) and the stair into the round hall of the boss. While the gate is shut nobody gets past it (`HoldAtGate` sets him down in front of it), the boss cannot be hit and notices nobody (`Fight.Shut`). A switch takes two seconds and counts for the whole copy.
  - Three patrols of the client walk right beside the switches, on floors where nobody stood before. They have half as much health again, because the owner remembers them as harder. How much is a guess.
  - The portal after Zi Sanqian leads into the corridor in front of the gate, no longer behind the boss. `!boss`, `!again` and the window of the game master open the gate by themselves.
  - Export 125 (`Pieces`), no storage change. Without the pieces in the export there is no gate. Self-test only, D76.

- New: **Enemies on patrol.** In the dungeons groups of enemies walk their rounds as they did in the original, and whoever attacks one has the whole group against them.
  - The ways are the client's (`path_infos`): points, waiting times, in a circle or there and back. The export keeps them for each dungeon (`Rounds`). Who walked them it does not say, so the group that already stood where a way begins walks it. Only the script `shuiyuansu_pathall` names somebody, the spirits of water: 9012 and 9013 on five ways between the second and third boss of 1001.
  - `Fight.Patrols.cs`: a group walks in step at 1.5 m a second while a player is within 90 m, waits for whoever is behind, fights together, comes back to where the fight began and goes on. `enemies.stroll` turns it off. That a group fights together is what the owner remembers, not proven.
  - Patrols may begin 10 m from a boss instead of 18, so more of them have a group. 137 ways in 19 dungeons, 72 had one with the old distance.
  - Export 124, no storage change. Self-test only, D75.

- Improved: **Waking up in front of the palace.** After Wu Yeyu escapes in Yemo City everybody wakes up at the next part of the way, with the chest beside them.
  - The scene after her defeat (`cg_d55_02`) has two places now: `Wakes`, where whoever has watched or skipped it finds himself (`LiftTo`, no loading), and `Chest`, where her chest stands. From the owner's memory. The next scene, in front of the palace, begins right there. Her portal stays for whoever comes later.
  - The zone `texiao` stays hidden. The map hides it from the start, and shown its effects were a surface in the air at the last place that grew without end.
  - No export or storage change. Self-test only, D74.

- New: **The water of the Yin Spring.** In the last part of Yemo City the lake hurts whoever steps into it and washes off the rage of the last fight.
  - `Haunts` has a second place: the lake around the last fight of 1028. Whoever has his feet below its surface (5732 in `maps/d55/elems.xml`, the dry floor is 5740) carries 4210060. The client's program does the rest: a twentieth of the health and twenty stacks of the Five Clouds of Evil (4210061) each second. Wu Yeyu gives those with every blow, at a hundred the player loses his mind.
  - The dungeon journal says that only this water weakens them. The surface comes from the map of the client. The water is reachable inside the ring, 15 to 40 m from its middle. No export or storage change. Self-test only, D73.

- Fixed: **Checks that do not disturb each other.** The server's own test no longer reports faults that are none when everything is tested at once.
  - A complete run on Windows with export 123 passed 3786 of 3788 checks on 31 December (commit 4d0c9ab). Two deadly blows took a fifth of the health only, because the check of a first fight weakens all enemies to 5 % and every part shares the settings. Another part could put that back later on and leave it so until the end.
  - The weaker enemies now belong to that one fight (`OtherRules`, also for `damage`), and a check only puts back the setting it has changed (`Rule`). No change for players, export or storage. Self-test only.

- Improved: **Others run with fewer jerks.** Other players run evenly, forward, sideways and backward, and bosses keep up with somebody who runs away.
  - The main line up to b576877 is joined. Its way ahead on the ground (`Moved`, flag 8, the pace after each move) works together with ours: whether somebody stands on the ground still comes from the height, because the client names whole layers there (`Floor.Holds`), and heights stay five units below the layer. What is 1.4 times faster than running goes through the air.
  - What is said about a thing on the ground, such as the buff that gives an animal of a Summoner its body, goes to whoever sees its master (`_things`, `SeenWith`). Every skill of such a thing is told to the clients (`DummyAct.Casts`), also when a program orders it, and its table always has a direction.
  - No export or storage change. Self-test only.

- Fixed: **Self-rescue from the first second.** A Reaper who heals can raise themselves with a heart of the group even right after a boss fight has begun.
  - The hearts of a fight were only counted out at the next tick, up to a second later (`PoolOf`). A check failed on a busy computer because of it.
  - Six more checks no longer depend on the speed of the computer or on chance: zones on the ground count from the moment the boss begins and he does not strike in between, the blow with which a summoned animal leaps is a certain one (`forced_state` 1), because one in five is seen through and moves nobody, as in the original (`effect_do_result` in the client's `combat/server/combat_system`).
  - No export or storage change. Self-test only.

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

- Improved: **Pace of the original for the Heart Demon.** The bosses of both Flights from the Heart Demon attack at the times of the main line, with everything their skills do in the game.
  - The main line up to 621d6e3 is joined. Its sixteen encounter files for 1047 and 1064 replace ours and keep the button to struggle free (2405) with weaker webs for 14811.
  - Where the server has the program of a skill from the client, the program lays its places on the ground, moves the boss and gives the buffs itself. There `zones`, `cover` and `mark` of a step do nothing, and `damage: 0` beside `zones` does not weaken the skill. Without the program they work as in the main line.
  - `by` with `spawn` stays the skill that calls the helpers, `by` with `skill` is the kind of helper who uses it. Helpers who join in use the programs too.
  - Export 123, because both lines had used 122 for different content.

- Improved: **Titles in one place.** The titles your character has already earned are kept when you change to this version.
  - The main line up to c04712f is joined. Its titles replace ours: they can end, belong to a kind of body and also come from quests, and those of achievements go the same way (`GiveTitle`). What two versions of ours had saved with the settings moves to the bag on entering (`MoveTitles`). Portraits stay as they were.
  - Its new steps `mark`, `markLasts`, `idle` and `while` work in every encounter file. The four bosses of 1047 keep our files, which leave the webs on the ground and give the button to struggle free. Our own way of taking a player along (`Leap`) stays, with its list of what only the server starts, and passes its checks: the thrown sword (1033019), 1083018, the phantom (1063022) and 1083514.
  - Export 122.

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

- New: **Stones on the way to Mengdu.** On the way from the palace to Mengdu in Yemo City a red arrow and a red circle show where a stone comes down, and you have to get out of it.
  - Buff 4210116 of the client ("a target which can be stoned", only for map 1028) does all of it: the first stone after one to five seconds, then one every 30 seconds for each player. It takes a twentieth of the health within 3.3 m and throws down. The server gives it between the arrival and his place as long as Mengdu lives (`Fight.Haunts`). Where the original drew the line is not known, the owner remembers the whole way.
  - Export 121.

- Fixed: **The first part of Frostbitten Path.** You now arrive at the real beginning of the dungeon, with enemies on the way to Huang Chenshui.
  - Both beginnings, of 1001 and 1028, are the places where the owner stood (`Content.Routes`, `Starts`). Until now 1001 began beside the first boss, so there was no way for enemies.

- Improved: **Each boss has buttons for portals.** The game master chooses the boss a portal belongs to, and it counts for every difficulty.
  - Before it was always the boss closest as the crow flies. At the entrance of a dungeon that could be the last one. `!portal begin` now means the first who still stands, `!portal` the one beside you or the last who fell.

- Improved: **Square boss places.** A place can be a square of the size you type, turned like the ground the boss stands on.
  - `Arenas.Square` looks at everything one can walk to without passing a narrow spot. Remembered by the owner and built in: Huang Chenshui on his square platform of 36 m, Gua Dazhuang with 30 m around the middle of his clearing, Gui Langjun with 30 m. The first and the last are 1.5 times as large as their model.

- Fixed: **Bosses show their real level.** A boss has his level, his full health and a red bar again.
  - Since export 119 a boss carried property 1380 in the message with which it enters. The client reads nothing behind it there, so level, health and the number of bars were missing: "Mortal 1", an empty or grey bar. The message is again as in export 113, and what came later follows in up to three updates as soon as the enemy stands there (`World.Plate`), the doubtful one last but one, then level and health once more.
  - The check compares both parts with what the client of the test reads.

- New: **Walls drawn by hand.** The game master walks to the middle and the edge of a boss place, or to two corners and the side opposite, and the wall goes there.
  - `Arenas.Shape`, a circle or a rectangle that may stand at an angle, kept in `data/arena-shapes.json` by map and boss. Everything that asks for the place of a fight uses it: who is in, who is set back, how far a boss follows, where the wall stands.
  - 31 looks of the client to choose from for the wall, and none (`data/arena-look.txt`).

- Improved: **Numbers to type in.** Size, health and place of a boss can be typed into the window of the game master, with a comma as well.
  - Zi Sanqian and Mengdu begin at 1.5 times their size, Tongpi at 3. Places of 35 m (Zi Sanqian), 20 m (Tongpi, Li Xiaotang) and 40 m (Mengdu), all as the owner remembers them.

- Improved: **Guided tests wait longer.** After a loading screen the next step begins eight seconds later, not three.
  - A journey right after an arrival left the client in its loading screen for good.

- Fixed: **Bosses stay where they are.** The charge of a Spearmaster and a few other skills no longer push a boss across the arena, you run up to him instead.
  - The programs of 33 skills and effects ask for property 1380 (`prop_combat_immune_hitback`), and neither the client nor the server had it from bosses and posts to practise on. The original gives those skills another way for whoever cannot be moved: the charge 1013042 ends at the boss, and 1013058 leaves a spear in his place that 1013063 needs.
  - The test of all skills now has every passive of the last level, and sees to it that nothing moves a post. `GetRangeActors` tells a program of the things it has put there.

- Improved: **Files nobody has a description for.** Whoever repairs the server can look at a few bytes of one of the game's files to find out how it is built.
  - `bytes FROM COUNT TEXT` in `data/questions.txt`, at most 2048.

- New: **See what was in the chest.** When you open a chest of a dungeon, everything you found appears on the screen, one line after the other.
  - The client has a display of its own for this (message 170, `modules/drop/item_assort`, `addons/DropItemShow`): "Loot of ...", followed by the lines. The chests of its tables carry the names of their bosses. World bosses and bounties outside use it as well. Asked for by a player on export 113.

- Fixed: **Leave Map comes last.** The white portal in Yemo City that leads out no longer stands there from the start, and a click on it works.
  - NPC 80 was put on the map because quest 2995 asks for it, and nobody knew what to do with a click. It is the way out of the original, so it now stands behind the last boss of every dungeon and at the start instead of circle and portal. In Yemo City it has the place that quest names. In Yemo City it waits for the secret boss, and so do those who mourn there (5761, 5812 to 5814).

- Improved: **The plate over a boss.** Beside the name of a boss you see the equipment the fight is made for, a second name such as Demonsword Emissary, and how many bars of health are left.
  - Properties 317 (`prop_num_result_tpl_lv`), 46 and 47 (names before and behind), 44 (number of bars). A recording of the original shows 10 on practice and 50 on hard for Wu Yeyu, the same numbers as `lv_templates`. Three bars in dungeons and six in raids are estimates from three recordings.
  - The plate was grey, as if somebody else had tagged the boss. It asks for 86 (`prop_npc_valid_type`), 1 stands for everybody (GetKillRewardType in `client/actor_interface`). In the recordings it is red.

- Improved: **Goals with a bar and gifts.** In the list beside the map the ordinary enemies of a dungeon are counted in percent with a bar, and a small gift marks each goal with a chest.
  - `IsBar` and `RewardNpc` of the list (582), as a recording of the original shows them. Before it was "(60/60)" in broken lines.

- Fixed: **The phantom answers.** A Berserker who left a phantom behind can strike together with it again.
  - Skill 1023048 looks for the phantom (NPC 10000114) with `GetRangeActors`, which only told of players and enemies. It now tells a program of its own creatures as well.

- Improved: **What time it is in a dungeon.** The clock beside the small map tells the hour of the day everywhere, not only on maps that get dark.
  - Message 490 with the part of the day alone. Recordings of dungeons at 14:25, 13:19 and 21:07 show the very part our reckoning gives. The light of a dungeon stays the first one. `!light` lists the sets of light of a map and switches between them, for testing.

- Improved: **Questions to the game while it runs.** Whoever repairs the server can look at single lines of large files and at the ground of a map without stopping it.
  - `lines 2-20 WORD TEXT` and `ground MAP X Y FAR` in `data/questions.txt`, answers in `answers-live.json`.

- Improved: **Reaching the enemy.** The enemy you have chosen is hit even when it stands one step further away than your skill reaches.
  - The client lets a skill begin from 4 metres whose area is 3 metres deep and takes the player there, what it tells of his way comes later. The chosen target counts 60 units further away, an estimate of the main line. A skill without a chosen place counts from where its target stands (`new_skill` of the client), not from its player. `--selftest zauber` of the main line runs all 823 attacks from three distances with our programs.
- Fixed: **Animals leap, not their master.** When a called animal of the Summoner jumped at an enemy, the player was thrown there instead.
  - An effect that moves whoever starts it (addition 3 and 4) went by the player behind the animal. It broke when players began to be moved by effects as well, on the same day. The golden bird (`dummy` with skill 1054005) did it every few seconds. Seen by the owner on export 113.

- Fixed: **Skills that came to nothing.** A skill used shortly after a step or a leap no longer fails without a word.
  - The server took a skill back when its player had moved more than 80 units while casting. That was a guess: the client decides about it by itself and says so (461), 30 times in the log of the owner. Whoever was still on his way when he pressed the key lost the skill, seen with 1073005 after 1073006.

- Fixed: **What rains from the sky.** A big skill for a place on the ground now hits whoever stands there, also far away from you.
  - 1083029 of the Fox Mage and 1093015 of the archers put a thing five metres above the place. It used its own skill on the player who had called it, so only what stood beside him was hit. A thing meant for a place now knows that place (`Fight.Things`).

- Improved: **Trying out writes itself down.** The server notes what your skills do while you play, and you need not end it for that.
  - Every ten seconds, on leaving, and before another way of fighting begins. Each try has a file of its own in `data/tryout`. What programs start by themselves for a thing on the ground is no longer listed as refused.

- Improved: **Ending a try-out.** The short word many people type for it works as well now.
  - `!tryoff` is `!tryout off`. The owner typed it and was told that there is no such command.

- New: **A friend to practise on.** Somebody with little health stands beside you while you try out your class, so that you can heal, shield and raise him.
  - `!tryout` brings him, `!partner` calls him alone, `!partner fall` lets him fall and `!partner off` sends him away (`server/Game.Partner.cs`). For the clients he is a player in the looks of whoever called him, for the fight a member of that group. Nothing of him is saved.
  - He stays in the fight, has 35 percent health again 12 seconds after a heal, and carries state 1034110, which does nothing and can be driven out (`server/Fight.Patients.cs`). A sprint is no longer reported as refused by `!tryout`.

- Improved: **Your great skill lights up.** When the golden body of your enemy breaks, the skill that becomes stronger by it glows on your bar until the body is whole again.
  - Buff 4190 tells the client which skill of a class that is, such as Yin and Yang of the Bard. It was in no export, so nobody ever got it. Export 114. When the original server gave it is not in the client, the time between breaking and rising again is taken.

- Fixed: **How a Fox Mage stands as a fox.** In a fight she takes another pose while she has the nature of a fox, and she walks through the air when she floats.
  - The programs of these states change properties 26 and 27, the sets of moves in peace and in a fight. For players the server kept that to itself. Set 1025 has the same steps as 1023 and another pose for standing, set 1035 is for floating (1080001), set 1162 for a leap of the archers (class 8, 1090201). Her body stays the same, the row of the state has no other model.

- Fixed: **Two talents of the Spearmaster.** They did nothing, because the server did not know a calculation they need.
  - `math.modf` was missing in the library for the programs (`server/Lua.cs`). It stopped `combat/passive/1011002` and `combat/buff/1011040`, and four programs of enemies use it as well. Found by a run in which every class has all its talents at once.

- Fixed: **Logging in after a first start.** A server that had just read the game for the first time let nobody in, because it could not read its achievements.
  - `Achievements` read `achievements.json` as soon as the export asked for the name of a counter, and at that moment the file is not there yet. The export wrote an empty list, and every login of the same run stopped with a `TypeInitializationException`. It did not show where an older file lay in `data/content`.
  - The list now lies in a class of its own that is read with the first question for an achievement. Found by the trial run on the owner's PC with export 113.

- Improved: **Boxes for your way of fighting.** Boxes with equipment and the bosses of dungeons give something that suits your class and how you fight.
  - The client recommends most pieces for one kind of fighter (`recommend_mastery`, such as magical damage or healing), and players remember boxes that way. A piece that is new to the player comes next, as before. Pieces of enemies outside of dungeons and shared pieces of a raid that somebody else wins stay by class. No export or storage change.

- Improved: **Food at the food merchant.** Grocers no longer sell gems and stones or take crystals, because no merchant of the original did.
  - `gear.sellSupplies` in server.json brings them back. The crystals of hard dungeons wait for the window of the Arcane Codex, where the client says they are exchanged.

- Improved: **Only your own server starts.** Without the .NET SDK the launcher uses the server that is there and does not swap it for a download.
  - The releases hold the main line. `$source` in `get-server.ps1` names whose release to fetch, here none. The workflow that publishes releases only runs in the repository of the main line.

- New: **The window of the collections.** It shows how you stand with each faction, what you have collected and an overview of everything.
  - Properties 1057 and 1014 lock these pages and their entries in the menu, and nobody had set them. Reputation was counted since export 108. The Underworld Lantern can be dragged to a bar from there. The pages were opened with the scripts of the client against the server without an error.

- New: **Search for the dungeon of the day.** Its button in the window of activities finds a group for one of two dungeons by chance.
  - The entrance "a random small dungeon" (1069) and its search 165, kind 10 in `arena_queue`. It also fills up groups that search for one of the two. Export 113. `RandomDungeonInfo.Count` tells the window of the queue how many of four there were.

- Fixed: **A full list of activities.** The window with the daily and weekly activities really lists them now, and they no longer fill the list of your quests.
  - The client asks for the list only after it was told of a new day (`UpdateActivityDate`), so nothing ever filled it. It gets it on arrival, with a new level and at six, with every group it looks for. `Repeat` 2 is its own mark for quests that only show there. The icon of the window appears for everybody who has an activity. Found by running the scripts of the client against the server.

- New: **Achievements.** The window for achievements is there. Quests, places, bosses, crafting and much more count, also what you did before.
  - Message 339, properties 439, 440 and 1061, export 111. About 430 of the 1,640 listed ones count by themselves and 360 more add up others: quests, enemies, named places, whole dungeons, bosses named in a plain sentence, mounts, levels, homes, strengthening, crafting, gathering, duels and bounties. The others waited for scripts of the original server ("without being hit once") and stay open. Points, things and titles come from the table of the client. ACH-001.

- New: **Your best equipment.** The game says when your best item level rises and shows it on your card and in the dungeon queue. Leaders can ask for a least level.
  - The client asks for `Equip.PVEHistoryMaxEval` and `Equip.PVPHistoryMaxEval` in 28 and 16 places and never works them out itself. The server keeps the highest of both in the settings of the character and sends them with 744, a rise with the events `MaxEvalChange` and `MaxPVPEvalChange`. With them the sixth value of 425 and 269 counts, the least equipment of a listing. No export or storage change.

- Fixed: **Dead is dead.** After a deadly blow a player sometimes stood there without any health. Now he falls, or whoever guards him saves him.
  - The health of players is a share, and share minus damage missed 0 by a hair in about one of ten cases. Neither the fall nor the programs that prevent it (event 16, such as the tiger of the Summoner) noticed.

- New: **Portraits and titles.** Choose a portrait and a frame in the menu. Items that give a portrait or a title work, and everybody sees the title you wear.
  - Messages 4, 500 and 184, answered with 423, 461 and 242, properties 105, 175, 394 and 1049. The pictures of a class and the plain frames belong to everybody, which is a guess. Export 101 reads both tables and which items give what (`Effect_portrait`, `Effect_title`), so the merchants for coins sell them as well. SOC-003, TTL-001.

- Fixed: **The boost takes its rest.** The boost of a flying mount shares its rest of six seconds again.
  - Export 98 only wrote down the shared cooldowns of skills in the skill book, 29 of the boost (1000115, 1000118) was lost. A trial on the owner's PC found it.

- Fixed: **The song that heals all.** The long healing song of the Bard did nothing. It heals the whole group again and keeps healing for a while.
  - Skill 1043062, effect 6630029 with buff 1041062. Its time in the table is -1, which means that somebody else starts it, and no program of the client does. The server starts it now.

- Fixed: **Heals for one party.** In a raid some heals and helps reach only the five of the one they are meant for, as their descriptions say.
  - Effects with `target_relation` 6 and 7 (own five, five of the target) went to the whole raid or to every friend: 1063072, 1063075, 1053024, 1053025 and 1083512 among others.

- Improved: **A fairer test ground.** `!tryout` no longer complains about rolls, knockdowns, orders to animals and skills that only end a state.
  - All 420 skills of the eight classes were pressed once in both ways of fighting without a client. Except for those that need something first, such as a corpse or a phantom, each of them does something.

- Improved: **Other numbers in a duel.** Skills and passives the original made different between players are different in a duel now.
  - About 180 programs ask for it with `IsInPvpState` or property 24, change number 114 tells passives when it begins and ends.

- New: **Inside the enemy.** A Reaper can hide in the body of an enemy for five seconds. Nothing hurts him there, and when he comes out he reaps.
  - Skills 1063037 and 1063038. They tie one actor to another one (`SetBindMaster`, message 484), which only did something for the riders of bosses. The place of somebody who is tied follows the other one (`Fight.Ties`).

- New: **On the spear.** The Spearmaster takes his enemy along on his spear and throws him off again.
  - Skills 1012010 and 1012014. Bosses and whoever has a golden shell stay where they are, our own rule.

- New: **Riding together.** A Fox Mage in the shape of a fox can sit on the head of a friend, a wolf can carry somebody on his back. The other one is asked first.
  - Skill 1083522 and the menu of another player. The questions come from combat/yf_ride and zf_ride of the client, which the export takes along now (98). The same way a Fox Mage can ask a Summoner for the looks of her beast (skill 1083037).

- Fixed: **Gone in the smoke.** A Reaper can hide now. Whoever fights him alone lets go of him, and in his smoke the enemies are no longer angry with him.
  - Skill 1063003 with buff 1060001, buffs 1060030, 1060097 and 1060099. Hiding is effect 12 of a buff, taken from the main line. The threat list of a player is the enemies who are after him, it was always empty, so his smoke took no anger away. Export 98.

- Fixed: **Heals for everybody.** The big heal of the Bard also reaches the hurt friends around its target.
  - Skill 1043052 with effect 630586 asks for the five of the group it belongs to (`GetSquadOnlineMembersList`). The server did not know that and stopped the whole program. With passive 1473 only the own five of a raid are healed.

- Fixed: **The tiger keeps watch.** The tiger of a Summoner saves the friend it guards from one deadly blow, as long as the group has a green heart.
  - Skill 1001205, buff 1050056. It reads and changes the hearts itself (property 247) and only comes to help in a dungeon (`GetSceneType`).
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

- Fixed: **Even healers fall.** A healing Reaper goes on as a spirit for twelve seconds after a deadly blow and then falls. Before, every deadly blow gave him his whole health back.
  - Passive 14 asks before a death (event 16) with what kind of end it is, who does it, the damage and that it is meant. The last one was missing, so it filled the health and gave no buff 1060052. `Kill` lets a player fall now, for programs of the classes only (`Fight.LetFall`).

- Improved: **A borrowed life.** When a Fox Mage calls somebody back from death with her long cast, it lasts for half a minute and heals the friends around him.
  - Skill 1083506, buffs 1081026, 1081028 and 1081006. It raised people for good, and at once instead of after its bar.

- Improved: **Hearts for the whole group.** The green hearts beside the group show how many of you can still be raised in this fight, and a spirit can take one for himself.
  - The rule of the main line, one to three by the size of the group for each attempt. The panel stays while the gold heart rests: 245 and 246 only show the two halves of it (addons/RaidGrid, RaidGrid_LimitBreakSkill), the client counts the eight minutes by buff 1090045.

- Fixed: **The whole card.** The card of a player opens completely, also when nobody has chosen a colour for it.
  - `VisitingCard` of the client stops while it opens when `frame_color` is missing. Every card has the first colour from the start now.

- New: **Two are enough.** The game master chooses how many players the dungeon finder waits for, so a few friends can use it.
  - Switch in the tab with the dungeons for `finderPlayers`, which only the settings file had. As in the original it waits for 10 or 20.

- New: **It was over there.** A game master who remembers where a portal inside a dungeon stood puts it there, and where it leads as well.
  - `!portal`, `!portal begin`, `!portal off` and three buttons (`OwnPortals`, `data/portals.json`). The client has the shapes of these portals, their places were on the original server only.

- New: **A wall of light.** While a boss fights you see where his place ends, and it is only as large as his hall or platform.
  - The original drew eight pieces of `misc/special_wall509` around one of its bosses (combat/buff/3334324), message 469. How far the place reaches is measured on the ground (`Arenas`): up to the door, the bridge or the edge, 23 to 53 m, 35 m in the open. Before it was 55 m everywhere. Two buttons of the game master change it for one boss (`data/arenas.json`), `bosses.walls` hides the wall.

- New: **A fortune for the day.** Sign in once a day in a window that opens by itself, draw the fortune of the day and collect gifts for several days.
  - Addon ActivityRun, from shown level 15 on, the day begins at six (`Almanac`). The rules are those of the original, the amounts are estimates: one token and 500 silver a day, gifts for 3, 5, 7, 10 and 14 days. The merchant for the tokens is not there yet. Of the twelve fortunes only the one with more healing does something.

- Improved: **Still full after a break.** A meal, a potion and other long effects are still there when you log in again.
  - Everything that lasts a minute or longer, by `time_type` as in `combat_save_buffs` of the original (`Fight.Carried`). For most of them the time stands still while you are away.

- Fixed: **Still locked tomorrow.** Locks on items, the order of your sets and pieces in several sets are kept when the server starts again.
  - The tables of the database have no column for them, nor for the last meal and for waiting items that are bound. They lie with the settings of the character now (`Bag.Rest`), without a database step.

- New: **Chapter by chapter.** The window with the storyline shows the chapters of the story with your progress, and a finished chapter has a reward.
  - The client shows none before message 265, which was never sent. Rewards by 511 and 761 (`Chapters`), `chapters.json` in export 97. Chapters that ask for reputation or achievements cannot be finished yet.

- New: **What to do today.** The window with the bosses of the week lists the activities of the day, with their rewards and the way to them.
  - 467 `SendTableToClient`, answered by 714 `SetActivitiesTables`. The daily quests behind the list are not there yet, so nothing can be claimed.

- New: **One ring for two sets.** A piece of equipment can belong to several of your sets and comes along when you change them.
  - Property 417 and message 231 (`Bag.Sets`). Without 417 the list of sets beside a worn piece ended in an error of the client.

- Improved: **Sets in your order.** The list of your equipment sets can be sorted.
  - Message 337.

- New: **One sip at a time.** Potions and other items rest after you use them, and their icons show how long.
  - `cd` and `pub_cd` of the items, messages 450, 780 and 281 (`Items.Pause`). Uses per day or week are not counted yet.

- Fixed: **One rune at a time.** Runes, shadows and other stacks are used up one by one and come back after a while, so Summoners no longer run dry after a single skill.
  - `RemoveBuffByTID`, `RemoveBuffByUID` and `RemoveBuffByType` take one stack unless they are told another number, below 0 all (combat/combat_interface). The reason a buff ends with reached its program as 1, for good, instead of 0, taken: runes and shadows only return after 0. A Summoner in the test does 40 to 100 % more damage with the rotation of the developers.

- Fixed: **Taking turns.** Skills that belong together wait for each other, as they did in the original.
  - Shared cooldowns (`public_cd`, `skill_pub_cd_info`) and message 780, which was never sent. Passives change them through property 1394.

- Fixed: **No harm done.** A cast you break off no longer costs you its cooldown.
  - The cooldown and the time of a charge begin with a full bar (`Cooldowns.Filled`).

- Fixed: **Charged by hand.** Some strong skills have to be charged with other skills and no longer fill up by themselves.
  - A `charge_time` of -1 counted as half a second. Skills with charges keep their own cooldown as well.

- Fixed: **Yours to keep.** Runes, stances and marks of your class stay with you when you fall.
  - Only buffs with `die_clean` 1 end with their owner.

- New: **Company in a fight.** The phantoms of the Berserker, the flower of the Fox Mage and the doll of the Reaper stand where they are put and do their work.
  - `Fight.Creatures`: NPCs 10000114, 8186, 10000115 with buffs 1025022 and 1081002. Enemies cannot hurt them.

- New: **Sharp again.** A Warrior can put up a table that sharpens the weapons of the group.
  - NPC 17088, three seconds, buffs 1111007 and 1111067.

- Improved: **Nothing stops me.** Skills protect you while they run, if their description says so.
  - `duration_effects_type1` to 4 of a skill (`Stage.Lasts`).

- New: **Immune!** The word appears over the head of whoever cannot be stunned, pushed or slowed.
  - Message 33 with the reason of combat/module/buff, event 30 for programs.

- Fixed: **Friend or foe.** The skills of healing Summoners change with the target, healing for friends and harm for enemies.
  - Event 275 when property 185 changes, `AddPassiveSkill` and `RemovePassiveSkill` (59, 60) keep a taught passive as long as its teacher.

- Improved: **Seen on the post.** Stuns and other short effects stay on a practice post, so you can see them work.
  - `Fight.Practice.Endure` took them away within a second.

- Fixed: **Shield up.** Berserkers who protect take 6 % less damage behind a shield of their own.
  - Passive 1020090 has no program, its text is all there is.

- New: **What is left this week.** An icon beside the small map opens a window with the bosses you have beaten this week, and with goals of the season that have rewards.
  - Addon PracticeRouteNew. Icon by 714 ActivityIcons.SetIconVisible, click 118, beaten lines in property 458, goals by 744, rewards by 467 (`Agenda`). `agenda.json` in export 97. The tasks of the day in the same window are not there yet.

- New: **Right behind you.** "Follow" in the menu of a player lets you walk after a friend until you press a key.
  - 467 `OnFollowPlayer` of buff 2015. Begins within 10 m, ends beyond 30 m. The walking key ends it on the side of the client with message 96.

- New: **A friend of your own making.** Fox Mages catch a creature and call its spirit, which heals friends or harms enemies around it.
  - NPC 13265 in the shape of the caught one (`Fight.Beasts`): 1083012 catches, 1083011 calls, 1083036 dismisses, 1083013 sends it. Its waves come from buff 1080007 once passive 1082003 is there. Before, the call put a helper on the side of the boss.

- Fixed: **Nothing comes for free.** Skills use up the petals, blessings and other effects they need, so strong ones can no longer be pressed again and again.
  - `cost_buff_id` and `cost_buff_number` were never read (`Stage.PayInBuffs`). The client took them away on its side only.

- Improved: **Why not?** When a skill cannot begin because of its target, the game tells you the reason.
  - `Say` of a player's own program goes to him as message 378 on lines 59 to 69, in the language of his client.

- Fixed: **Measured by its health.** Skills that take a share of an enemy's health take the right amount.
  - `property1` 1001 counted as attack for enemies (1033006, 1083012).

- Fixed: **The heart of your class.** The display between health and energy shows again what your class has gathered: stars, notes, blades or the dragon.
  - `prop_switch_kp` (973) was never sent, so the client only showed the sign of the class there (addons/KpHUD, OnDefaultKPSwitch).

- New: **Day and night.** Some maps get dark for two hours twice a day, and the clock beside the small map tells when.
  - Message 402 names the set of lights of a map, 490 the values for the clock (`Daylight`). Without 402 the client got no set at all, which may be why Cloudrise was too bright. Names from the table areagroups, `lights.json` in export 97.

- New: **Your card.** Everybody has a figure and a background on the card, you can change yours, and a line about you is there for others to read.
  - `Cards`: messages 410, 251, 458, answers 651, 716, property 108. What was sold or earned in the original is not given out. `cards.json` in export 97.

- New: **Second thoughts.** You can give up a quest in the quest window and take it again later.
  - Message 397, answer 372. The client had shown the button all along because a 0 is a yes for it. Names of quests in the chat can be clicked (244), and the list beside the map knows where an enemy is (343).

- New: **Hidden or shown.** The small eyes in the character window hide parts of your outfit, and Fox Mages have ears and a tail again.
  - Messages 510, 147, 358 and 79, kept with the settings by their property (`Visible`). 126 and 127 were missing for everybody.

- New: **Under lock and key.** The lock in the bag protects an item from being sold or thrown away by mistake.
  - Messages 456 and 344, `mplock` of the item.

- New: **Let the dice decide.** `/roll` or `/roll 1 50` in the chat rolls a number that your whole group reads.
  - Message 105.

- New: **Try out your class.** Type `!tryout`, press every skill once and see which ones work.
  - Three posts, energy that fills up, a wounded player. What each skill did is counted where its effects land (`Fight.Tryout`) and written to `data/tryout`.

- Improved: **Blows as they were.** Focus, buffs and passives count in every blow and heal the way the original reckoned, and the numbers on the screen have their right colours.
  - Layers of the properties, `forced_state`, `temp_prop1`, `target_type`, conditions, `resource_recover_*` from `combat/compute_result_system` (`Might`, `Fight.Might`). Value 6 of message 348 is focus, it was always false. Heals tell all of their number and what was too much.

- New: **Stop right there.** Skills that break off what an enemy prepares do that now, and your group reads who it was.
  - `is_counter`, `counter_level`, gaps between `flaw_start_time` and `flaw_end_time` (`Fight.Counter`).

- Fixed: **Healers can heal.** One heal no longer empties the whole bar, and every class gets its energy back the way it did in the original.
  - Rhythm and conditions from `combat/recovery`, sizes from the costs (`Resources`). KP2 and KP3 are paid, gained and sent. Shields a boss gives himself count towards the blows that break them.

- New: **Quick hands.** Haste shortens your cooldowns, casts and lasting effects, and heals can be critical.
  - The four factors 244, 1366, 487 and 488 of the client, told by frame 10 and message 711, and the same number for the cooldowns of the server (`Fight.Haste`). Rows of the client say what goes by it.

- Fixed: **Every class has its basics.** Tanks hold their enemies again and healers get stronger with equipment made for them.
  - The passives of each way of fighting (`Groundwork`, combat/server/mastery) and what the equipment gives by the pieces worn (`Fight.Dress`). Export 97.

- Fixed: **Two chests, two keys.** The chest for a completed dungeon no longer stands inside that of the last boss.
  - 33 places, moved by 200 on export (`Content.WithChests`).

- Fixed: **Side stories on demand.** A game master can open any chapter of a biography to try it.
  - `!quest` with a quest of a biography lets that biography begin there (`Quests.State.Renew`).

- Fixed: **A clean first start.** Setting up a new server reads the dungeons again.
  - The export asked `Dungeons.Names`, and the class loads dungeons.json at the first touch, which is not written yet at that moment. The words stand in `Dungeons.Mode` now. Existing servers would have kept their old dungeons until the second start.

- Improved: **Real numbers.** Health, attack and healing come from your equipment the way they did in the original, so fights take as long as you remember.
  - 20 health for a point of constitution, 5 attack for one of attack, 2 for one of the main attribute, ratings by percent (`Stats` in Equips.cs). Measured by Chinese players, confirmed by `fight_npc_prop` and a recording. Enemies outside of dungeons follow the level of equipment their level stands for, world bosses of the last maps that of 195. Duels at 40 percent, critical hits at 160. Export 96.

- Fixed: **One armour, two meanings.** Many pieces give a tank or a healer something else than a damage dealer. That counts now, and changes with your way of fighting.
  - `prop_num_multi_*` and `prop_num_enchant_*` by `prop_mastery` and `mastery_templ.PropType`, up to now they gave nothing at all. Neither did enchantments for the main attribute.

- New: **An old raid, new again.** In the window of the game master equipment can count only as much as the dungeon asks for. Old bosses then show everything they can.
  - `dungeons.fitEquipment`, always so in story. The original had the property for it (1084, 331). Outfits begin at level 10 instead of 180 (`!gear`).

- Fixed: **Out of breath.** Boosting in flight needs its rest again before the next time.
  - A part of the merge of 2026-12-29 was lost: skills for sprint and mounts keep their own handling although programs run (`Stage.Cast`).

- Fixed: **Astral Essence selections** Your saved star map selections and names now load when you enter the world.

- Fixed: **Mastery changes** Switching paths now uses the new resource pool and keeps selected abilities on their own page.

- Fixed: **Quick revivals** A delayed defeat message can no longer reopen the revival window after you stand up.

## 2026-12-29

- New: **Blade Heart in boss fights** Your group can boost its critical chance without spending a revival.

- Improved: **As strong as they were.** Bosses in dungeons and raids last and hit as in the original, each difficulty made for its own level of equipment.
  - Health 60 times and blows a tenth per share of what `fight_npc_prop` and the pools of the equipment give for the level in `lv_templates`, measured in two recordings of the western version (`Fight.Blows.cs`). Tanks take 35 percent. The window of the game master still lowers the blows, `bosses.byDifficulty` false brings back the old way.

- Fixed: **Shared pain.** Blows that a group should share are shared by everybody they hit, and skills on very many enemies give each of them less, as in the original.
  - `shared_damage_min` of the effects, the client reckons with it as well (`get_share_num`).

- New: **The ground parts.** The boss of the Ruins of Nuowu has her whole fight now: winds, poisonous seeds, geysers, and the arena that splits into a clear and a dark half.
  - The programs of the client lay the 168 fields, the file of the fight says when. `target: home` lets a boss leap back to its place first, `strengths` also takes effects, `SetInvincibleLevel` makes invulnerable (`Buffs.Shelter`). The next part also begins at a share of her health, in the original only the clock counted.

- Improved: **Patient checks.** The automatic checks also pass on a computer that is busy with the game.
  - Each part of the self-test may take five minutes.

- New: **A bell on the map.** Click a place on the map, and everybody in your group sees and hears where you mean.
  - Message 377 was not answered. The answer is 601, which the server had used for the warnings of the fight monitor by mistake.

- Fixed: **Warnings reach the group.** What the fight monitor of one player warns of now appears for the others in the group as well.
  - `TEAM_ADDON_MESSAGE` is 113 (modules/team, `SetStub`), not 601.

- Fixed: **Second thoughts.** Whoever breaks off a cast does not hit any more, and everybody nearby sees that he has stopped.
  - The client reports it with message 461, which was not answered. It only counts before the launch, afterwards the client merely cuts the end of the movement short.

- New: **The true extreme.** Raids have their extreme form again, and what our window called extreme there now has its right name: easy, the form for practice.
  - The names come from `dungeon_process.szDifficultyText` (`Mode.Name`). The book of bosses leaves the extreme form of twelve dungeons out, it gets the bosses and fights of the closest one (`Mode.Like`). Export 95, unseen, see D62.

- Improved: **Harder means harder.** The easy form of a dungeon is weaker than normal, hard and extreme are stronger, each boss by the numbers of the game.
  - Ratios of `fight_npc_prop` between the levels of `lv_templates`. `bosses.byDifficulty` in server.json switches it off.

- Improved: **Two ways become one.** Progress, chests and stories of the main line now work together with the bosses, forms and helpers of our evenings.
  - Merge of the main line up to export 94, export 95. Its loot rules count, equipment of bosses is still bound and `dungeons.lootLimits` in server.json switches the limits per day and week off. `progress.gatherMinutes` is 0 now: enemies who come to you by themselves did not exist in the original. A biography takes the way there and back that quests take, so nobody gets stuck. Test cases of this line begin at 51, its task about the ladder of equipment is EQP-051.

- New: **The little fox.** A Fox Mage who turns into the fox looks like one now and has the three skills of that form, one of them to turn back.
  - Any buff that changes the body of a player or gives him a bar of its own does so now, as the common program of all buffs did on the original server (`combat/default/buff_default`, Transform and ActionBarChange): model 2, moves 224, bar 421 with its skills 423. Export 87 adds the bars (`skill_transform`) and their skills. Bosses who hand out such a bar profit too.

- Fixed: **Skills from the saddle.** A skill used on a mount or in another body works with the first press.
  - The client does not begin these by itself, it asks for them (message 112) and waits for the frame everybody gets. The message was not answered, 427 casts of one evening were lost that way. A right click ends every buff the client's table lets the player end.
  - The peers of the self-test for duels keep the frames of a fight as well now, so they see that the one who asks gets the same frame as the others.

- Fixed: **Healers cleanse again.** Skills that free an ally of harmful effects do that now, for every class.
  - Effects with the addition 9 drive out what `stack_lose_on_driven_out` of the buff allows, the program of the buff hears the reason 2 and event 35 follows.

- New: **Keep those two apart.** Shi Dao hits harder and heals as long as he stands beside Vixen Yuzao, so tank them away from each other.
  - The dungeon journal says that her rosemary heals and strengthens him. `strongerBeside` in the file of a fight, how near and how much is guessed.

- New: **More health for one boss.** The game master gives a single boss more or less health, also in the middle of the fight.
  - `data/bosshealth.json`, from a twentieth to a hundred times. The share it has lost stays.

- Fixed: **Symbols follow the way of fighting.** Whoever changes the way of fighting inside a group or a dungeon carries the right symbol at once.
  - The group window shows what was chosen for the group first (506), then property 7. Both follow a change now, and everybody nearby hears of it.

- Fixed: **Where you aim.** A skill set on a place on the ground happens at that place.
  - With a chosen place the client sends it first and the place of the player behind it. The programs got the second one.

- New: **Walk there by yourself.** Click a travel point on the map you are on, and your character walks or rides there. Any key for walking stops it, Alt+G goes on.
  - As the program of buff 10201 describes it. The client looks for the way itself (frame 14, way 1), `Game.Traffic` follows and sets a player down there who gets no further for four seconds. Other maps are still reached at once. `walkToTravelPoints` in server.json or the window of the game master switch it off.

- Fixed: **Masters in peace.** The masters on Cloudrise and other people of the story can no longer be attacked. They only fight whoever has come to them with a quest for it.
  - 22 enemies carry the name of somebody who stands on the same map in peace, and a single step of a single quest wants to fight them. The script of that quest called them, here `Game.Rivals` does while somebody with that step is on the map (`Quests.Npc.Rival`). They stand where the quest leads.

- New: **Buffs by name.** The window of the game master finds every buff by its name, gives it to you, your friends or your target, and takes it away again.
  - Export 86 writes `buffs.json` with the names and descriptions in the languages of the client. `!buff NAME` lists the numbers in the chat, `!buff ID SECONDS` and `!buff ID off` are new. Those no skill gives work as well.

- New: **As large as you remember.** The game master makes a boss or an NPC larger or smaller with two buttons, and everybody sees it at once.
  - The tables of the client do not say how large anything was: `prop_base_scale_range` is known by name only, so the entry about sizes below was wrong about its source. `data/sizes.json` keeps what is set, Tongpi and Zhi Fengbiao begin larger.

- Fixed: **Quick casts look quick.** When a passive or a buff makes a skill faster, cheaper or ready at once, the game shows it too, such as Black River after Autumn Water.
  - Messages 523 (changes of a row for one actor) and 711 (casting haste), `Fight.Rows`. Others see the shorter cast as well. `shareRows` in server.json switches it off.

- Fixed: **Out of the games again.** The snowball fight and the fight of the ducks hold nobody any more, and their button to leave works.
  - The maps 2018 and 2547 open the windows of these games. They are no travel goals now, 163 leads back to where one was before, a login does not end there.

- Fixed: **Golden shells mend.** The shell of a boss comes back after eight seconds even when he is stunned meanwhile, and practice posts fall over as well.

- Fixed: **One fall is enough.** Whoever falls below the world lies where the ground was, and is not thrown back again and again.
  - The sky far below an island counted as ground. The last steps the client still reports of its fall count as one with it.

- Fixed: **Tongpi waits his turn.** In Chou Prison and two raids the hidden boss only comes when the one at the same place has fallen.

- Fixed: **An eye in the sky.** The Destroyer's Eye hangs above the nest of the Niao Minion instead of sticking in the ground, and its light falls on you from there.
  - `height` in a boss file. Ten metres follow from its light: 2 m wide by the effect, 0.2 per metre by the program.

- Fixed: **The window for private talks shows them.** What you whisper and hear appears in the window of its own.
  - Message 169 has the line in the second place, the function of the client leaves the first one alone.

- Improved: **Answers without a restart.** Whoever helps building can ask for tables of the game while the server runs.
  - A change of data/questions.txt is answered in data/content/answers-live.json a little later.

- Fixed: **The button to struggle free reaches everybody.** What all players of a boss fight carry now also reaches those who join later or have been raised.
  - Only whoever had struck the Spiny Spider first got it. Buffs of a boss file (`gives`) without an end are handed out once a second to whoever lacks them.

- Fixed: **As large as they were.** Bosses, monsters and things that skills call are drawn in the size the game gives them, no longer all in that of their model.
  - The client only knows the model, the size came from the server (`prop_base_scale_range` of the NPC table, property 216). Export 85, `Npc.Scale`. The bodies that blows hit grow along. Suspected by two players who knew the original, the numbers have not been seen yet.

- Fixed: **Gathering ends when it ends.** The bar goes away as soon as you are done or walk off, and what you have gathered is gone until it has grown again.
  - Message 544 has to say true or false, a zero leaves the bar standing. 255 is the client calling it off. The node goes for this one player and comes back after `crafting.regrowSeconds`. The same bar opens chests.

- Fixed: **One after another in Yemo City.** The three last bosses come one after the other instead of all at once, and the royal family only appears after the fight.
  - The programs of the client call them sboss1 to sboss3 and those who watch act_sboss, guides speak of three fights in a row. On extreme the next one stands at the side and joins in. `place` in a boss file puts a helper at an exact spot.

- New: **Boss fights close their doors.** Once a boss fights, everybody near it stays in the fight, nobody walks in or out, and only your group can raise you.
  - Our own rule for raids and dungeons, 55 m around the boss (`Fight.Arena`), as two players remember the original. The buttons to get up alone are off until the fight is over.

- New: **Strength in company.** Each class in your group makes everybody a little stronger, and the signs over the group window light up.
  - Buffs 1556 to 1561, who gives what comes from the client's group window. More health and more healing by buffs count now, so the pill of the cauldron does what it says.

- Fixed: **Spells find their target.** Skills that burst around the target hit it again when you stand far away from it.
  - The aim in the message of the client is the place of the caster for these skills. The server took it for the middle of the area, so a Summoner 18 m away hit nothing.

- Fixed: **Quick casts keep their hits.** Pressing the next skill early no longer swallows the last hits of the one before.
  - The server lets time pass by the two starts the client reports, at most a second, instead of by the arrival of the messages.

- Fixed: **Skills that leap.** Skills whose program moves you do so now, such as the second press of Desert Ice.

- Fixed: **The right skills on the mouse.** Both mouse buttons begin with the attacks of your class, and more skills lie on the bars.
  - Some classes had Blade Heart there, whose skill rests for eight minutes. What an older version has put there is replaced, what you have chosen yourself stays.

- Fixed: **Marks on the ground.** The leader of a group can place the numbered marks again.
  - Skill 8 belongs to everybody now, before the client refused it as not learned.

- Fixed: **No walking on the sky.** Whoever falls below the map dies there and lies where the ground was last.

- Fixed: **Gear score over the name.** Other players show their gear score instead of 0.

- Fixed: **Fast flight lasts.** The sprint in the air goes on until the breath is used up.
  - The program asks every moment whether the player moves (properties 1322 and 1321), the server never told it.

- Fixed: **Friends have legs.** Other players walk and run on the ground instead of gliding in the pose for flying.

- New: **Beasts of the Summoner.** The tiger fights and the healing spirit heals, both follow their master.
  - `Fight.Beasts`, buffs 1050041 and 1050042. How they walk and choose is our own.

- Fixed: **Flying blades.** Skills that send out several blades or arrows in a fan do so now, such as the spinning sword of the Angry Wild Spectre.

- Fixed: **Ghosts take steps.** Enemies that rise from the ground walk afterwards instead of jumping from place to place.

- Fixed: **Hops for the others.** The jumps of Gua Dazhuang go for somebody else than the tank.
  - New target `other` in boss files.

- New: **A window for private talks.** Whispers open in the window of the client as well, and the channels for languages and beginners work.

- Improved: **Portals where the boss fell.** The way on opens right beside the defeated boss, and the chat says so.
  - The chests of two bosses at one place stand apart now.

- New: **Company on the way in raids.** Groups of enemies stand where the patrols of three raids begin.
  - 1009, 1021 and 1057. The map itself gives no way there.

- Fixed: **More merchants open their shop.** Merchants with a shop of their own number answer again, such as the food trader Mu Wei.

- Improved: **Whole tables on request.** Whoever helps building can ask for a table as a whole and for the text of files.
  - `TABLE *` and `text TEXT` in data/questions.txt, see docs/TOOLS.md. Answers of the guided test go into a second file when the first one cannot be written.

- Fixed: **Enemies walk again.** Bosses, helpers and monsters no longer jump from place to place while they follow you.
  - The client counts heights in layers of 10 units and lets an enemy walk only inside the layers of the floor. The server put them 12 units below it, which left the lowest layer wherever the floor is thin. Now every height lies in the highest layer (`Floor.Stand`). Found in the video of a player. Checked against the client's data for all enemies of four dungeons, not seen in the real client yet, see K12 and D08.

- Fixed: **Bosses stay in their arena.** Charges and leaps now end where the ground ends, and dungeon bosses follow you farther before they give up.
  - `Walkways.Clear`, 60 m for dungeon bosses. Reported for Blight Beast (11262), whose charge led 45 m past the wall and below the map.

- Fixed: **Sweeping beams hit.** The beam of the Blackstone Destroyer and of other bosses that turn now hits whoever it passes.
  - The server turned the boss at once and told nobody. It now turns over the time the program gives and sends frame 18. The pieces of armour that should fall in this fight are still missing.

- Fixed: **Deadly attacks are deadly.** Attacks that take a share of your health, such as the stab of Ismael, now do so however good your equipment is.
  - Property 1001 is `TARGET_HP_MAX` in the client's scripts. 16 hits in the tables take at least five times the whole health, a kill. The stab of Ismael took a tenth before.

- Fixed: **Stacks count from the start.** An effect that comes with several stacks at once now does so for your skills as well, such as the instant Black River of the Bard.
  - The client calls `OnStackNumChanged` with 0 and the first number, the server did not.

- Improved: **Warnings of bosses on request.** The large lines that say what to do are hidden now, `!warnings on` or a button of the game master shows them to you.
  - For each character, `enemies.warnings` sets what counts for everybody who has not chosen.

- Improved: **Better questions to the game data.** Whoever helps building can now search the tables of the game for a text.
  - `npcs ~TEXT` in data/questions.txt gives the rows that contain it, at most 200.

- Fixed: **Gems stay after a restart.** Some pieces lost their gems and their strength when the server started again, now they keep both.
  - Pieces for which the tables have no values of their own were loaded without the columns behind them. The check for it failed with the content of export 84.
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

- New: **Buttons for the game master.** Whoever runs the server gets a page that equips players, starts a dungeon together, travels, heals and begins a boss again.
  It stands next to the shop management (`/master`), only on the server's own computer and only with its key. `!master`, `gamemaster.cmd` or the launcher opens it. English and German, names as the game shows them. In Chrome and Edge it can stay above the game. It shows the health and phase of the bosses and runs the guided test. A command that needs more than ten seconds answers in the chat. Export 75 adds the names of dungeons and travel points. Played with two simulated players and a real browser, not beside the real game yet.

- New: **Relaxed rules for a test evening.** The owner can let the rules against cheating only take notes, so that they do not stop a friend by mistake.
  `trustPlayers` in server.json or "Rules for players" in the window of the game master until the server stops. The window says when a rule has stopped somebody, and why. Strict stays the default.

- New: **Ready in one step.** `!ready` gives a new character level 73, a complete outfit, potions, silver and flying, `!gear` only the outfit.
  15 pieces of one level (180 to 285) for the class and the chosen way of fighting (`Outfits`). What was worn goes into the bag.

- New: **Into a dungeon together.** `!together` forms one group of everybody online and takes all of you into the same dungeon, `!again` begins it anew at the same boss.
  `!safe` keeps a player from falling, `!strength` and `enemies.damage` in server.json set how hard enemies hit, so that two players can look at the large dungeons.

- Improved: **Joining finds the game.** Players who join the server of somebody else no longer have to look for their game folder.
  `find-game.ps1` reads the Steam libraries as the server does, and the folder that worked is kept. In a folder without the server the launcher begins with "Join".

- Improved: **Online play without router settings.** With Tailscale on both computers the invitation of the launcher already has the right address in it.
  The field for the internet address takes the address of the Tailscale adapter. Two simulated players went through an evening over login.ps1 and tunnel.ps1 with answers of 70 to 700 ms: chat, group, trade, a dungeon with a boss, a lost connection and a second login. Not tried between two real PCs yet.

- Fixed: **Ground hazards of bosses hurt.** Pools, flames and shadows that a boss leaves on the ground now hit everybody who stands in them.
  What an enemy put on the ground counted as standing on no map, so its area never met anybody. Client verification pending.

- Fixed: **Effects start at the marked player.** When a boss puts something on a player, it now bursts around that player instead of around the boss.
  An effect that a buff starts has the carrier of the buff as its middle and whoever gave the buff as its author. Message 151 names the carrier. Client verification pending.

- New: **More boss mechanics.** Officers leave cores behind, mushrooms explode in the fire wave, and phantoms, trials, cocoons and a tiger join their fights.
  Twelve helpers have encounter files of their own. New fields: `also`, `airy`, `protects`, `guardedBy`, `becomes`, `falls`, `last`, `dying`, a phase `by` a skill, and steps with `modes`, `when`, `turns`, `noted` and `last`. Helpers far from every player no longer vanish while their boss fights. Client verification pending.

- New: **Learn skills one by one.** The owner can let the skills of a class come with your level and some quests, as in the original.
  `skillsByLevel` in server.json, off by default, or `!skills level` until the server stops. The levels are those of the client's table for upgrades. A new character begins with 3 to 5 skills, new ones go onto bars nobody has arranged yet. Client verification pending.

- Improved: **New skill levels are shown.** When a skill reaches a new level, the game now shows its light, sound and icon.
  The client only does that if messages 537 and 284 name the level before the list changes. After a jump over many levels it stays quiet. Client verification pending.

- New: **The story goes on everywhere.** When a quest continues at a place no road leads to, the game now asks whether to take you there, and later back again.
  37 maps such as visions, memories and hidden caves had no travel point, so 108 quests of each class ended in a dead end and 680 more behind them were out of reach. The client's own window for a change of scene (656 with the tag `scene`) asks after accepting. `!story` asks again, `!leave` leads back, and talking to the giver works too. Client verification pending. Checked on 2026-12-29 with simulated players of all ten classes: level 73 and more than 2100 quests each, only those inside dungeons for groups were left over.

- New: **Jump to a quest.** Administrators can type `!quest ID`: everything before it counts as done and they stand in front of whoever gives it.

- Improved: **Boss equipment is bound.** Equipment from the bosses of dungeons now belongs to whoever gets it, stones and materials can still be passed on.
  A recording of the original shows that pieces of a raid boss bind when obtained. `gear.bindBossLoot` in server.json turns it off. Bound loot keeps this while it waits for room, also in the save. Client verification pending.

- Improved: **Boss health follows your group.** The more of you enter a dungeon, the more health its bosses have, as in the original.
  60 times the health the client's table gives a fighter of that level for each player on the copy, counted from one (`Fight.Fit`). Before, it was fixed for the smallest group the game names. A recording of the original shows 61 for each of ten players. During a fight it only grows. Helpers grow along. Client verification pending.

## 2026-12-28

- Fixed: **Loot of dungeon bosses.** Every boss now leaves what the game lists for it, with equipment in raids and stones for strengthening in most dungeons.
  Export 74 reads the owner of each list from the book of bosses. Amounts are a rule of ours, `bosses` in `data/loot.json`. Bosses who fight together leave one loot, the dungeon adds its own at the end, and a hidden boss comes only once when two fall at the same time. Client verification pending.

- New: **Defeat a boss at once.** Administrators can type `!slay` to try what comes after a fight.

- New: **Bosses of all dungeons.** Almost every boss now uses its own skills in order, calls its helpers, changes phases and warns before dangerous moves.
  198 encounter files for 100 of 104 dungeon bosses, 40 with times from recorded fights. New fields: `combo`, `far`, `stays`, `strengths`, `names`, `values`, `waits`, `aside`, `effect`, `gives`, `ends`, `health`, `named`. Client verification pending.

- New: **Hidden last bosses.** Twelve bosses that were missing now appear, some of them only after the others have fallen.
  Han Yi, Mosheng Sword, the second form of Wu Yeyu and others. Client verification pending.

- New: **Buttons for special moves.** Some bosses now lend you a skill of your own, such as tearing off the webs of the Spiny Spider.
  Message 714 calls `SHORTCUTS.SetSpecialShortcuts`. Client verification pending.

- New: **Breaking friends out of ice.** Ice and cocoons around a player now break when the others destroy them, or when the player struggles free.
  A hold without an end of its own ends after eight seconds.

- New: **Blade Heart in dungeons.** Skills such as Power of Melody now strengthen the whole group for half a minute, once every eight minutes.
  They only work in dungeons, as the client demands. Client verification pending.

- Fixed: **Quest signs above heads.** In busy places every quest giver close to you now shows its exclamation mark.
  The client has room for 36 signs and Cloudrise has more. The 16 nearest NPCs get one, exchanged while the player walks.

- New: **Travel to a dungeon boss.** `!boss` inside a dungeon lists its bosses and leads administrators to one of them.

- New: **Bosses and monsters use their full skills.** They now throw bubbles and arrows, leave moving areas on the ground and call helpers the way the game describes it.
  The programs of their skills run on the server and draw the same random numbers as the client. On by default (`enemies.programs`), `!cast SKILL` shows a single one. Client verification pending.

- New: **Being stunned, pushed and thrown.** Strong attacks can now stun you, push or pull you, lift you up and throw you down, and both mouse buttons in turn set you free.
  The same works on ordinary enemies, whose skills are interrupted by hard blows. Client verification pending.

- New: **Skills that protect completely.** Buffs that make you invulnerable or unstoppable now do what they say.
  Lasting effects 1 to 10, 16, 18 and 19 of the buff tables are read. Export 73.

- New: **Warnings on the ground.** The game now marks where an attack of an enemy will land.
  Property 970 and the rank of enemies are sent. Client verification pending.

- Improved: **Exact hits.** Rings, parts of a circle, heights and the size of a body now count the way your game draws them.

- Improved: **How buffs stack.** Buffs of several players now add up, replace each other or stay separate as their description says.

- Improved: **Weapons of bosses.** Bosses and other enemies now hold their weapons.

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
