import fs from 'node:fs'
import {execFileSync} from 'node:child_process'
import {randomUUID} from 'node:crypto'

const repo = 'https://github.com/RunZoR/CloudriseReborn'
const ref = 'refs/heads/task-locks'
const tasks = 'docs/05-Development/Tasks'
const validId = /^[A-Z]{2,6}-\d{3}$/
const validName = /^[A-Za-z0-9][A-Za-z0-9._-]{0,31}$/
const validKey = /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/
const usage = 'node tools/docs/task-lock.mjs list | board | claim ID Alias | check ID | release ID | recover ID ClaimId'
const git = (args,input) => execFileSync('git',args,{input,encoding:'utf8',stdio:['pipe','pipe','inherit']}).trimEnd()
const marker = key=>git(['rev-parse','--git-path','task-lock-'+key])
function owned(lock){
  const file = marker(lock.key)
  return fs.existsSync(file)&&fs.readFileSync(file,'utf8')===lock.id
}

// Three locks count per person, not per worker. The Git name is public in every commit anyway, an email address never is.
function me(){
  let name = ''
  try { name = git(['config','user.name']).trim() } catch {}
  if(!name||name.length>64||/[@\p{Cc}]/u.test(name)) throw Error('Set git config user.name to your public name, without an email address.')
  return name
}
// Claims of older versions carry no person. The author of the commit that brought the claim tells.
const personOf = (lock,tip)=>lock.person??git(['log','--reverse','--format=%an','-S'+lock.key,tip,'--','locks.json']).split('\n')[0]

function render(locks){
  const rows = locks.map(l=>l.id+'   '+l.owner+'   '+l.since.slice(0,16).replace('T',' ')+' UTC')
  if(!rows.length) rows.push('No active task locks')
  const svg = [
    '<svg xmlns="http://www.w3.org/2000/svg" width="640" height="'+(rows.length*26+16)+'">',
    '<rect width="100%" height="100%" rx="6" fill="#192637"/>',
    ...rows.map((row,i)=>'<text x="14" y="'+(26+i*26)+'" font-family="monospace" font-size="14" fill="'+
      (locks.length?'#ffd580':'#a2e8c1')+'">'+(locks.length?'LOCKED  ':'')+row+'</text>'),
    '</svg>',''
  ].join('\n')
  const readme = ['# Active task locks','',
    '[Task board]('+repo+'/blob/main/docs/05-Development/Task-Board.md) · [Instructions]('+repo+'/blob/main/docs/01-Project/Workflow.md#task-locks)','',
    ...locks.map(l=>'- 🔒 ['+l.id+']('+repo+'/blob/main/'+tasks+'/'+l.id+'.md) · '+l.owner+' · '+l.since+' · `'+l.key+'`'),
    ...(!locks.length?rows:[]),''].join('\n')
  return {'README.md':readme,'locks.json':JSON.stringify(locks,null,2)+'\n','locks.svg':svg}
}

// Keep coordination out of the contributor's index, branch and working tree.
function publish(parent,locks,message){
  const entries = Object.entries(render(locks)).map(([file,body])=>
    '100644 blob '+git(['hash-object','-w','--stdin'],body)+'\t'+file+'\n')
  const tree = git(['mktree'],entries.join(''))
  const commit = git(['commit-tree',tree,...(parent?['-p',parent]:[]),'-m',message])
  // The exact previous tip (empty on first creation) must still be current.
  try {
    git(['push','--no-follow-tags','--force-with-lease='+ref+':'+parent,'origin',commit+':'+ref])
  } catch {
    throw Error('Update unconfirmed. Stop and run list and check before retrying.')
  }
}

function run(action,id,arg,...extra){
  const count = {init:0,list:0,board:0,claim:2,check:1,release:1,recover:2}
  if(!Object.hasOwn(count,action)||extra.length||count[action]!==[id,arg].filter(v=>v!==undefined).length||
    (id!==undefined&&!validId.test(id))||(action==='claim'&&!validName.test(arg))||
    (action==='recover'&&!validKey.test(arg))) throw Error(usage)

  const origin = git(['config','--get-all','remote.origin.url'])
  if(!/^(https:\/\/github\.com\/|git@github\.com:|ssh:\/\/git@github\.com\/)RunZoR\/CloudriseReborn(?:\.git)?\/?$/i.test(origin)||
    git(['remote','get-url','--push','--all','origin'])!==git(['remote','get-url','origin']))
    throw Error('Use a checkout with the shared CloudriseReborn repository as origin for fetch and push.')
  if(action==='init') return publish('',[],'Initialize task locks')

  const refs = ['task-locks']
  if(action==='claim'||action==='board') refs.push('main')
  git(['fetch','--quiet','--no-tags','--no-write-fetch-head','origin',
    ...refs.map(name=>'refs/heads/'+name+':refs/remotes/origin/'+name)])
  const parent = git(['rev-parse','refs/remotes/origin/task-locks'])
  const locks = JSON.parse(git(['show',parent+':locks.json']))
  if(!Array.isArray(locks)||locks.some(l=>typeof l.id!=='string'||!validId.test(l.id)||
    typeof l.owner!=='string'||!validName.test(l.owner)||(l.person!==undefined&&typeof l.person!=='string')||typeof l.key!=='string'||!validKey.test(l.key)||
    new Date(l.since).toISOString()!==l.since)||new Set(locks.map(l=>l.id)).size!==locks.length||
    new Set(locks.map(l=>l.key)).size!==locks.length) throw Error('Invalid shared task locks. Stop and investigate.')
  if(action==='list'){
    if(!locks.length) console.log('No active task locks')
    for(const l of locks) console.log('🔒',l.id,l.owner,l.since,l.key)
    return
  }
  if(action==='board'){
    const board = git(['show','refs/remotes/origin/main:docs/05-Development/Task-Board.md'])
    console.log(board.replace(/^(\| [1-6] \| [1-3] \| )\[([A-Z]+-\d{3})\]/gm,(match,prefix,task)=>{
      const lock = locks.find(l=>l.id===task)
      return prefix+(lock?'🔒 '+lock.owner+' '+lock.since:'🔓')+' ['+task+']'
    }))
    return
  }
  const lock = locks.find(l=>l.id===id)
  if(action==='claim'){
    if(lock) throw Error(id+' locked by '+lock.owner+' since '+lock.since)
    const person = me()
    if(locks.filter(l=>personOf(l,parent).toLowerCase()===person.toLowerCase()).length>=3)
      throw Error(person+' already holds three locks.')
    if(locks.some(owned)) throw Error('This worktree already owns another task.')
    const branch = git(['branch','--show-current'])
    if(!branch||branch==='main') throw Error('Use a separate task branch and worktree.')
    const task = git(['show','refs/remotes/origin/main:'+tasks+'/'+id+'.md']).split(/^---\s*$/m)[1]||''
    if(!/^status: (backlog|ready|in-progress|blocked|review)$/m.test(task)) throw Error(id+' is not an open task on main.')
    const key = randomUUID()
    const claim = {id,owner:arg,person,since:new Date().toISOString(),key}
    // Keep the identifier even if the network drops during push.
    fs.writeFileSync(marker(key),id,{flag:'wx'})
    publish(parent,[...locks,claim],'Lock '+id+' for '+arg)
    console.log('Locked',id,arg,claim.since,key)
    return
  }
  if(!lock) throw Error(id+' is not locked.')
  const mine = owned(lock)
  if(action==='recover' ? arg!==lock.key : !mine) throw Error('No matching claim for '+id+'. Stop and check with '+lock.owner+'.')
  if(action==='check') return console.log('Owned by this worktree:',id,lock.owner,lock.since)
  publish(parent,locks.filter(l=>l!==lock),(action==='recover'?'Recover ':'Release ')+id)
  if(mine) fs.unlinkSync(marker(lock.key))
  console.log('Released',id)
}

try { run(...process.argv.slice(2)) }
catch(error) {
  console.error(error.message)
  process.exitCode = 1
}
