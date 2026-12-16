// AppKit coordinates are in points with the origin at the bottom left.
const pets = [{x:0,y:0}, {x:0,y:0}];
let screens = [], now = 0, next = 3, active = null, held = -1, auto = true;
const size = 148, together = 218;
const pick = list => list[Math.floor(Math.random()*list.length)];
const clamp = (v, lo, hi) => Math.max(lo, Math.min(v, hi));
const walk = ['wx-0150','wx-0183'];
const solo = ['yier','bubu'].map(role => Object.keys(data.clips).filter(id => {
  const c = data.clips[id];
  return c.available && !c.walk && c.role === role;
}));
const rules = new Map(data.rules.map(r => [r.id,r]));
for (const c of Object.values(data.clips)) c.duration = c.times.reduce((a,b)=>a+b,0)/1000;
const duration = id => data.clips[id].duration;

function screen(p, width = size) {
  const x=p.x+width/2, y=p.y+width/2;
  return screens.find(([l,b,w,h]) => x>=l && x<l+w && y>=b && y<b+h) || screens[0];
}
function fit(p, s, width=size) {
  p.x=clamp(p.x,s[0],s[0]+s[2]-width);
  p.y=clamp(p.y,s[1],s[1]+s[3]-width);
}
function stop() {
  held=-1; active=null; next=now+5;
  for (const p of pets) { p.id=null; p.dx=0; }
}
function recall(s) {
  stop();
  pets.forEach((p,i) => {
    p.x=s[0]+s[2]-size*(2-i)-28;
    p.y=s[1]+18;
    fit(p,s);
  });
}
function configure(displays, positions, automatic) {
  screens=displays; auto=automatic; held=-1; stop();
  if (!positions || positions.length!==4) recall(screens[0]);
  else pets.forEach((p,i) => {
    p.x=positions[i*2]; p.y=positions[i*2+1]; fit(p,screen(p));
  });
}
function savePositions() { return pets.flatMap(p=>[p.x,p.y]); }
function beginDrag(i) { held=i; }
function drop(i,x,y) {
  held=-1;
  if (i===2) {
    const s=screen({x,y},together);
    const left=active.left;
    pets.forEach((p,j) => { p.x=x+(together-size)/2+(j===left?-78:78); p.y=y; fit(p,s); });
  } else { const p=pets[i]; p.x=x; p.y=y; fit(p,screen(p)); }
  stop();
}
function play(i,id,seconds,mirror=false) {
  Object.assign(pets[i],{id,start:now,end:now+seconds,mirror,dx:0});
}
function request(key) {
  const r=rules.get(key);
  if (!r) {
    const c=data.clips[key];
    if (!c || !c.available) return false;
    if (c.role==='pair' || c.role==='scene') {
      const match=data.rules.find(t=>['composite','scene'].includes(t.mode) && t.assetIds[0]===key);
      if (match) return request(match.id);
      return false;
    }
    stop(); play(c.role==='yier'?0:1,key,Math.max(2,duration(key)*2)); return true;
  }
  const s=screen(pets[0]);
  if (screen(pets[1])!==s) return false;
  stop();
  const left = r.positionRequirement==='any' ? +(pets[1].x<pets[0].x) : +(r.leftCharacter==='bubu');
  const margin=size+12;
  const x=clamp((pets[0].x+pets[1].x+size)/2,s[0]+margin,s[0]+s[2]-margin);
  const y=clamp((pets[0].y+pets[1].y)/2,s[1],s[1]+s[3]-together);
  active={r,s,left,x,y,phase:'meet'};
  return true;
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
  const seconds=Math.max(1.2,duration(id));
  a.end=now+seconds;
  play(data.clips[id].role==='yier'?0:1,id,seconds);
}
function cycle(dt) {
  const a=active;
  if (!a) {
    for (const p of pets) {
      if (p.end<=now) { p.id=null; p.dx=0; }
      if (p.dx) {
        const s=screen(p); p.x+=dt*p.dx; const x=p.x; fit(p,s);
        if (x!==p.x) { p.dx=-p.dx; p.mirror=p.dx>0; }
      }
    }
    if (!auto || now<next || pets.some(p=>p.id)) return;
    next=now+5+Math.random()*6;
    if (Math.random()<0.38 && screen(pets[0])===screen(pets[1])) {
      request(pick(data.rules.filter(r=>r.automatic)).id); return;
    }
    const i=Math.random()<.5?0:1;
    if (Math.random()<.46) {
      const right=Math.random()<.5;
      play(i,walk[i],2+Math.random()*3,right); pets[i].dx=right?52:-52;
    } else {
      const id=pick(solo[i]);
      const matches=data.rules.filter(r=>r.triggerIds?.includes(id));
      if (matches.length && screen(pets[0])===screen(pets[1])) request(pick(matches).id);
      else play(i,id,Math.max(2,duration(id)*2));
    }
    return;
  }
  if (a.phase==='meet') {
    let arrived=true;
    pets.forEach((p,i)=>{
      const dx=a.x+(a.left===i?-80:80)-size/2-p.x,dy=a.y-p.y;
      const d=Math.hypot(dx,dy);
      if (d<=dt*220) { p.x+=dx; p.y+=dy; p.id=null; return; }
      arrived=false;
      if (!p.id) play(i,walk[i],Infinity);
      p.mirror=dx>0;
      p.x+=dx*dt*220/d; p.y+=dy*dt*220/d;
    });
    if (arrived) startPair(a);
  } else if (now>=a.end) {
    if (a.r.mode==='response' && ++a.part<a.r.assetIds.length) respond(a);
    else stop();
  } else if (a.direction) {
    const offset=a.direction*dt*96;
    if (pets.every(p=>p.x+offset>=a.s[0] && p.x+offset+size<=a.s[0]+a.s[2])) {
      pets.forEach(p=>p.x+=offset);
    }
  }
}
function frame(id,elapsed) {
  let t=(elapsed%duration(id))*1000;
  const i=data.clips[id].times.findIndex(ms=>(t-=ms)<0);
  return id+'/'+Math.max(i,0);
}
function tick(dt) {
  if (held>=0) return [];
  now+=dt; cycle(dt);
  if (active?.shared) return [[2,active.x-together/2,active.y,frame(active.r.assetIds[0],now-active.start),false]];
  return pets.map((p,i)=>[i,p.x,p.y,p.id && now<p.end?frame(p.id,now-p.start):['yier','bubu'][i],!!p.id && p.mirror]);
}
