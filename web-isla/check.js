document.querySelector('button').onclick=async()=>{
  const result=document.querySelector('output');
  result.textContent='Conectando…';
  try {
    const ok=await chrome.runtime.sendNativeMessage('com.ddisland.alerts',{payload:'example.org|3|'});
    result.textContent=ok?'Conexión correcta. Se enviaron 3 avisos de prueba.':'Abre Isla y activa la recepción web.';
  } catch(e){result.textContent=e.message;}
};

function pageBatch(items) {
  const rows=[];
  let size=0;
  for(const item of items) {
    try {
      const u=new URL(item.url);
      if(!['http:','https:'].includes(u.protocol)||u.username||u.password||!item.lastVisitTime) continue;
      const row=Math.floor(item.lastVisitTime)+'|'+u.origin+u.pathname.replaceAll('|','%7C');
      if(row.length>2048 || size+row.length>46000) continue;
      rows.push(row);size+=row.length+1;
      if(rows.length===50) break;
    } catch {}
  }
  return rows;
}
document.querySelector('#pages').onclick=async()=>{
  const result=document.querySelector('#report');
  const access={permissions:['history']};
  let granted=false;
  try {
    granted=await chrome.permissions.request(access);
    if(!granted){result.textContent='Importación cancelada.';return;}
    const results=await chrome.history.search({text:'',startTime:Date.now()-7*86400000,maxResults:100});
    const rows=pageBatch(results);
    const sent=await chrome.runtime.sendNativeMessage('com.ddisland.alerts',{payload:'pages-v1:'+rows.join('\n')});
    result.textContent=sent?rows.length+' páginas enviadas. Abre Historial en Isla.':'Activa la recepción web en Isla.';
  } catch(e){result.textContent=e.message;}
  finally {if(granted) await chrome.permissions.remove(access);}
};
