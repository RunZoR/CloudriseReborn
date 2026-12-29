---
id: SYS-PVP
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 82cedcc91e2634ba7fa9ddb8ebc1b2eed024269b004461ba53e2ec23f6140a16
review_interval_days: 30
sources: [server/Game.Duel.cs, server/Fight.Duel.cs, server/Fight.cs, server/Combat.cs]
tests: [K08, S08]
---
# PvP

Duels are built. The entry in the menu of another player asks him, after ten seconds both can hit each other until one would fall. He keeps the last bit of health and has lost. Leaving the circle for five seconds or the map loses too, after five minutes nobody has won. Others can neither help nor hit the two.

Skills, healing and shields have 15% of their strength in a duel and one hit takes at most 12% of the health. Both numbers are custom rules, the original ones are not in the client. Arena and battlefield are open: `Foes` decides who is whose enemy and is the place to start, then arena_queue 262, pvprank and pvp5v5rank. K08 is a prerequisite visibility check only.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Duels.md)
