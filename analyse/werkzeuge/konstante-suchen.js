// konstante-suchen.js <const> [nameRegex]: functions that load an integer constant, with the names they use
const {parse}=require('./lua-listing.js');const fs=require('fs'),B=__dirname+'/../arbeitsdaten/skripte',ix=JSON.parse(fs.readFileSync(B+'.json')),b=fs.readFileSync(B+'.bin');
const [,,K,nr='.']=process.argv;const re=new RegExp(nr),pat=Buffer.alloc(9);pat[0]=0x13;pat.writeBigInt64LE(BigInt(K),1);
for(const n in ix){if(!re.test(n)||!/luac$/.test(n))continue;const d=b.subarray(ix[n].o,ix[n].o+ix[n].n);if(d.indexOf(pat)<0)continue;let f;try{f=parse(d)}catch{console.log(n,'?');continue}
 const w=g=>{if(g.k.includes(K))console.log(n,'L'+g.l0,'|',g.k.filter(x=>/^"|^[A-Za-z_"]/.test(x)).slice(0,9).join(' ').slice(0,150));g.p.forEach(w)};w(f)}
