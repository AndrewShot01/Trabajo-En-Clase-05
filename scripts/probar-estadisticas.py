"""Integración real: inicia API (5080) y MVC PostgreSQL/JSON (5090/5091).
Solo retira los registros temporales creados por esta ejecución.
"""
import json
import urllib.request
import urllib.error
from datetime import datetime
from pathlib import Path

BASE = 'http://localhost:5080'
resultados = []

def http(ruta, fuente='json', metodo='GET', datos=None, base=BASE):
    req = urllib.request.Request(base + ruta, method=metodo,
        headers={'X-Fuente-Datos': fuente, 'Content-Type': 'application/json'},
        data=json.dumps(datos).encode() if datos is not None else None)
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            raw = r.read()
            return r.status, json.loads(raw) if raw else None, dict(r.headers)
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode(), dict(e.headers)

def comprobar(nombre, condicion):
    if not condicion:
        raise AssertionError(nombre)
    resultados.append(nombre)
    print('OK:', nombre, flush=True)

def estadistica(fuente, fecha, movimiento, parqueo=1):
    estado, r, _ = http(f'/api/estadisticas?idParqueo={parqueo}&fecha={fecha}&movimiento={movimiento}', fuente)
    comprobar(f'{fuente}: HTTP 200 {movimiento} {fecha}', estado == 200)
    return r['datos']

def main():
    for fuente, puerto in [('json',5091), ('postgres',5090)]:
        estado, antes, _ = http('/api/ingresos', fuente)
        comprobar(f'{fuente}: lectura inicial', estado == 200)
        autos = http('/api/automoviles', fuente)[1]
        tipos = {a['id']:a['tipo'] for a in autos}
        for movimiento, campo in [('entradas','entrada'), ('salidas','salida')]:
            fechas = sorted({i[campo][:10] for i in antes if i[campo]})
            for fecha in fechas:
                for parqueo in [1,2]:
                    d = estadistica(fuente,fecha,movimiento,parqueo)
                    esperadas = [[0,0,0,0] for _ in range(24)]
                    for i in antes:
                        if i['idParqueo'] != parqueo or not i[campo] or i[campo][:10] != fecha: continue
                        h = datetime.fromisoformat(i[campo]).hour
                        esperadas[h][0] += 1
                        k = 1 if tipos[i['idAutomovil']] == 'sedán' else 2 if tipos[i['idAutomovil']] == '4x4' else 3
                        esperadas[h][k] += 1
                    comprobar(f'{fuente}: 24 horas, desglose y total {movimiento} {fecha} parqueo {parqueo}',
                        len(d['horas']) == 24 and d['total'] == sum(x[0] for x in esperadas) and
                        all([h['total'],h['sedan'],h['cuatroPorCuatro'],h['otros']] == esperadas[n] and h['hora']==n
                            for n,h in enumerate(d['horas'])))
        # Casos de frontera deliberados y sin colisiones con datos existentes.
        ids = range(985051,985057)
        comprobar(f'{fuente}: claves temporales libres', not set(ids) & {i['consecutivo'] for i in antes})
        plantillas = [
            (1,1,'2031-01-01T23:30:00','2031-01-02T00:00:00'),
            (1,2,'2031-01-02T00:00:00',None),
            (1,3,'2031-01-02T23:59:59.999999','2031-01-03T00:00:00'),
            (1,1,'2031-01-03T00:00:00',None),
            (2,1,'2031-01-02T10:00:00','2031-01-02T11:00:00'),
            (1,1,'2031-01-02T10:00:00','2031-01-02T12:00:00')]
        creados = []
        try:
            for clave,(p,a,e,s) in zip(ids,plantillas):
                code,_,_ = http('/api/ingresos',fuente,'POST',dict(consecutivo=clave,idParqueo=p,idAutomovil=a,entrada=e,salida=s))
                comprobar(f'{fuente}: crear fixture {clave}',code==201); creados.append(clave)
            entrada = estadistica(fuente,'2031-01-02','entradas')
            salida = estadistica(fuente,'2031-01-02','salidas')
            comprobar(f'{fuente}: medianoche, último microsegundo y otro parqueo',
                entrada['total']==3 and entrada['horas'][0]['total']==1 and entrada['horas'][23]['total']==1)
            comprobar(f'{fuente}: salida de ingreso del día anterior y nulos',
                salida['total']==2 and salida['horas'][0]['total']==1 and salida['horas'][12]['total']==1)
            for movimiento in ['entradas','salidas']:
                code,res,_=http(f'/Graficas/Datos?idParqueo=1&fecha=2031-01-02&movimiento={movimiento}',base=f'http://localhost:{puerto}')
                comprobar(f'{fuente}: MVC utiliza repositorio por API ({movimiento})',code==200 and res['fuente']==fuente and res['datos']['total']==(3 if movimiento=='entradas' else 2))
        finally:
            for clave in reversed(creados):
                code,_,_=http(f'/api/ingresos/{clave}',fuente,'DELETE')
                if code!=204: raise RuntimeError(f'No se retiró fixture {fuente}/{clave}')
        despues=http('/api/ingresos',fuente)[1]
        comprobar(f'{fuente}: datos originales conservados',antes==despues)
        code,provincias,_=http('/api/estadisticas/provincias',fuente)
        comprobar(f'{fuente}: provincias',code==200 and 'San José' in provincias and 'Heredia' in provincias)
        code,parqueos,_=http('/api/estadisticas/parqueos?provincia=San%20Jos%C3%A9',fuente)
        comprobar(f'{fuente}: parqueos solo de provincia elegida',code==200 and parqueos and all(p['provincia']=='San José' for p in parqueos))
        for parametros,esperado in [('idParqueo=0&fecha=2031-01-02',400),('idParqueo=999999&fecha=2031-01-02',404),
            ('idParqueo=1&fecha=incorrecta',400),('idParqueo=1&fecha=2031-01-02&movimiento=otro',400),
            ('idParqueo=1&fecha=9999-12-31',400),('idParqueo=1',400)]:
            code,_,_=http('/api/estadisticas?'+parametros,fuente)
            comprobar(f'{fuente}: validación {parametros}',code==esperado)
        vacia=estadistica(fuente,'1999-01-01','entradas')
        comprobar(f'{fuente}: fecha sin datos',vacia['total']==0 and len(vacia['horas'])==24)
    code,_,_=http('/api/estadisticas/provincias','invalida')
    comprobar('Fuente inválida rechazada',code==400)
    for recurso in ['/css/site.css','/css/graficas.css','/js/graficas.js','/lib/chart/chart.umd.min.js','/lib/signalr/signalr.min.js']:
        with urllib.request.urlopen('http://localhost:5090'+recurso) as r:
            comprobar('Recurso servido '+recurso,r.status==200 and len(r.read())>100)
    salida=Path(__file__).resolve().parents[1]/'docs'/'resultados-estadisticas.json'
    salida.parent.mkdir(exist_ok=True)
    salida.write_text(json.dumps({'comprobaciones':len(resultados),'resultado':'OK','casos':resultados},ensure_ascii=False,indent=2),encoding='utf-8')
    print(f'TOTAL: {len(resultados)} comprobaciones correctas')

if __name__=='__main__': main()
