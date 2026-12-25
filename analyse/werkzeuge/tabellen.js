// Library: reads the unpacked table archive without loading all of it. Creates an index file on first use.
const fs=require('fs');
exports.open=function(f){const d=fs.readFileSync(f);const idx=f+'.idx';let off,top;
 if(fs.existsSync(idx)){const b=fs.readFileSync(idx);off=new Uint32Array(b.buffer,b.byteOffset,b.length/4)}
 else{off=new Uint32Array(40e6);let n=0,p=0;
  const val=()=>{const t=d[p++];switch(t){case 0:return 0;case 13:val();val();return 1;case 12:case 1:case 2:return 1;case 3:case 14:p+=1;return 1;case 4:case 15:p+=2;return 1;case 5:case 16:p+=4;return 1;case 6:case 7:p+=8;return 1;
   case 8:p+=1+d[p];return 1;case 9:p+=2+d.readUInt16LE(p);return 1;case 10:p+=4+d.readUInt32LE(p);return 1;
   case 11:{off[n++]=p-1;const c=d.readUInt32LE(p);p+=4;for(let i=0;i<c;i++)val();while(val())val();return 1}default:throw Error('tag '+t+' at '+p)}};
  let c=d[p++];if(c&128){c&=127;p+=3}for(let i=0;i<c;i++)val();off=off.subarray(0,n);fs.writeFileSync(idx,Buffer.from(off.buffer,0,n*4));console.error('tables',n,'end',p,d.length)}
 const read=(p,depth)=>{const t=d[p];switch(t){case 0:case 12:return[null,p+1];case 13:{let a,b;[a,p]=read(p+1,1);[b,p]=read(p,2);return[b,p]}case 1:return[true,p+1];case 2:return[false,p+1];case 3:return[d.readInt8(p+1),p+2];case 4:return[d.readInt16LE(p+1),p+3];case 5:return[d.readInt32LE(p+1),p+5];case 6:return[Number(d.readBigInt64LE(p+1)),p+9];case 7:return[d.readDoubleLE(p+1),p+9];
  case 8:return[d.toString('utf8',p+2,p+2+d[p+1]),p+2+d[p+1]];case 9:{const l=d.readUInt16LE(p+1);return[d.toString('utf8',p+3,p+3+l),p+3+l]}case 10:{const l=d.readUInt32LE(p+1);return[d.toString('utf8',p+5,p+5+l),p+5+l]}
  case 14:return[depth>0?read(off[d[p+1]],depth-1)[0]:'<t>',p+2];case 15:return[depth>0?read(off[d.readUInt16LE(p+1)],depth-1)[0]:'<t>',p+3];case 16:return[depth>0?read(off[d.readUInt32LE(p+1)],depth-1)[0]:'<t>',p+5];
  case 11:{const c=d.readUInt32LE(p+1);p+=5;const o={};let v;for(let i=0;i<c;i++){[v,p]=read(p,depth-1);if(depth>0)o[i+1]=v}for(;;){let k;if(d[p]===0)return[depth>0?o:'<t>',p+1];[k,p]=read(p,2);[v,p]=read(p,depth-1);if(depth>0)o[typeof k=='object'?JSON.stringify(k):k]=v}}}throw Error('tag '+t)};
 return{d,off,read,root:d[0]&128?4:1}}
