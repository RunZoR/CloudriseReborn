// Actor properties: number, name, type (table inside gujianol.exe)
const fs=require('fs');const b=fs.readFileSync(require('./client-ordner.js')+'/bin64/gujianol.exe');
const pe=b.readUInt32LE(60),n=b.readUInt16LE(pe+6),so=pe+24+b.readUInt16LE(pe+20);const S=[];for(let i=0;i<n;i++){const s=so+40*i;S.push([b.readUInt32LE(s+12),b.readUInt32LE(s+16),b.readUInt32LE(s+20)])}
const r2o=r=>{for(const [v,z,o] of S)if(r>=v&&r<v+z)return r-v+o;return -1};const str=v=>{const o=r2o(v-0x140000000);if(o<0)return null;let e=o;while(b[e])e++;return b.toString('utf8',o,e)};
let o=r2o(0x143105360-0x140000000)-16;for(let i=0;i<4000;i++,o+=24){const id=Number(b.readBigUInt64LE(o));if(id!==i+1)break;console.log(id,str(Number(b.readBigUInt64LE(o+8))),str(Number(b.readBigUInt64LE(o+16))))}
