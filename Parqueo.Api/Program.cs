using Parqueo.Api;
using Parqueo.Repositorios;
using System.Text.Encodings.Web;
using System.Text.Unicode;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR();
builder.Services.AddCors(o => o.AddPolicy("Mvc", p => p
    .WithOrigins(builder.Configuration.GetSection("SignalR:OrigenesPermitidos").Get<string[]>()
        ?? ["http://localhost:5090", "http://localhost:5091"])
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
var ruta = builder.Configuration["Parqueo:RutaJson"] ?? Path.Combine(builder.Environment.ContentRootPath, ".datos-api");
ruta = Path.GetFullPath(ruta, builder.Environment.ContentRootPath);
builder.Configuration["Parqueo:RutaJson"] = ruta;
Directory.CreateDirectory(ruta);
foreach (var archivo in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "DatosIniciales"), "*.json"))
{
    var destino = Path.Combine(ruta, Path.GetFileName(archivo)); if (!File.Exists(destino)) File.Copy(archivo, destino);
}
builder.Services.AddSingleton<AccesoDatos>();
builder.Services.AddScoped<IAlmacen>(sp => sp.GetRequiredService<AccesoDatos>().Crear());
builder.Services.AddScoped<IAutomoviles, Automoviles>();
builder.Services.AddScoped<IParqueos, Parqueos>();
builder.Services.AddScoped<IIngresos, Ingresos>();
builder.Services.AddScoped<IEstadisticas, Estadisticas>();
builder.Services.AddScoped<NotificadorEstadisticas>();
builder.Services.AddScoped<Navegaciones>();
var app = builder.Build();
app.UseCors("Mvc");
app.Use(async (ctx, next) => { try { await next(); } catch (Exception e) when (!ctx.Response.HasStarted) { await Errores.Responder(ctx, e); } });
app.MapGet("/", () => Results.Ok(new { trabajo = "Trabajo en clase 05 — API y SignalR", ayuda = "GET /api/estadisticas?idParqueo=1&fecha=2026-10-02&movimiento=entradas. Cabecera X-Fuente-Datos: json o postgres.", hub = "/hubs/estadisticas" }));
app.MapControllers();
app.MapHub<EstadisticasHub>("/hubs/estadisticas");
app.Run();
