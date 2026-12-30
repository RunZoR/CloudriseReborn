import fs from 'node:fs'
import path from 'node:path'
import {execFileSync} from 'node:child_process'
import {createHash} from 'node:crypto'
import {fileURLToPath} from 'node:url'

process.chdir(fileURLToPath(new URL('../..',import.meta.url)))
const mode = process.argv[2]
const read = f => fs.readFileSync(f,'utf8').replaceAll('\r','')
const git = (...args) => execFileSync('git',args,{encoding:'utf8'}).trim()
const errors = [], warnings = []
const fail = msg => errors.push(msg)
const warn = msg => warnings.push(msg)
const age = date => (Date.now()-Date.parse(date))/86400000
const dateOK = d => /^\d{4}-\d\d-\d\d$/.test(d) && Number.isFinite(age(d)) && new Date(d).toISOString().startsWith(d)
const list = s => /^\[.*\]$/.test(s) ? s.slice(1,-1).split(',').map(x=>x.trim()).filter(Boolean) : []
const files = git('ls-files','-co','--exclude-standard','-z').split('\0').filter(f=>f && fs.existsSync(f))
const paths = new Set(files)
const notes = files.filter(f=>f.endsWith('.md')).sort()
const days = [...read('CHANGELOG.md').matchAll(/^##(?:[ \t]+(.*))?$/gm)].map(m=>m[1]??'')
if(!days.length || days.some((d,i)=>!dateOK(d) || (i>0 && d>=days[i-1])))
  fail('Use unique ## YYYY-MM-DD headings in CHANGELOG.md, newest first')
// Validate a staged commit locally. CI checks the checkout against its parent.
const changes = process.env.GITHUB_ACTIONS==='true' && process.env.GITHUB_EVENT_NAME!=='schedule'
  ? git('diff','--name-only','HEAD^','HEAD')
  : git('diff','--cached','--name-only')
if(mode!=='sync' && changes){
  const changed=new Set(changes.split('\n'))
  for(const f of ['docs/STATUS.md','CHANGELOG.md']) if(!changed.has(f)) fail('Missing companion change: '+f)
  for(const base of ['README','docs/SETUP','docs/HOSTING']){
    if(changed.has(base+'.md')!==changed.has(base+'.de.md')) fail('Update both languages: '+base)
  }
}
const data = new Map(notes.map(f=>[f,read(f)]))
const tests = new Map()
const ids = new Set(), tasks = [], systems = []
const board = 'docs/05-Development/Task-Board.md'
const home = 'docs/00-Home/Dashboard.md'
const handover = 'docs/09-Handover/ACTIVE.md'
const meta = f => {
  const block = data.get(f)?.match(/^---\n([\s\S]*?)\n---\n/)?.[1] || ''
  const m = {}
  for(const line of block.split('\n')){
    const match = line.match(/^([a-z_]+): (.+)$/)
    if(!match || Object.hasOwn(m,match[1])) fail(f+' invalid or duplicate metadata: '+line)
    else m[match[1]]=match[2]
  }
  return m
}
for(const f of files){
  if(/^docs\/\.(obsidian|trash)\//.test(f)) fail('Private vault file '+f)
  if(/^docs\/09-Handover\//.test(f) && ![handover,'docs/09-Handover/README.md'].includes(f)) fail('Unexpected handover '+f)
}
for(const line of read('docs/CLIENT-TESTS.md').split('\n').filter(l=>/^\| [A-Z]\d/.test(l))){
  const [,id,state,steps,evidence] = line.split('|').map(v=>v.trim())
  if(tests.has(id)|| !/^[A-Z]\d\d$/.test(id)||!steps||!['open','partial','client-verified','failed'].includes(state)||state!=='open'&&!evidence) fail('Invalid test '+id)
  tests.set(id,state)
}
if(!tests.size) fail('Empty client test matrix')
const played = [...(data.get('docs/06-Testing/Play-Sessions.md')||'').matchAll(/\b[A-Z]\d\d\b/g)].map(m=>m[0])
for(const id of played) if(!tests.has(id)) fail('Unknown case in play sessions '+id)
// T cases mostly wait for features. Housing is only retested for reported bugs.
for(const [id,state] of tests) if(!/^[TH]/.test(id) && (state==='client-verified')===played.includes(id)) fail('Play sessions must list exactly the unconfirmed cases, see '+id)
const review = process.argv[3]
for(const f of notes){
  const task=f.startsWith('docs/05-Development/Tasks/')
  if(!task && !f.startsWith('docs/03-Systems/')) continue
  const m=meta(f), name=path.basename(f,'.md')
  m.file=f
  m.name=name
  m.title=data.get(f).match(/^# (.+)$/m)?.[1]
  if(!m.title||!m.id||ids.has(m.id)) fail(f+' missing title or invalid ID')
  ids.add(m.id)
  m.cases=list(m.tests)
  if(!m.cases.length||m.cases.some(t=>!tests.has(t))) fail(f+' invalid test references')
  if(task){
    if(m.type!=='task'||m.id!==name||!/^[A-Z]{2,6}-\d{3}$/.test(name)||!['backlog','ready','in-progress','blocked','review','done'].includes(m.status)||!dateOK(m.updated)||!/^[123]$/.test(m.priority)) fail(f+' invalid task')
    if(!/^## Acceptance\n\n- \[[ x]\]/m.test(data.get(f))) fail(f+' missing acceptance checks')
    if(m.status==='done'){
      if(data.get(f).includes('- [ ]')) fail(f+' incomplete checklist')
      if(age(m.updated)>14) warn(f+' review for retirement')
    }
    tasks.push(m)
  } else {
    if(m.type!=='system'||m.id!=='SYS-'+name.toUpperCase()||!['open','partial','implemented'].includes(m.implementation)||!dateOK(m.reviewed_at)||!(Number(m.review_interval_days)>0)) fail(f+' invalid system')
    const sources=list(m.sources)
    if(!sources.length||sources.some(s=>!paths.has(s)||!s.startsWith('server/'))) {fail(f+' missing sources');continue}
    const digest=createHash('sha256').update(JSON.stringify(sources.map(s=>[s,read(s)]))).digest('hex')
    if(mode==='sync' && review===name){
      const updated=data.get(f).replace(/^source_digest: .*\n/m,'').replace(/^reviewed_at: .+$/m,'reviewed_at: '+new Date().toISOString().slice(0,10)+'\nsource_digest: '+digest)
      fs.writeFileSync(f,updated)
      data.set(f,updated)
    }else{
      if(!m.source_digest) fail(f+' missing source review')
      if(m.source_digest!==digest) warn(f+' changed sources, review required')
      if(age(m.reviewed_at)>Number(m.review_interval_days)) warn(f+' periodic review due')
    }
    systems.push(m)
  }
}
if(!systems.length) fail('No systems')
if(review && !systems.some(s=>s.name===review)) fail('Unknown review target')
for(const t of tasks) if(!systems.some(s=>s.name===t.system)) fail(t.file+' unknown system')
if(paths.has(handover)){
  const h=meta(handover)
  if(h.type!=='handover'||!dateOK(h.updated)||!tasks.some(t=>t.id===h.task&&t.status!=='done')) fail('Handover needs an unfinished task and date')
  if(age(h.updated)>7) warn('Check unresolved handover')
}
const version=read('server/Content.cs').match(/const int Version\s*=\s*(\d+)/)?.[1]
const schema=read('server/Database.cs').match(/\bSteps\s*=\s*\[([^\]]+)\]/)?.[1].split(',').filter(x=>x.trim()).length
if(!version||!schema) fail('Cannot derive versions')
const counts=Object.groupBy([...tests.keys()],k=>tests.get(k))
const generate=(f,body)=>{
  const output=body.map(line=>line.trimEnd()).join('\n')+'\n'
  if(mode==='sync'){
    fs.mkdirSync(path.dirname(f),{recursive:true})
    fs.writeFileSync(f,output)
  }else if(data.get(f)!==output) fail('Stale generated file '+f)
  data.set(f,output)
  paths.add(f)
}
const notice='<!-- Generated by tools/docs/sync-docs.ps1. Edit the linked records. -->'
const areas = {
  Core:'Core gameplay', Story:'Story and progression', World:'Open world',
  Dungeons:'Dungeons and raids', Economy:'Equipment and economy', Life:'Life skills',
  Rewards:'Collections and rewards', Social:'Social and guilds', PvP:'PvP',
  Events:'Events and minigames', Housing:'Housing', Infrastructure:'Infrastructure'
}
const queue = tasks.filter(t=>t.focus).sort((a,b)=>a.focus-b.focus)
if(new Set(queue.map(t=>t.focus)).size!==queue.length) fail('Duplicate focus position')
const byId = new Map(tasks.map(t=>[t.id,t]))
const visited = new Set()
function checkPlan(t,chain=[]){
  if(chain.includes(t.id)) return fail('Dependency cycle '+[...chain,t.id].join(' -> '))
  if(visited.has(t.id)) return
  visited.add(t.id)
  if(!Object.hasOwn(areas,t.area)||!/^[1-6]$/.test(t.phase)&&!(t.phase==='0'&&t.status==='done'&&t.area==='Housing'))
    fail(t.file+' invalid area or phase')
  if(t.focus&&(!/^[1-4]$/.test(t.focus)||['done','blocked'].includes(t.status))) fail(t.file+' invalid focus')
  if(!/^\[.*\]$/.test(t.after)) fail(t.file+' invalid prerequisites')
  for(const id of list(t.after)){
    if(!byId.has(id)) fail(t.file+' unknown prerequisite '+id)
    else checkPlan(byId.get(id),[...chain,t.id])
  }
}
tasks.forEach(t=>checkPlan(t))
tasks.sort((a,b)=>a.phase-b.phase||a.priority-b.priority||a.id.localeCompare(b.id,'en'))
const active=tasks.filter(t=>t.status!=='done')
const linkTask=id=>'['+id+'](Tasks/'+id+'.md)'
function section(title,rows){
  return ['','## '+title,'',...(!rows.length?['No tasks.']:[
    '| Phase | Priority | Task | Status | Depends on | Client checks |','|---|---|---|---|---|---|',
    ...rows.map(t=>'| '+(t.phase==='0'?'—':t.phase)+' | '+t.priority+' | '+linkTask(t.id)+' · '+t.title+' | '+t.status+' | '+(list(t.after).map(linkTask).join(', ')||'—')+' | '+t.cases.join(', ')+' |')
  ])]
}
const nav='[Play sessions](../06-Testing/Play-Sessions.md) · [Roadmap](../ROADMAP.md) · [Client checks](../CLIENT-TESTS.md) · [By area](Areas.md) · [Archive](Archive.md) · [Task template](../99-Templates/Task.md)'
const locks=['','[![Active task locks](https://raw.githubusercontent.com/RunZoR/CloudriseReborn/task-locks/locks.svg)](https://github.com/RunZoR/CloudriseReborn/tree/task-locks)','',
  'The image may be cached. Run `node tools/docs/task-lock.mjs board` for current 🔒 and 🔓 markers. [Claim the task](../01-Project/Workflow.md#task-locks) before starting.']
generate(board,['# Task board',notice,'',nav,...locks,'',
  'Now holds at most three tasks to build and one [play session](../06-Testing/Play-Sessions.md). Below, each open task appears once by status, phase before priority. Operations run alongside the phases.',
  ...section('Now',queue),
  ...Object.entries({'in-progress':'In progress',review:'Review and client retests',ready:'Ready',blocked:'Blocked',backlog:'Backlog'})
    .flatMap(([state,title])=>section(title,active.filter(t=>t.status===state&&t.area!=='Infrastructure'))),
  ...section('Operations',active.filter(t=>t.area==='Infrastructure'))])
generate('docs/05-Development/Areas.md',['# Gameplay areas',notice,'','[Task board](Task-Board.md) · [Roadmap](../ROADMAP.md) · [Archive](Archive.md)',
  ...locks,
  ...Object.entries(areas).flatMap(([area,title])=>section(title,active.filter(t=>t.area===area)))])
generate('docs/05-Development/Archive.md',['# Completed tasks',notice,'','[Task board](Task-Board.md) · [By area](Areas.md)',
  ...section('Done',tasks.filter(t=>t.status==='done'))])
generate(home,['# CloudriseReborn',notice,'','[Current work](../STATUS.md) · [Roadmap](../ROADMAP.md) · [Task board](../05-Development/Task-Board.md) · [Workflow](../01-Project/Workflow.md)',
  '', 'Content export **'+version+'** · SQLite schema **'+schema+'** · '+(paths.has(handover)?'[Active handover](../09-Handover/ACTIVE.md)':'No active handover'),
  '', '## Knowledge','', '[Architecture](../02-Architecture/Overview.md) · [Protocol](../PROTOCOL.md) · [Decisions](../08-Decisions/Decisions.md) · [Research](../07-Research/Research.md) · [Tools](../TOOLS.md)',
  '', '[Setup](../SETUP.md) · [Hosting](../HOSTING.md) · [Database](../DATABASE.md) · [Commands](../COMMANDS.md)',
  '', '## Client coverage','', '[Procedures and evidence](../CLIENT-TESTS.md) · [Test strategy](../06-Testing/Strategy.md)','',
  ...['open','partial','failed','client-verified'].map(k=>'- '+k+' ('+(counts[k]?.length||0)+') '+(counts[k]||[]).join(', ')),
  '', '## Systems','', 'Implementation describes scope. Linked test IDs may include other systems. Consult the matrix for the exact observation.','','| System | Implementation | Related cases |','|---|---|---|',
  ...systems.map(s=>'| ['+s.name+'](../03-Systems/'+s.name+'.md) | '+s.implementation+' | '+s.cases.join(', ')+' |'),
  '', '## Documentation health','', 'Run pwsh -File tools/docs/audit-docs.ps1 for current errors and review reminders. See the latest GitHub Actions run for checks on the pushed revision.'])
const incoming=new Set()
for(const [f,body] of data){
  if(f.startsWith('docs/')&&/[A-Za-z]:[\\/](?:Users|Dev|SteamLibrary)[\\/]/i.test(body)) fail('Local path in '+f)
  if(f!=='CHANGELOG.md'&&/\b(?:STAND|PROTOKOLL|WERKZEUGE|PLAN|CLIENT-TEST)\.md\b/.test(body)) fail('Legacy path in '+f)
  for(const match of body.matchAll(/\]\(([^)\n]+)\)|<img [^>]*src="([^"]+)"/g)){
    const ref=match[1]||match[2]
    if(/^(https?:|mailto:)/.test(ref)) continue
    const [target,anchor]=decodeURIComponent(ref).split('#')
    const dest=target?path.posix.normalize(path.posix.join(path.posix.dirname(f),target)):f
    if(!paths.has(dest)) fail(f+' broken link '+ref)
    if(anchor&&!Array.from((data.get(dest)||'').matchAll(/^#+ (.+)$/gm),m=>m[1].toLowerCase().replace(/[^\p{L}\p{N} _-]/gu,'').replaceAll(' ','-')).includes(anchor)) fail(f+' broken heading '+ref)
    if(dest!==f) incoming.add(dest)
  }
}
if(mode==='audit'){
  for(const f of notes) if(f.startsWith('docs/')&&!incoming.has(f)) warn('No inbound link '+f)
  const seen=new Map()
  for(const [f,body] of data) for(const para of body.replace(/^```[^]*?^```/gm,'').split('\n\n').filter(p=>p.length>180)){
    if(seen.has(para)&&seen.get(para)!==f) warn('Repeated paragraph in '+f+' and '+seen.get(para))
    seen.set(para,f)
  }
  console.log('Manual review: research assumptions, outstanding test evidence, roadmap priorities and uncovered source changes.')
}
for(const m of warnings) console.warn('WARNING '+m)
for(const m of errors) console.error('ERROR '+m)
console.log(data.size+' pages, '+systems.length+' systems, '+tasks.length+' tasks, '+tests.size+' cases, '+warnings.length+' warnings, '+errors.length+' errors')
if(errors.length) process.exitCode=1
