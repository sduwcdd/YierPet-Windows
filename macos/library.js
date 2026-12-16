const grid = document.querySelector('main'), bar = document.querySelector('nav');
const result = document.querySelector('output'), query = document.querySelector('input');
const filters = ['新表情','双人互动','一二','布布','全部'];
let tab=0;
function notice(ok) {
  result.dataset.state=ok?'ok':'bad';
  result.textContent=ok?'已在桌面触发':'请先召回两位角色，再试一次';
}
function render() {
  const entries=tab===1?data.rules.map(r=>[r.id,r.name,r.assetIds,r.note]):
    Object.entries(data.clips).filter(([,c])=>c.available && (tab===4 ||
      (tab===0?c.source==='Tenor':c.role===(tab===2?'yier':'bubu'))))
      .map(([id,c])=>[id,c.name,[id],c.action]);
  grid.replaceChildren();
  for (const [id,name,ids,detail] of entries) {
    const label=detail && name.includes('wx-')?detail:name;
    const keywords=[id,name,detail,...ids.flatMap(k=>[k,data.clips[k].action,data.clips[k].source])].join(' ').toLowerCase();
    if (!keywords.includes(query.value.trim().toLowerCase())) continue;
    const card=document.createElement('button'), art=document.createElement('figure');
    card.title=detail||label;
    for (const key of ids) {
      const im=document.createElement('img');
      im.loading='lazy'; im.alt='';
      im.src='frames/'+key+'/'+Math.floor(data.clips[key].times.length/2)+'.png';
      art.append(im);
    }
    const title=document.createElement('strong'), sub=document.createElement('small');
    title.textContent=label; sub.textContent=ids.join(' ＋ ');
    card.append(art,title,sub);
    card.onclick=()=>window.webkit.messageHandlers.pet.postMessage(id);
    grid.append(card);
  }
  result.dataset.state='';
  result.textContent=grid.childElementCount?grid.childElementCount+' 项':'没有匹配项，试试其他分类';
  Array.from(bar.children).forEach((b,i)=>b.setAttribute('aria-pressed',String(tab===i)));
  window.scrollTo(0,0);
}
filters.forEach((label,i)=>{
  const b=document.createElement('button');
  b.textContent=label;
  b.onclick=()=>{tab=i;query.value='';render();};
  bar.append(b);
});
query.oninput=render;
render();
