# Current status

[Dashboard](00-Home/Dashboard.md) · [Roadmap](ROADMAP.md) · [Test evidence](CLIENT-TESTS.md) · [Handover policy](09-Handover/README.md)

**Start with [HOU-002](05-Development/Tasks/HOU-002.md).** The owner confirmed build toolbar entry and exit on grass and working rotation. Skills still overlapped and placement failed after selecting buildings with 3. Request 15 reached the server but the old decoder rejected Float4 before dispatch. Retest shortcut replacement, 3, rotation, confirmation (15 then 444), moving, visitor visibility, relog and skill restoration. Continue with H04 and H05. Ctrl+J was empty despite a recorded crafting increment. Retest task initialization, reopening, claims and the follow-up at Lou.

H04 needs a real-client check. The reported blueprint issue had no matching save or load request in the sampled traffic. Compare the panel with !blueprint on a disposable plot. Automated peers covered separate timers, water boundaries, stock shortages and visitor refresh. Verify the pond visuals and relog in game.

Export 68 turns the island 1 return portal from 241 to 331 degrees at the same position. Verify facing and travel in game (H01).

The ground held on planet 101, island 1 in the 2026-12-28 real-client comparison. Other islands, visitors, ponds and placed objects are outside that result. See [Housing](03-Systems/Housing.md) and [wire sequence](04-Protocol/Housing.md). The regular server may be older than the checkout. Verify the running build before drawing conclusions. Export version alone cannot identify it.

The 2026-12-28 documentation review used a separate Release build. Configuration validation and all eight self-test groups passed. No new client session. For furniture crafting, `600,0` also occurs on failure. Check the stock change in 164 before recording success. Map offers and the green respawn marker still need follow-up. See [open work](05-Development/Task-Board.md).

The 2026-12-28 contribution adds boss encounters from files, golden shells, skill programs of the installed client, threat, walking enemies, duels, the star map, companions and a guided test. All ten self-test groups passed. One Bard saw much of it in the client on 2026-12-26 to 28 and reported faults that are fixed since, so repeat `!test` before relying on the revised parts, it asks again for everything that failed. Start with [boss programs](05-Development/Tasks/CMB-001.md) for the next step. Two-client cases K13, S08, S09 and W09 have never been seen. Export 72 reads the game data once more and takes one to two minutes.

Bosses and monsters now run the programs of their own skills by default, with projectiles, bubbles, moving areas, helpers and marks on the ground. Players and enemies can be stunned, pushed, lifted and thrown, and buffs that make invulnerable work. All of it is new and only checked on the server, including all shipped encounters. Test D08, D11 and K15 to K17 first. Set `enemies.programs` to false if a fight breaks. Export 73 reads the game data once more.

Encounter files now cover 100 of the 104 dungeon bosses, and twelve hidden bosses appear. All of it ran on the server only. Start with D12 and D13, `!boss NUMBER` inside a dungeon leads straight to each fight. The skills of 14923, 14909, 14891 and 14892 (1048) are known after export 73, their files are still to be written.

Since 2026-12-29 what a boss leaves on the ground hits, effects of a mark start at the marked player, and twelve helpers of bosses have files of their own ([Bosses](03-Systems/Bosses.md), D17). Mechanics whose numbers are not in the exported rows yet are still missing for 14812, 14620, 12046, 12843, 14846, 7791 and the great magics of 5693.

The owner of a server has a page with buttons beside the game now ([Game master](03-Systems/GameMaster.md)), and `!ready`, `!gear`, `!together`, `!again`, `!safe` and `!strength` do the same from the chat. Checked with simulated players and a browser. Look at the outfits and the group in the client first (W12). The launcher has a button for it while the server runs, its pictures in docs/assets still show the version without. Ordinary players have never met the rules with the real client (N01): the page shows when one stops them, `trustPlayers` only writes them down.

Online play went through a rehearsal with two simulated players over login.ps1 and tunnel.ps1. The launcher fills in the address of Tailscale and joiners find their game folder by themselves ([Hosting](HOSTING.md)). Two real PCs are still missing (N05).

Dungeon bosses had no loot except in some raids, because the lists of the client use numbers of their own. Export 74 connects them ([Loot](03-Systems/Loot.md)). Check D14 with `!slay`. All difficulties of a dungeon are still equally strong and set bonuses do not count, see [EQP-002](05-Development/Tasks/EQP-002.md).

The health of dungeon bosses follows the number of players on the copy since 2026-12-29 ([Bosses](03-Systems/Bosses.md)). Alone it is what it was for the smallest group before. Check D15 with two clients. Equipment from these bosses is bound to its winner now (D16).

Quests that go on at a place without a road ask with the client's own window now (`Secluded`, [Quests](03-Systems/Quests.md)). Simulated players of all ten classes reached level 73 with it, each with more than 2100 quests. Only those inside dungeons for groups were left over. Check W11 with `!quest 259`. The window is known from the client's scripts only, nobody has seen it in the game yet.

`skillsByLevel` brings the skills of a class with its level, as in the original. It is off by default. Check K19 with `!skills level` and a new character.

Only the 16 nearest quest givers get a sign above their head, because the client has room for 36 and map 14 has more. Check Gu Mingzhu (W10, `!npc 8465`). The list to switch sets of stars has names now (K14).

The rider test now measures the rush up to its stop frame. The previous fixed window included a later walk back into range. Repeat D08 in the client.

The changelog groups changes by Berlin calendar date. Documentation checks reject undated, repeated or out-of-order day headings.

The English vault replaces the previous project notes. Use Git history for past states. Read `09-Handover/ACTIVE.md` if present on this branch. No session diary is required.
