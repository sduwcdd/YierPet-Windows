import fs from 'node:fs';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import path from 'node:path';
const dir=process.argv[2];
const read=name=>fs.readFileSync(path.join(dir,name),'utf8');
const out=vm.runInNewContext(read('data.js')+'\n'+read('world.js')+'\n({data,configure,tick,request,moveDrag,releaseDrag,beginDrag,savePositions,recall,current:()=>active,loadLibrary,options,action,updateLibrary,menuEntries,checkHealth,pets,exportInfo,savedLibrary})');
const {data,configure,tick,request,moveDrag,releaseDrag,beginDrag,savePositions,recall,current}=out;
const bundle=JSON.parse(read('library.json'));
out.loadLibrary(bundle,{});
const drop=(i,x,y)=>{
  const p=out.pets[i]; beginDrag(i,p.x,p.y,0);moveDrag(x,y,.3);releaseDrag(x,y,.5);
};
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
  configure(layout,[],false);out.options({paused:true,noPairs:true});
  drop(0,x+55,y+80);
  assert.equal(request(data.rules[0].id),false);
  drop(1,x+w-235,y+h-206);
  beginDrag(1); assert.equal(tick(.1).length,2); releaseDrag(0,0,.1);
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
  configure(layout,savePositions(),true);out.options({});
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
const setup=(positions=[300,40,900,40])=>{out.options({paused:true});configure([[0,0,1440,900]],positions,false);};
const toss=(i,dx,dy)=>{beginDrag(i,0,0,1);moveDrag(dx,dy,1.08);releaseDrag(dx,dy,1.1);};
const run=t=>{for(let n=0;n<Math.round(t*60);n++)tick(1/60);};
for(const i of [0,1]){
  setup();toss(i,0,100);run(.2);assert.ok(out.pets[i].y>140);run(2);
  assert.equal(out.pets[i].y,0);assert.ok(tick(0)[i][5]);
  setup();toss(i,0,0);assert.ok(tick(0)[i][3].startsWith(i?'wx-0344':'wx-0483'));
  setup();toss(i,-200,50);run(.1);assert.ok(out.pets[i].flight.vx>0||i===1);
  setup();drop(i,100,500);run(.5);assert.equal(out.pets[i].y,500);
  setup();out.action(1-i,'right');const x=out.pets[1-i].x;beginDrag(i,0,0,0);run(.25);assert.ok(out.pets[1-i].x>x);
}
setup([300,40,300,40]);toss(0,0,120);run(.2);assert.ok(!current());run(.75);
assert.equal(current()?.r.id,'pair-0401');assert.equal(current().left,1);
beginDrag(2,current().x-5,10,2);moveDrag(100,60,2.1);assert.equal(out.pets[1].id,'wx-0183');
setup();drop(0,760,40);assert.equal(current()?.r.id,'hug');
setup();out.options({paused:true,follow:true});run(5);assert.equal(out.pets[1].x,470);
out.options({paused:true,hideBubu:true});assert.equal(tick(.01).length,1);assert.equal(request('hug'),false);
setup();assert.deepEqual([...out.menuEntries(0).map(a=>a.length)],[5,6,6]);
for(const id of Object.keys(data.clips))assert.ok(fs.existsSync(path.join(dir,data.clips[id].original)),id);
const clip={id:'user-abc',name:'测试',role:'yier',times:[100,200],available:true,positionRequirement:'any',quick:true};
assert.ok(out.updateLibrary('clip',clip));
const rule={id:'link-abc',assetIds:[clip.id,'wx-0344'],triggerIds:[clip.id],enabled:true,positionRequirement:'bubu-left',durationSeconds:4,name:'测试搭配'};
assert.ok(out.updateLibrary('rule',rule));assert.ok(request(clip.id));assert.equal(current()?.r.id,rule.id);
assert.ok(out.updateLibrary('clip',{...clip,available:false}));assert.ok(!request(rule.id));
assert.ok(out.updateLibrary('clip',clip));assert.ok(request(rule.id));
assert.equal(out.updateLibrary('rule',{...rule,triggerIds:[]}),false);
assert.equal(out.exportInfo(rule.assetIds).rules.length,1);
setup();for(let i=1;i<=60;i++)out.checkHealth(i*30,12,0,'',{});
assert.ok(bundle.messages.Water.includes(tick(0)[0][5]));
console.log('投掷、反弹、接住、拖动、菜单、跟随、编辑、关联、停用恢复、提醒通过');
setup();out.options({paused:true,noPairs:true});
drop(0,770,40);assert.ok(!current());
setup([300,40,900,40]);toss(0,0,110);run(2);assert.ok(!current());assert.equal(out.pets[0].y,0);
setup([300,40,300,40]);toss(1,0,120);run(.9);assert.ok(!current());
setup([300,40,300,40]);out.options({paused:true,hideBubu:true});toss(0,0,120);run(.9);assert.ok(!current());
setup();out.action(0,'right');out.action(1,'left');run(.5);
assert.ok(out.pets[0].x>300&&out.pets[1].x<900);
const chase=data.rules.find(r=>r.mode==='chase');assert.ok(request(chase.id));
run(2);assert.equal(current()?.direction,1);assert.ok(out.pets[0].x<out.pets[1].x);
setup([1010,0,1210,0]);assert.ok(request(chase.id));run(2);assert.equal(current()?.direction,-1);
assert.ok(out.pets[1].x<out.pets[0].x);
assert.ok(read('keys.txt').includes('NumpadEnter'));
for(const name of ['noodle','drumstick','tea','boba','cheekRub','stretch','whistle','makeup','nosePick'])assert.ok(read('scene.html').includes(name));
console.log('分开控制、未接住、隐藏、追逐方向、键鼠互动通过');
