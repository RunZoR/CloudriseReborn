// Copies all scripts packed inside gujianol.exe to arbeitsdaten/skripte.bin and skripte.json
const fs=require('fs'),path=require('path');const d=fs.readFileSync(require('./client-ordner.js')+'/bin64/gujianol.exe');const out=__dirname+'/../arbeitsdaten/skripte';
const e=d.readUInt32LE(60),n=d.readUInt16LE(e+6),o=d.readUInt16LE(e+20);const secs=[];for(let i=0;i<n;i++){const s=e+24+o+40*i;const [vs,va,rs,ro]=[8,12,16,20].map(k=>d.readUInt32LE(s+k));secs.push({vs,va,rs,ro})}
const v2o=v=>{const r=Number(v-0x140000000n);for(const s of secs)if(r>=s.va&&r<s.va+s.rs)return r-s.va+s.ro;return -1};
const str=o=>{let q=o;while(d[q]>=32&&d[q]<127&&q-o<300)q++;return d[q]===0&&q>o?d.toString('latin1',o,q):null};
function lz4(s,i,end,ulen){const out=Buffer.alloc(ulen);let p=0;while(i<end&&p<ulen){const t=s[i++];let l=t>>4;if(l==15){let b;do{b=s[i++];l+=b}while(b==255)}s.copy(out,p,i,i+l);i+=l;p+=l;if(p>=ulen||i>=end)break;const off=s.readUInt16LE(i);i+=2;let m=t&15;if(m==15){let b;do{b=s[i++];m+=b}while(b==255)}m+=4;if(!off||off>p)throw Error('off');for(let k=0;k<m&&p<ulen;k++,p++)out[p]=out[p-off]}return {out,p}}

const q0=n=>d.readBigUInt64LE(n);const ds=secs[3];const idx={},parts=[];let pos=0,bad=0,conf=0;
for(let q=ds.ro;q+24<=ds.ro+ds.rs;q+=8){const on=v2o(q0(q)),sz=q0(q+8)&0xffffffffn,more=Number(q0(q+8)>>32n),dt=v2o(q0(q+16));if(on<0||dt<0||sz<12n||sz>0x4000000n)continue;const nm=str(on);if(!nm||!/^[\w\/ .@-]+\.\w{1,8}$/.test(nm))continue;if(q0(dt+16)!==sz)continue;
 const us=d.readUInt32LE(dt+24),len=d.readUInt32LE(dt+32);let r,src=d.subarray(dt,dt+Number(sz));
 // Scripts over 16380 bytes are split: the next entries have an empty name and point to the other pieces
 if(more){const pieces=[d.subarray(dt,dt+16380)];let left=Number(sz)-16380;for(let k=1;k<=more;k++){const at=v2o(q0(q+24*k+16)),l=Math.min(left,16380);pieces.push(d.subarray(at,at+l));left-=l}src=Buffer.concat(pieces)}
 try{r=lz4(src,36,36+len,us)}catch(x){bad++;continue}if(r.p!=us){bad++;continue}
 let k=nm;if(idx[k]){if(idx[k].dt===dt)continue;conf++;k=nm+'#'+q.toString(16)}idx[k]={dt,q,o:pos,n:us};parts.push(r.out);pos+=us}
fs.writeFileSync(out+'.bin',Buffer.concat(parts));fs.writeFileSync(out+'.json',JSON.stringify(idx));console.log(Object.keys(idx).length,'bad',bad,'conf',conf,'bytes',pos);
