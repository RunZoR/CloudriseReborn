# Roadmap

Use the [task board](05-Development/Task-Board.md) for individual states and the [test matrix](CLIENT-TESTS.md) for acceptance. The goal is full server functionality including housing. No release date is assumed.

B6 housing was accepted on 2026-12-28. Reopen only for reported bugs. The matrix preserves remaining client coverage gaps.

1. Finish quest map view and filter checks and investigate the green respawn marker.
2. Verify C2 multiplayer visibility, turns, landing, targeting and healing with two clients. Test C1 account rules with ordinary users. Verify LAN, Internet, Linux and fresh installation only on authorized hosts.
3. Validate A5 professions and A6 equipment including gems (B07). Check B3 mail before B5 auctions. Verify B4 guild growth and bank concurrency. Run C4 dungeons and C5 bosses with B1 parties and A4 loot.
4. Extend C3 combat and C5 bosses with programs of their own (CMB-001), quest placement A1–A3, reputation vendors and PvP C6 beyond duels. Follow [research leads](07-Research/Research.md) for remaining features.

## Dependencies and scheduling

A1 precedes A2. A3 shares Content and Quests with both. C2 and C3 share World and Fight. A6 and C3 share equipment calculations. Serialize overlapping edits. B1 precedes dungeon groups, B4 precedes guild land, C3 precedes boss and PvP mechanics. Keep client testing serial.

Before release verify another PC, ordinary accounts, sustained load and installation from scratch. A short 50-peer sight test does not establish capacity. Plan a separate isolated 300+ bot workload with CPU, memory, latency, disconnects and storage queue measurements.
