// tabellenliste.js [regex]: names of the tables
const T=require('./tabellen.js').open(__dirname+'/../arbeitsdaten/tabellen.bin');let p=T.root+5;const re=new RegExp(process.argv[2]||'.');const o=[];while(T.d[p]!==0){let k,q;[k,p]=T.read(p,1);if(re.test(k))o.push(k);[q,p]=T.read(p,0)}console.log(o.length,o.join(' '));
