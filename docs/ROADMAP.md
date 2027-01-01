# Gameplay roadmap

[Now](05-Development/Task-Board.md#now) · [Workflow board](05-Development/Task-Board.md) · [By area](05-Development/Areas.md) · [Completed tasks](05-Development/Archive.md) · [Client evidence](CLIENT-TESTS.md)

The goal is a complete independent server. Players should be able to enjoy every class, finish the story without administrator help, play dungeons in small groups, pursue goals at endgame and explore outside combat. No release date is assumed.

Phases follow the way of a player. Work through them in order. Within a phase, prioritize blockers (1), then breadth (2), then optional depth (3). The current queue holds at most three tasks to build and one [play session](06-Testing/Play-Sessions.md). Take multiplayer test opportunities across phases. Record blockers against the affected task. Linked dependencies can be delivered in stages.

## Phase one — Combat

Start with boss 9009 and Blade Heart. Check [saved Astral Essence maps](05-Development/Tasks/AST-001.md) alongside mastery changes. Compare rotations for all ten classes, projectile travel, haste, interruption, control effects and immunities. Retest flight boost and one complete dungeon with two players.

**Exit check** — Both masteries of each class have a documented rotation. Two ordinary players can see and avoid attacks, manage threat, heal, revive and collect their own rewards. Recheck K17 and K18 under the conditions that exposed the original issues.

## Phase two — Leveling

Follow [PRG-001](05-Development/Tasks/PRG-001.md) without commands. Cover distinct class starts, tutorials, class lessons, quest offers on both maps, NPC signs, location triggers, cutscenes, respawn, gear sources and balance.

**Original access only.** [DNG-001](05-Development/Tasks/DNG-001.md) covers every dungeon and raid, one map at a time. Document the original route and unlock conditions for each map. Check guides and websites against client data. Leave unresolved routes open without substitute entrances.

**Exit check** — Trace one continuous ordinary account run through the main story and an endgame upgrade. Document each class opening separately. Verify original dungeon entrances, completion, reconnects and exits, then repeat representative runs alone and in pairs.

## Phase three — Groups and dungeons

Give the remaining dungeon bosses their own fights, endgame first, then the raids. Build recruitment, replacement of missing players and allies for small parties.

**Exit check** — Recruit a party, replace a member and finish an endgame dungeon whose bosses all have their own fights.

## Phase four — Weekly goals

Connect the lantern hunt, bounties, world bosses and treasure hunting with reputation, merchants and weekly activities. Add material recovery, account storage and equipment sets. Verify mail before trading through the auction house.

**Exit check** — A player discovers a target, earns and spends its reward, sees lasting progress and returns after a reset. Two accounts can settle a sale without losing or duplicating items or money.

## Phase five — PvP and guilds

Use verified duels as the basis for team duels, arenas, battlegrounds and weekly records. Add factions with open fights, guild activities and bosses, guild land and guild wars.

**Exit check** — For each supported mode verify entry, cancellation, scoring, rewards and clean return to normal play. Players who do not want to fight cannot be attacked.

## Phase six — A living world

Follow a catch from fishing to the fish book and cooking. Dyeing is absent from this client. Add collections, achievements, titles, public quests and area rewards. Read books, customize profiles and build player mentoring. Apply biography conditions incrementally. Investigate the flying competition, parkour, card games and seasonal festivals. [Version scope](01-Project/Version-Scope.md) says what the original still had and what comes first. The button and window for daily quests come last.

**Exit check** — Complete a noncombat activity chain and verify its collection and appearance changes after relog.

## Operations

These tasks run alongside the phases and have their own section on the board: load with many players ([OPS-001](05-Development/Tasks/OPS-001.md)), other computers ([OPS-002](05-Development/Tasks/OPS-002.md)), game data for servers without the game ([OPS-005](05-Development/Tasks/OPS-005.md)), and player reports and mutes ([OPS-003](05-Development/Tasks/OPS-003.md)). Finish them before inviting many players.

## Evidence and scope

Client modules and windows are research leads. Before building a mechanic compare public sources with installed data, record links, estimates and unsupported features in the system note, and refine the planned test. Only a real session verifies a client outcome. Preserve failure history until a scoped retest resolves it. The [research list](07-Research/Research.md) retains protocol leads.

B6 housing was accepted on 2026-12-28. Reopen only for reported bugs. The matrix preserves remaining client coverage gaps.

## Dependencies and scheduling

Keep C1 account checks with ordinary users, C2 visibility and movement checks with two clients, and authorized LAN, Internet, Linux and fresh install checks on the release path (N01–N04). Retest professions, equipment, guild growth and bank concurrency alongside their phases.

A1 precedes A2. A3 shares Content and Quests with both. C2 and C3 share World and Fight. A6 and C3 share equipment calculations. Serialize overlapping edits. B1 precedes dungeon groups, B4 precedes guild land, C3 precedes boss and PvP mechanics. Keep client testing serial.

Before release finish the operations tasks. A short 50-peer sight test does not establish capacity.
