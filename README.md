# Trabajo en Clase 05

BSI-19 Programación Avanzada. Estadísticas de entradas y salidas de parqueos por hora, con cuatro gráficas y actualización mediante SignalR.

## Ejecutar

Requisitos: .NET SDK 10; PostgreSQL para la fuente `postgres`. Las pruebas adicionales usan Python 3 y Node.js 22 o posterior, sin paquetes externos.

Desde la raíz del repositorio:

```powershell
dotnet restore TrabajoEnClase05.slnx
dotnet build TrabajoEnClase05.slnx
```

En dos terminales:

```powershell
dotnet run --project Parqueo.Api --no-launch-profile -- --urls http://localhost:5080
dotnet run --project Parqueo.Mvc --no-launch-profile -- --urls http://localhost:5090
```

Abrir <http://localhost:5090>. La API se ejecuta en 5080 y el hub en `/hubs/estadisticas`.

### PostgreSQL

Se conserva el modelo de la clase anterior: `PRQAutomoviles`, `PRQParqueos` y `PRQIngresosAutomoviles`, esquema `user_07`. Para una base nueva revisar `diseño-bd.sql` e `insertar-registros.sql`. No ejecutar esos scripts sobre una base que ya tenga las tablas y los datos del curso.

La conexión se lee de User Secrets del proyecto `Parqueo`, con el identificador de la clase anterior. Configurar una conexión propia en `ConnectionStrings:Parqueo` mediante `dotnet user-secrets --project Parqueo set`; no guardar credenciales en el repositorio. En el equipo de desarrollo se verificó la conexión existente a PostgreSQL de Azure.

### JSON y configuración mixta

`Parqueo.Mvc/appsettings.json` define:

```json
"ParqueoApi": {
  "BaseUrl": "http://localhost:5080/",
  "FuenteMantenimiento": "json",
  "FuenteConsultas": "postgres",
  "FuenteGraficas": "postgres"
}
```

Los mantenimientos usan JSON y las consultas/gráficas PostgreSQL. Para ejecutar solo con archivos, cambiar las tres fuentes a `json` o pasar los valores por línea de comandos. La API inicializa `.datos-api` con copias de los archivos de `Parqueo/Datos`; los cambios locales están excluidos de Git.

Una segunda instancia MVC permite comparar las gráficas JSON con PostgreSQL:

```powershell
dotnet run --project Parqueo.Mvc --no-launch-profile -- --urls http://localhost:5091 --ParqueoApi:FuenteGraficas=json
```

## Diseño y comportamiento

Flujo: navegador → MVC → API → `IEstadisticas` → almacén EF/PostgreSQL o JSON. MVC obtiene los datos mediante la API, que delega en los repositorios; las vistas no acceden directamente a los archivos ni a la base.

- `Parqueo/Repositorios/Estadisticas.cs`: entradas y salidas agrupadas por hora y tipo; filtro de provincia y parqueo.
- `Parqueo.Api/Controllers/EstadisticasController.cs`: consultas HTTP y validaciones.
- `Parqueo.Api/EstadisticasHub.cs`: suscripciones al día actual por fuente, parqueo y fecha.
- `Parqueo.Api/NotificadorEstadisticas.cs`: notificaciones después de guardar altas, cambios o eliminaciones de ingresos.
- `Parqueo.Mvc/Controllers/GraficasController.cs` y `Views/Graficas/Index.cshtml`: filtros y cuatro gráficas.
- `Parqueo.Mvc/wwwroot/js/graficas.js`: Chart.js, conexión SignalR, reconexión y consulta de la nueva instantánea.

Cada consulta devuelve 24 horas, incluso sin movimientos. El total equivale a sedán + 4x4 + otros. Las salidas se agrupan por su propia fecha, aunque el vehículo haya ingresado el día anterior. Se usa el intervalo desde las 00:00 inclusive hasta las 00:00 del día siguiente exclusive. El día actual se calcula en `America/Costa_Rica`.

Las fechas históricas muestran datos sin suscripción en vivo. En el día actual, un cambio realizado por la API dispara `EstadisticasActualizadas`; el cliente vuelve a consultar los repositorios y actualiza las cuatro gráficas sin recargar la página. Una edición directa en SQL o en un archivo JSON no emite eventos. Las fuentes se mantienen independientes: no hay sincronización automática entre JSON y PostgreSQL.

Chart.js 4.5.1 y SignalR JS 10.0.0 están incluidos localmente con sus licencias. Este proyecto académico se ejecuta localmente y no incluye autenticación ni despliegue de la aplicación web en Azure.

## API

Enviar `X-Fuente-Datos: postgres` o `json` (JSON es el valor predeterminado).

```http
GET /api/estadisticas/provincias
GET /api/estadisticas/parqueos?provincia=San%20Jos%C3%A9
GET /api/estadisticas?idParqueo=1&fecha=2026-12-03&movimiento=entradas
GET /api/estadisticas?idParqueo=1&fecha=2026-12-03&movimiento=salidas
```

Ejemplos ejecutables: `Parqueo.Api/Parqueo.Api.http`. Respuestas reales de la demostración: `docs/api-postgres-ejemplo.json` y `docs/api-json-ejemplo.json`.

## Verificación

Con API en 5080, MVC PostgreSQL en 5090 y MVC JSON en 5091:

```powershell
python scripts/probar-estadisticas.py
node scripts/probar-signalr.mjs
```

La ejecución documentada pasó **280 comprobaciones de consultas y validaciones** y **24 de SignalR**. Los resultados están en `docs/resultados-estadisticas.json` y `docs/resultados-signalr.json`.

Se contrastaron los conteos horarios con los registros originales, ambas fuentes, filtros, límites de medianoche, salidas del día siguiente, fechas vacías, errores de validación y recursos estáticos. Tres clientes WebSocket verificaron altas, modificaciones, eliminaciones, aislamiento por fuente/parqueo y rechazo de suscripciones históricas. Los scripts crean registros temporales con claves comprobadas y retiran solo los creados por la ejecución.

## Repetir la demostración

Los datos iniciales pertenecen a octubre de 2026; para mostrar movimientos en el día actual:

```powershell
python scripts/demostracion.py preparar
# Abrir el panel: San José, Central, hoy, Entradas. Total inicial: 20.
python scripts/demostracion.py incrementar
# SignalR actualiza total a 21 y sedán a 10 sin recargar.
python scripts/demostracion.py limpiar
```

El manifiesto local `.artifacts/demo.json` identifica los registros de demostración. La limpieza comprueba que no hayan sido modificados antes de eliminarlos. Las capturas de `docs/capturas` corresponden al 3 de diciembre de 2026 y usan datos sintéticos guardados mediante la API en las dos fuentes. Los datos previos del curso se conservan.

## Commits por etapa

1. `d9e9ada`: repositorio y consultas por hora para EF y JSON.
2. `d9d03f4`: API, validaciones y notificaciones SignalR.
3. `13c1694`: MVC, filtros, cuatro gráficas y actualización en vivo.

El historial incluye además las pruebas, evidencias e instrucciones de entrega.
