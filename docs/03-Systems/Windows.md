---
id: SYS-WINDOWS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 0820f8f00c832765927cdfdb4d91ccb39a9c2c192812b40719153ebb3da4c389
review_interval_days: 30
sources: [server/Game.Windows.cs, server/Gestures.cs, server/Fight.Gestures.cs, server/GuildRules.cs]
tests: [K07, S10]
---
# Windows

Allow only registered script/function pairs for 467. Unstuck enters death and opens the revive selector. Type 1 revives at full health on the spot with a 180-second cooldown (90 with guild skill 105). Type 3 or a 60-second timeout returns the player to the instance entrance inside a dungeon, or to the map travel point with a class starting location as fallback elsewhere. Type 5 leaves the dungeon. With a party in a dungeon the window waits five minutes. Administrators raise a fallen player, themselves or their group on the spot with `!revive`, at full health, without checking or restarting the cooldown. Respawn points (NPC 88, maps 2 and 14) are shown only to the fallen and to players whose quest asks them to use one, because the client puts its green marker on every one that appears. Raising by a healer is described under [Combat](Combat.md). Paid and camp options are incomplete. Hints for beginners and looking at other players are described under [Practice](Practice.md). Check 29 gestures plus rock-paper-scissors with two players within 10 m. Invitation expires in 20 s. Once both have chosen, everybody who sees one of the two reads the choices and the winner or a draw in the chat. The wording is our own, the original let both characters speak a phrase.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Windows.md)
