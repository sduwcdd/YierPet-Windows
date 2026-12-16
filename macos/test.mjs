import fs from 'node:fs';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import path from 'node:path';
const dir=process.argv[2];
const read=name=>fs.readFileSync(path.join(dir,name),'utf8');
const out=vm.runInNewContext(read('data.js')+'\n'+read('world.js')+'\n({data,configure,tick,request,drop,beginDrag,savePositions,recall,current:()=>active})');
const {data,configure,tick,request,drop,beginDrag,savePositions,recall,current}=out;
const layouts=[[[0,25,1440,850],[-1920,-180,1920,1020]],[[0,0,1280,680],[150,745,1460,950]]];
const exists=f=>assert.ok(fs.existsSync(path.join(dir,'frames',f+'.png')),f);
let frames=0;
exists('yier'); exists('bubu');
for (const [key,c] of Object.entries(data.clips)) {
  c.times.forEach((ms,i)=>{ assert.ok(ms>=20); exists(key+'/'+i); frames++; });
  configure(layouts[0],[],false); assert.ok(request(key),key); tick(.033);
}
for (const layout of layouts) {
  const [x,y,w,h]=layout[1];
  configure(layout,[],false);
  drop(0,x+55,y+80);
  assert.equal(request(data.rules[0].id),false);
  drop(1,x+w-235,y+h-206);
  beginDrag(1); assert.equal(tick(.1).length,0); drop(1,x+w-235,y+h-206);
  function check(rows) {
    for (const [i,px,py,file] of rows) {
      const d=i===2?218:148;
      assert.ok(px>=x-.01 && px+d<=x+w+.01 && py>=y-.01 && py+d<=y+h+.01,JSON.stringify(rows));
      assert.ok(file.length);
    }
  }
  for (const r of data.rules) {
    assert.ok(request(r.id),r.id);
    let started=false;
    for (let i=0;i<3000 && current();i++) {
      const rows=tick(.05); check(rows);
      if (current()?.phase==='play') {
        started=true;
        const [a,,b]=savePositions();
        if (r.positionRequirement==='yier-left') assert.ok(a<b);
        if (r.positionRequirement==='bubu-left') assert.ok(b<a);
        for (const row of rows) exists(row[3]);
      }
    }
    assert.ok(started && !current(),r.id);
  }
  configure(layout,savePositions(),true);
  for (let i=0;i<1800;i++) check(tick(.1));
  recall(layout[1]); check(tick(.1));
  configure([layout[0]],savePositions(),false);
  assert.ok(tick(.05).every(r=>r[1]>=0 && r[2]>=layout[0][1] && r[2]<layout[0][3]));
}
const commands=[];
const context={webkit:{messageHandlers:{pet:{postMessage:c=>commands.push(c)}}}};
context.window=context;
vm.runInNewContext(read('bridge.js'),context);
let value;
context.chrome.webview.addEventListener('message',e=>value=e.data);
context.chrome.webview.postMessage('get_pet_settings');
context.receivePet({event:'settings'});
assert.equal(value.event,'settings');
assert.equal(commands[0],'get_pet_settings');
assert.ok(read('scene.html').includes('pet-input'));
assert.equal(read('keys.txt').trim().split(' ').length,127);
console.log(JSON.stringify({clips:Object.keys(data.clips).length,frames,rules:data.rules.length,layouts:layouts.length,bridge:'ok'}));
