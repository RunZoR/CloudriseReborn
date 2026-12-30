# Current status

[Dashboard](00-Home/Dashboard.md) · [Roadmap](ROADMAP.md) · [Test evidence](CLIENT-TESTS.md) · [Handover policy](09-Handover/README.md)

**The classes were gone through one by one** on 2026-12-30, export 97, unseen. A test used every skill of all 19 ways of fighting alone, and nearly all of them do something now. Start with `!tryout` in the client ([K67](CLIENT-TESTS.md), [Practice](03-Systems/Practice.md)): it writes down what works for the player.

- Energy, haste, critical heals ([K63, K64](CLIENT-TESTS.md)): healers of classes 3, 4 and 5 pay a small unit, before one heal emptied their bar. The Fox Mage has both kinds of her points. How much energy comes at a time is partly assumed.
- What a blow takes follows the reckoning in the client ([K65](CLIENT-TESTS.md), [Combat](03-Systems/Combat.md)): focus, buffs, passives, conditions. The client was told that every ordinary hit had been seen through, now it learns the truth. Compare the numbers with a parse.
- Skills that break off what an enemy prepares do so ([K66](CLIENT-TESTS.md)).
- The display of the class in the middle was switched off all the time: property 973 was never sent ([W58](CLIENT-TESTS.md)).
- The Fox Mage catches a creature and calls its spirit ([K68](CLIENT-TESTS.md)), about a third of what her healing can do. Skills use up the effects they need, which nothing did before ([K69](CLIENT-TESTS.md)): watch for skills that end too early or cannot be used any more.
- Open: borrowing the shape of a Summoner's tiger (1083037), riding along on the fox (1083522), property 838, additional jumps by a passive. In the original only skills made for it break off what a boss prepares. Here a stun still does so where an encounter file says `breakable`.

**Functions of the windows** were compared with the scripts of the client on 2026-12-30: which messages it can send and nobody answers ([Windows](03-Systems/Windows.md#what-nobody-answers-yet)). Built since, export 97, unseen: the card of a player ([W59](CLIENT-TESTS.md)), day and night ([W60](CLIENT-TESTS.md)), giving up a quest, hiding parts of the outfit, a lock on items, dice ([W61](CLIENT-TESTS.md)).

**Health, attack and healing follow what players of the original measured** since 2026-12-30 ([K62](CLIENT-TESTS.md), [Equipment](03-Systems/Equipment.md)), unseen, export 96. The attack is about half of what it was at 285 and a seventh at 50, enemies outside of dungeons shrank with it. The equipment of tanks and healers gives them what the client says. In old dungeons equipment can count only up to their level ([D65](CLIENT-TESTS.md), `dungeons.fitEquipment`, off except in story). Wanted: a parse and a character window of the original at the highest level.

**A trial on an empty data folder failed on 2026-12-30** because the export of the dungeons needed the dungeons, corrected the same night. An export only runs on a computer with the game: whoever changes `Content.cs` has it run once there, with an empty data folder.

**Bosses are as strong as in the original** by two recordings and the levels in the client ([D64](CLIENT-TESTS.md), [Bosses](03-Systems/Bosses.md)), unseen. Too much for three players? The window of the game master lowers the blows, `bosses.byDifficulty` false is the old way.

**The Plaguebringer (1026, 1029) has her whole fight** and is unseen ([D63](CLIENT-TESTS.md)): winds, seeds, geysers, the parting ground, and on hard cocoons and the Wild God. Three rows of tables her winds need only come with the next export (3333085, 3333086, 3500025).

**Two lines are one again since 2026-12-29, export 95.** The main line (dungeon progress, personal chests, cutscenes, biographies, loot outside of dungeons, coin merchants) and the line of the three evenings together (bosses, control, forms, game master) are merged. Loot follows the main line, bound equipment and the switch `dungeons.lootLimits` come from the other one. Missing enemies no longer come to the last boss by themselves, the original had nothing like it (`progress.gatherMinutes`, 0). Biographies lead to places without a road and back the way quests do. The difficulties of dungeons have the names of the client, twelve extreme forms came in and easy, hard and extreme differ from normal in strength (D62). Test cases from 51 on are those of the second line. The tables of the client are needed for the test groups biografien, geschichten and part of spiel, they have to run on a PC with the game.

**Export 87 answers the third round of 2026-12-29** and is unseen: the fox form with its bar (K57), skills the client asks for from the back of a mount or in another body (K58), driving out harmful effects (K59), casting while walking with Quick Notes, which needed message 523 of export 86 (K60), Shi Dao beside Vixen Yuzao (D61), health for one boss (W57) and the symbol after a change of the way of fighting (S52). The numbers for Shi Dao are guessed, the buff of the rosemary is probably 4104034 or near it, data/questions.txt of the owner asks for it. All eleven parts of the self-test passed.

**The second round of 2026-12-29** ran on export 85 with two to three players. Confirmed: spells of a Summoner from afar, a group by the button, strengths of the classes, marks on the ground, gear score, the cauldron, walking of others. Export 86 answers what they reported and is unseen: masters who can be attacked (W53), sizes (D59), Tongpi and shells (D60), instant Black River (K56), games without a way out (W55), the window for private talks (S07), falling again and again (D58), a search for buffs (W54).

Open from there, most wanted first: the day and night of Cloudrise is too bright because nothing tells the client its phase (`Scene.AreaGroup.nDayNightPhase`, message 402, table `areagroups`). The border of a boss fight should be seen and be smaller (property 57 and the models light_503, pen_396). Portals between parts of dungeons at fixed places (Yemo City and Langquan Bridge after the first boss). Travel points let the player walk there by himself now, on the same map only and unseen (W56). The two camps of PvP (property 35) with their guilds. The alliance steward only offers to found an alliance.

**Three players on three PCs played together on 2026-12-29**, two hours over Tailscale with export 84 ([N51](CLIENT-TESTS.md)). Group, trade, duel, whispers, chests, helpers of bosses and walking enemies are confirmed. What they reported is revised in export 85 and unseen so far: spells of a Summoner far from the boss, skills on the mouse, marks on the ground, class strengths, gathering, fast flight, legs of other players, falling below the map, closed boss fights (D58), sizes (D59), the button to struggle free for everybody (D51) and the turns of the last bosses of Yemo City (D12). Start with those rows.

Still open from the same evening: the window that counts defeated enemies for additional loot, the harmful water in Yemo City, the difficulties of Horror of Huaixiu (1007, 1008), the merchant who comes with Heaven's Fortune (8493, called by 1014014), the move of the figure while gathering (row of `sing_actions` for property 1223) the list of star sets that stays empty (K14), one crash of a client while it loaded a home, and the armour that should fall in the fight against the Blackstone Destroyer. data/questions.txt of the owner asks for the tables these need.

Large warnings of bosses are off until a player types `!warnings on`. [Skill programs](03-Systems/Programs.md) of players run by default like those of enemies, an explicit false in server.json keeps the tables. All bosses run theirs, so the separate way the main line took for Gua Dazhuang (9009) is not needed here, its comparison is in [Bosses](03-Systems/Bosses.md). Check K09, K10 and D08.

**2026-12-29 dungeon access.** [DNG-001](05-Development/Tasks/DNG-001.md) requires the original route for every map. Nine routes need research and 22 existing entrances need comparison. No substitute access.

**2026-12-29 planning update.** The [roadmap](ROADMAP.md) now has six phases along the way of a player and an operations track. Start with the three tasks and the play session under [Now](05-Development/Task-Board.md#now). Unconfirmed cases are bundled into [play sessions](06-Testing/Play-Sessions.md). New tasks cover the 81 of 96 bosses without their own fight, the lantern hunt, dungeons with rising difficulty, factions, load, reports and mutes. Whether some of these systems were active in version 2.1 is open and noted in the task. T01–T63 describe planned checks. No new client evidence. Retest mail before auctions on map 3 (S02 partial, S03 failed). Housing remains closed except for reported bugs.

Five merchants on map 14 take Dew coins and the world boss currencies since 2026-12-29. Places, currencies and most goods come from the client, all prices are estimates (`merchants` in server.json). The original also asked for reputation, which is waived. Titles, portraits, name cards, music and the week-long vials are left out because the server lacks their effects. Self-test only, export 94, no database step. The merchants still missing are planned in [VND-001](05-Development/Tasks/VND-001.md). Check [B09](CLIENT-TESTS.md), see [Vendors](03-Systems/Vendors.md).

Enemies outside of dungeons leave packages with food or materials and green or blue equipment since 2026-12-29, elites and bosses more often and with more experience and money. Bounty bosses give Dew coins, world bosses pay once a week and their mounts are rare. Contents, bounties and gifts come from the client, resets and shares from public notes. All chances are estimates, `field` in loot.json. Self-test only, export 93, no database step. Check [K20](CLIENT-TESTS.md), see [Loot](03-Systems/Loot.md).

Elite enemies outside of dungeons have three times and bosses ten times the health of ordinary ones since 2026-12-29, also in the main story. Estimates, `elite` and `boss` under `enemies` in server.json. Self-test only, export 92. Check [K19](CLIENT-TESTS.md), see [Enemies](03-Systems/Enemies.md).

Biographies, the side stories of the client, start from their window (Ctrl+L) since 2026-12-29. 94 of them with 822 of 902 quests can be played, one at a time and again. The reward comes once, up to three of the day in a week give extra. 45 of their cutscenes play. Reputation, collections, achievements, friendship and time online are waived as conditions because the server has none of them. They are on the [task board](05-Development/Task-Board.md), and BIO-001 applies them to the biographies afterwards. Moments of the scenes, what stays after giving up, which three come when and their reward are estimates. On 13 maps without a travel point the server takes the player there. A test plays all 94 over the connection with every talk, fight and scene, two blocked ones were repaired. Self-test only, database step 20. Check [W14](CLIENT-TESTS.md), see [Quests](03-Systems/Quests.md).

All quests and cutscenes were reviewed on 2026-12-29. 114 missing quests came in, 184 places to reach moved to where names or cutscenes of the client put them, 135 cutscenes of the story play with their quests and scenes of 23 dungeons with their bosses. The moments of the scenes, two journeys between maps and most places of objects and enemies stay estimates. A journey to the next map that was missed by leaving during its scene comes again. Self-test only, export 90, database step 19. Check [W12, W13 and D15](CLIENT-TESTS.md). See [Quests](03-Systems/Quests.md).

Dungeons count progress in the client's own window. The last chest needs 100 percent (all bosses and 80 percent of the ordinary enemies), the secret enemy also needs it in 30 or 45 minutes. Unreachable groups of enemies were placed anew, and missing enemies can come to the last arena (`progress.gatherMinutes`, off by default). Raids of 2.1 give everybody equipment from every boss, older ones after four bosses without any, and raid groups can roll or let the leader assign. Weights, share, guarantee and token numbers are estimates in loot.json. Self-test only, export 89, no database step. Check [D13 and D14](CLIENT-TESTS.md). Map 1064 and most raids have no known ordinary enemies, five raids no height data, see [Dungeons](03-Systems/Dungeons.md).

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

Rock-paper-scissors now tells the result in the chat. The self-test covers the line, the real client has not shown it yet, see [S10](CLIENT-TESTS.md).

The mausoleum on map 5 stays hidden after the opening scene and replaces the sword terrace while a vision quest (2941 to 2948) is active. Its quest enemies stand on its floor, export 79. The self-test walks through the whole chain. Visibility, floor and lighting in the real client are unverified, see [W11](CLIENT-TESTS.md).

**Housing closed on 2026-12-28.** The owner accepted the final residence portal alignment on island 1 with export 78. Automated checks covered the relative placement on all 20 islands. Travel after this adjustment and visuals on other islands remain outside that confirmation. Reopen housing only for reported bugs. Keep unverified cases in the [matrix](CLIENT-TESTS.md). Resume non-housing work from the [roadmap](ROADMAP.md).

Earlier reports for future investigation include shortcut overlap, placement after selecting buildings, blueprint UI, empty Ctrl+J and a lingering workshop bar. No matching blueprint request was seen. The placement decoder and task initialization changed since the reports.

The ground held on planet 101, island 1 in the 2026-12-28 real-client comparison. Other islands, visitors, ponds and placed objects are outside that result. See [Housing](03-Systems/Housing.md) and [wire sequence](04-Protocol/Housing.md). The regular server may be older than the checkout. Verify the running build before drawing conclusions. Export version alone cannot identify it.

The 2026-12-28 documentation review used a separate Release build. Configuration validation and all eight self-test groups passed. No new client session. H05: repeated furniture crafting worked but the progress bar stayed visible. The new type 8 progress messages still need in-game confirmation. The owner confirmed that the green respawn marker is still visible while alive. It should appear on death and disappear on revival. See [WIN-001](05-Development/Tasks/WIN-001.md). See [open work](05-Development/Task-Board.md).

On 2026-12-28 the owner saw quest offers on the map, accepted them and saw their offer markers disappear. The sign over NPC 8465 also appeared. Comparison of both map views, filters and broader NPC coverage remain open in [W02 and W10](CLIENT-TESTS.md).

The 2026-12-28 contribution adds boss encounters from files, golden shells, skill programs of the installed client, threat, walking enemies, duels, the star map, companions and a guided test. All ten self-test groups passed. One Bard saw much of it in the client on 2026-12-26 to 28 and reported faults that are fixed since, so repeat `!test` before relying on the revised parts, it asks again for everything that failed. Start with [boss programs](05-Development/Tasks/CMB-001.md) for the next step. Two-client cases K13, S08, S09 and W09 have never been seen. Export 78 reads the game data once more and takes one to two minutes.

Since 2026-12-29 the start and end of a duel name the opponent instead of the banner, as the client scripts expect. Self-test only, check it with S08.

Bosses and monsters now run the programs of their own skills by default, with projectiles, bubbles, moving areas, helpers and marks on the ground. Players and enemies can be stunned, pushed, lifted and thrown, and buffs that make invulnerable work. All of it is new and only checked on the server, including all shipped encounters. Test D08, D57 and K51 to K53 first. Set `enemies.programs` to false if a fight breaks. Export 73 reads the game data once more.

Encounter files now cover 100 of the 104 dungeon bosses, and twelve hidden bosses appear. All of it ran on the server only. Start with D51 and D52, `!boss NUMBER` inside a dungeon leads straight to each fight. The skills of 14923, 14909, 14891 and 14892 (1048) are known after export 73, their files are still to be written.

Since 2026-12-29 what a boss leaves on the ground hits, effects of a mark start at the marked player, and twelve helpers of bosses have files of their own ([Bosses](03-Systems/Bosses.md), D56). Mechanics whose numbers are not in the exported rows yet are still missing for 14812, 14620, 12046, 12843, 14846, 7791 and the great magics of 5693.

The owner of a server has a page with buttons beside the game now ([Game master](03-Systems/GameMaster.md)), and `!ready`, `!gear`, `!together`, `!again`, `!safe` and `!strength` do the same from the chat. Checked with simulated players and a browser. Look at the outfits and the group in the client first (W51). The launcher has a button for it while the server runs, its pictures in docs/assets still show the version without. Ordinary players have never met the rules with the real client (N01): the page shows when one stops them, `trustPlayers` only writes them down.

Online play went through a rehearsal with two simulated players over login.ps1 and tunnel.ps1. The launcher fills in the address of Tailscale and joiners find their game folder by themselves ([Hosting](HOSTING.md)). Two real PCs are still missing (N51).

Dungeon bosses had no loot except in some raids, because the lists of the client use numbers of their own. Export 74 connects them ([Loot](03-Systems/Loot.md)). Check D53 with `!slay`. All difficulties of a dungeon are still equally strong and set bonuses do not count, see [EQP-002](05-Development/Tasks/EQP-002.md).

The health of dungeon bosses follows the number of players on the copy since 2026-12-29 ([Bosses](03-Systems/Bosses.md)). Alone it is what it was for the smallest group before. Check D54 with two clients. Equipment from these bosses is bound to its winner now (D55).

Quests that go on at a place without a road ask with the client's own window now (`Secluded`, [Quests](03-Systems/Quests.md)). Simulated players of all ten classes reached level 73 with it, each with more than 2100 quests. Only those inside dungeons for groups were left over. Check W52 with `!quest 259`. The window is known from the client's scripts only, nobody has seen it in the game yet.

`skillsByLevel` brings the skills of a class with its level, as in the original. It is off by default. Check K55 with `!skills level` and a new character.

Only the 16 nearest quest givers get a sign above their head, because the client has room for 36 and map 14 has more. Check Gu Mingzhu (W10, `!npc 8465`). The list to switch sets of stars has names now (K14).

The rider test now measures the rush up to its stop frame. The previous fixed window included a later walk back into range. Repeat D08 in the client.

Since 2026-12-29 gems can be put into sockets, and every stone for strengthening has a source. Export 80 and one more database step. Pieces without values of their own lost gems and strength at a restart until the same day. Automated tests only, nobody has seen it in the client: repeat `!test` or B07. Senior gems remain refused and 73 gems of higher levels have no source yet, see [Equipment](03-Systems/Equipment.md).

On 2026-12-29 the owner reported for Yemo City (1028) an arrival in front of the boss, missing enemies and missing cutscenes. One now walks to the bosses past soldiers, four cutscenes play and the map changes with them. Dungeons with a usable waypoint net got a start farther away and enemies along the way as well. Start place, moments of the cutscenes and meaning of the map parts are inferred, export 83. On the same day two clients started at the new place and played the first three cutscenes. The minimap showed the wrong half after the first portal and is revised with export 84. At the owner's wish the portals out appear only when all bosses are defeated, in every dungeon (D04). The rest is self-test only, check D02 and D12. See [Dungeons](03-Systems/Dungeons.md).

The changelog groups changes by Berlin calendar date. Documentation checks reject undated, repeated or out-of-order day headings.

The English vault replaces the previous project notes. Use Git history for past states. Read `09-Handover/ACTIVE.md` if present on this branch. No session diary is required.
