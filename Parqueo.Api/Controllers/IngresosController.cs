using Microsoft.AspNetCore.Mvc;
using Parqueo.Repositorios;
namespace Parqueo.Api.Controllers;

[ApiController, Route("api/ingresos")]
public sealed class IngresosController(IIngresos repo, Navegaciones nav, NotificadorEstadisticas eventos) : ControllerBase
{
    [HttpGet] public IActionResult Todos() => Ok(nav.Ingresos(repo.Todos()));
    [HttpGet("{id:int}")] public IActionResult PorId(int id) => repo.PorId(id) is { } i ? Ok(nav.Ingresos([i]).Single()) : NotFound();
    [HttpGet("por-automovil/{id:int}")] public IActionResult PorAutomovil(int id) => Ok(nav.Ingresos(repo.PorAutomovil(id)));
    [HttpGet("por-tipo")] public IActionResult Tipo([FromQuery] string texto, [FromQuery] DateTime desde, [FromQuery] DateTime hasta) => Ok(nav.Ingresos(repo.PorTipo(texto, desde, hasta).Select(x => x.Ingreso)));
    [HttpGet("por-provincia")] public IActionResult Provincia([FromQuery] string texto, [FromQuery] DateTime desde, [FromQuery] DateTime hasta) => Ok(nav.Ingresos(repo.PorProvincia(texto, desde, hasta).Select(x => x.Ingreso)));
    [HttpGet("precio-por-hora/{idParqueo:int}")] public IActionResult Precio(int idParqueo) => Ok(new { idParqueo, precioPorHora = repo.ObtenerPrecioPorHoraPorParqueo(idParqueo) });
    [HttpPost] public async Task<IActionResult> Insertar(IngresoSolicitud solicitud)
    {
        var ingreso = solicitud.Entidad();
        repo.Insertar(ingreso);
        await eventos.Publicar(ingreso);
        return CreatedAtAction(nameof(PorId), new { id = solicitud.Consecutivo }, nav.Ingresos([repo.PorId(solicitud.Consecutivo)!]).Single());
    }
    [HttpPut("{id:int}")] public async Task<IActionResult> Actualizar(int id, IngresoSolicitud solicitud)
    {
        if (id != solicitud.Consecutivo) return BadRequest("La clave de la URL debe coincidir con el cuerpo.");
        var previo = repo.PorId(id) ?? throw new KeyNotFoundException("Ingreso inexistente.");
        var nuevo = solicitud.Entidad();
        repo.Actualizar(nuevo);
        await eventos.Publicar(previo, nuevo);
        return NoContent();
    }
    [HttpDelete("{id:int}")] public async Task<IActionResult> Borrar(int id)
    {
        var previo = repo.PorId(id) ?? throw new KeyNotFoundException("Ingreso inexistente.");
        repo.Borrar(id);
        await eventos.Publicar(previo);
        return NoContent();
    }
}
