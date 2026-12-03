using Microsoft.AspNetCore.SignalR;
using Parqueo.Modelos;

namespace Parqueo.Api;

// Los grupos aíslan fuente, parqueo y día; una consulta histórica nunca se suscribe.
public sealed class EstadisticasHub : Hub
{
    public static string Grupo(string fuente, int id, DateOnly fecha) => $"{fuente}:{id}:{fecha:yyyy-MM-dd}";

    public async Task Observar(string fuente, int idParqueo, string fecha)
    {
        if (fuente is not ("json" or "postgres") || idParqueo <= 0 ||
            !DateOnly.TryParseExact(fecha, "yyyy-MM-dd", out var dia) || dia != RelojParqueo.Hoy)
            throw new HubException("Solo se permite observar hoy, un parqueo válido y una fuente válida.");
        await DejarDeObservar();
        var grupo = Grupo(fuente, idParqueo, dia);
        await Groups.AddToGroupAsync(Context.ConnectionId, grupo);
        Context.Items["grupo"] = grupo;
    }

    public async Task DejarDeObservar()
    {
        if (Context.Items.Remove("grupo", out var previo) && previo is string grupo)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, grupo);
    }
}

public sealed class NotificadorEstadisticas(IHubContext<EstadisticasHub> hub,
    IHttpContextAccessor http, ILogger<NotificadorEstadisticas> logger)
{
    public async Task Publicar(params Ingreso?[] registros)
    {
        var fuente = http.HttpContext!.Response.Headers["X-Fuente-Datos"].ToString();
        var hoy = RelojParqueo.Hoy;
        var parqueos = registros.Where(i => i != null &&
            (DateOnly.FromDateTime(i.Entrada) == hoy ||
             (i.Salida.HasValue && DateOnly.FromDateTime(i.Salida.Value) == hoy)))
            .Select(i => i!.IdParqueo).Distinct();
        foreach (var id in parqueos)
        {
            try
            {
                await hub.Clients.Group(EstadisticasHub.Grupo(fuente, id, hoy))
                    .SendAsync("EstadisticasActualizadas", new { fuente, idParqueo = id, fecha = hoy });
            }
            catch (Exception e)
            {
                // La escritura ya fue confirmada: no responder un fallo que induzca a repetirla.
                logger.LogWarning(e, "El registro se guardó, pero falló la notificación de estadísticas.");
            }
        }
    }
}
