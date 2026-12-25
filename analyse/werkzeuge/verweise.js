// verweise.js refs <str|0xVA>... : find strings/VAs, rip-rel + abs pointer refs with containing function
const fs=require('fs');const d=fs.readFileSync(require('./client-ordner.js')+'/bin64/gujianol.exe');
const e=d.readUInt32LE(60),n=d.readUInt16LE(e+6),o=d.readUInt16LE(e+20);const S=[];for(let i=0;i<n;i++){const s=e+24+o+40*i;S.push({nm:d.toString('latin1',s,s+8).replace(/\0/g,''),vs:d.readUInt32LE(s+8),va:d.readUInt32LE(s+12),rs:d.readUInt32LE(s+16),ro:d.readUInt32LE(s+20)})}
const o2r=f=>{for(const s of S)if(f>=s.ro&&f<s.ro+s.rs)return f-s.ro+s.va};const r2o=r=>{for(const s of S)if(r>=s.va&&r<s.va+s.rs)return r-s.va+s.ro};
const P=S.find(s=>s.nm=='.pdata');const fnOf=r=>{let lo=0,hi=(P.vs/12|0)-1;while(lo<=hi){const m=lo+hi>>1,b=d.readUInt32LE(P.ro+m*12),en=d.readUInt32LE(P.ro+m*12+4);if(r<b)hi=m-1;else if(r>=en)lo=m+1;else return[b,en]}return null};
const h=r=>'0x'+(0x140000000+r).toString(16);const T=S[0];const targets=[];
for(const a of process.argv.slice(2)){if(/^0x/.test(a))targets.push([a,Number(BigInt(a)-0x140000000n)]);else{const b=Buffer.from('\0'+a+'\0','latin1');let i=-1,c=0;while((i=d.indexOf(b,i+1))>=0&&c++<5)targets.push([a,o2r(i+1)]);if(!c)console.log(a,'NOT FOUND')}}
const m=new Map();for(const[t,r]of targets)m.set(r,[]);
for(let i=T.ro;i<T.ro+T.rs-4;i++){const r=i-T.ro+T.va+4+d.readInt32LE(i);const l=m.get(r);if(l)l.push(i-T.ro+T.va)}
for(const[t,r]of targets){console.log(t,h(r));for(const x of m.get(r)){const f=fnOf(x);console.log('   code',h(x),'fn',f?h(f[0])+'-'+h(f[1]):'?')}const b=Buffer.alloc(8);b.writeBigUInt64LE(0x140000000n+BigInt(r));let i=-1,c=0;while((i=d.indexOf(b,i+1))>=0&&c++<6)console.log('   ptr @',h(o2r(i)),'next',d.readBigUInt64LE(i+8).toString(16),'prev',d.readBigUInt64LE(i-8).toString(16))}
