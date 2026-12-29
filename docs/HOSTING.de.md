# Einen Server ins Internet stellen

*[English version](HOSTING.md)*

Hier geht es um einen Server, den jeder aus dem Internet erreichen kann. Für den eigenen PC oder das LAN reicht die [README](../README.de.md).
Ohne `-Internet` (Startskript) oder `--internet` (Server) kann sich von außen niemand verbinden. Das ändert sich nicht von selbst.

**Geprüft ist:** der Selbsttest unter Windows und unter Ubuntu 24.04 (in WSL2), und ein Server unter Ubuntu, dem ein Testspieler von Windows aus
auf demselben PC über die verschlüsselte Verbindung beigetreten ist. Zwei simulierte Spieler haben mit den Skripten für Anmeldung und Verbindung und mit 70 bis 700 ms
Antwortzeit einen ganzen Abend durchgespielt: Chat, Gruppe, Handel, Dungeon mit Boss, Abbruch und neue Anmeldung. **Noch nicht geprüft:** das echte Spiel über diese Verbindung, zwei PCs in
verschiedenen Netzen, ein gemieteter Server und viele Spieler über lange Zeit. Fang klein an, mit Leuten, die du kennst.

## Was geschützt ist und was nicht

- Im Internet-Modus laufen Anmeldung und Spiel über TLS. Wer unterwegs mitliest, sieht weder Passwörter noch Chat und kann nichts verändern.
  Das Spiel selbst kann das nicht, deshalb läuft bei jedem Mitspieler `tunnel.ps1` und reicht die Daten weiter. Das erledigen die Startskripte.
- Im LAN ist nur die Anmeldung so verschlüsselt. Die eigene Verschlüsselung des Spiels ist schwach: Wer dort mithören kann, kann alles lesen und verändern.
- Der **Fingerabdruck** beweist, dass man mit deinem Server spricht. Er steckt in der Einladung, niemand muss ihn abtippen. Schicke die Einladung direkt, denn wer sie
  unterwegs austauscht, könnte Mitspieler auf seinen Server locken. Geheim ist sie nicht. Genauer erklärt in [Einrichtung im Detail](SETUP.de.md#was-ist-der-fingerabdruck).
- Passwörter sind immer Pflicht. Anmeldeversuche, Verbindungen und Nachrichten sind je Adresse und Konto begrenzt.
- Gegen eine große Datenflut (DDoS) kann der Server nichts tun, das kann nur dein Anbieter.
- Du kannst auf deinem Server alles lesen, auch den Chat zwischen Spielern. Sag das deinen Mitspielern.
- Keinen Proxy oder Tunneldienst davorschalten. Sonst scheinen alle von einer Adresse zu kommen, und die Grenzen greifen nicht richtig.

## Ports

| Port | Zweck |
|---|---|
| TCP 8001 | Spiel |
| TCP 8101 | Anmeldung (Port des Spiels + 100) |

Nur diese beiden öffnen. Ändern lassen sie sich in `data\server.json` mit `port` und `loginPort`.

Zu Hause leitest du beide im Router an den PC mit dem Server weiter. Der Server benutzt IPv4. Hat dein Anschluss keine öffentliche IPv4-Adresse
(oft DS-Lite oder CGNAT genannt), erreicht dich niemand. Dann hilft der nächste Abschnitt oder ein gemieteter Server.

### Zu Hause ohne Einstellungen am Router

Mit einem kostenlosen Programm wie Tailscale entsteht ein eigenes Netz zwischen deinem PC und denen deiner Mitspieler. Der Router bleibt, wie er ist, und es geht auch ohne
öffentliche IPv4-Adresse. Der Server läuft trotzdem mit `-Internet`, also mit Passwörtern und TLS.

1. Alle installieren [Tailscale](https://tailscale.com/download) und melden sich an, jeder mit seinem eigenen Konto.
2. Auf der Seite [Machines](https://console.tailscale.com/admin/machines) gibst du nur deinen PC frei: im Menü neben ihm „Share“, den Link kopieren und deinem Mitspieler schicken.
   Er öffnet ihn und nimmt an. Mehr als diesen einen PC sieht er nicht.
3. `launcher.cmd`, „Host internet“. Die Adresse deines PCs bei Tailscale (sie beginnt mit `100.`) steht schon im Feld und damit in der Einladung.
4. Fragt Windows nach der Firewall, genügt „Private Netzwerke“.

Jeder Mitspieler hat dabei seine eigene Adresse, die Grenzen je Adresse greifen also weiter.

## Windows

Du brauchst dasselbe wie in der [README](../README.de.md#was-du-brauchst), auch das installierte Spiel.

1. `launcher.cmd` doppelklicken und „Host internet“ wählen. Trage deine Internetadresse ein, dann steht sie gleich in der Einladung. Beim ersten Mal legst du ein Passwort
   für dein Konto fest, es wird Verwalter. Nimm ein langes. Ohne Fenster geht dasselbe mit `.\start.cmd -Internet -NurServer -Account <Name>`.
2. Nach dem Start erscheinen die Ports und die Einladung für deine Mitspieler. Steht dort noch `<address>`, ersetze es durch deine Internetadresse.
3. Fragt Windows nach der Firewall, für deine Netzwerkart erlauben. Du kannst die Regel auch selbst anlegen, in einer PowerShell als Administrator:

```powershell
New-NetFirewallRule -DisplayName "CloudriseReborn" -Direction Inbound -Protocol TCP -LocalPort 8001,8101 -Action Allow
```

4. Die beiden Ports im Router weiterleiten.

Zum Beenden im Serverfenster Strg+C drücken.

## Linux

Der Server läuft ohne Fenster und ohne das Spiel. Er braucht aber Spieldaten, die aus einem installierten Spiel entstehen. Deshalb bereitest du ihn auf einem Windows-PC vor.

**1. Auf dem Windows-PC** im Projektordner einmal `.\start.cmd` ausführen, damit es `data\content` gibt. Dann die Linux-Fassung bauen:

```powershell
dotnet publish server -c Release -r linux-x64 --self-contained -o publish
```

**2. Auf den Linux-Server kopieren:** den Ordner `publish` nach `/opt/cloudrise/app`, den Ordner `bosses` (Abläufe der Bosskämpfe) nach `/opt/cloudrise/bosses` und den Ordner `data\content` nach `/opt/cloudrise/data/content`,
zum Beispiel mit `scp` oder WinSCP. In `data/content` stehen Texte des Spiels: nur auf den eigenen Server kopieren und nicht veröffentlichen.

**3. Auf dem Linux-Server** (hier Ubuntu 24.04). .NET ist dabei, es fehlt nur die ICU-Bibliothek:

```bash
sudo apt install libicu74
sudo useradd --system --home /opt/cloudrise --shell /usr/sbin/nologin cloudrise
sudo chmod +x /opt/cloudrise/app/CloudriseReborn
sudo chown -R cloudrise: /opt/cloudrise/data
sudo chmod 700 /opt/cloudrise/data
cd /opt/cloudrise
sudo -u cloudrise ./app/CloudriseReborn --create-admin <Name> --data /opt/cloudrise/data
sudo -u cloudrise ./app/CloudriseReborn --fingerprint --data /opt/cloudrise/data
```

**4. Als Dienst:** diesen Text als `/etc/systemd/system/cloudrise.service` speichern:

```ini
[Unit]
Description=CloudriseReborn game server
Wants=network-online.target
After=network-online.target

[Service]
User=cloudrise
WorkingDirectory=/opt/cloudrise
ExecStart=/opt/cloudrise/app/CloudriseReborn --internet --data /opt/cloudrise/data
Restart=on-failure
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=true
PrivateTmp=true
ReadWritePaths=/opt/cloudrise/data

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now cloudrise
journalctl -u cloudrise -f
```

**5. Firewall**, falls du `ufw` benutzt (gemietete Server haben oft noch eine auf der Webseite des Anbieters):

```bash
sudo ufw allow 8001/tcp
sudo ufw allow 8101/tcp
```

## So treten Mitspieler bei

Mitspieler brauchen Windows, eine eigene Installation des Spiels und dieses Projekt. In `launcher.cmd` wählen sie „Join“ und fügen deine
Einladung ein. Für einen Linux-Server setzt du sie selbst zusammen: `cloudrise:<Adresse>:8001:8101:<Fingerabdruck>`. Oder sie starten dies, als Adresse geht eine IPv4-Adresse oder ein Name:

```powershell
.\start.cmd -Server <Adresse> -Account <eigener Name> -NeuesKonto -Fingerprint <von dir>
```

Ab dem zweiten Mal reichen `-Server` und `-Account`. Hast du die Ports geändert, kommen `-Port` und `-LoginPort` dazu. Ein kleines minimiertes Fenster
gehört zur sicheren Verbindung. Es muss beim Spielen offen bleiben und schließt sich danach von selbst.

## Konten

In der Vorgabe kann sich jeder, der den Server erreicht, ein Konto anlegen. Willst du selbst entscheiden, setze `"registration": false` in `server.json`
([Vorlage](../server.example.json)), starte neu und lege Konten mit `--set-password` an.

Diese Befehle laufen auf dem Rechner mit dem Server, unter Windows mit `.\server\bin\Release\net10.0\CloudriseReborn.exe` und `--data data`,
unter Linux mit `sudo -u cloudrise /opt/cloudrise/app/CloudriseReborn` und `--data /opt/cloudrise/data`:

| Befehl | Wirkung |
|---|---|
| `--create-admin <Name>` | Neues Verwalterkonto, fragt nach dem Passwort |
| `--set-password <Name>` | Neues Konto, oder ein neues Passwort für ein vorhandenes |
| `--list-accounts` | Namen, Rollen und Erstellungszeit |
| `--grant-admin <Name>`, `--revoke-admin <Name>` | Rolle ändern |
| `--fingerprint` | Fingerabdruck für die Mitspieler |

Im Spiel können Verwalter mit `!grantadmin Name` Adminrechte vergeben und mit `!revokeadmin Name` wieder entziehen.
Als Name geht der vollständige Konto- oder Charaktername, auch bei Spielern, die offline sind. Bei Mehrdeutigkeit wähle das Konto mit `account:Name`.
Die Vergabe gilt ab der nächsten Anmeldung, der Entzug sofort. Das letzte Verwalterkonto behält seine Rolle.

Charaktere gehören zum Kontonamen. Auf dem eigenen PC ohne Passwort ist das `local`. Nimm auch im Internet-Modus `local`, dann behältst du deine Figuren.
Von außen kann niemand `local` oder einen Namen beanspruchen, der schon Charaktere hat. Ein Passwort bekommen sie nur von dir, am Server. Spielst du lokal
unter einem anderen Namen, gib ihm ein Passwort, bevor du andere hereinlässt.

Im Spiel zeigt `!help` die Befehle für Verwalter, darunter `!kick`, `!ban` und `!unban`, siehe [COMMANDS.md](COMMANDS.md) (englisch).

## Der Shop

Die Shop-Verwaltung startet mit dem Server. In einem Serverfenster steht dort ihr Link; ein Dienst schreibt keinen Link, weil seine Ausgabe in einem Protokoll landet.
Den Link zeigt dieser Befehl mit demselben Datenordner (er nennt nur die Adresse der Seite, die schon läuft):

```sh
./CloudriseReborn --shop-admin --data data --no-browser
```

Vom eigenen PC per SSH dorthin tunneln: `ssh -L 8201:127.0.0.1:8201 du@server`, dann die angezeigte Adresse öffnen. Der Port ist der Spielport + 200
(`--shop-port` ändert ihn). **Diesen Port nicht in Router oder Firewall freigeben.** Die Seite hört nur auf 127.0.0.1 und hat kein eigenes Passwort, nur den Schlüssel in der Adresse,
der gleich bleibt (`data/shop-key.txt`). Der laufende Server liest `data/shop.json` nach jeder Änderung neu. Ohne Spielordner gibt es keine Bilder;
Namen sind übersetzt, wenn `data/content/shopnames.json` von einem Windows-PC mitkopiert wurde, der die Seite einmal geöffnet hat.

## Sicherung

Server beenden, den **ganzen Ordner `data`** an einen sicheren Ort kopieren, wieder starten. Darin liegen Konten, Charaktere, Einstellungen und der Schlüssel zum
Fingerabdruck. Geht der Schlüssel (`login-certificate.pfx`) verloren, brauchen alle Mitspieler den neuen Fingerabdruck. Stiehlt ihn jemand, kann er sich als dein Server ausgeben.
Sicherungen nicht weitergeben.
Der Server macht auch selbst Kopien der Datenbank, siehe [DATABASE.md](DATABASE.md#sicherungen), aber sie liegen auf derselben Platte.

```bash
sudo systemctl stop cloudrise
sudo sh -c 'umask 077; tar -czf /root/cloudrise-$(date +%F).tar.gz -C /opt/cloudrise data'
sudo systemctl start cloudrise
```

Zum Wiederherstellen den Server beenden und den Ordner zurücklegen.

## Aktualisieren

Vorher sichern und [CHANGELOG.md](../CHANGELOG.md) lesen.

- **Windows:** Server beenden, `git pull`, wieder starten.
- **Linux:** auf dem Windows-PC `git pull`, einmal `.\start.cmd` und den Befehl `dotnet publish` ausführen. Den Dienst beenden,
  `/opt/cloudrise/app` ersetzen und `data\content` neu kopieren. Die Zeilen mit `chmod +x` und `chown` wiederholen und den Dienst starten. Sind die Spieldaten zu alt, sagt es der Server und startet nicht.

Die Mitspieler sollten ebenfalls aktualisieren. Betreibst du eine veränderte Fassung, musst du deinen Mitspielern laut [Lizenz](../LICENSE) den Quelltext anbieten.

## Wenn etwas nicht klappt

| Problem | Was du prüfen kannst |
|---|---|
| Niemand kommt auf den Server | Läuft er? Sind beide Ports im Router **und** in der Firewall offen? Öffentliche IPv4-Adresse? |
| „The fingerprint does not match“ | Der Mitspieler hat einen falschen oder alten, oder es ist nicht dein Server. Ein Passwort wurde nicht gesendet |
| „The game data is missing or does not fit“ | `data\content` von einem PC mit derselben Fassung dieses Projekts neu kopieren |
| „Data folder in use“ | Ein anderer Server benutzt diesen Datenordner schon |
| Etwas anderes | `data/server.log`. Darin stehen Namen und Adressen der Spieler, also nicht öffentlich posten |
