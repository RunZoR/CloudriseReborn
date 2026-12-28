---
id: SYS-PREFERENCES
type: system
implementation: partial
reviewed_at: 2026-12-28
source_digest: 09140f2b76b5184fef74b7c41d2ad655f14ff024d9ccb38c32d4d8778255a9f4
review_interval_days: 30
sources: [server/PlayerPreferences.cs, server/Game.Preferences.cs, server/Combat.cs]
tests: [K05, K06, W05]
---
# Preferences

Store chat, HUD, settings, bars, both sets of own keys, holding and targeting per skill group and names of configurations per character. Game, chat and HUD settings require plain values, at most 3000 visited values, nesting depth at most seven and packed size at most 16384 bytes. The separate item bar accepts a MessagePack container prefix and a length of 1–4096 bytes for binary input or characters for string input. It is stored without interpreting its contents. Check the server log for rejected settings. Each mastery has five configurations. A new configuration begins as a copy. Inspect mouse assignments and separate item bars after a restart.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Preferences.md)
