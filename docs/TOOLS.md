# Client research tools

Use Node.js and .NET 10 from analyse/werkzeuge. The server records the discovered path in data/client-path.txt. CLOUDRISE_CLIENT can select another installation. Read only. Keep all extracted output local.

```powershell
New-Item -ItemType Directory -Force ../arbeitsdaten
node skripte-auspacken.js
dotnet run -c Release --project archiv -- index ../arbeitsdaten/index.txt
dotnet run -c Release --project archiv -- get data/caches/all_tables.new_cache ../arbeitsdaten/tabellen.bin
node --max-old-space-size=8000 skripte-export.js ../skripte 0 1
```

The last arguments specify shard and count. Lua 5.3 listings use R for registers, up for outer variables and skip for the next instruction. Start with a sanitized unhandled number from server.log. Compare sender, receiver, tables and the relevant Game handler. Enum order is unreliable.

| Command | Purpose |
|---|---|
| node skripte-suchen.js find REGEX | Search listings |
| node skripte-suchen.js dis NAME | Disassemble a module |
| node lesbar.js FILE FUNCTION FROM TO | Fold operations for inspection |
| node konstante-suchen.js 262 | Find numeric constants |
| node zahlen-index.js | Build index, then pass a number to query |
| node eigenschaften.js | Property IDs, names and types |
| node nachrichten.js trade | Message sites by module |
| node tabellenliste.js quest | List tables |
| node tabelle.js scene 5 4 | Inspect scene 5 to depth 4 |
| node zwischensequenz.js 2932 | Inspect cutscene placement |
| node quests-zaehlen.js | Local quest inventory |
| ./spielfenster.ps1 -Out FILE.png | Capture only game window for local diagnosis |

Without these tools the server answers simple questions itself. Put lines into `data/questions.txt` and restart, or do it while the server runs: then the answers are in `data/content/answers-live.json` a little later. `skill 1001206 1000001` gives rows of a table, `skill` the whole table (first 3000 rows), `npcs ~TEXT` its rows that contain a text (at most 200), `npcs *` all of them however many, `text TEXT` the content of text files, `lines 2-20 WORD TEXT` only their lines with a word, with two lines before and twenty after each, `bytes FROM COUNT TEXT` a few bytes of files without a description (2048 at most), `ground MAP X Y FAR` the raw cells of the height map around a place (rest of the picture, marks, then mask, top, bottom, direction and slope of each floor), `*` the names of all tables and `files Boss` names of files in the archive. The answers are in `data/content/answers.json`, answered lines are marked with `# answered:`. Never commit either file.

Use --stack-size=4000 --max-old-space-size=8000 for large tables. Start with quest_name, quest_target, quest_dialog, quest_camera, new_npcs, scene, maps, traffic, vocation_templ, items, item_source and equip_pool. Movement names come from asset/action.act. Ground reads waypoints.graph at 25 horizontal and 10 vertical units with origin from info.block. Exact heights come from the terrain blocks, see [terrain files](04-Protocol/Terrain.md). ClientArchive handles readable 512 KB blocks. Leave encrypted entries alone. [Research notes](07-Research/Research.md)
