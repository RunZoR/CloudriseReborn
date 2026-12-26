// Postet die neuen Einträge aus CHANGELOG.md als eine Nachricht nach Discord.
// Läuft in GitHub (.github/workflows/discord-changelog.yml) einmal am Tag.
//   node .github/changelog-posten.js <alter Commit> <neuer Commit> [--probe]
// --probe zeigt die Nachricht nur an. Die Webhook-Adresse kommt aus DISCORD_CHANGELOG_WEBHOOK und wird nie ausgegeben.
'use strict';
const { execFileSync } = require('child_process');

// Ein Eintrag ist eine Zeile mit „- “ samt ihren eingerückten Folgezeilen (Einzelheiten, die nicht gepostet werden).
// Die erste Zeile steht in liste[i].kopf, der ganze Eintrag in liste[i].alles. Format: AGENTS.md, „Changelog geht nach Discord“.
function eintraege(text) {
  const liste = [];
  let offen = false;
  for (const zeile of text.split(/\r?\n/)) {
    if (zeile.startsWith('- ')) { liste.push({ kopf: zeile.slice(2).trim(), alles: zeile.slice(2).trim() }); offen = true; }
    else if (offen && /^\s+\S/.test(zeile)) liste[liste.length - 1].alles += ' ' + zeile.trim();
    else offen = false;
  }
  return liste;
}

// Neu ist, was es vorher nicht gab. Wurde ein Eintrag nur hinten umformuliert, zählt er nicht noch einmal.
function neue(alt, neu) {
  const anfang = e => e.alles.slice(0, 40);
  const frei = new Map();
  for (const e of alt) frei.set(anfang(e), (frei.get(anfang(e)) || 0) + 1);
  const unveraendert = new Set(alt.map(e => e.alles));
  const rest = [];
  for (const e of neu) {
    if (unveraendert.has(e.alles)) frei.set(anfang(e), frei.get(anfang(e)) - 1);
    else rest.push(e);
  }
  return rest.filter(e => {
    const n = frei.get(anfang(e)) || 0;
    if (n > 0) frei.set(anfang(e), n - 1);
    return n <= 0;
  });
}

const GRUPPEN = { New: '✨ New', Improved: '🔧 Improved', Fixed: '🐛 Fixed' };
const ALLES = 'https://github.com/RunZoR/CloudriseReborn/blob/main/CHANGELOG.md';

const kuerzen = (t, max) => t.length > max ? t.slice(0, max - 1).replace(/\s+\S*$/, '') + '…' : t;
const ersterSatz = t => (t.match(/^.*?[.!?](?=\s|$)/) || [t])[0];

// Ein Stichpunkt. Passt der Eintrag nicht zum Format, bleibt sein erster Satz ohne Klammern und Codezeichen.
function punkt({ kopf }) {
  const [, art, rest] = kopf.match(/^(?:(New|Improved|Fixed):\s*)?(.*)$/);
  const [, titel, satz] = rest.match(/^\*\*(.+?)\*\*\s*(.*)$/) || [null, null, rest];
  let text = ersterSatz(satz.replace(/\s*\([^)]*\)/g, '').replace(/`/g, ''));
  text = kuerzen(text, 180);
  if (!titel) text = text.charAt(0).toUpperCase() + text.slice(1);
  return { art: art || 'Improved', zeile: '• ' + (titel ? `**${titel}** ${text}` : text).trim() };
}

// Eine Nachricht mit einem Kasten, höchstens 4096 Zeichen (Grenze von Discord).
// Gleiche Stichpunkte und gleiche Titel derselben Gruppe stehen nur einmal da, der oberste (neueste) gewinnt.
function nachricht(liste, datum = new Date()) {
  const einmal = new Map();
  for (const p of liste.map(punkt)) {
    const schluessel = p.art + (p.zeile.match(/^• \*\*(.+?)\*\*/) || [null, p.zeile])[1].toLowerCase();
    if (!einmal.has(schluessel)) einmal.set(schluessel, p);
  }
  const punkte = [...einmal.values()];
  let text = '', gezeigt = 0;
  for (const [art, ueberschrift] of Object.entries(GRUPPEN)) {
    let kopf = (text ? '\n' : '') + `**${ueberschrift}**\n`;
    for (const p of punkte.filter(p => p.art === art)) {
      if (text.length + kopf.length + p.zeile.length > 3900) break;
      text += kopf + p.zeile + '\n';
      kopf = '';
      gezeigt++;
    }
  }
  if (gezeigt < punkte.length) text += `… and ${punkte.length - gezeigt} more changes.\n`;
  const tag = datum.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'Europe/Berlin' });
  return {
    username: 'CloudriseReborn',
    allowed_mentions: { parse: [] },
    embeds: [{ title: `CloudriseReborn update · ${tag}`, description: `${text}\n[Full changelog](${ALLES})`, color: 0x4f8ad9 }],
  };
}

function stand(commit) {
  return execFileSync('git', ['show', `${commit}:CHANGELOG.md`], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] });
}

async function main() {
  const [vorher, nachher] = process.argv.slice(2);
  const probe = process.argv.includes('--probe');
  let alt, neu;
  try {
    alt = stand(vorher);
    neu = stand(nachher);
  } catch {
    throw new Error('Kein Vergleich möglich: Stand im Verlauf nicht gefunden. Nichts gepostet.');
  }
  const liste = neue(eintraege(alt), eintraege(neu));
  if (!liste.length) return console.log('Keine neuen Einträge. Nichts gepostet.');
  if (probe) return console.log(JSON.stringify(nachricht(liste), null, 2));
  const adresse = process.env.DISCORD_CHANGELOG_WEBHOOK;
  if (!adresse) throw new Error('Secret DISCORD_CHANGELOG_WEBHOOK fehlt. Nichts gepostet.');
  let antwort;
  try {
    antwort = await fetch(adresse, {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(nachricht(liste)),
    });
  } catch {
    throw new Error('Discord nicht erreichbar.');
  }
  if (!antwort.ok) throw new Error(`Discord antwortet ${antwort.status}.`);
  console.log(`${liste.length} Einträge gepostet.`);
}

module.exports = { eintraege, nachricht };
if (require.main === module) main().catch(e => { console.error(e.message); process.exitCode = 1; });
