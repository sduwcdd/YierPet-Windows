import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import assert from 'node:assert/strict';
const root='../content/wechat', out=process.argv[2], meta={};
const read=f=>JSON.parse(fs.readFileSync(path.join(root,f),'utf8').replace(/^\uFEFF/,''));
fs.mkdirSync(path.join(out,'originals'),{recursive:true});
for(const file of fs.readdirSync(root).filter(f=>/^catalog.*\.json$/.test(f))){
  for(const {id,sha256,original,sourceUrl} of read(file).assets){
    assert.match(original,/^originals\/[\w-]+\.(gif|png|jpe?g)$/i);
    const src=path.join(root,original);
    assert.equal(crypto.createHash('sha256').update(fs.readFileSync(src)).digest('hex'),sha256,id);
    fs.copyFileSync(src,path.join(out,original));
    meta[id]={sha256,original,sourceUrl};
  }
}
for(const file of ['semantics.json','semantics.tenor.json']){
  for(const {id,partnerPossibility,category,positionRequirement,positionNote} of read(file).entries)
    if(meta[id])Object.assign(meta[id],{partnerPossibility,category,positionRequirement,positionNote});
}
const service=fs.readFileSync('../windows/YierPet.Windows/Core/ReminderService.cs','utf8');
const messages=Object.fromEntries(Array.from(service.matchAll(/\[ReminderKind\.(\w+)\] = (\[.*?\])/g),m=>[m[1],JSON.parse(m[2])]));
assert.equal(Object.keys(messages).length,4);
fs.writeFileSync(path.join(out,'library.json'),JSON.stringify({meta,messages}));
