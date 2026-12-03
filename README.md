# Trabajo en Clase 05 — Gráficas en tiempo real con SignalR

Programación Avanzada, Andrey Matarrita Vásquez. Se continúa el modelo PRQ de los trabajos 02–04 (base: commit `5e22125` de `AndrewShot01/Trabajo-En-Clase-02`) en un repositorio independiente.

La solución contiene el repositorio de datos, API ASP.NET Core y web MVC. Consulta entradas o salidas por parqueo, fecha y hora, con desglose sedán, 4x4 y otros. Usa PostgreSQL mediante EF Core y archivos JSON mediante el mismo contrato de repositorios.

## Base existente

Se conservan las tablas `user_07."PRQAutomoviles"`, `user_07."PRQParqueos"` y `user_07."PRQIngresosAutomoviles"`, las relaciones y el CRUD anterior. No ejecute los scripts históricos de creación sobre la base existente.

La conexión local de desarrollo permanece en Secret Manager, identificador `trabajo-en-clase-02-parqueo`, clave `ConnectionStrings:Parqueo`. No se incluyen credenciales en Git.

## Consultas

`IEstadisticas` ofrece `Provincias`, `ParqueosPorProvincia`, `EntradasPorHora` y `SalidasPorHora`. El intervalo diario es `[00:00, 00:00 del día siguiente)`. Las salidas se agrupan por la fecha y hora de salida, incluso si la entrada ocurrió otro día. Las salidas nulas se excluyen. Cada consulta devuelve 24 horas y en cada hora se cumple `total = sedan + cuatroPorCuatro + otros`.

Las fechas corresponden a la hora local de Costa Rica, como el modelo PostgreSQL `timestamp without time zone` del curso.
