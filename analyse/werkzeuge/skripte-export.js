// skripte-export.js <target> <part> <parts>, e.g. ../skripte 0 1
// Writes every script of the client in readable form: Lua bytecode as a listing, xml/toc/config as they are.
const fs=require('fs'),path=require('path');const {parse,show}=require('./lua-listing.js');const O=process.argv[2];const part=+process.argv[3],of=+process.argv[4];
const ix=JSON.parse(fs.readFileSync(__dirname+'/../arbeitsdaten/skripte.json')),b=fs.readFileSync(__dirname+'/../arbeitsdaten/skripte.bin');let ok=0,bad=[];
Object.keys(ix).forEach((n,i)=>{if(i%of!==part||n.includes('..')||/[:*?"<>|]/.test(n))return;const d=b.subarray(ix[n].o,ix[n].o+ix[n].n);let out,f=path.join(O,n);
 if(n.endsWith('.luac')){f+='.txt';const o=[];try{show(parse(d),n,o,0,null);out=o.join('\n')}catch(e){bad.push(n+' '+e.message);return}}else out=d;
 fs.mkdirSync(path.dirname(f),{recursive:true});fs.writeFileSync(f,out);ok++});
console.log(part,'ok',ok,'fehler',bad.length,bad.slice(0,3));
