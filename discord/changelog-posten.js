// Postet die neuen Einträge aus CHANGELOG.md als eine Nachricht nach Discord.
// Läuft in GitHub (.github/workflows/discord-changelog.yml) bei jedem Push auf main.
//   node discord/changelog-posten.js <alter Commit> <neuer Commit> [--probe]
// --probe zeigt die Nachricht nur an. Die Webhook-Adresse kommt aus DISCORD_CHANGELOG_WEBHOOK und wird nie ausgegeben.
'use strict';
const { execFileSync } = require('child_process');

// Ein Eintrag ist eine Zeile mit „- “ samt ihren eingerückten Folgezeilen.
function eintraege(text) {
  const liste = [];
  let offen = false;
  for (const zeile of text.split(/\r?\n/)) {
    if (zeile.startsWith('- ')) { liste.push(zeile.slice(2).trim()); offen = true; }
    else if (offen && /^\s+\S/.test(zeile)) liste[liste.length - 1] += ' ' + zeile.trim();
    else offen = false;
  }
  return liste;
}

// Neu ist, was es vorher nicht gab. Wurde ein Eintrag nur hinten umformuliert, zählt er nicht noch einmal.
function neue(alt, neu) {
  const anfang = e => e.slice(0, 40);
  const frei = new Map();
  for (const e of alt) frei.set(anfang(e), (frei.get(anfang(e)) || 0) + 1);
  const unveraendert = new Set(alt);
  const rest = [];
  for (const e of neu) {
    if (unveraendert.has(e)) frei.set(anfang(e), frei.get(anfang(e)) - 1);
    else rest.push(e);
  }
  return rest.filter(e => {
    const n = frei.get(anfang(e)) || 0;
    if (n > 0) frei.set(anfang(e), n - 1);
    return n <= 0;
  });
}

// Höchstens 6000 Zeichen je Nachricht und 4096 je Kasten (Grenzen von Discord).
function nachricht(liste) {
  const kaesten = [''];
  let gesamt = 0, gezeigt = 0;
  for (const e of liste) {
    const punkt = '• ' + (e.length > 1500 ? e.slice(0, 1497) + '…' : e) + '\n';
    if (gesamt + punkt.length > 5700) break;
    if (kaesten[kaesten.length - 1].length + punkt.length > 4000) kaesten.push('');
    kaesten[kaesten.length - 1] += punkt;
    gesamt += punkt.length;
    gezeigt++;
  }
  if (gezeigt < liste.length) kaesten[kaesten.length - 1] += `… and ${liste.length - gezeigt} more changes.`;
  return {
    username: 'CloudriseReborn',
    allowed_mentions: { parse: [] },
    embeds: kaesten.map((text, i) => ({ ...(i ? {} : { title: 'New in CloudriseReborn' }), description: text, color: 0x4f8ad9 })),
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
    console.log('Kein Vergleich möglich (neuer Zweig oder überschriebener Verlauf). Nichts gepostet.');
    return;
  }
  const liste = neue(eintraege(alt), eintraege(neu));
  if (!liste.length) return console.log('Keine neuen Einträge. Nichts gepostet.');
  if (probe) return console.log(JSON.stringify(nachricht(liste), null, 2));
  const adresse = process.env.DISCORD_CHANGELOG_WEBHOOK;
  if (!adresse) return console.log('Secret DISCORD_CHANGELOG_WEBHOOK fehlt noch. Nichts gepostet.');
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

main().catch(e => { console.error(e.message); process.exitCode = 1; });
