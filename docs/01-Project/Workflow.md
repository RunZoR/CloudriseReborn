# Working across Claude, Codex and human contributors

Start with the root instructions and [status](../STATUS.md). Check Git before editing. Read [server architecture](../02-Architecture/Overview.md) and the task's dependencies. Use stable IDs across assistants. Assign by risk, evidence and available test environment. Escalate uncertain packet semantics after two unsuccessful client attempts with the exact remaining question. Record only public, reproducible observations.

## Isolation

Use one task per branch. Example from a clean main checkout:

```powershell
git worktree add .worktrees/housing -b task/housing
Set-Location .worktrees/housing
dotnet build server -c Release
dotnet run -c Release --project server -- --selftest
```

Each worktree owns its data, builds and docs. Never point it at the main data directory. Keep the existing port allocation (main 8001, lanes A/B/C 8011/8012/8013 only in an explicitly authorized test environment). Self-tests allocate free ports. Read extracted analysis inputs from the primary checkout only. Never copy or symlink them into disposable worktrees. Reserve the game window for one tester. Others use bots or self-tests. Never reuse pre-history-cleanup clones. Preserve local work and saves independently before a fresh clone.

## Task locks

Before starting work on a [board task](../05-Development/Task-Board.md), create a separate worktree as above. Use Node.js 22+ and Git with read and push access to the shared repository as `origin`. Run these commands from that worktree, replacing the example ID and public alias. Use a distinct alias for each worker, up to 32 letters, digits, dots, underscores or hyphens, starting with a letter or digit.

```powershell
node tools/docs/task-lock.mjs board
node tools/docs/task-lock.mjs claim CMB-001 Codex-A
```

The board shows 🔒 with the worker and UTC start time or 🔓 beside each task. The image in the Markdown views can lag. Click it for [active locks](https://github.com/RunZoR/CloudriseReborn/tree/task-locks). Task status and dependencies still apply. A free task can be blocked or waiting for a client test. Changes spanning several tasks need coordination with their owners.

Start only when the claim succeeds. The update must match the previous tip of the shared `task-locks` branch. If another worker gets there first, refresh and choose a different task or retry if yours is still free. Never work offline on an unconfirmed claim. Each person can lock up to three open tasks, counted over all workers of that person by the Git name (`git config user.name`), which the lock publishes. Use the same public name for every worker, never an email address. Keep the lock through integration. On resume, before integrating or after an uncertain push, verify ownership in the original worktree.

```powershell
node tools/docs/task-lock.mjs list
node tools/docs/task-lock.mjs check CMB-001
```

Stop if the check fails. After verifying the main push, or when stopping work and handing it back, release from that same worktree before removing it.

```powershell
node tools/docs/task-lock.mjs release CMB-001
```

Locks never expire automatically. For a lost worktree, first confirm with the worker and project owner that work has stopped. Use `node tools/docs/task-lock.mjs recover ID ClaimId` with the exact ID and claim identifier from `list`. This cannot remove a newer claim. Recovery is a coordination rule for trusted contributors with push access. Never merge, delete or manually edit the coordination branch. Its generated records contain public aliases and timestamps. They have separate history and leave the main changelog and working files alone.

Run `node --test tools/docs/task-lock.test.mjs` to test contention and recovery against a temporary local remote with network transports disabled.

## Integrate one branch at a time

Commit and push the task branch, fetch and merge origin/main there. Preserve both contributors' findings, reconcile overlapping claims and regenerate indexes. If two exports diverged, increment beyond both versions. Run the full self-test. From clean updated main merge the task, repeat tests and documentation checks, push. Remove the worktree only after verifying integration and separately preserving all local data.

After each main push run `git fetch origin main`, `git status --short --branch` and `git rev-list --left-right --count HEAD...origin/main`. Require a clean tree and 0/0. For a direct GitHub commit reconcile locally in the same task. Inspect differences before any adjustment. Only when `git diff --quiet origin/main --` and `git diff --cached --quiet` both succeed and HEAD is an ancestor of origin/main may you run `git reset --mixed origin/main` to align the index and branch while preserving files.

## Releases

`.github/workflows/release.yml` builds every push to main and starts both downloads on clean Windows and Linux machines. Once a day after 21:00 in Berlin it also publishes them with all changes since the last release, if there are any. The tag is `v<day>`. GitHub starts timed runs late or not at all, so the first run after 21:00 publishes, a timed one or a push, if need be the next morning, still under the day it belongs to. `tools/release/due.sh` decides that and keeps a day from being published twice. Releases are never deleted automatically. `tools/release/package.ps1` decides what goes in: committed files and the fresh build, and it stops on anything that looks like game or player data. `tools/release/notes.sh` takes the news from the changelog. `tools/release/try.ps1` is the start check. GitHub has no game, so the self-test still runs locally before a push.

The same run builds the `Dockerfile` and checks it with `tools/release/try-image.sh`. Every push to main then goes to `ghcr.io/runzor/cloudrisereborn` as `test`. With a release the same image also becomes `latest` and gets the version as a name. Of several pushes waiting at once only the newest is built. Its commit is in the label `org.opencontainers.image.revision`. `.dockerignore` lets in only what the image needs. The `compose.yaml` names `latest`, or what `CLOUDRISE_TAG` says, because the container makes `data/content` from the owner's [game pack](../02-Architecture/Overview.md#game-pack) whenever the export version changes. Images are not deleted automatically.

To check the package without publishing: `powershell -ExecutionPolicy Bypass -File tools/release/package.ps1`, result in `publish/release`.

## Knowledge lifecycle

For a fresh clone with default hooks, copy tools/docs/pre-commit to .git/hooks/pre-commit and enable execution on Unix. Check for an existing hook or custom hooks path first and integrate without replacing it. The hook runs Node directly. It checks companion changes in the index and reads the working tree for page content. It stops on unstaged tracked edits under docs, tools/docs, server or Markdown files. Review untracked links before staging because CI sees committed files only. Git does not distribute active hooks through a clone.

After checking a system against changed source files, run `pwsh -File tools/docs/sync-docs.ps1 -Review Housing` with its exact page name. This explicitly updates the review date and source fingerprint. Ordinary sync leaves both alone. Stage all intended files and run check again to validate companion changes. Avoid editing staged files before commit. Source fingerprints cover declared dependencies, so update the sources list when code moves.

Use the [system template](../99-Templates/System.md). Task states are backlog, ready, in-progress, blocked, review and done. Priorities run from 1 (first) to 3. Replace all template placeholders. Keep metadata lists on one line. Update the linked test matrix independently of the source review date.

One owner per fact. [Status](../STATUS.md) directs today's work, roadmap orders it, task files own acceptance, system notes own behavior, protocol pages own fields, test rows own outcomes. Refresh relevant content in place. Git preserves earlier states. Replace evidence only with equivalent or broader coverage. Preserve exceptions and dated observations. Move durable findings before deleting a note. Review resolved tasks within 14 days and retire them once referenced knowledge and dependencies are reconciled. Keep failed approaches while their premise applies. Mark superseded decisions and link successors.

Node.js 22+ and PowerShell 7 run the tools from the repository root. Ordinary sync writes derived views. The explicit -Review option also updates one system record. Check validates the working tree, including generated pages. Audit weekly and before releases with `pwsh -File tools/docs/audit-docs.ps1`. Every month compare flagged sources, open assumptions and client coverage with code. Review changes even when the file name is unchanged. Set reviewed_at only after review. CI checks pushes and pull requests and schedules audits. A warning needs judgment. CI cannot prove prose correct or block a direct push retroactively.

## Gameplay planning

Each task owns its area, phase (1–6, 0 for archived housing), priority and tests. Use Core, Story, World, Dungeons, Economy, Life, Rewards, Social, PvP, Events, Housing or Infrastructure. List prerequisite IDs in after, including partial dependencies explained in the task. Remove retired references after transferring evidence. An optional unique focus number from 1 to 4 orders the current queue. Remove it when closing or blocking work. Review includes client retests. Keep matrix evidence separate from task status. Sync generates the queue, workflow, archive and area views.
