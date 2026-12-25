// Counts all quests by what the server needs for them; writes ../quests-uebersicht.json
const T=require('./tabellen.js').open(__dirname+'/../arbeitsdaten/tabellen.bin');let p=T.root+5;const o={};const want={quest_name:4,quest_target:5,quest:3,quest_camera:10,new_npcs:2,scene:2,quest_level:3};while(T.d[p]!==0){let k,q;[k,p]=T.read(p,1);if(want[k])o[k]=T.read(p,want[k])[0];[q,p]=T.read(p,0)}
const V=x=>x&&typeof x=='object'?Object.values(x).some(V):!(x===0||x==='0'||x===''||x==null||x==='nil');
const Q=o.quest_name;const ids=Object.keys(Q).filter(i=>Q[i]);
// positions from cutscenes
const pos={};let cams=0;for(const i in o.quest_camera)for(const a in o.quest_camera[i]||{}){const c=(o.quest_camera[i][a]||{}).tNpcs;if(!c)continue;cams++;for(const n in c){const id=c[n].tBase&&c[n].tBase.dwTID;if(!id||id==1||!c[n].tMove)continue;for(const g in c[n].tMove){const m=c[n].tMove[g][1];if(m&&m.tPos&&typeof m.tPos=='object'){(pos[(Q[i]||{}).scene_id>>4]??={})[id]=1}}}}
const kinds=['Monster','Dialog','ItemUse','Item','Gear','InterGear','Inter','Region','Custom'];
const cnt={},sets={},scenesOk={};let npcOk=0,main=0,mainBy={};
const isT=(t,k)=>{for(const f in t){if(f=='ID')continue;const m=f.match(/^Target(Monster|Dialog|ItemUse|Item|InterGear|InterNpc|Gear|Region|CustomProgresses)(?!Trace)/);if(m&&m[1]==k&&!/Trace/.test(f)&&V(t[f]))return true}return false};
const isTr=(t,k)=>{for(const f in t)if(f.startsWith('Target'+k+'')&&/Trace/.test(f)&&V(t[f]))return true;return false};
const fields=new Set();const row={};
for(const i of ids){const t=o.quest_target[i];const s=new Set();if(!t){s.add('KEIN_ZIELEINTRAG')}else{for(const f in t)fields.add(f.replace(/\d+$/,''));
 for(const k of ['Monster','Dialog','ItemUse','Item','InterGear','InterNpc','Gear','Region','CustomProgresses'])if(isT(t,k)||isTr(t,k))s.add(k)}
 const key=[...s].sort().join('+')||'nichts';row[i]=key;sets[key]=(sets[key]||0)+1;if(Q[i].main){main++;mainBy[key]=(mainBy[key]||0)+1}for(const k of s)cnt[k]=(cnt[k]||0)+1}
console.log('Quests',ids.length,'main',main,'mit Dialogtext',ids.filter(i=>o.quest[i]).length,'quest_camera',Object.keys(o.quest_camera).length,'mit Zieleintrag',ids.filter(i=>o.quest_target[i]).length);
console.log('Felder',[...fields].join(' '));console.log('je Art',cnt);console.log('Kombis',Object.entries(sets).sort((a,b)=>b[1]-a[1]).slice(0,25));console.log('Haupt',Object.entries(mainBy).sort((a,b)=>b[1]-a[1]).slice(0,15));
let need=0,has=0,none=0;const full=[];for(const i of ids){const q=Q[i],s=q.scene_id>>4,s2=q.submit_scene_id>>4;const n=[[q.accept_npc_id,s],[q.submit_npc_id,s2]].filter(x=>x[0]);if(!n.length){none++;continue}need++;if(n.every(([a,b])=>pos[b]&&pos[b][a])){has++;full.push(i)}}
console.log('ohne NPC',none,'mit NPC',need,'alle NPC-Orte bekannt',has);
const sc={};for(const i of ids){const s=Q[i].scene_id>>4;sc[s]=(sc[s]||0)+1}console.log('Karten',Object.entries(sc).sort((a,b)=>b[1]-a[1]).slice(0,15).map(([s,n])=>s+':'+((o.scene[s]||{}).name||'FEHLT')+':'+n).join(' | '),'Karten gesamt',Object.keys(sc).length,'Quests auf fehlender Karte',ids.filter(i=>!o.scene[Q[i].scene_id>>4]).length);
console.log('accept+submit 0',ids.filter(i=>!Q[i].accept_npc_id&&!Q[i].submit_npc_id).length,'ohne Vorgaenger',ids.filter(i=>!Object.keys(Q[i].pre_ids||{}).length).length);
const c={};for(const i of ids)c[Q[i].chapter]=(c[Q[i].chapter]||0)+1;console.log('Kapitel',JSON.stringify(c).slice(0,500));
require('fs').writeFileSync(__dirname+'/../quests-uebersicht.json',JSON.stringify(ids.map(i=>[i,Q[i].main?1:0,Q[i].chapter,Q[i].scene_id>>4,row[i],full.includes(i)?1:0])));
