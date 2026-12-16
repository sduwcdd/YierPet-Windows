// AppKit uses points, with the origin at the bottom left.
const pets=[{},{}], size=148, together=218, roles=['yier','bubu'];
const walk=['wx-0150','wx-0183'], wave=['wx-0483','wx-0344'], failed=['wx-0068','wx-0234'];
const pick=a=>a[Math.floor(Math.random()*a.length)];
const clamp=(v,l,h)=>Math.max(l,Math.min(v,h));
const duration=id=>data.clips[id].duration;
const available=id=>data.clips[id]?.available;
const usable=r=>r?.enabled && r.assetIds.every(available);
let screens=[], now=0, active=null, drag=null, cooldown=0, nextPair=35;
let auto=true, pairs=true, follow=false, visible=[true,true], solo, rules, changes;
function initLibrary(saved={}) {
  changes={clips:{},rules:{},...saved};
  const actions='0219 0079 0018 0004 0483 0134 0344 0066 0053 0166'.split(' ').map(n=>'wx-'+n);
  const source=['pair-0025','pair-0075','pair-0173','pair-0243','pair-0265','pair-0331'];
  const joint=['hug','nuzzle','sem-wx-0079-wx-0015','sem-wx-0417-wx-0441','sem-wx-0004-wx-0053','sem-wx-0018-wx-0066'];
  for(const [id,c] of Object.entries(data.clips)) c.quick=actions.includes(id);
  for(const r of data.rules) {r.sourceMenu=source.includes(r.id); r.jointMenu=joint.includes(r.id);}
  for(const [id,c] of Object.entries(changes.clips)) data.clips[id]={...data.clips[id],...c};
  rules=new Map(data.rules.map(r=>[r.id,r]));
  for(const r of Object.values(changes.rules)) rules.set(r.id,r);
  data.rules=Array.from(rules.values());
  for(const c of Object.values(data.clips)) c.duration=c.times.reduce((a,b)=>a+b,0)/1000;
  solo=roles.map(role=>Object.keys(data.clips).filter(id=>available(id)&&!data.clips[id].walk&&data.clips[id].role===role));
}
initLibrary();
function menuEntries(i) {
  const groups=[Object.keys(data.clips).filter(id=>available(id)&&data.clips[id].role===roles[i]&&data.clips[id].quick).map(id=>[id,data.clips[id].name])];
  for(const key of ['sourceMenu','jointMenu']) groups.push(data.rules.filter(r=>usable(r)&&r[key]).map(r=>[r.id,r.name]));
  return groups;
}
function updateLibrary(kind,v) {
  if(!v.name?.trim()||v.name.length>80) return false;
  const {id,name,positionRequirement:pos}=v;
  if(!['any','bubu-left','yier-left','chase'].includes(pos)) return false;
  const left=pos==='bubu-left'?'bubu':'yier';
  if(kind==='rule') {
    const old=rules.get(id), ids=v.assetIds;
    if((old&&!old.isLinked)||(!old&&!/^link-[a-f0-9-]+$/.test(id))||ids.length!==2||
      !ids.every((k,i)=>data.clips[k]?.role===roles[i])||!v.triggerIds.length||!v.triggerIds.every(k=>ids.includes(k))||
      !(v.durationSeconds>=1&&v.durationSeconds<=60)) return false;
    if(old?.mode==='chase' ? pos!=='chase'||ids.some((k,i)=>k!==old.assetIds[i]) : pos==='chase') return false;
    changes.rules[id]={mode:'simultaneous',isLinked:true,...old,...v,leftCharacter:left};
  } else {
    const c=data.clips[id];
    if(!c&&(!/^user-[A-F0-9-]+$/i.test(id)||!['yier','bubu','pair','scene'].includes(v.role)||!v.times?.length)) return false;
    if(c&&v.role!==c.role) return false;
    changes.clips[id]={...changes.clips[id],...v};
    if(['pair','scene'].includes(v.role)) {
      const own=data.rules.filter(r=>r.assetIds.length===1&&r.assetIds[0]===id);
      if(!own.length) own.push({id:'pair-'+id,mode:v.role==='scene'?'scene':'composite',assetIds:[id],triggerIds:[],enabled:true,automatic:true});
      for(const r of own) changes.rules[r.id]={...r,name,positionRequirement:pos,leftCharacter:left,positionNote:v.positionNote,sourceMenu:v.sourceMenu,jointMenu:v.jointMenu};
    }
  }
  initLibrary(changes); stop(); return true;
}
function snapshot(){return data;}
function savedLibrary(){return changes;}
function screen(p,w=size) {
  const x=p.x+w/2,y=p.y+w/2;
  return screens.find(([l,b,width,h])=>x>=l&&x<l+width&&y>=b&&y<b+h)||screens[0];
}
function fit(p,s) {
  p.x=clamp(p.x,s[0],s[0]+s[2]-size); p.y=clamp(p.y,s[1],s[1]+s[3]-size);
}
function clear(p){Object.assign(p,{id:null,dx:0,flight:null,mirror:false,end:0});}
function stop(){
  if(active){cooldown=now+12; nextPair=now+35+Math.floor(Math.random()*31);}
  active=null; drag=null; pets.forEach(clear);
}
function recall(s){
  stop();
  pets.forEach((p,i)=>{p.x=s[0]+s[2]-size*(i+1)-28-i*32;p.y=s[1]+18;fit(p,s);});
}
function configure(displays,positions,automatic){
  screens=displays;auto=automatic;stop();cooldown=now;nextPair=now+35;
  if(positions?.length!==4) recall(screens[0]);
  else pets.forEach((p,i)=>{p.x=positions[2*i];p.y=positions[2*i+1];fit(p,screen(p));});
  for(const p of pets) p.next=now+4+Math.random()*4;
}
function options(o){
  auto=!o.paused;pairs=!o.noPairs;follow=!!o.follow;
  const show=[!o.hideYier,!o.hideBubu];
  if(!show.some(Boolean))show[0]=true;
  if(show.some((v,i)=>v!==visible[i]))stop();
  visible=show;
}
function savePositions(){return pets.flatMap(p=>[p.x,p.y]);}
function busy(){return drag||pets.some(p=>p.flight);}
function same(){return visible.every(Boolean)&&screen(pets[0])===screen(pets[1]);}
function play(i,id,seconds,mirror=false) {
  Object.assign(pets[i],{id:available(id)?id:null,start:now,end:now+seconds,mirror,dx:0});
}
function say(p,msg){p.text=msg;p.until=now+4;}
function beginDrag(i,x=0,y=0,t=0){
  if(i===2){if(!active?.shared)return; i=x<active.x?active.left:1-active.left;}
  if(active)stop();
  nextPair=Math.max(nextPair,now+20);
  const p=pets[i];clear(p);p.until=0;
  drag={i,x,y,px:p.x,py:p.y,samples:[[x,y,t]],moved:false};
}
function moveDrag(x,y,t){
  if(!drag)return;
  const d=drag,p=pets[d.i],dx=x-d.x,dy=y-d.y;
  d.samples.push([x,y,t]);d.samples=d.samples.filter(a=>t-a[2]<=.12);
  if(!d.moved&&Math.hypot(dx,dy)<=3)return;
  d.moved=true;p.x=d.px+dx;p.y=d.py+dy;
  if(!p.id)play(d.i,walk[d.i],Infinity);
  p.mirror=dx>=0;
}
function releaseDrag(x,y,t){
  if(!drag)return;
  moveDrag(x,y,t);
  const {i,samples,moved}=drag,p=pets[i], [sx,sy,start]=samples[0];
  drag=null;clear(p);fit(p,screen(p));
  if(!moved){play(i,wave[i],2*duration(wave[i]));return;}
  const dt=t-start;
  if(dt>0&&Math.hypot(x-sx,y-sy)/dt>=550){
    p.flight={vx:(x-sx)/dt,vy:(y-sy)/dt,s:screen(p),impact:0};return;
  }
  if(pairs&&now>=cooldown&&same()&&!busy()&&Math.abs(pets[0].x-pets[1].x)<180&&Math.abs(pets[0].y-pets[1].y)<65)request('hug');
}
// Clip the descending segment to Bubu's torso before the first floor contact.
function catches(x,y,nx,ny,b){
  if(ny>=y)return false;
  const lo=Math.max(ny,b.y+.2*size),hi=Math.min(y,b.y+.9*size);
  if(lo>hi)return false;
  const at=h=>x+(nx-x)*(h-y)/(ny-y);
  return Math.min(at(lo),at(hi))<=b.x+size/2+100&&Math.max(at(lo),at(hi))>=b.x+size/2-100;
}
function fly(i,dt){
  const p=pets[i],f=p.flight,[l,b,w,h]=f.s,ox=p.x,oy=p.y;
  f.vy-=3000*dt;p.x+=f.vx*dt;p.y+=f.vy*dt;
  if(p.x<l||p.x+size>l+w){p.x=clamp(p.x,l,l+w-size);f.vx*=-.6;}
  const other=pets[1],r=rules.get('pair-0401');
  if(!i&&!f.impact&&f.vy<0&&p.y<oy&&visible[1]&&!other.flight&&drag?.i!==1&&screen(other)===f.s&&usable(r)){
    const end=Math.max(b,p.y),ex=ox+(p.x-ox)*(end-oy)/(p.y-oy);
    if(catches(ox+size/2,oy+size/2,ex+size/2,end+size/2,other)){
      const x=clamp(other.x+size/2,l+together/2,l+w-together/2),y=clamp(other.y,b,b+h-together);
      stop();pets.forEach((q,j)=>{q.x=x-size/2+(j?-65:65);q.y=y;fit(q,f.s);q.until=0;});
      active={r,s:f.s,left:1,x,y};startPair(active);
      const d=duration('wx-0401');active.end=now+Math.max(2,Math.ceil(3/d))*d;return;
    }
  }
  if(p.y+size>b+h){p.y=b+h-size;f.vy=-Math.abs(f.vy)*.45;}
  else if(p.y<b){
    p.y=b;f.impact=Math.max(f.impact,-f.vy);f.vy*=-.45;f.vx*=.88;
    if(f.vy<120){
      clear(p);
      if(f.impact>=700){play(i,failed[i],duration(failed[i])*2);say(p,i?'晕乎乎……轻一点嘛～':'请轻拿轻放一二大王！');}
    }
  }
}
function semantic(key) {
  if(!pairs||!same()||busy()||active||now<cooldown||pets.some(p=>p.id&&!p.dx&&p.end!==Infinity))return false;
  const list=data.rules.filter(r=>r.isLinked&&usable(r)&&r.triggerIds.includes(key));
  return list.length&&request(pick(list).id);
}
function action(i,key){
  if(!visible[i]||busy())return false;
  if(active)stop();
  const p=pets[i];clear(p);
  if(key==='left'||key==='right'){
    play(i,walk[i],2+Math.floor(Math.random()*4),key==='right');p.dx=key==='right'?125:-125;
  }else if(key!=='idle'&&available(key))play(i,key,2*duration(key));
  return true;
}
function request(key){
  const r=rules.get(key);
  if(!r){
    const c=data.clips[key];if(!c?.available)return false;
    const i=roles.indexOf(c.role);
    if(i<0){
      const match=data.rules.find(t=>['composite','scene'].includes(t.mode)&&t.assetIds[0]===key&&usable(t));
      return !!match&&request(match.id);
    }
    if(!visible[i]||drag?.i===i||pets[i].flight)return false;
    if(active)stop();
    if(!semantic(key))play(i,key,2*duration(key));
    return true;
  }
  if(!usable(r)||!same()||busy())return false;
  stop();
  const s=screen(pets[0]),gap=r.isLinked?100:65,margin=gap+size/2;
  const x=clamp((pets[0].x+pets[1].x+size)/2,s[0]+margin,s[0]+s[2]-margin);
  const y=clamp((pets[0].y+pets[1].y)/2,s[1],s[1]+s[3]-together);
  let left=r.positionRequirement==='any'?+(pets[1].x<pets[0].x):+(r.leftCharacter==='bubu');
  if(r.mode==='chase')left=+(x>s[0]+s[2]/2);
  active={r,s,left,x,y,gap,phase:'meet'};return true;
}
function startPair(a) {
  const {mode,assetIds:ids,durationSeconds}=a.r;
  a.phase='play'; a.start=now;
  if (mode==='composite' || mode==='scene') {
    a.shared=true; a.end=now+Math.max(3,2*duration(ids[0]));
  } else if (mode==='response') {
    a.part=0; respond(a);
  } else {
    const seconds=Math.max(durationSeconds||4,...ids.map(duration));
    a.end=now+seconds;
    if (mode==='chase') a.direction=pets[1].x>pets[0].x?1:-1;
    const flip=a.direction===1?a.r.mirrorWhenMovingRight:a.r.mirrorWhenMovingLeft;
    ids.forEach((id,i)=>play(i,id,seconds,!!a.direction && (flip||[]).includes(id)));
  }
}
function respond(a) {
  const id=a.r.assetIds[a.part];
  const seconds=duration(id);
  a.end=now+seconds;
  play(data.clips[id].role==='yier'?0:1,id,seconds);
}
function approach(i,x,y,dt){
  const p=pets[i],dx=x-p.x,dy=y-p.y,d=Math.hypot(dx,dy);
  if(d<=Math.max(1,dt*115)){p.x=x;p.y=y;clear(p);return true;}
  if(p.id!==walk[i])play(i,walk[i],Infinity);
  p.mirror=dx>=0;p.dx=0;p.x+=dx*dt*115/d;p.y+=dy*dt*115/d;return false;
}
function cycle(dt){
  const a=active;
  if(a){
    if(a.phase==='meet'){
      if(pets.map((p,i)=>approach(i,a.x+(a.left===i?-a.gap:a.gap)-size/2,a.y,dt)).every(Boolean))startPair(a);
    }else if(now>=a.end){
      if(a.r.mode==='response'&&++a.part<a.r.assetIds.length)respond(a);
      else stop();
    }else if(a.direction){
      const offset=a.direction*dt*95;
      if(pets.every(p=>p.x+offset>=a.s[0]&&p.x+offset+size<=a.s[0]+a.s[2]))pets.forEach(p=>p.x+=offset);
      else stop();
    }
    return;
  }
  for(const [i,p] of pets.entries()){
    if(!visible[i]||drag?.i===i)continue;
    if(p.flight){fly(i,dt);if(active)return;continue;}
    if(p.end<=now)clear(p);
    if(p.dx){
      const s=screen(p);p.x+=dt*p.dx;const x=p.x;fit(p,s);
      if(x!==p.x){p.dx=-p.dx;p.mirror=p.dx>0;}
    }
    if(auto&&now>=p.next){
      p.next=now+4+Math.random()*4;
      if(p.id&&p.end!==Infinity)continue;
      if(solo[i].length&&Math.random()<.8){
        const id=pick(solo[i].filter(k=>k!==p.last))||solo[i][0];p.last=id;
        if(semantic(id))return;
        play(i,id,clamp(Math.ceil(3/duration(id)),1,4)*duration(id));
      }else action(i,Math.random()<.5?'left':'right');
    }
  }
  const [y,b]=pets;
  if(follow&&same()&&!busy()&&(!b.id||b.end===Infinity||b.dx)){
    const s=screen(y),x=y.x+170+size>s[0]+s[2]?y.x-170:y.x+170;
    approach(1,clamp(x,s[0],s[0]+s[2]-size),y.y,dt);
  }else if(b.end===Infinity&&drag?.i!==1)clear(b);
  if(now>=nextPair){
    nextPair=now+35+Math.floor(Math.random()*31);
    if(pairs&&same()&&!busy()&&now>=cooldown&&!pets.some(p=>p.id&&!p.dx&&p.end!==Infinity)){
      const r=pick(data.rules.filter(r=>r.automatic&&usable(r)));if(r)request(r.id);
    }
  }
}
function frame(id,elapsed){
  let t=(elapsed%duration(id))*1000;
  return id+'/'+Math.max(0,data.clips[id].times.findIndex(ms=>(t-=ms)<0));
}
function tick(dt){
  while(dt>0){const step=Math.min(dt,1/60);now+=step;cycle(step);dt-=step;}
  if(active?.shared)return [[2,active.x-together/2,active.y,frame(active.r.assetIds[0],now-active.start),false,'']];
  return pets.flatMap((p,i)=>visible[i]?[[i,p.x,p.y,p.id&&now<p.end?frame(p.id,now-p.start):roles[i],!!p.id&&p.mirror,p.until>now?p.text:'']]:[]);
}
let messages={},health={active:0,water:0,last:-Infinity,late:-Infinity,video:-Infinity,since:0};
function loadLibrary(bundle,saved){
  for(const [id,v] of Object.entries(bundle.meta))if(data.clips[id])Object.assign(data.clips[id],v);
  messages=bundle.messages;initLibrary(saved);
}
function remind(kind){
  if(busy()||!messages[kind])return false;
  if(active)stop();
  const i=visible[0]?0:1;
  const id=({Water:wave,LateNight:['wx-0437','wx-0432'],Slacking:[null,'wx-0290']})[kind]?.[i];
  clear(pets[i]);if(id)play(i,id,duration(id)*2);
  say(pets[i],pick(messages[kind]));return true;
}
function checkHealth(t,hour,idle,app,off){
  const h=health;
  if(idle>=300){h.active=h.water=0;}else{h.active+=30;h.water+=30;}
  if(h.app!==app){h.app=app;h.since=t;}
  if(t-h.last<90)return;
  const notify=k=>!off[k]&&remind(k);
  if(h.active>=3600&&notify('Sedentary'))h.active=0;
  else if((hour>=23||hour<5)&&t-h.late>=1800&&notify('LateNight'))h.late=t;
  else if(h.water>=1800&&notify('Water'))h.water=0;
  else if(/^(vlc|potplayer|qmplay2|iina|qqlive|youku|iqiyi|bilibili|tencentvideo|quicktime player|腾讯视频|优酷|爱奇艺|哔哩哔哩)$/i.test(app)&&t-h.since>=1800&&t-h.video>=900&&notify('Slacking'))h.video=t;
  else return;
  h.last=t;
}
function exportInfo(ids){
  const clips=ids.map(id=>({id,...data.clips[id]}));
  return {clips,rules:data.rules.filter(r=>r.assetIds.every(id=>ids.includes(id)))};
}
function hit(i,x){return i===2&&active?.shared?(x<active.x?active.left:1-active.left):i;}
