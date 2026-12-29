# Current status

[Dashboard](00-Home/Dashboard.md) · [Roadmap](ROADMAP.md) · [Test evidence](CLIENT-TESTS.md) · [Handover policy](09-Handover/README.md)

**Export 87 answers the third round of 2026-12-29** and is unseen: the fox form with its bar (K21), skills the client asks for from the back of a mount or in another body (K22), driving out harmful effects (K23), casting while walking with Quick Notes, which needed message 523 of export 86 (K24), Shi Dao beside Vixen Yuzao (D23), health for one boss (W18) and the symbol after a change of the way of fighting (S12). The numbers for Shi Dao are guessed, the buff of the rosemary is probably 4104034 or near it, data/questions.txt of the owner asks for it. All eleven parts of the self-test passed.

**The second round of 2026-12-29** ran on export 85 with two to three players. Confirmed: spells of a Summoner from afar, a group by the button, strengths of the classes, marks on the ground, gear score, the cauldron, walking of others. Export 86 answers what they reported and is unseen: masters who can be attacked (W14), sizes (D21), Tongpi and shells (D22), instant Black River (K20), games without a way out (W16), the window for private talks (S07), falling again and again (D20), a search for buffs (W15).

Open from there, most wanted first: the day and night of Cloudrise is too bright because nothing tells the client its phase (`Scene.AreaGroup.nDayNightPhase`, message 402, table `areagroups`). The border of a boss fight should be seen and be smaller (property 57 and the models light_503, pen_396). Portals between parts of dungeons at fixed places (Yemo City and Langquan Bridge after the first boss). Travel points let the player walk there by himself now, on the same map only and unseen (W17). The two camps of PvP (property 35) with their guilds. The alliance steward only offers to found an alliance.

**Three players on three PCs played together on 2026-12-29**, two hours over Tailscale with export 84 ([N05](CLIENT-TESTS.md)). Group, trade, duel, whispers, chests, helpers of bosses and walking enemies are confirmed. What they reported is revised in export 85 and unseen so far: spells of a Summoner far from the boss, skills on the mouse, marks on the ground, class strengths, gathering, fast flight, legs of other players, falling below the map, closed boss fights (D20), sizes (D21), the button to struggle free for everybody (D13) and the turns of the last bosses of Yemo City (D12). Start with those rows.

Still open from the same evening: the two halves of the ground and the great magics of the Plaguebringer (1026, 5693), the window that counts defeated enemies for additional loot, the harmful water in Yemo City, the difficulties of Horror of Huaixiu (1007, 1008), declining a guild invitation, inviting with the right mouse button, pictures of the player card, the merchant who comes with Heaven's Fortune (8493, called by 1014014), the move of the figure while gathering (row of `sing_actions` for property 1223) the list of star sets that stays empty (K14), one crash of a client while it loaded a home, and the armour that should fall in the fight against the Blackstone Destroyer. data/questions.txt of the owner asks for the tables these need.

Large warnings of bosses are off until a player types `!warnings on`. Skill programs of players stay off by default, a server needs `skillPrograms` in server.json for passives.

Dishes with an effect now give their buff and rolled values, food merchants sell the reputation recipe scrolls and three profession levels send a scroll by mail. The self-test covers it, the real client has not, see [B08](CLIENT-TESTS.md). Export 82.

Administrators on password-protected servers can grant and revoke account roles in chat using account or character names. The protection self-test covers both changes, ambiguous names and the last active administrator. Real-client verification remains open in [W06](CLIENT-TESTS.md).

Whispers never arrived in a real session on 2026-12-29 because the client names the receiver in a table. The server now reads it, finds typed names and reports an absent receiver. The self-test sends the same shapes. Retest in the client, see [S07](CLIENT-TESTS.md).

Accepting a guild invitation declined it, and applications were decided the wrong way round. Both answers now follow the client scripts and the self-test uses the same values. Retest in the client, see [S04](CLIENT-TESTS.md).

Rock-paper-scissors now tells the result in the chat. The self-test covers the line, the real client has not shown it yet, see [S10](CLIENT-TESTS.md).

Defeated dungeon bosses now leave the reward chest the client has for them, and a second one stands there after the last boss. Before, bosses with a chest were treated like ordinary enemies and gave almost nothing. The self-test opens one and checks that every boss of every difficulty has loot. The real client has not shown a chest yet, see [D11](CLIENT-TESTS.md). The self-test part spiel has 120 seconds now, its fixed waits alone take about 57. The two items of the easiest difficulty have no use on the server yet, see [Loot](03-Systems/Loot.md).

The mausoleum on map 5 stays hidden after the opening scene and replaces the sword terrace while a vision quest (2941 to 2948) is active. Its quest enemies stand on its floor, export 79. The self-test walks through the whole chain. Visibility, floor and lighting in the real client are unverified, see [W11](CLIENT-TESTS.md).

**Housing closed on 2026-12-28.** The owner accepted the final residence portal alignment on island 1 with export 78. Automated checks covered the relative placement on all 20 islands. Travel after this adjustment and visuals on other islands remain outside that confirmation. Reopen housing only for reported bugs. Keep unverified cases in the [matrix](CLIENT-TESTS.md). Resume non-housing work from the [roadmap](ROADMAP.md).

Earlier reports for future investigation include shortcut overlap, placement after selecting buildings, blueprint UI, empty Ctrl+J and a lingering workshop bar. No matching blueprint request was seen. The placement decoder and task initialization changed since the reports.

The ground held on planet 101, island 1 in the 2026-12-28 real-client comparison. Other islands, visitors, ponds and placed objects are outside that result. See [Housing](03-Systems/Housing.md) and [wire sequence](04-Protocol/Housing.md). The regular server may be older than the checkout. Verify the running build before drawing conclusions. Export version alone cannot identify it.

The 2026-12-28 documentation review used a separate Release build. Configuration validation and all eight self-test groups passed. No new client session. H05: repeated furniture crafting worked but the progress bar stayed visible. The new type 8 progress messages still need in-game confirmation. The owner confirmed that the green respawn marker is still visible while alive. It should appear on death and disappear on revival. See [WIN-001](05-Development/Tasks/WIN-001.md). See [open work](05-Development/Task-Board.md).

On 2026-12-28 the owner saw quest offers on the map, accepted them and saw their offer markers disappear. The sign over NPC 8465 also appeared. Comparison of both map views, filters and broader NPC coverage remain open in [W02 and W10](CLIENT-TESTS.md).

The 2026-12-28 contribution adds boss encounters from files, golden shells, skill programs of the installed client, threat, walking enemies, duels, the star map, companions and a guided test. All ten self-test groups passed. One Bard saw much of it in the client on 2026-12-26 to 28 and reported faults that are fixed since, so repeat `!test` before relying on the revised parts, it asks again for everything that failed. Start with [boss programs](05-Development/Tasks/CMB-001.md) for the next step. Two-client cases K13, S08, S09 and W09 have never been seen. Export 78 reads the game data once more and takes one to two minutes.

Since 2026-12-29 the start and end of a duel name the opponent instead of the banner, as the client scripts expect. Self-test only, check it with S08.

Bosses and monsters now run the programs of their own skills by default, with projectiles, bubbles, moving areas, helpers and marks on the ground. Players and enemies can be stunned, pushed, lifted and thrown, and buffs that make invulnerable work. All of it is new and only checked on the server, including all shipped encounters. Test D08, D19 and K15 to K17 first. Set `enemies.programs` to false if a fight breaks. Export 73 reads the game data once more.

Encounter files now cover 100 of the 104 dungeon bosses, and twelve hidden bosses appear. All of it ran on the server only. Start with D13 and D14, `!boss NUMBER` inside a dungeon leads straight to each fight. The skills of 14923, 14909, 14891 and 14892 (1048) are known after export 73, their files are still to be written.

Since 2026-12-29 what a boss leaves on the ground hits, effects of a mark start at the marked player, and twelve helpers of bosses have files of their own ([Bosses](03-Systems/Bosses.md), D18). Mechanics whose numbers are not in the exported rows yet are still missing for 14812, 14620, 12046, 12843, 14846, 7791 and the great magics of 5693.

The owner of a server has a page with buttons beside the game now ([Game master](03-Systems/GameMaster.md)), and `!ready`, `!gear`, `!together`, `!again`, `!safe` and `!strength` do the same from the chat. Checked with simulated players and a browser. Look at the outfits and the group in the client first (W12). The launcher has a button for it while the server runs, its pictures in docs/assets still show the version without. Ordinary players have never met the rules with the real client (N01): the page shows when one stops them, `trustPlayers` only writes them down.

Online play went through a rehearsal with two simulated players over login.ps1 and tunnel.ps1. The launcher fills in the address of Tailscale and joiners find their game folder by themselves ([Hosting](HOSTING.md)). Two real PCs are still missing (N05).

Dungeon bosses had no loot except in some raids, because the lists of the client use numbers of their own. Export 74 connects them ([Loot](03-Systems/Loot.md)). Check D15 with `!slay`. All difficulties of a dungeon are still equally strong and set bonuses do not count, see [EQP-002](05-Development/Tasks/EQP-002.md).

The health of dungeon bosses follows the number of players on the copy since 2026-12-29 ([Bosses](03-Systems/Bosses.md)). Alone it is what it was for the smallest group before. Check D16 with two clients. Equipment from these bosses is bound to its winner now (D17).

Quests that go on at a place without a road ask with the client's own window now (`Secluded`, [Quests](03-Systems/Quests.md)). Simulated players of all ten classes reached level 73 with it, each with more than 2100 quests. Only those inside dungeons for groups were left over. Check W13 with `!quest 259`. The window is known from the client's scripts only, nobody has seen it in the game yet.

`skillsByLevel` brings the skills of a class with its level, as in the original. It is off by default. Check K19 with `!skills level` and a new character.

Only the 16 nearest quest givers get a sign above their head, because the client has room for 36 and map 14 has more. Check Gu Mingzhu (W10, `!npc 8465`). The list to switch sets of stars has names now (K14).

The rider test now measures the rush up to its stop frame. The previous fixed window included a later walk back into range. Repeat D08 in the client.

Since 2026-12-29 gems can be put into sockets, and every stone for strengthening has a source. Export 80 and one more database step. Pieces without values of their own lost gems and strength at a restart until the same day. Automated tests only, nobody has seen it in the client: repeat `!test` or B07. Senior gems remain refused and 73 gems of higher levels have no source yet, see [Equipment](03-Systems/Equipment.md).

On 2026-12-29 the owner reported for Yemo City (1028) an arrival in front of the boss, missing enemies and missing cutscenes. One now walks to the bosses past soldiers, four cutscenes play and the map changes with them. Dungeons with a usable waypoint net got a start farther away and enemies along the way as well. Start place, moments of the cutscenes and meaning of the map parts are inferred, export 83. Self-test only, check D02 and D12. Cutscenes of other dungeons are not assigned, see [Dungeons](03-Systems/Dungeons.md).

The changelog groups changes by Berlin calendar date. Documentation checks reject undated, repeated or out-of-order day headings.

The English vault replaces the previous project notes. Use Git history for past states. Read `09-Handover/ACTIVE.md` if present on this branch. No session diary is required.
