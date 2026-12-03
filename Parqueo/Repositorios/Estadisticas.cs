using Parqueo.Modelos;

namespace Parqueo.Repositorios;

public record HoraEstadistica(int Hora, int Total, int Sedan, int CuatroPorCuatro, int Otros);
public record EstadisticaDiaria(int IdParqueo, string Parqueo, string Provincia, DateOnly Fecha,
    string Movimiento, IReadOnlyList<HoraEstadistica> Horas)
{
    public int Total => Horas.Sum(x => x.Total);
}

public interface IEstadisticas
{
    IReadOnlyList<string> Provincias();
    IReadOnlyList<Estacionamiento> ParqueosPorProvincia(string provincia);
    EstadisticaDiaria EntradasPorHora(int idParqueo, DateOnly fecha);
    EstadisticaDiaria SalidasPorHora(int idParqueo, DateOnly fecha);
}

// EF ejecuta WHERE, JOIN, GROUP BY y COUNT en PostgreSQL; JSON evalúa la misma consulta.
public sealed class Estadisticas(IAlmacen datos) : IEstadisticas
{
    public IReadOnlyList<string> Provincias() => datos.Consultar<Estacionamiento>()
        .Select(p => p.Provincia).Distinct().OrderBy(p => p).ToList();

    public IReadOnlyList<Estacionamiento> ParqueosPorProvincia(string provincia)
    {
        var nombre = Validacion.Texto(provincia).ToUpperInvariant();
        return datos.Consultar<Estacionamiento>().Where(p => p.Provincia.ToUpper() == nombre)
            .OrderBy(p => p.Nombre).ToList();
    }

    public EstadisticaDiaria EntradasPorHora(int idParqueo, DateOnly fecha) => Consultar(idParqueo, fecha, false);
    public EstadisticaDiaria SalidasPorHora(int idParqueo, DateOnly fecha) => Consultar(idParqueo, fecha, true);

    private EstadisticaDiaria Consultar(int idParqueo, DateOnly fecha, bool salidas)
    {
        if (idParqueo <= 0) throw new ArgumentException("Seleccione un parqueo válido.");
        if (fecha == DateOnly.MinValue || fecha == DateOnly.MaxValue)
            throw new ArgumentException("Seleccione una fecha válida.");
        var parqueo = datos.Consultar<Estacionamiento>().SingleOrDefault(p => p.Id == idParqueo)
            ?? throw new KeyNotFoundException("Parqueo inexistente.");
        // Las tablas PRQ guardan hora civil local (timestamp without time zone).
        var desde = fecha.ToDateTime(TimeOnly.MinValue);
        var hasta = desde.AddDays(1);
        var ingresos = datos.Consultar<Ingreso>().Where(i => i.IdParqueo == idParqueo);
        var eventos = salidas
            ? ingresos.Where(i => i.Salida.HasValue && i.Salida >= desde && i.Salida < hasta)
                .Select(i => new { i.IdAutomovil, Hora = i.Salida!.Value.Hour })
            : ingresos.Where(i => i.Entrada >= desde && i.Entrada < hasta)
                .Select(i => new { i.IdAutomovil, Hora = i.Entrada.Hour });
        var agrupados = (from e in eventos
                        join a in datos.Consultar<Automovil>() on e.IdAutomovil equals a.Id
                        group e by new { e.Hora, a.Tipo } into g
                        select new { g.Key.Hora, g.Key.Tipo, Cantidad = g.Count() }).ToList();
        var horas = Enumerable.Range(0, 24).Select(h =>
        {
            var filas = agrupados.Where(x => x.Hora == h).ToArray();
            var total = filas.Sum(x => x.Cantidad);
            var sedan = filas.Where(x => x.Tipo == "sedán").Sum(x => x.Cantidad);
            var cuatro = filas.Where(x => x.Tipo == "4x4").Sum(x => x.Cantidad);
            return new HoraEstadistica(h, total, sedan, cuatro, total - sedan - cuatro);
        }).ToArray();
        return new(parqueo.Id, parqueo.Nombre, parqueo.Provincia, fecha, salidas ? "salidas" : "entradas", horas);
    }
}
