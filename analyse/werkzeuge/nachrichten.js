// node nachrichten.js <Modul>  Welche Nachrichten ein Client-Modul empfängt und sendet, z. B. trade, team, home, guild, mail. Ohne Modul: Anzahl je Modul.
// Liest die Listings in ../skripte/modules (vorher skripte-export.js ausführen).
const fs = require('fs'), path = require('path'), root = path.join(__dirname, '../skripte/modules');
const files = d => fs.readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? files(path.join(d, e.name)) : e.name.endsWith('.luac.txt') ? [path.join(d, e.name)] : []);
function scan(file) {
  const lines = fs.readFileSync(file, 'utf8').split(/\r?\n/), regs = {}, handlers = [], sends = [], heads = [];
  let fn = '', params = '', top = true, closure = {}, send = null, stub = null, stubNo = 0;
  lines.forEach((l, i) => {
    let m;
    if ((m = l.match(/^(\s*)function (\S+?)\((.*?)\) -- L/))) { fn = m[2].replace(/"/g, ''); params = m[3]; top = m[1] === ''; send = null; for (const k in regs) delete regs[k]; if (m[1].length === 2) heads.push({ fn, params, line: i + 1 }); return; }
    if ((m = l.match(/^\s*\d+ (R\d+) = closure#(\d+)/))) closure[m[1]] = +m[2];
    if (top && (m = l.match(/^\s*\d+ R\d+\[(\d+)\] = (R\d+)$/)) && closure[m[2]] !== undefined) handlers.push([+m[1], closure[m[2]]]);
    // SetStub(number, function): the number first, then a register or the function itself
    if ((m = l.match(/OP49 A(\d+) .*"SetStub(?:Internal)?"|^\s*\d+ R(\d+) = .*"SetStub(?:Internal)?"\]/))) { stub = +(m[1] ?? m[2]); stubNo = 0; }
    else if (stub !== null && (m = l.match(/^\s*\d+ R(\d+) = (\d+)$/)) && +m[1] === stub + 1) stubNo = +m[2];
    else if (stub !== null && stubNo && (m = l.match(/^\s*\d+ R(\d+) = (?:closure#(\d+)|(R\d+)|_ENV\["(.+?)"\])/)) && +m[1] === stub + 2) { const c = m[4] ?? (top ? m[2] ?? closure[m[3]] : undefined); if (c !== undefined) handlers.push([stubNo, m[4] ?? +c]); stub = null; }
    if ((m = l.match(/OP49 A(\d+) .*"(?:net_manager|_)_send"/))) send = 'R' + (+m[1] + 1);
    else if ((m = l.match(/^\s*\d+ (R\d+) = (\d+)$/)) && m[1] === send) { sends.push([+m[2], fn, params, i + 1]); send = null; }
  });
  return { receives: handlers.map(([n, c]) => [n, typeof c === 'string' ? heads.find(h => h.fn === c) : heads[c]]).map(([n, h]) => [n, h?.params ?? '?', h?.line ?? 0, h && !h.fn.startsWith('#') ? '  ' + h.fn : '']), sends };
}
const want = process.argv[2];
for (const m of want ? [want] : fs.readdirSync(root)) {
  if (!fs.existsSync(path.join(root, m)) || !fs.statSync(path.join(root, m)).isDirectory()) { if (want) console.log('Modul nicht gefunden:', m); continue; }
  const all = files(path.join(root, m)).map(f => [path.relative(root, f).replace(/\\/g, '/'), scan(f)]);
  if (!want) { const r = all.reduce((a, [, s]) => a + s.receives.length, 0), g = all.reduce((a, [, s]) => a + s.sends.length, 0); if (r + g) console.log(`${m}: empfängt ${r}, sendet ${g}`); continue; }
  for (const [f, s] of all) if (s.receives.length + s.sends.length) {
    console.log('\n' + f);
    for (const [n, p, l, name] of s.receives) console.log(`  Server → Client ${n}(${p})  Zeile ${l}${name}`);
    for (const [n, name, p, l] of s.sends) console.log(`  Client → Server ${n}  in ${name}(${p})  Zeile ${l}`);
  }
}
