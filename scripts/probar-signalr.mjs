// Prueba real del protocolo JSON de SignalR sobre WebSocket, sin simular el servidor.
import assert from 'node:assert/strict';
import { writeFile, mkdir } from 'node:fs/promises';
const api = 'http://localhost:5080';
const sep = '\x1e';
const casos = [];
const check = (label, value) => { assert.ok(value,label); casos.push(label); console.log('OK:',label); };
async function request(path, fuente, method='GET', body) {
  const r = await fetch(api+path,{method,headers:{'Content-Type':'application/json','X-Fuente-Datos':fuente},body:body?JSON.stringify(body):undefined});
  const raw = await r.text();
  return {status:r.status,data:raw?JSON.parse(raw):null};
}
async function cliente() {
  const ws = new WebSocket('ws://localhost:5080/hubs/estadisticas');
  const cola = [], pendientes = [];
  ws.addEventListener('message', e => {
    for(const raw of e.data.split(sep).filter(Boolean)) {
      const m=JSON.parse(raw);
      if(m.type===6)continue;
      const index=pendientes.findIndex(p=>p.match(m));
      if(index>=0) pendientes.splice(index,1)[0].resolve(m); else cola.push(m);
    }
  });
  const esperar=(match,ms=5000)=>new Promise((resolve,reject)=>{
    const index=cola.findIndex(match);
    if(index>=0){resolve(cola.splice(index,1)[0]);return;}
    const item={match,resolve:m=>{clearTimeout(timer);resolve(m);}};
    const timer=setTimeout(()=>{const i=pendientes.indexOf(item);if(i>=0)pendientes.splice(i,1);reject(new Error('Tiempo de espera SignalR'));},ms);
    pendientes.push(item);
  });
  await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject;});
  ws.send(JSON.stringify({protocol:'json',version:1})+sep);
  await esperar(m=>m.type===undefined);
  let id=0;
  return {ws, cola, esperar, async invocar(target,...args){const invocationId=String(++id); ws.send(JSON.stringify({type:1,invocationId,target,arguments:args})+sep);return esperar(m=>m.type===3&&m.invocationId===invocationId);}};
}
const hoy=(await request('/api/estadisticas?idParqueo=1&fecha=2026-10-02','json')).data.hoy;
const clientes=[];
try {
  const j=await cliente(),p=await cliente(),otro=await cliente(); clientes.push(j,p,otro);
  check('Handshake WebSocket de tres clientes SignalR',clientes.length===3);
  check('Suscripción JSON',!(await j.invocar('Observar','json',1,hoy)).error);
  check('Suscripción PostgreSQL',!(await p.invocar('Observar','postgres',1,hoy)).error);
  check('Suscripción a otro parqueo',!(await otro.invocar('Observar','json',2,hoy)).error);
  check('Histórico rechazado por el hub',!!(await otro.invocar('Observar','json',2,'1999-01-01')).error);
  for(const [fuente,clienteActual,ajeno] of [['json',j,p],['postgres',p,j]]) {
    const id=985070, path=`/api/ingresos/${id}`;
    check(`${fuente}: clave temporal disponible`,(await request(path,fuente)).status===404);
    const entrada={consecutivo:id,idParqueo:1,idAutomovil:1,entrada:`${hoy}T08:30:00`,salida:null};
    let creado=false;
    try {
      const evento=clienteActual.esperar(m=>m.type===1);
      check(`${fuente}: API registra entrada`,(await request('/api/ingresos',fuente,'POST',entrada)).status===201); creado=true;
      const recibido=await evento;
      check(`${fuente}: POST notifica fecha, fuente y parqueo correctos`,recibido.target==='EstadisticasActualizadas'&&recibido.arguments[0].fuente===fuente&&recibido.arguments[0].fecha===hoy&&recibido.arguments[0].idParqueo===1);
      const salida=clienteActual.esperar(m=>m.type===1);
      check(`${fuente}: API registra salida`,(await request(path,fuente,'PUT',{...entrada,salida:`${hoy}T09:30:00`})).status===204);
      await salida; check(`${fuente}: PUT notifica salida`,true);
      check(`${fuente}: otra fuente no recibe cambios`,!ajeno.cola.some(m=>m.type===1));
      check(`${fuente}: otro parqueo no recibe cambios`,!otro.cola.some(m=>m.type===1));
    } finally {
      if(creado){const borrado=clienteActual.esperar(m=>m.type===1);check(`${fuente}: retirar registro temporal`,(await request(path,fuente,'DELETE')).status===204);await borrado;check(`${fuente}: DELETE notifica corrección`,true);}
    }
  }
  check('Dejar de observar',!(await j.invocar('DejarDeObservar')).error);
  await mkdir(new URL('../docs/',import.meta.url),{recursive:true});
  await writeFile(new URL('../docs/resultados-signalr.json',import.meta.url),JSON.stringify({fecha:hoy,comprobaciones:casos.length,resultado:'OK',casos},null,2));
  console.log(`TOTAL: ${casos.length} comprobaciones correctas`);
} finally {for(const c of clientes)c.ws.close();}
