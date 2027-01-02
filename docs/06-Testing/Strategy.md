# Test strategy

Build with .NET 10. Run from the repository root.

```powershell
dotnet build server -c Release
dotnet run -c Release --project server -- --selftest
powershell -STA -ExecutionPolicy Bypass -File launcher.ps1 -Selbsttest
```

If the executable is locked, build to a fresh temporary folder with -o and run CloudriseReborn.exe --selftest there. Never replace a live server or clear player data. Individual diagnostic selectors are ereignisse, angeln, spiel, schutz, post, auktion, gilden, schmiede, dungeons, housing, sterne, dinge, bosse, biografien, geschichten, hauptgeschichte, fortschritt, laterne, taten, lager, sammlungen, begleiter, helfer, sets, erkundung, nachruecken and zauber. The group geschichten plays every biography over the connection and names each step that cannot be done. The group hauptgeschichte does the same for the main story with all ten classes and compares the faults with `KnownStoryFaults`. Whoever repairs one removes its line. The complete run is required after server edits. A bot verifies our interpretation only.

Two long parts run only when asked for. Use them after changes to dungeons, bosses or the programs:

| Selector | What it does | Time |
|---|---|---|
| `rundgang` | One player walks through every dungeon on every difficulty, defeats the ordinary enemies, then the bosses in their order and the secret one. It fails without 100 percent, a chest or a way out | about 2 minutes |
| `kaempfe` | Five players who never fall fight every boss with his programs and his file until he is down, eight fights at a time for each processor. It fails if one still stands after seven minutes | an hour on two processors |

Both take maps behind a colon: `--selftest rundgang:1003,1028`. They show what hangs, not how hard a fight is.

## Windows startup

From the checkout run the isolated startup test with Windows PowerShell 5.1.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/release/test-windows-start.ps1
```

The test uses temporary folders with spaces. It exercises release and SDK selection, the release checksum and cache fallback, and startup diagnostics with a local ZIP and a console executable that answers startup probes. SDK commands, network requests and process launch are replaced by test functions. The rehearsal requires no game or .NET SDK and leaves the real-device checks N02, N03 and N04 open.

## Steady checks

The groups run side by side, so any step can be held up for a second. A check has to fail when the server is wrong and only then:

- Wait for what has to come (`Comes` in `SelfTest.cs`), never a fixed time. A generous limit costs nothing unless the check fails.
- A fixed wait is right to show that something does not happen. It begins when the thing could happen.
- After "exactly two came" a short wait still has to show that no third one follows.
- What lasts a moment is read from the messages to the clients, not by looking again and again.
- Count the looks of a waiting loop instead of comparing the clock. While the computer is busy the fight waits as well.
- Compare a time the server names with the time before the question and the time after the answer, not with the clock at the check.
- After closing a connection use `Closes`, which waits until the server has noticed and saved.
- Ask for an answer that may be refused for a while again only after that very refusal, never after any failure.
- Chance gets a fixed seed, or the check allows for everything that can be drawn. Whoever compares damage needs blows that are sure (`prop_num_add_con_lv`), or one in five is seen through.
- What the whole server uses and a check changes belongs in a `Setting`. Each group has its own there. Never change another static value.
- Prove a changed check: it still fails when the rule in the server is broken on purpose.

## Real client

Use a fresh isolated checkout and disposable data. Before storage changes or destructive testing, stop your own server cleanly after notice and verify an external backup of data/. Check actual build and server mode. Launch start.cmd -Account TestA and optionally TestB. The default password-free mode grants administrator privileges. For negative permission tests, use N01 with an ordinary registered account. In particular, H07 requires an ordinary visitor because Allowed can let an administrator enter a closed home. Direct placement requires the owning account even for administrators. Check the server's Rule log and verify ownership independently. Admin commands prepare fixtures only. Exercise the normal UI. Run destructive cases last. Never open ports for routine testing.

`!test` leads an administrator through the cases in `docs/GUIDED-TEST.txt` and keeps the answers in `data/test-results.txt`. Transfer confirmed results into the matrix.

Record [case ID](../CLIENT-TESTS.md), build, class, map, time, steps, expected and actual result. Compare new server.log and bin64/gujianol.log events locally, including Rule, HOMESYSTEM, skill and action. Publish only sanitized findings. Never include full logs, identifiers of real accounts, tickets or game files. Recheck entry warnings for SetRotation, freed actors during shortcut refresh and collection initialization before attributing a new regression.
