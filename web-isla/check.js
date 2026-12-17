document.querySelector('button').onclick=async()=>{
  const result=document.querySelector('output');
  result.textContent='Conectando…';
  try {
    const ok=await chrome.runtime.sendNativeMessage('com.ddisland.alerts',{payload:'example.org|3|'});
    result.textContent=ok?'Conexión correcta. Se enviaron 3 avisos de prueba.':'Abre Isla y activa la recepción web.';
  } catch(e){result.textContent=e.message;}
};
