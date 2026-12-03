(() => {
    'use strict';
    const root = document.getElementById('monitor');
    if (!root) return;
    const $ = id => document.getElementById(id);
    const fuente = root.dataset.fuente;
    const hoy = () => {
        const p = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Costa_Rica', year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(new Date());
        return ['year', 'month', 'day'].map(k => p.find(x => x.type === k).value).join('-');
    };
    let actual = null, revision = 0, solicitud = null, revisionParqueos = 0, suscripcion = Promise.resolve();
    let refrescos = 0;
    const graficas = {};
    const connection = new signalR.HubConnectionBuilder().withUrl(root.dataset.hub)
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: c => Math.min(1000 * (c.previousRetryCount + 1), 10000) })
        .configureLogging(signalR.LogLevel.Warning).build();
    function estado() {
        const conectado = connection.state === signalR.HubConnectionState.Connected;
        $('conexion').textContent = conectado
            ? (actual && actual.fecha !== hoy() ? 'Consulta histórica · SignalR conectado' : 'SignalR conectado · en vivo')
            : 'SignalR desconectado · reconectando…';
        $('conexion').classList.toggle('offline', !conectado);
    }
    function error(mensaje) { $('error').textContent = mensaje || ''; $('error').hidden = !mensaje; }
    async function json(url, signal) {
        const response = await fetch(url, { signal });
        if (!response.ok) {
            let detail;
            try { detail = await response.json(); } catch { /* Respuesta no JSON. */ }
            throw new Error(detail?.mensaje || 'No fue posible consultar los datos. Intenta de nuevo.');
        }
        return response.json();
    }
    function observar() {
        suscripcion = suscripcion.catch(() => {}).then(async () => {
            if (connection.state !== signalR.HubConnectionState.Connected) return;
            if (actual?.fecha === hoy()) await connection.invoke('Observar', fuente, Number(actual.idParqueo), actual.fecha);
            else await connection.invoke('DejarDeObservar');
            estado();
        });
        return suscripcion;
    }
    function dibujar(respuesta, automatico) {
        const d = respuesta.datos;
        $('titulo-consulta').textContent = `${d.parqueo} · ${d.provincia}`;
        const fechaLegible = d.fecha.split('-').reverse().join('/');
        $('detalle-consulta').textContent = `${d.movimiento === 'entradas' ? 'Entradas' : 'Salidas'} del ${fechaLegible} · 00:00 a 23:59 · Costa Rica`;
        $('sin-datos').hidden = d.total !== 0;
        $('filas-horas').replaceChildren(...d.horas.map(h => {
            const tr = document.createElement('tr');
            [`${String(h.hora).padStart(2, '0')}:00`, h.total, h.sedan, h.cuatroPorCuatro, h.otros].forEach(v => {
                const td = document.createElement('td'); td.textContent = v; tr.append(td);
            });
            return tr;
        }));
        const colores = { total: '#166b58', sedan: '#4678aa', cuatroPorCuatro: '#af7b25', otros: '#8a659d' };
        for (const key of Object.keys(colores)) {
            const valores = d.horas.map(h => h[key]);
            $(key).textContent = valores.reduce((a, b) => a + b, 0);
            if (!graficas[key]) {
                graficas[key] = new Chart($(`grafica-${key}`), {
                    type: key === 'sedan' || key === 'otros' ? 'bar' : 'line',
                    data: { labels: d.horas.map(h => `${String(h.hora).padStart(2, '0')}:00`), datasets: [{
                        label: 'Vehículos', data: valores, borderColor: colores[key], backgroundColor: colores[key] + (key === 'cuatroPorCuatro' ? '35' : 'c0'),
                        fill: key === 'cuatroPorCuatro', tension: 0, borderWidth: 2, borderRadius: 3, pointRadius: 2
                    }] },
                    options: { responsive: true, maintainAspectRatio: false, animation: false,
                        plugins: { legend: { display: false } },
                        scales: { y: { beginAtZero: true, suggestedMax: 3, ticks: { precision: 0 }, grid: { color: '#edf1ee' } },
                            x: { grid: { display: false }, ticks: { maxTicksLimit: 8, maxRotation: 0, font: { size: 10 } } } }
                    }
                });
            } else { graficas[key].data.datasets[0].data = valores; graficas[key].update(); }
            $(`grafica-${key}`).setAttribute('aria-label', `${key}: ${valores.reduce((a, b) => a + b, 0)} vehículos; detalle disponible en la tabla`);
        }
        if (automatico) refrescos++;
        root.dataset.actualizaciones = String(refrescos);
        root.dataset.fecha = d.fecha;
        root.dataset.movimiento = d.movimiento;
        $('actualizacion').textContent = `${automatico ? 'Actualizado por SignalR' : 'Consulta completada'} · ${new Intl.DateTimeFormat('es-CR', { timeZone: 'America/Costa_Rica', timeStyle: 'medium' }).format(new Date())}`;
    }
    async function cargar(automatico = false) {
        if (!actual) return;
        const turno = ++revision;
        solicitud?.abort(); solicitud = new AbortController();
        const signal = solicitud.signal;
        try {
            error('');
            const respuesta = await json('/Graficas/Datos?' + new URLSearchParams(actual), signal);
            if (turno !== revision) return;
            dibujar(respuesta, automatico);
        } catch (e) { if (e.name !== 'AbortError' && turno === revision) error(e.message); }
    }
    async function consultar(e) {
        e?.preventDefault();
        if (!$('filtros').reportValidity()) return;
        actual = { idParqueo: $('parqueo').value, fecha: $('fecha').value, movimiento: new FormData($('filtros')).get('movimiento') };
        // Suscribirse antes del snapshot impide perder una escritura entre lectura y conexión.
        try { await observar(); } catch { estado(); }
        await cargar(); estado();
    }
    async function parqueos() {
        const turno = ++revisionParqueos;
        $('parqueo').disabled = true; $('consultar').disabled = true;
        $('parqueo').replaceChildren(new Option('Cargando…', ''));
        try {
            const lista = await json('/Graficas/Parqueos?' + new URLSearchParams({ provincia: $('provincia').value }));
            if (turno !== revisionParqueos) return;
            $('parqueo').replaceChildren(...lista.map(p => new Option(p.nombre, p.id)));
            if (!lista.length) $('parqueo').append(new Option('Sin parqueos', ''));
            $('parqueo').disabled = !lista.length; $('consultar').disabled = !lista.length;
        } catch (e) { if (turno === revisionParqueos) error(e.message); }
    }
    connection.on('EstadisticasActualizadas', async evento => {
        if (actual?.fecha === hoy() && evento.fuente === fuente && evento.idParqueo === Number(actual.idParqueo) && evento.fecha === actual.fecha)
            await cargar(true);
    });
    connection.onreconnecting(estado);
    connection.onreconnected(async () => { estado(); try { await observar(); if (actual?.fecha === hoy()) await cargar(true); } catch (e) { error(e.message); } });
    connection.onclose(() => { estado(); setTimeout(conectar, 3000); });
    async function conectar() {
        if (connection.state !== signalR.HubConnectionState.Disconnected) return;
        try { await connection.start(); estado(); await observar(); if (actual?.fecha === hoy()) await cargar(true); }
        catch { estado(); setTimeout(conectar, 3000); }
    }
    $('fecha').value = hoy();
    $('filtros').addEventListener('submit', consultar);
    $('provincia').addEventListener('change', parqueos);
    (async () => {
        try {
            const provincias = await json('/Graficas/Provincias');
            $('provincia').replaceChildren(...provincias.map(p => new Option(p, p)));
            $('provincia').disabled = !provincias.length;
            if (!provincias.length) { error('No hay provincias con parqueos registrados.'); return; }
            if (provincias.includes('San José')) $('provincia').value = 'San José';
            await parqueos();
            if (!$('consultar').disabled) await consultar();
        } catch (e) { error(e.message); }
    })();
    conectar();
})();
