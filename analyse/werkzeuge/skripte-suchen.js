// skripte-suchen.js find <regex> [nameRegex] | dis <name>... | raw <name>
const fs=require('fs'),B=__dirname+'/../arbeitsdaten/skripte';const ix=JSON.parse(fs.readFileSync(B+'.json')),b=fs.readFileSync(B+'.bin');const [,,c,...a]=process.argv;const g=n=>b.subarray(ix[n].o,ix[n].o+ix[n].n);
if(c=='find'){const re=new RegExp(a[0],'g'),nr=new RegExp(a[1]||'.');for(const n in ix){if(!nr.test(n))continue;const m=g(n).toString('latin1').match(re);if(m)console.log(n,'|',[...new Set(m)].slice(0,12).join(' '))}}
else if(c=='ls')for(const n in ix){if(new RegExp(a[0]).test(n))console.log(ix[n].n,n)}
else for(const n of a){if(c=='raw'){process.stdout.write(g(n));continue}const {parse,show}=require('./lua-listing.js');const o=[];try{show(parse(g(n)),n,o,0,null)}catch(e){o.push('ERR '+e.message)}console.log(o.join('\n'))}
