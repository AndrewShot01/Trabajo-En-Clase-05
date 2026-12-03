using Microsoft.AspNetCore.Mvc;
using Parqueo.Repositorios;

namespace Parqueo.Api.Controllers;

[ApiController, Route("api/estadisticas")]
public sealed class EstadisticasController(IEstadisticas repo) : ControllerBase
{
    [HttpGet("provincias")]
    public IActionResult Provincias() => Ok(repo.Provincias());

    [HttpGet("parqueos")]
    public IActionResult Parqueos([FromQuery] string provincia) => Ok(repo.ParqueosPorProvincia(provincia));

    [HttpGet]
    public IActionResult Consultar([FromQuery] int idParqueo, [FromQuery] DateOnly fecha,
        [FromQuery] string movimiento = "entradas")
    {
        var datos = movimiento switch
        {
            "entradas" => repo.EntradasPorHora(idParqueo, fecha),
            "salidas" => repo.SalidasPorHora(idParqueo, fecha),
            _ => throw new ArgumentException("Movimiento debe ser entradas o salidas.")
        };
        return Ok(new { fuente = Response.Headers["X-Fuente-Datos"].ToString(),
            hoy = RelojParqueo.Hoy, zonaHoraria = RelojParqueo.ZonaHoraria, datos });
    }
}
