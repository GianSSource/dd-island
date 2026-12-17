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
