# CloudriseReborn contributor instructions

Read this file and [current status](docs/STATUS.md) in full before every task, including small changes and after context resets. Claude imports both. Follow the active handover if present, then [workflow](docs/01-Project/Workflow.md), [roadmap](docs/ROADMAP.md), task, linked system, protocol and tests. Use the same records across assistants. Speak German with the owner unless asked otherwise. Write project knowledge, new code comments, file names, tasks, commits and changelog entries in English. Preserve localized user guides and original identifiers.

Build a complete independent server including housing for Swords of Legends Online 2.1.19.42851. The Western service closed on 2023-06-30. AGPL-3.0. Treat everything committed as public. Only the owner changes repository visibility.

## Before editing

- Run `git status --short --branch`. Stop and ask about foreign changes. Never overwrite or discard them. On main run `git fetch origin main` and fast-forward a clean, strictly behind branch with `git merge --ff-only origin/main`. Investigate divergence.
- Before building a new game mechanic, first check public sources: changelogs, official and player guides, wikis, Reddit, Steam. Compare them with the client data. Note links and open questions in the system note, mark what stays an estimate.
- One worker per directory. Up to three concurrent tasks per person, each in a separate branch and worktree. Only one session uses the game. Follow the workflow for isolation, merges and recovery.
- Match the request to the [task board](docs/05-Development/Task-Board.md) even when no ID was given. Run `node tools/docs/task-lock.mjs board` for current locks. For a listed task run `node tools/docs/task-lock.mjs claim ID Alias` in your task worktree with its ID and a distinct public alias. Start only after a successful claim. On conflict or error stop that task.
- When resuming a claimed task and before integration, run `node tools/docs/task-lock.mjs check ID`. Stop if it fails. Keep the lock until the main push is verified or you give up the task, then run `node tools/docs/task-lock.mjs release ID` in the claiming worktree. Never take over another worker's lock. See [task locks and recovery](docs/01-Project/Workflow.md#task-locks).
- Never change the game directory without asking and backing up first. Never bypass client protections. Announce a server restart before disconnecting a client. Stop only processes you started.
- Never delete data/. Back up before storage changes, retain old saves (Place.From, Quests.State.From, OldSaves), append migrations to Database.Steps only. Keep world data out of players.db. Use IStorage for player state and SafeFile for new server files.
- Generate content from installed tables in server/Content.cs and increment Version for export changes. No hardcoded machine paths, client content, quest text, private logs, credentials, data/, analyse/skripte/ or analyse/arbeitsdaten/ in Git.
- Default to 127.0.0.1 without passwords. LAN requires explicit -Lan, private addresses and passwords. Internet requires explicit -Internet, passwords and TLS for game traffic. No disable switches. Configuration alone never opens access. Never change ports or firewall rules on the owner's PC.
- Validate values, ownership and proximity (CanTalk) on the server. Use Allowed for uncertain rules that might hit a legitimate client. Administrators may proceed with a Rule: log entry.

## Finish every change

1. After server edits run `dotnet build server -c Release` and `dotnet run -c Release --project server -- --selftest`. Add test steps for new messages. Never commit failing tests. See [testing](docs/06-Testing/Strategy.md) for locked binaries and launcher checks.
2. Keep evidence scoped. Only real game observations count as client verification. Reconcile linked notes, tests, assumptions and protocol, remove superseded claims and close temporary handovers. Document remaining failures in docs/STATUS.md and your reply. Update paired guides together. Refresh docs/assets/ launcher images after visual changes.
3. Include **docs/STATUS.md and CHANGELOG.md in the same commit** as each change. Group entries under the current Berlin date (## YYYY-MM-DD), newest day first. Reuse an existing heading for the same day. The external daily player feed publishes unique first-line titles on main. Never reword older entries. Add one English line starting with `- New:`, `- Improved:` or `- Fixed:`, a short bold title and at most one simple player-facing sentence. Keep paths, checks, identifiers, private information and technical detail out of that line. Indent details below it.
4. Run `pwsh -File tools/docs/sync-docs.ps1` then `pwsh -File tools/docs/check-docs.ps1`. Inspect staged changes and git status. Commit each finished change separately with a short English subject and push. Never rewrite main. Follow the workflow through integration and remote verification.
