# CloudriseReborn

*[English version](README.md)*

[![Zum Discord](https://img.shields.io/badge/Discord-Mitmachen-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/7cFpNnJ6Nc)

**Komm auf unseren Discord** (auf Englisch): <https://discord.gg/7cFpNnJ6Nc>

Inoffizieller MMO-Server von Fans für den Client von *Swords of Legends Online* (getestet mit Version 2.1.19.42851).
Ziel ist ein vollständiger Mehrspieler-Server, den man zu Hause, auf einer LAN-Party oder im Internet betreiben kann.
Er steht noch am Anfang, siehe [Aktueller Stand](#aktueller-stand).

> **Inoffizielles Fanprojekt.** Es besteht keine Verbindung zu Wangyuan Shengtang, Aurogon oder Gameforge, und keine dieser
> Firmen unterstützt oder billigt das Projekt. Namen und Marken gehören ihren Inhabern. Dieses Projekt enthält keine Dateien,
> Texte oder Bilder des Spiels. Du brauchst eine eigene Installation des Spiels.

## Was du brauchst

- Windows 10 oder 11, 64 Bit
- Swords of Legends Online, über Steam installiert oder als vorhandener Spielordner
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (das SDK, nicht nur die Runtime)
- [Git](https://git-scm.com/download/win), oder du lädst das Projekt über „Code“ → „Download ZIP“ herunter

## Aufsetzen

```powershell
git clone https://github.com/RunZoR/CloudriseReborn.git
cd CloudriseReborn
.\start.cmd
```

Statt der letzten Zeile geht auch ein Doppelklick auf `start.cmd`, oder auf `launcher.cmd` für ein Startfenster ohne Befehle. Das Skript

1. baut den Server,
2. sucht den Spielordner über Steam und fragt danach, wenn es ihn nicht findet,
3. liest beim ersten Start die nötigen Spieldaten aus deinem Client, das dauert einige Sekunden,
4. startet den Server in einem eigenen Fenster und danach das Spiel.

Im Spiel eine Taste drücken, einen Charakter erstellen und „Enter Game“ wählen. Auf dem eigenen PC brauchst du kein Konto.
Zum Beenden erst das Spiel schließen, dann im Serverfenster Strg+C drücken.

Neue Version holen: Server beenden, `git pull`, dann wieder `start.cmd`. Deine Charaktere bleiben erhalten.

## Im LAN spielen

Auf dem PC, der den Server stellt: `.\start.cmd -Lan -Account <Name>`. Beim ersten Mal legst du ein Passwort für dein
Konto fest, es wird Verwalter. Das Skript zeigt den Befehl für die Mitspieler an. Fragt
Windows nach der Firewall, nur private Netzwerke erlauben.

Alle anderen brauchen das Spiel und dieses Projekt auf ihrem Rechner und starten

```powershell
.\start.cmd -Server <Adresse des Servers> -Account <eigener Name> -NeuesKonto -Fingerprint <vom Betreiber>
```

Der Fingerabdruck stellt sicher, dass dein Passwort beim richtigen Server landet. Ab dem zweiten Mal reichen `-Server` und `-Account`.
Passwort vergessen: Der Betreiber setzt mit `CloudriseReborn.exe --set-password <Name> --data data` ein neues.

Der Betreiber verwaltet vorhandene Passwortkonten lokal über die Konsole:

```powershell
dotnet run -c Release --project server -- --list-accounts --data data
dotnet run -c Release --project server -- --grant-admin <Name> --data data
dotnet run -c Release --project server -- --revoke-admin <Name> --data data
```

Die Liste enthält Kontoname, Rolle und Erstellungszeit in UTC. Das letzte Verwalterkonto behält seine Rolle.
Bei laufenden Spielverbindungen gilt die neue Rolle nach der nächsten Anmeldung.

Jeder braucht einen anderen Kontonamen. Der Server nimmt nur Adressen aus privaten Netzen an. Mit einem zweiten PC ist das noch nicht
ausprobiert, nur mit zwei Spielfenstern auf einem PC.

## Einen Server ins Internet stellen

Ein Server für alle im Internet geht unter Windows und, ohne Fenster, unter Linux. Anmeldung und Spiel sind dann verschlüsselt, Passwörter immer Pflicht.
Dieser Modus ist neu: Ein Testspieler hat ihn benutzt, das echte Spiel und Mitspieler aus anderen Netzen noch nicht.
Lies vorher [docs/HOSTING.de.md](docs/HOSTING.de.md). Dort stehen Ports, Firewall, Verwalter, Sicherung, Aktualisieren und wie Mitspieler beitreten.

## Den Server einstellen

Der laufende Server entscheidet über die Anmeldung. `start.cmd` fragt seinen Modus ab und übernimmt auch die Ports. Du kannst den Stand im Projektordner mit `.\server\bin\Release\net10.0\CloudriseReborn.exe --status` ansehen. `local` bedeutet lokaler Testbetrieb, `accounts` lokal mit Passwort, `lan` Heimnetz mit Passwort und `internet` für alle, mit Passwort und Verschlüsselung. Ohne laufenden Server liefert die Abfrage den Rückgabewert 3.

Mit `start.cmd -Konten -Account <Name>` verlangst du auch auf dem eigenen PC ein Passwort. Der Kontoname bestimmt, welche Charaktere du siehst. Deine bisherigen Figuren aus dem Standardstart gehören zu `local`.

Nur `start.cmd -Lan` oder direkt `CloudriseReborn.exe --lan` startet den Server für andere Rechner. Wenn `lan` in der Datei auf `true` steht, bleiben bei einem Start ohne diesen Schalter die Passwörter Pflicht und die Verbindung lokal. Vor einem Wechsel der Betriebsart den laufenden Server beenden.

`server.example.json` als `data\server.json` speichern und ändern: Name von Server und Realm, Ports, LAN, Raten für Erfahrung, Geld und
Beute. Die Datei erklärt jeden Eintrag. Danach den Server neu starten. Angaben beim Start wie `-Port` gehen vor.

## Wenn etwas nicht klappt

| Problem | Lösung |
|---|---|
| Spielordner wird nicht gefunden | `.\start.cmd -Client "D:\Pfad\zu\Swords of Legends Online"` |
| „Es fehlt das .NET 10 SDK“ | SDK installieren, danach ein neues Fenster öffnen |
| Port 8001 ist belegt | `.\start.cmd -Port 8002` |
| Das Spiel startet, verbindet aber nicht | Über `start.cmd` starten, nicht über Steam. In `data\server.log` nachsehen |
| Nur den Server starten | `.\start.cmd -NurServer` |

## Aktueller Stand

**Es geht:** Charakter erstellen, Welt betreten, laufen, Karten wechseln, Kämpfen, Quests mit Gesprächen, Objekten, Orten und Gegnern und Mehrspieler. Spieler in der Nähe sehen einander laufen und können im Umgebungschat schreiben. Es gibt eine Tasche mit Gegenständen, Geld, Ausrüstung mit Werten, Questbelohnungen, Läden, Bank und Stufen.

Gruppen, Handel und erste Buffs funktionieren ebenfalls. Fähigkeiten lernen, Gilden und Housing fehlen noch.

**Als Nächstes:** mehr Tiefe im Kampf und weitere Quests.

Was bestätigt und was nur geraten ist, steht in [docs/STAND.md](docs/STAND.md).

Verwalter haben Chatbefehle für Stufe, Gegenstände, Silber, Teleport, Heilen, Kicken, Sperren und Servernachrichten.
`!help` im Spiel zeigt sie, die Beschreibung (englisch) steht in [docs/COMMANDS.md](docs/COMMANDS.md).

## Was mit deinem Spiel passiert

Es wird keine Datei des Spiels geändert. `start-client.ps1` setzt nur für den einen Programmstart drei Umgebungsvariablen,
die der Client von sich aus auswertet:

| Variable | Inhalt |
|---|---|
| `gj_uinfo` | `Gruppe:Zone:Servername:Kontotyp:Konto:Benutzernummer` |
| `gj_gates` | `127.0.0.1:8001` |
| `gj_ticket` | Ticket aus der Anmeldung, ohne Passwörter ein beliebiger Text |

Dazu kommt `--fs=data:_index:_index`, dasselbe Argument, das auch Steam übergibt. Ein normaler Start über Steam verhält sich
unverändert. Der Client legt beim Start selbst `settings\`, `ExportFace\`, `ExportPrefab\`, `bin64\gujianol.log` und
`bin64\Log_gujianol.htm` an. Die Oodle-DLL wird aus der Installation geladen und nicht mitgeliefert.

Der Server lauscht nur auf `127.0.0.1`. Mit `-Lan` lässt er das eigene Netz zu und nur mit `-Internet` alle. Ports im Router nur für einen
mit `-Internet` gestarteten Server weiterleiten. Bitte `data\` nicht weitergeben, dort liegen auch die Konten.
Charaktere, Protokoll und die erzeugten Spieldaten liegen in `data\`. Charaktere und Konten stehen in einer SQLite-Datenbank, [docs/DATABASE.md](docs/DATABASE.md#datenbank) erklärt, wie man sie ansieht und ändert. Bitte `data\content` nicht weitergeben, dort stehen Texte des Spiels.

## Mitentwickeln

- [docs/HOSTING.de.md](docs/HOSTING.de.md): Einen Server ins Internet stellen
- [AGENTS.md](AGENTS.md): Einstieg und Regeln, auch für KI-Programme
- [docs/PROTOKOLL.md](docs/PROTOKOLL.md): Nachrichten und Datenformate
- [docs/WERKZEUGE.md](docs/WERKZEUGE.md): Client-Skripte und Tabellen lesen
- [CHANGELOG.md](CHANGELOG.md)

Selbsttest ohne Spiel: `dotnet run -c Release --project server -- --selftest`

## Lizenz

[GNU Affero General Public License v3.0](LICENSE). Wer eine veränderte Fassung für andere betreibt, muss ihnen den Quelltext anbieten.
Die Lizenz gilt nur für Code und Dokumentation in diesem Repository, nicht für das Spiel.
