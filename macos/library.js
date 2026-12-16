const $=s=>document.querySelector(s);
const grid=$('main'),bar=$('nav'),query=$('#query'),dialog=$('dialog'),fields=$('#fields'),related=$('#related');
const send=(cmd,value,key,zip)=>window.webkit.messageHandlers.pet.postMessage(JSON.parse(JSON.stringify({cmd,value,key,zip})));
const filters=['新表情','双人互动','一二','布布','全部','我的上传','已停用'];
const roles={yier:'一二',bubu:'布布',pair:'双人同框',scene:'场景'};
const positions={any:'与左右无关','yier-left':'一二在左','bubu-left':'布布在左'};
let data,tab=0,ids=[],center=true;
function el(parent,tag,text){
  const e=document.createElement(tag);if(text!=null)e.textContent=text;parent.append(e);return e;
}
function button(node,text,fn){
  const b=el(node,'button',text);b.type='button';b.onclick=fn;return b;
}
function notice(text){$(dialog.open?'#message':'#result').textContent=text;}
function loadPage(packet){
  if(dialog.open)dialog.close();
  data=packet.data;center=packet.center;render();
}
function field(parent,label,value,choices){
  const line=el(parent,'label',label);
  const e=el(line,choices?'select':'input');
  if(choices){
    for(const [k,v] of Object.entries(choices))el(e,'option',v).value=k;
    e.value=value;
  }else if(typeof value==='boolean'){e.type='checkbox';e.checked=value;}
  else{e.type='text';e.value=value||'';e.maxLength=500;}
  return e;
}
function preferences(o){
  const host=$('#center');host.replaceChildren();
  function group(title){const section=el(host,'section');el(section,'h2',title);return section;}
  function toggle(parent,label,key,inverse=false){
    const e=field(parent,label,!!o[key]!==inverse);
    e.onchange=()=>send('control',e.checked!==inverse,key);
    return e;
  }
  function number(parent,label,k,min,max){
    const e=field(parent,label,o[k]);e.type='number';e.min=min;e.max=max;
    e.onchange=()=>send('control',Math.round(Math.max(min,Math.min(max,+e.value))),k);
  }
  const duo=group('桌面上的一二和布布');
  toggle(duo,'双人桌宠','duo');
  toggle(duo,'显示一二','hideYier',true).disabled=!!o.hideBubu;
  toggle(duo,'显示布布','hideBubu',true).disabled=!!o.hideYier;
  toggle(duo,'自主行走与单人动作','paused',true);
  toggle(duo,'自动情侣互动','noPairs',true);
  toggle(duo,'布布跟着一二','follow');
  button(duo,'召回到鼠标所在屏幕',()=>send('control',true,'recall')).className='accent';
  const desk=group('键鼠陪伴');
  toggle(desk,'显示键鼠桌宠','desk');toggle(desk,'响应全局键鼠','input');
  el(desk,'p','仅在本次打开期间生效。需要允许输入监控，不保存按键内容。');
  toggle(desk,'布布上班','bubu');
  const layout=field(desk,'键盘布局',o.layout,{87:'87 键',98:'98 键',104:'104 键',108:'108 键'});
  layout.onchange=()=>send('control',layout.value,'layout');
  number(desk,'大小（%）','scale',25,150);number(desk,'不透明度（%）','opacity',10,100);
  toggle(desk,'置于最前','top');toggle(desk,'鼠标穿透','through');
  toggle(desk,'按键投影（共享屏幕时建议关闭）','projection');toggle(desk,'设备朝向角色','face');
  button(desk,'重置键鼠位置',()=>send('control',true,'reset'));
  const care=group('健康提醒');
  for(const [k,label] of Object.entries({Sedentary:'久坐一小时',Water:'每半小时喝水',LateNight:'深夜关怀（23 时至次日 5 时）',Slacking:'前台视频播放器停留半小时'}))toggle(care,label,k,true);
  el(care,'p','提醒显示在桌宠旁。可在右键菜单中测试。');
  toggle(care,'键鼠休息提醒','rest');toggle(care,'按固定间隔提醒','fixed');number(care,'间隔（分钟）','minutes',1,180);
  const app=group('启动与使用');toggle(app,'登录时启动','login');
  el(app,'p',o.approval?'请在系统设置的登录项中允许启动。':'建议先将应用移到“应用程序”，再开启登录启动。');
  el(app,'p','单击打招呼，快速拖动松手可抛起角色。试试让一二落到布布怀里，或把两只拖到一起。');
  el(app,'p','右键选择动作或键鼠互动。在表情库中编辑资料、设置搭配与菜单。');
}
function art(parent,id,animate=false){
  const im=el(parent,'img'),c=data.clips[id];im.alt=c.name;im.loading='lazy';
  const src=n=>id.startsWith('user-')?'sticker://local/'+id+'/'+n:'frames/'+id+'/'+n+'.png';
  im.src=src(0);
  let timer,n=0;
  function loop(){
    if(!im.isConnected||!animate&&!im.closest('figure')?.matches(':hover')||animate&&!dialog.open)return;
    im.src=src(n);timer=setTimeout(loop,c.times[n]);n=(n+1)%c.times.length;
  }
  if(c.times.length>1){
    if(animate)timer=setTimeout(loop,100);
    else{parent.addEventListener('mouseenter',loop);parent.addEventListener('mouseleave',()=>clearTimeout(timer));}
  }
}
function render(){
  $('#center').hidden=!center;grid.hidden=$('#tools').hidden=center;
  $('h1').textContent=center?'陪伴中心':'表情与互动';$('#switch').textContent=center?'表情与互动':'陪伴中心';
  grid.replaceChildren();
  if(center){notice('一二和布布');return;}
  const entries=tab===1?data.rules.map(r=>[r.id,r.name,r.assetIds,r.note,r]):
    Object.entries(data.clips).sort(([a],[b])=>a.localeCompare(b)).filter(([id,c])=>tab===6?!c.available:c.available&&
      (tab===4||tab===5&&id.startsWith('user-')||tab===0&&c.source==='Tenor'||tab===2&&c.role==='yier'||tab===3&&c.role==='bubu'))
      .map(([id,c])=>[id,c.name,[id],c.action]);
  const matches=new Set();
  for(const [id,name,keys,detail,r] of entries){
    const words=[id,name,detail,...keys.flatMap(k=>{const c=data.clips[k];return [k,c.name,c.action,c.partnerPossibility,c.category,c.source,c.positionNote];})];
    if(!words.join(' ').toLowerCase().includes(query.value.trim().toLowerCase()))continue;
    keys.forEach(k=>matches.add(k));
    const card=el(grid,'article'),fig=el(card,'figure');
    for(const k of keys)art(fig,k);
    const title=detail&&name.includes('wx-')?detail:name;
    el(card,'strong',title).title=title;el(card,'small',keys.join(' ＋ '));
    const row=el(card,'div');row.className='row';
    const ok=(!r||r.enabled)&&keys.every(k=>data.clips[k].available);
    const play=button(row,ok?'播放':'已停用',()=>send('play',id));play.disabled=!ok;
    fig.onclick=()=>play.click();
    if(!r||r.isLinked||keys.length===1)button(row,r?.isLinked?'编辑搭配':'编辑 / 下载',()=>r?.isLinked?editRule(keys[0],r):editClip(keys[0]));
  }
  ids=[...matches];$('#batch').disabled=!ids.length;notice(grid.childElementCount+' 项 · 悬停预览，点击播放');
  Array.from(bar.children).forEach((b,i)=>b.setAttribute('aria-pressed',String(tab===i)));
  window.scrollTo(0,0);
}
function editor(title,keys,submit){
  fields.replaceChildren();related.replaceChildren();$('#preview').replaceChildren();$('#message').textContent='';
  $('h2').textContent=title;$('button[type=submit]').textContent=submit;
  $('#download').hidden=true;if(!dialog.open)dialog.showModal();
  keys.forEach(k=>art($('#preview'),k,true));
  dialog.scrollTop=0;
  const name=field(fields,'名称','');name.required=true;name.maxLength=80;
  return name;
}
function editClip(id){
  const c=data.clips[id]||{role:'yier',available:true};
  const name=editor(id?'编辑表情':'上传 GIF 或 PNG',id?[id]:[],id?'保存资料':'选择文件并保存');name.value=c.name||'';
  if(!id)el(fields,'p','不超过 50 MB、2048 × 2048、500 帧，累计最多 1.6 亿像素。角色保存后固定。');
  const role=field(fields,'角色',c.role,roles);role.disabled=!!id;
  const action=field(fields,'动作',c.action),partner=field(fields,'对方的回应',c.partnerPossibility),category=field(fields,'分类',c.category);
  const own=data.rules.find(r=>r.assetIds.length===1&&r.assetIds[0]===id);
  const pos=field(fields,'左右站位',own?.positionRequirement||c.positionRequirement||'any',positions);
  if(!pos.value)pos.value='any';
  const note=field(fields,'位置说明',own?.positionNote||c.positionNote);
  const enabled=field(fields,'启用表情',c.available),quick=field(fields,'加入切换动作',!!c.quick);
  const source=field(fields,'加入原表情关联互动',!!own?.sourceMenu),joint=field(fields,'加入和对方互动',!!own?.jointMenu);
  role.onchange=()=>{
    const single=['yier','bubu'].includes(role.value);
    quick.parentNode.hidden=!single;source.parentNode.hidden=joint.parentNode.hidden=single;
  };role.onchange();
  if(id){
    $('#download').hidden=false;$('#download').onclick=()=>send('export',[id],null,false);
    if(!quick.parentNode.hidden){
      el(related,'h3','关联关系');
      button(related,'＋ 新增关联候选',()=>editRule(id));
      for(const r of data.rules.filter(r=>r.isLinked&&r.assetIds.includes(id)))button(related,(r.enabled?'':'已停用 · ')+r.name,()=>editRule(id,r));
    }
  }
  $('form').onsubmit=e=>{
    e.preventDefault();if(!name.value.trim())return notice('请填写名称');
    if(!id){tab=5;query.value='';}
    send(id?'clip':'upload',{id:id||'',name:name.value.trim(),role:role.value,action:action.value,partnerPossibility:partner.value,category:category.value,
      positionRequirement:pos.value,positionNote:note.value,available:enabled.checked,quick:quick.checked,sourceMenu:source.checked,jointMenu:joint.checked});
  };
}
function editRule(id,r){
  const other=data.clips[id].role==='yier'?'bubu':'yier',chase=r?.mode==='chase';
  const name=editor('关联关系',[id],'保存搭配');name.value=r?.name||'';
  const filter=field(fields,'搜索搭档',''),mate=field(fields,roles[other],'',{});
  const selected=r?.assetIds.find(k=>k!==id);
  function preview(){
    $('#preview').replaceChildren();art($('#preview'),id,true);if(mate.value)art($('#preview'),mate.value,true);
  }
  filter.oninput=()=>{
    mate.replaceChildren();
    for(const [k,c] of Object.entries(data.clips)){
      if(c.role!==other||![k,c.name,c.action].join(' ').toLowerCase().includes(filter.value.toLowerCase()))continue;
      el(mate,'option',k+' '+(c.action||c.name)).value=k;
    }
    if(selected&&Array.from(mate.options).some(x=>x.value===selected))mate.value=selected;
    preview();
  };filter.oninput();mate.onchange=preview;filter.disabled=mate.disabled=chase;
  const pos=field(fields,'左右站位',r?.positionRequirement||'any',chase?{chase:'沿追逐方向'}:positions);
  const note=field(fields,'搭配说明',r?.note),secs=field(fields,'播放秒数',r?.durationSeconds||4);
  secs.type='number';secs.min=1;secs.max=60;secs.step='any';secs.required=true;
  const triggers=['一二','布布'].map((label,i)=>field(fields,label+'可触发',!r||r.triggerIds.includes(r.assetIds[i])));
  const enabled=field(fields,'启用搭配',r?.enabled??true),automatic=field(fields,'参与随机双人互动',!!r?.automatic);
  const source=field(fields,'加入原表情关联互动',!!r?.sourceMenu),joint=field(fields,'加入和对方互动',!!r?.jointMenu);
  button(related,'返回表情资料',()=>editClip(id));
  $('form').onsubmit=e=>{
    e.preventDefault();if(!mate.value||!triggers.some(t=>t.checked))return notice('请选择搭档和至少一个触发方');
    const assetIds=other==='bubu'?[id,mate.value]:[mate.value,id];
    send('rule',{id:r?.id||'link-'+crypto.randomUUID(),name:name.value.trim(),assetIds,triggerIds:assetIds.filter((_,i)=>triggers[i].checked),
      positionRequirement:pos.value,note:note.value,durationSeconds:+secs.value,enabled:enabled.checked,automatic:automatic.checked,sourceMenu:source.checked,jointMenu:joint.checked});
  };
}
filters.forEach((s,i)=>button(bar,s,()=>{tab=i;query.value='';render();}));
$('#switch').onclick=()=>{center=!center;render();};
$('#close').onclick=()=>dialog.close();
$('#batch').onclick=()=>send('export',ids,null,true);
$('#add').onclick=()=>editClip();
query.oninput=render;
send('ready');
