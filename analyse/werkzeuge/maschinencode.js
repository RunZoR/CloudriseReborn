// maschinencode.js <0xaddr>... : disassemble containing function(s), annotate strings/imports
const {execFileSync}=require('child_process'),fs=require('fs');const EXE=require('./client-ordner.js')+'/bin64/gujianol.exe';const d=fs.readFileSync(EXE);
const e=d.readUInt32LE(60),n=d.readUInt16LE(e+6),o=d.readUInt16LE(e+20);const S=[];for(let i=0;i<n;i++){const s=e+24+o+40*i;S.push({nm:d.toString('latin1',s,s+8).replace(/\0/g,''),vs:d.readUInt32LE(s+8),va:d.readUInt32LE(s+12),rs:d.readUInt32LE(s+16),ro:d.readUInt32LE(s+20)})}
const r2o=r=>{for(const s of S)if(r>=s.va&&r<s.va+s.rs)return r-s.va+s.ro;return -1};const P=S.find(s=>s.nm=='.pdata');
const z=o=>{let q=o;while(d[q]>=32&&d[q]<127)q++;return d[q]==0&&q-o>1?d.toString('latin1',o,q):null};
const imp={};let i=r2o(d.readUInt32LE(e+24+112+8));for(;d.readUInt32LE(i+12);i+=20){const dl=z(r2o(d.readUInt32LE(i+12)));let t=r2o(d.readUInt32LE(i)),a=d.readUInt32LE(i+16);for(let k=0;;k++){const lo=d.readUInt32LE(t+k*8),hi=d.readUInt32LE(t+k*8+4);if(!lo&&!hi)break;imp[a+k*8]=dl+'!'+((hi>>>31)?'#'+(lo&65535):z(r2o(lo)+2))}}
function fn(r){let lo=0,hi=(P.vs/12|0)-1;while(lo<=hi){const m=lo+hi>>1,b=d.readUInt32LE(P.ro+m*12),en=d.readUInt32LE(P.ro+m*12+4);if(r<b)hi=m-1;else if(r>=en)lo=m+1;else return[b,en]}return[r,r+0x60]}
for(const a of process.argv.slice(2)){const pr=a.split('-').map(x=>Number(BigInt(x)-0x140000000n));const[b,en]=pr.length>1?pr:fn(pr[0]);const H=x=>'0x'+(0x140000000+x).toString(16);console.log('=== '+H(b)+'-'+H(en));
const db=process.env.DUMPBIN||'C:/Program Files/Microsoft Visual Studio/18/Community/VC/Tools/MSVC/14.51.36231/bin/Hostx64/x64/dumpbin.exe';
const out=execFileSync(db,['/nologo','/disasm:nobytes',`/range:${H(b)},${H(en-1)}`,EXE],{maxBuffer:1<<28}).toString();
for(const l of out.split('\n')){const m=l.match(/^\s+0000000(1[0-9A-F]{8}): (.*?)\s*$/);if(!m)continue;let t=m[2].replace(/\s+/g,' ').replace(/0000000(1[0-9A-F]{8})h?/g,'$1');const r=t.match(/\[(1[0-9A-F]{8})\]/);if(r){const v=parseInt(r[1],16)-0x140000000;if(imp[v])t+=' ; '+imp[v];else{const f=r2o(v);const s=f>0&&/lea/.test(t)?z(f):null;if(s)t+=' ; "'+s.slice(0,80)+'"'}}console.log(m[1].slice(2)+' '+t)}}
