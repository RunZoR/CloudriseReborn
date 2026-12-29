---
id: SYS-PREFERENCES
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: ba58aa6618ff8306f2911bee4166dd69e2f1c42c3c1e28529b0536a24c62d1b2
review_interval_days: 30
sources: [server/PlayerPreferences.cs, server/Game.Preferences.cs, server/Combat.cs]
tests: [K05, K06, W05]
---
# Preferences

Store chat, HUD, settings, bars, both sets of own keys, holding and targeting per skill group and names of configurations per character. Game, chat and HUD settings require plain values, at most 3000 visited values, nesting depth at most seven and packed size at most 16384 bytes. The separate item bar accepts a MessagePack container prefix and a length of 1–4096 bytes for binary input or characters for string input. It is stored without interpreting its contents. Check the server log for rejected settings. Each mastery has five configurations. A new configuration begins as a copy. Inspect mouse assignments and separate item bars after a restart.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Preferences.md)
