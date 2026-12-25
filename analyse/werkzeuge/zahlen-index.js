// Zahl -> Skripte, die sie benutzen. "node zahlen-index.js" baut den Index, "node zahlen-index.js 921 304" fragt ihn ab.
const fs=require('fs'),path=require('path'),root=__dirname+'/../skripte',out=__dirname+'/../arbeitsdaten/zahlen.json';
if(process.argv.length>2){const ix=JSON.parse(fs.readFileSync(out));for(const n of process.argv.slice(2))console.log(n+': '+(ix[n]||[]).map(i=>ix.files[i]).join(' '));return}
const ix={},files=[];
for(const f of fs.readdirSync(root,{recursive:true})){if(!f.endsWith('.txt'))continue;const id=files.push(f.replace(/\\/g,'/').replace('.luac.txt',''))-1;
  for(const n of new Set([...fs.readFileSync(path.join(root,f),'latin1').matchAll(/ = (\d{2,7})(?= \[B|\r?\n)/g)].map(m=>m[1])))(ix[n]??=[]).push(id)}
ix.files=files;fs.writeFileSync(out,JSON.stringify(ix));console.log(files.length+' Skripte');
