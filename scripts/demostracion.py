"""Datos sintéticos por API para capturas. Uso: preparar | incrementar | limpiar.
Mantiene un manifiesto local; limpiar elimina solo lo creado y sin cambios posteriores.
"""
import json
import sys
from pathlib import Path
from probar_estadisticas_import import http

raiz = Path(__file__).resolve().parents[1]
manifest = raiz/'.artifacts'/'demo.json'
creados = json.loads(manifest.read_text()) if manifest.exists() else []

def guardar():
    manifest.parent.mkdir(exist_ok=True)
    manifest.write_text(json.dumps(creados,ensure_ascii=False,indent=2),encoding='utf-8')

def crear(fuente,r):
    if any(x['fuente']==fuente and x['registro']['consecutivo']==r['consecutivo'] for x in creados):
        return
    estado,_,_=http(f"/api/ingresos/{r['consecutivo']}",fuente)
    if estado!=404: raise RuntimeError('Clave ocupada; no se reemplaza un registro existente.')
    estado,_,_=http('/api/ingresos',fuente,'POST',r)
    if estado!=201: raise RuntimeError('No se pudo crear el registro de demostración.')
    creados.append({'fuente':fuente,'registro':r}); guardar()

accion = sys.argv[1]
hoy = http('/api/estadisticas?idParqueo=1&fecha=2026-10-02')[1]['hoy']
if accion=='preparar':
    # Simulación académica: cada fila es un movimiento independiente.
    eventos=[(6,1),(7,2),(7,3),(8,1),(8,4),(8,2),(8,3),(9,1),(9,2),(10,3),(10,1),(11,1),(11,4),(11,2),(11,5),(11,3),(12,2),(13,1),(13,3),(14,4)]
    for fuente in ['postgres','json']:
        for n,(hora,auto) in enumerate(eventos):
            crear(fuente,dict(consecutivo=985100+n,idParqueo=1,idAutomovil=auto,entrada=f'{hoy}T{hora:02}:00:00',salida=f'{hoy}T{hora+1:02}:30:00' if hora<14 else None))
    print('Demostración preparada: 20 entradas por fuente (9 sedán, 6 4x4, 5 motos).')
elif accion=='incrementar':
    for fuente in ['postgres','json']:
        crear(fuente,dict(consecutivo=985120,idParqueo=1,idAutomovil=1,entrada=f'{hoy}T15:30:00',salida=None))
    print('Entrada nueva por API: total 21, sedán 10; SignalR actualiza el panel.')
elif accion=='limpiar':
    for item in creados[:]:
        f,r=item['fuente'],item['registro']
        code,actual,_=http(f"/api/ingresos/{r['consecutivo']}",f)
        if code==404: creados.remove(item);guardar();continue
        if code!=200 or any(actual.get(k)!=v for k,v in r.items()):
            raise RuntimeError('Registro cambiado desde la demostración; se conserva para revisión.')
        code,_,_=http(f"/api/ingresos/{r['consecutivo']}",f,'DELETE')
        if code!=204: raise RuntimeError('No se pudo retirar el registro temporal.')
        creados.remove(item);guardar()
    print('Datos de demostración retirados. Los datos previos se conservan.')
else: raise SystemExit('Use preparar, incrementar o limpiar.')
