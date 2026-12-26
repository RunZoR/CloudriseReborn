// Legt Kategorien, Kanäle und den Changelog-Webhook im Discord-Server an.
//   node discord/einrichten.js             zeigt nur, was passieren würde
//   node discord/einrichten.js --anlegen   legt an, was fehlt
// Vorhandenes wird weder gelöscht noch umbenannt oder verschoben. Gleiche Namen zählen als vorhanden.
// Der Bot-Token steht in data/discord-token.txt (nicht im Git). Token und Webhook-Adresse werden nie ausgegeben.
'use strict';
const fs = require('fs');
const path = require('path');
const { spawnSync } = require('child_process');

const PLAN = [
  { kategorie: 'INFO', kanaele: [
    { name: '👋・arrivals', thema: 'New members arrive here', nurLesen: true },
    { name: '📜・rules', thema: 'Rules for this server', nurLesen: true },
    { name: '📢・announcements', thema: 'News about CloudriseReborn', nurLesen: true },
    { name: '📝・changelog', thema: 'All changes, posted automatically', nurLesen: true },
  ] },
  { kategorie: 'COMMUNITY', kanaele: [
    { name: '💬・general', thema: 'Everything about the game' },
    { name: '📸・screenshots', thema: 'Pictures from the game' },
    { name: '🎲・off-topic', thema: 'Everything else' },
  ] },
  { kategorie: 'DEVELOPMENT', kanaele: [
    { name: '🐛・bug-reports', thema: 'What does not work' },
    { name: '💡・ideas', thema: 'Wishes and suggestions' },
  ] },
];

const TEXT = 0, KATEGORIE = 4, ANKUENDIGUNG = 5, FORUM = 15;
const SCHREIBEN = 1n << 11n;
const THREADS = (1n << 35n) | (1n << 36n) | (1n << 38n);
const WEBHOOK = 'CloudriseReborn Changelog';
const GEHEIMNIS = 'DISCORD_CHANGELOG_WEBHOOK';
const REPO = 'RunZoR/CloudriseReborn';

const anlegen = process.argv.includes('--anlegen');
const tokenDatei = path.join(__dirname, '..', 'data', 'discord-token.txt');
let token = '';

class Fehler extends Error {
  constructor(text, status) { super(text); this.status = status; }
}

async function api(methode, ziel, inhalt) {
  for (let versuch = 0; versuch < 5; versuch++) {
    const antwort = await fetch('https://discord.com/api/v10' + ziel, {
      method: methode,
      headers: {
        Authorization: 'Bot ' + token,
        'User-Agent': 'DiscordBot (https://discord.com, 1.0)',
        ...(inhalt ? { 'Content-Type': 'application/json' } : {}),
      },
      body: inhalt ? JSON.stringify(inhalt) : undefined,
    });
    const daten = await antwort.json().catch(() => null);
    if (antwort.status === 429) {
      await new Promise(r => setTimeout(r, ((daten && daten.retry_after) || 1) * 1000 + 200));
      continue;
    }
    if (!antwort.ok) throw new Fehler(`Discord antwortet ${antwort.status}: ${(daten && daten.message) || 'ohne Text'} (${methode})`, antwort.status);
    return daten;
  }
  throw new Fehler('Discord bremst zu lange, bitte später noch einmal starten.', 429);
}

async function kanalAnlegen(server, kanal, eltern) {
  const grund = { name: kanal.name, type: TEXT, topic: kanal.thema, parent_id: eltern };
  if (!kanal.nurLesen) return api('POST', `/guilds/${server}/channels`, grund);
  // Discord lässt den Bot nur Rechte sperren, die er selbst hat. Darum erst mit Threads, dann ohne.
  for (const sperre of [SCHREIBEN | THREADS, SCHREIBEN]) {
    try {
      return await api('POST', `/guilds/${server}/channels`, {
        ...grund, permission_overwrites: [{ id: server, type: 0, deny: sperre.toString() }],
      });
    } catch (e) {
      if (e.status !== 403) throw e;
    }
  }
  console.log(`  Hinweis: #${kanal.name} konnte nicht auf „nur lesen“ gestellt werden. Bitte in Discord beim Kanal für @everyone „Nachrichten senden“ abschalten.`);
  return api('POST', `/guilds/${server}/channels`, grund);
}

async function webhookEinrichten(kanal) {
  const vorhandene = await api('GET', `/channels/${kanal}/webhooks`);
  let hook = vorhandene.find(w => w.name === WEBHOOK && w.token);
  console.log(hook ? 'Webhook ist schon da.' : 'Webhook wird angelegt.');
  if (!hook) hook = await api('POST', `/channels/${kanal}/webhooks`, { name: WEBHOOK });
  const gh = spawnSync('gh', ['secret', 'set', GEHEIMNIS, '--repo', REPO], {
    input: `https://discord.com/api/webhooks/${hook.id}/${hook.token}`, encoding: 'utf8',
  });
  if (gh.status === 0) console.log(`Webhook-Adresse als Secret ${GEHEIMNIS} in ${REPO} gespeichert.`);
  else {
    console.log(`Das Secret ließ sich nicht speichern (gh): ${(gh.stderr || (gh.error && gh.error.message) || '').trim()}`);
    console.log('Bitte „gh auth login“ ausführen und dieses Skript noch einmal starten.');
    process.exitCode = 1;
  }
}

async function main() {
  token = fs.existsSync(tokenDatei) ? fs.readFileSync(tokenDatei, 'utf8').replace(/^﻿/, '').trim() : '';
  if (!token) {
    console.log(`Kein Token gefunden. Bitte den Bot-Token in diese Datei schreiben:\n  ${tokenDatei}\n\nGeplant:`);
    for (const k of PLAN) console.log(`  ${k.kategorie}: ${k.kanaele.map(c => '#' + c.name + (c.nurLesen ? ' (nur lesen)' : '')).join(', ')}`);
    process.exitCode = 1;
    return;
  }

  const gilden = await api('GET', '/users/@me/guilds');
  if (gilden.length !== 1) {
    throw new Fehler(gilden.length === 0
      ? 'Der Bot ist noch auf keinem Server. Bitte zuerst über den Einladungslink hinzufügen.'
      : `Der Bot ist auf ${gilden.length} Servern. Bitte von den anderen entfernen, damit nichts im falschen landet.`);
  }
  const server = gilden[0].id;
  console.log(`Discord-Server: ${gilden[0].name}${anlegen ? '' : '  (nur Vorschau, nichts wird geändert)'}`);

  const vorhanden = await api('GET', `/guilds/${server}/channels`);
  // Ein Emoji oder Trennzeichen vor dem Namen zählt beim Vergleich nicht.
  const kern = n => n.toLowerCase().replace(/^[^\p{L}\p{N}]+/u, '');
  const gleich = (a, b) => kern(a) === kern(b);
  let changelog = null;
  for (const k of PLAN) {
    let kategorie = vorhanden.find(c => c.type === KATEGORIE && gleich(c.name, k.kategorie));
    const fehlend = [];
    for (const kanal of k.kanaele) {
      const da = vorhanden.find(c => [TEXT, ANKUENDIGUNG, FORUM].includes(c.type) && gleich(c.name, kanal.name));
      if (!da) { fehlend.push(kanal); continue; }
      console.log(`  vorhanden: #${da.name}`);
      if (kanal.name.endsWith('changelog')) changelog = da;
    }
    if (!fehlend.length) continue;
    if (!kategorie) {
      console.log(`  ${anlegen ? 'lege an' : 'würde anlegen'}: Kategorie ${k.kategorie}`);
      if (anlegen) kategorie = await api('POST', `/guilds/${server}/channels`, { name: k.kategorie, type: KATEGORIE });
    }
    for (const kanal of fehlend) {
      console.log(`  ${anlegen ? 'lege an' : 'würde anlegen'}: #${kanal.name}${kanal.nurLesen ? ' (nur lesen)' : ''}`);
      if (!anlegen) continue;
      const neu = await kanalAnlegen(server, kanal, kategorie.id);
      if (kanal.name.endsWith('changelog')) changelog = neu;
    }
  }

  if (!anlegen) {
    console.log('Zum Ausführen: node discord/einrichten.js --anlegen');
    return;
  }
  if (changelog.type === FORUM) throw new Fehler('#changelog ist ein Forum, dort kann der Webhook nicht posten.');
  await webhookEinrichten(changelog.id);
}

main().catch(e => {
  // Nur eigene Meldungen ausgeben: Fremde Fehlertexte könnten Token oder Adressen enthalten.
  console.error(e instanceof Fehler ? e.message : `Unerwarteter Fehler (${e.name}). Ist das Internet da und der Token vollständig?`);
  process.exitCode = 1;
});
