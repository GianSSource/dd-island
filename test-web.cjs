const assert=require('node:assert/strict');
const vm=require('node:vm');
const fs=require('node:fs');
const listeners={}, state={}, messages=[];
const event=name=>({addListener:fn=>listeners[name]=fn});
const chrome={
  action:{onClicked:event('clicked'),setBadgeText:async()=>{}},
  tabs:{onRemoved:event('removed'),onUpdated:event('updated')},
  storage:{session:{get:async()=>state,set:async v=>Object.assign(state,v),remove:async k=>delete state[k]}},
  runtime:{sendNativeMessage:async(_,msg)=>{assert.equal(typeof msg.payload,"string");messages.push(msg.payload);return true}}
};
vm.runInNewContext(fs.readFileSync('web-isla/worker.js','utf8'),{chrome,URL});
(async()=>{
  const tab={id:1,title:'(2) Chat',url:'https://example.org/private'};
  await listeners.clicked(tab);
  for(const title of ['(2) Chat','(1) Chat','(4) Chat','(4) Chat']) await listeners.updated(1,{title},tab);
  await listeners.updated(1,{title:'(5) Other'},{...tab,url:'https://example.net/'});
  assert.deepEqual(messages,['example.org|0|','example.org|4|']);
  assert.equal(state[1],undefined);
  console.log('OK: contador, origen, privacidad y duplicados');
})();
const ctx={URL,document:{querySelector:()=>({})}};
vm.runInNewContext(fs.readFileSync('web-isla/check.js','utf8'),ctx);
const rows=ctx.pageBatch(['https://example.org/p?token=123#x','file:///a','https://user:pass@example.org','javascript:void(0)'].map(url=>({url,lastVisitTime:123})));
assert.equal(rows.join(''),'123|https://example.org/p');
assert.equal(ctx.pageBatch(Array(70).fill({url:'https://example.org',lastVisitTime:12})).length,50);
(async()=>{
  const elements={};
  const calls=[];
  const ui={document:{querySelector:id=>elements[id]??={}},URL,chrome:{
    permissions:{request:async()=>true,remove:async()=>{calls.push('released');}},
    history:{search:async()=>[{url:'https://example.org/path?q=hidden#anchor',lastVisitTime:123}]},
    runtime:{sendNativeMessage:async(_,msg)=>{calls.push(msg.payload);return true;}}
  }};
  vm.runInNewContext(fs.readFileSync('web-isla/check.js','utf8'),ui);
  await elements['#pages'].onclick();
  assert.deepEqual(calls,['pages-v1:123|https://example.org/path','released']);
  ui.chrome.permissions.request=async()=>false;
  await elements['#pages'].onclick();
  assert.equal(calls.length,2);
  console.log('OK: importación simulada, permiso temporal y cancelación');
})();
