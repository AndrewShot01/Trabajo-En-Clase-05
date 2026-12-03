using Microsoft.AspNetCore.Mvc;
using Parqueo.Mvc.Services;

namespace Parqueo.Mvc.Controllers;

public sealed class GraficasController(ParqueoApi api) : Controller
{
    public IActionResult Index()
    {
        ViewData["Fuente"] = api.FuenteGraficas;
        ViewData["HubUrl"] = api.HubUrl;
        return View();
    }

    [HttpGet] public Task<IActionResult> Provincias() => ConsultarApi("/provincias");
    [HttpGet] public Task<IActionResult> Parqueos(string provincia) =>
        ConsultarApi("/parqueos?provincia=" + Uri.EscapeDataString(provincia ?? ""));
    [HttpGet] public Task<IActionResult> Datos(int idParqueo, DateOnly fecha, string movimiento = "entradas")
    {
        if (!ModelState.IsValid) return Task.FromResult<IActionResult>(BadRequest(new { mensaje = "Revise la fecha y el parqueo." }));
        return ConsultarApi($"?idParqueo={idParqueo}&fecha={fecha:yyyy-MM-dd}&movimiento={Uri.EscapeDataString(movimiento)}");
    }
    private async Task<IActionResult> ConsultarApi(string ruta)
    {
        try { return Json(await api.Graficas(ruta)); }
        catch (ApiException e) { return StatusCode(e.Estado, new { mensaje = e.Message }); }
    }
}
