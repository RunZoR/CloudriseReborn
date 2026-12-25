// tabelle.js <table> [key|~regex] [depth]
const T=require('./tabellen.js').open(__dirname+'/../arbeitsdaten/tabellen.bin');const [,,n,k,dep]=process.argv;const dd=+(dep||3);
let p=T.root;const d=T.d;if(d[p]!==11)throw 1;p+=5;
for(;;){if(d[p]===0)break;let key,q;[key,p]=T.read(p,1);if(key===n){const [v]=T.read(p,dd);if(!k){const K=Object.keys(v);console.log(K.length,K.slice(0,60).join(' '));console.log(JSON.stringify(v[K[0]]).slice(0,1500))}else if(k[0]=='~'){for(const x in v){const s=JSON.stringify(v[x]);if(new RegExp(k.slice(1),'i').test(x+' '+s))console.log(x,s.slice(0,+process.env.W||300))}}else console.log(JSON.stringify(v[k]).slice(0,+process.env.W||5000));break}
[q,p]=T.read(p,0)}
