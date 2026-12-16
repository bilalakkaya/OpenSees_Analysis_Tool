'use strict';
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const src=fs.readFileSync(path.join(__dirname,'../app/ui.html'),'utf8').split('<main><script>').at(-1);
const raw=fs.readFileSync(path.join(__dirname,'../app/ui.html'),'utf8');
const script=raw.match(/<script>([\s\S]*?)<\/script>/)[1].replace('__MODEL__','null');
new vm.Script(script);
const match=src.match(/\/\/ BEGIN shell bulk load operation[^\n]*\n([\s\S]*?)\/\/ END shell bulk load operation/);
const assign=vm.runInNewContext(match[1]+'\nassignShellLoads',{structuredClone});
const m={cases:{G:{},Q:{}},shells:[{id:1},{id:2},{id:3}],shellloads:{G:[{id:1,v:[1,0,0]},{id:3,v:[0,0,-2]}],Q:[{id:2,v:[0,1,0]}]}};
const normalize=x=>JSON.parse(JSON.stringify(x));
const a={ids:[1,2,2],lc:'G',action:'replace',dir:'gravity',value:4};
const changed=normalize(assign(m,a));
assert.deepEqual(changed.shellloads,{G:[{id:3,v:[0,0,-2]},{id:1,v:[0,0,-4]},{id:2,v:[0,0,-4]}],Q:m.shellloads.Q});
assert.equal(m.shellloads.G[0].v[0],1);
const plus=normalize(assign(changed,{...a,action:'add',ids:[1],dir:'gy',value:-2}));
assert.deepEqual(plus.shellloads.G.at(-1),{id:1,v:[0,-2,0]});
const remove=normalize(assign(plus,{...a,action:'remove',value:NaN}));
assert.deepEqual(remove.shellloads.G,[{id:3,v:[0,0,-2]}]);
for(const variants of [{lc:'BAD'},{ids:[99]},{ids:[]},{value:NaN},{value:0},{value:-1},{dir:'lz'}])
 assert.throws(()=>assign(m,{...a,...variants}));
console.log('PASS: UI JavaScript syntax, 2-shell overwrite/add/remove, unrelated loads/cases kept, global axes, deduplication and invalid input.');

