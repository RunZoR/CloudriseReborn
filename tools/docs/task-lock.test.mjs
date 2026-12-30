import {test} from 'node:test'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import {execFile,execFileSync} from 'node:child_process'
import {fileURLToPath} from 'node:url'

const script = fileURLToPath(new URL('task-lock.mjs',import.meta.url))
const url = 'https://github.com/RunZoR/CloudriseReborn.git'

test('task locks across clones and worktrees',async t=>{
  const root = fs.mkdtempSync(path.join(os.tmpdir(),'task-lock-test-'))
  t.after(()=>fs.rmSync(root,{recursive:true,force:true}))
  const remote = path.join(root,'origin.git')
  const a = path.join(root,'a'), b = path.join(root,'b'), c = path.join(root,'c')
  const env = {...process.env,GIT_ALLOW_PROTOCOL:'file',GIT_CONFIG_NOSYSTEM:'1',
    GIT_CONFIG_GLOBAL:path.join(root,'config'),GIT_TERMINAL_PROMPT:'0'}
  for(const name of ['GIT_DIR','GIT_WORK_TREE','GIT_INDEX_FILE','GIT_COMMON_DIR']) delete env[name]
  const git = (cwd,...args)=>execFileSync('git',args,{cwd,env,encoding:'utf8'}).trim()
  const run = (cwd,...args)=>new Promise(resolve=>{
    execFile(process.execPath,[script,...args],{cwd,env},(error,out,err)=>resolve({ok:!error,out,err}))
  })
  async function success(...args){
    const r = await run(...args)
    assert.ok(r.ok,r.err)
    return r.out
  }
  async function refused(...args){
    const r = await run(...args)
    assert.ok(!r.ok,r.out)
    return r.err
  }
  git(root,'config','--global','user.name','Test')
  git(root,'config','--global','user.email','test@example.invalid')
  git(root,'config','--global','url.'+remote+'.insteadOf',url)
  git(root,'init','-q','--bare','-b','main',remote)
  git(root,'init','-q','-b','main',a)
  git(a,'remote','add','origin',url)
  const dir = path.join(a,'docs/05-Development')
  fs.mkdirSync(path.join(dir,'Tasks'),{recursive:true})
  const id = 'ABC-001'
  fs.writeFileSync(path.join(dir,'Task-Board.md'),'| 1 | 2 | [ABC-001](Tasks/ABC-001.md) | ready |\n')
  for(const [name,state] of [['ABC-006','ready'],[id,'ready'],['ABC-002','done'],['ABC-003','review'],['ABC-004','backlog'],['ABC-005','ready']])
    fs.writeFileSync(path.join(dir,'Tasks',name+'.md'),'---\nid: '+name+'\nstatus: '+state+'\n---\n')
  git(a,'add','docs')
  git(a,'commit','-qm','Fixture')
  git(a,'push','-q','origin','main')
  const initial = git(a,'rev-parse','HEAD')
  await refused(a,'list')
  await success(a,'init')
  await refused(a,'claim',id,'Test')
  git(a,'switch','-qc','task/one')
  git(a,'worktree','add','-qb','task/other',c)
  git(root,'clone','-q',url,b)
  git(b,'switch','-qc','task/two')
  await refused(a,'claim','ABC-002','Test')
  await refused(a,'claim','ABC-999','Test')
  await refused(a,'claim',id,'<Test>')
  const results = await Promise.all([run(a,'claim',id,'Alpha'),run(b,'claim',id,'Beta')])
  assert.equal(results.filter(r=>r.ok).length,1,JSON.stringify(results))
  const [winner,other] = results[0].ok?[a,b]:[b,a]
  const listing = await success(c,'list')
  const key = listing.trim().split(' ').at(-1)
  assert.match(listing,/🔒 ABC-001 (Alpha|Beta)/)
  assert.match(await success(other,'board'),/🔒 (Alpha|Beta).*\[ABC-001\]/)
  assert.match(git(remote,'show','task-locks:locks.svg'),/LOCKED +ABC-001/)
  await refused(other,'init')
  await refused(winner,'claim',id,'Again')
  await success(winner,'check',id)
  await refused(other,'release',id)
  await refused(c,'release',id)
  await refused(winner,'claim','ABC-003','Second')
  await success(c,'claim','ABC-003','Third')
  await success(other,'claim','ABC-004','Fourth')
  // Three per person: a further worktree of the same one is refused, somebody else is not.
  const d = path.join(root,'d'), e = path.join(root,'e')
  git(a,'worktree','add','-qb','task/fourth',d)
  assert.match(await refused(d,'claim','ABC-005','Fifth'),/Test already holds three locks/)
  git(root,'clone','-q',url,e)
  git(e,'switch','-qc','task/else')
  git(e,'config','user.name','else@example.invalid')
  assert.match(await refused(e,'claim','ABC-005','Else'),/without an email/)
  git(e,'config','user.name','Else')
  await success(e,'claim','ABC-005','Else')
  // Claims of older versions name no person, the history does.
  git(e,'fetch','-q','origin')
  git(e,'switch','-q','--detach','origin/task-locks')
  const file = path.join(e,'locks.json')
  const old = JSON.parse(fs.readFileSync(file,'utf8'))
  assert.deepEqual(old.map(l=>l.person),['Test','Test','Test','Else'])
  for(const l of old) delete l.person
  fs.writeFileSync(file,JSON.stringify(old,null,2)+'\n')
  git(e,'commit','-qam','Older version')
  git(e,'push','-q','origin','HEAD:task-locks')
  git(e,'switch','-q','task/else')
  assert.match(await refused(d,'claim','ABC-006','Fifth'),/Test already holds three locks/)
  await success(e,'release','ABC-005')
  await success(e,'claim','ABC-006','Else')
  await success(e,'release','ABC-006')
  await success(other,'release','ABC-004')
  await success(winner,'release',id)
  assert.match(await success(winner,'list'),/ABC-003/)
  await success(other,'claim',id,'Next')
  await refused(c,'recover',id,key)
  const current = (await success(other,'list')).trim().split(' ').at(-1)
  await success(c,'recover',id,current)
  await refused(other,'check',id)
  await success(c,'release','ABC-003')
  assert.match(await success(b,'board'),/🔓 \[ABC-001\]/)
  assert.equal(git(remote,'rev-parse','main'),initial)
  for(const cwd of [a,b,c]) assert.equal(git(cwd,'status','--porcelain'),'')
  fs.renameSync(remote,remote+'.offline')
  await refused(a,'claim',id,'Offline')
  await refused(a,'list')
})
