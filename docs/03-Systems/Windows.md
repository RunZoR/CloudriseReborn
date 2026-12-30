---
id: SYS-WINDOWS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: bef9937e1e403800d80bd31f2cecd4fae23d5de98771ee459f015c9b984d558f
review_interval_days: 30
sources: [server/Game.Windows.cs, server/Gestures.cs, server/Fight.Gestures.cs, server/GuildRules.cs]
tests: [K07, S10]
---
# Windows

Allow only registered script/function pairs for 467. Unstuck enters death and opens the revive selector. Type 1 revives at full health on the spot with a 180-second cooldown (90 with guild skill 105). Type 3 or a 60-second timeout returns the player to the instance entrance inside a dungeon, or to the map travel point with a class starting location as fallback elsewhere. Type 5 leaves the dungeon. With a party in a dungeon the window waits five minutes. Administrators raise a fallen player, themselves or their group on the spot with `!revive`, at full health, without checking or restarting the cooldown. Raising by a healer is described under [Combat](Combat.md). Paid and camp options are incomplete. Hints for beginners and looking at other players are described under [Practice](Practice.md). Check 29 gestures plus rock-paper-scissors with two players within 10 m. Invitation expires in 20 s. Once both have chosen, everybody who sees one of the two reads the choices and the winner or a draw in the chat. The wording is our own, the original let both characters speak a phrase.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Windows.md)
