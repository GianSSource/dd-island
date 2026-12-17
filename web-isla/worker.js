const count = title => Number(/^\s*[\[(](\d{1,6})\+?[\])]/.exec(title || '')?.[1] || 0);
const badge = (tabId,text) => chrome.action.setBadgeText({tabId,text});
async function icon(origin) {
  try {
    const url = new URL(chrome.runtime.getURL('/_favicon/'));
    url.searchParams.set('pageUrl',origin);
    url.searchParams.set('size','48');
    const bitmap = await createImageBitmap(await (await fetch(url)).blob());
    const canvas = new OffscreenCanvas(48,48);
    canvas.getContext('2d').drawImage(bitmap,0,0,48,48);
    bitmap.close();
    const bytes = new Uint8Array(await (await canvas.convertToBlob()).arrayBuffer());
    return btoa(String.fromCharCode(...bytes));
  } catch {return '';}
}
async function send(id,origin,n) {
  try {
    const image=await icon(origin);
    const current=(await chrome.storage.session.get(String(id)))[id];
    if(current?.origin!==origin) return;
    const ok=await chrome.runtime.sendNativeMessage('com.ddisland.alerts',{payload:new URL(origin).hostname+'|'+n+'|'+image});
    if(!ok) throw new Error('Isla no está recibiendo avisos');
    await chrome.action.setTitle?.({tabId:id,title:'Isla conectada · '+n+' sin leer'});
    await badge(id,'ON');
  } catch(error) {
    await chrome.action.setTitle?.({tabId:id,title:'Isla · '+error.message}).catch(()=>{});
    await badge(id,'!').catch(()=>{});
    console.error('Isla: '+error.message);
  }
}
async function disable(id) {
  await chrome.storage.session.remove(String(id));
  await chrome.action.setTitle?.({tabId:id,title:'Activar Isla en esta pestaña'}).catch(()=>{});
  await badge(id,'').catch(()=>{});
}
chrome.action.onClicked.addListener(async tab=>{
  const id=tab.id;
  if((await chrome.storage.session.get(String(id)))[id]) return disable(id);
  if(!/^https?:\/\//.test(tab.url || '')) return badge(id,'—');
  const origin=new URL(tab.url).origin;
  await chrome.storage.session.set({[id]:{origin,n:count(tab.title)}});
  await send(id,origin,0);
});
chrome.tabs.onRemoved.addListener(id=>chrome.storage.session.remove(String(id)));
chrome.tabs.onUpdated.addListener(async (id,change,tab)=>{
  const previous=(await chrome.storage.session.get(String(id)))[id];
  if(!previous) return;
  if(!tab.url || new URL(tab.url).origin!==previous.origin) return disable(id);
  if(change.title===undefined) return;
  const n=count(change.title);
  if(n===previous.n) return;
  await chrome.storage.session.set({[id]:{origin:previous.origin,n}});
  if(n>previous.n) await send(id,previous.origin,n);
});
