using System.Diagnostics;
using System.Net;
using Lienzo.App;
using Lienzo.App.Componentes;
using Lienzo.App.Ia;
using Lienzo.Mcp;
using Lienzo.Nucleo;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.StaticFiles;
using Radzen;

// Instalado como herramienta, sus archivos están junto al programa. Al desarrollar, en la carpeta del proyecto.
var instalado = Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot"));
Opciones opciones;
try { opciones = instalado ? Opciones.Leer(args) : new(); }
catch (OperacionInvalida e) { Console.Error.WriteLine(e.Message); return 1; }
if (opciones.Ayuda) { Console.WriteLine(Opciones.Texto); return 0; }
if (opciones.Version) { Console.WriteLine(VersionLienzo.Actual); return 0; }

if (opciones.Generar || opciones.Paginas || opciones.Crear is not null)
{
    try
    {
        using var generador = new Almacen(opciones.Carpeta ?? Opciones.CarpetaPorDefecto, opciones.Web);
        if (opciones.Crear is { } encargo)
        {
            var hechas = generador.Encargar(PlanWeb.Leer(File.ReadAllBytes(encargo)));
            if (!opciones.Paginas) { Console.WriteLine(hechas == 1 ? "1 página nueva." : $"{hechas} páginas nuevas."); return 0; }
        }
        if (opciones.Paginas)
        {
            // Lo lee otro programa: siempre en UTF-8, también en Windows.
            using var salida = Console.OpenStandardOutput();
            salida.Write(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(generador.EstadoEnlazada(), Documento.Json));
            return 0;
        }
        var cambios = generador.Generar();
        foreach (var c in cambios) Console.WriteLine($"  {c}");
        Console.WriteLine(cambios.Count == 0 ? "La web ya estaba al día." : $"{cambios.Count} archivos al día en {opciones.Web}");
        if (ExportadorProyecto.Falta(opciones.Web!) is { } falta) Console.WriteLine(falta);
        return 0;
    }
    catch (Exception e) when (e is OperacionInvalida or IOException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); return 1; }
}

var builder = WebApplication.CreateBuilder(instalado ? new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory } : new WebApplicationOptions { Args = args });
if (instalado)
{
    builder.WebHost.UseUrls($"http://localhost:{opciones.Puerto}");
    // Si el puerto está ocupado, se dice con una frase, no con una traza.
    builder.Logging.AddFilter("Microsoft.Extensions.Hosting.Internal.Host", LogLevel.None);
}
// Las páginas abiertas mantienen una conexión: sin esto, cerrar con Ctrl+C tardaría medio minuto.
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(2));
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddRadzenComponents();
builder.Services.AddSingleton(_ => new Almacen(
    opciones.Carpeta ?? Path.GetFullPath(builder.Configuration["Lienzo:Carpeta"] ?? Opciones.CarpetaPorDefecto, builder.Environment.ContentRootPath), opciones.Web ?? builder.Configuration["Lienzo:Web"]));

// IA: preferencias, proveedores del panel y servidor MCP para Claude y otros programas.
var carpetaAjustes = Path.GetFullPath(builder.Configuration["Lienzo:CarpetaAjustes"] ?? AjustesIa.CarpetaPorDefecto);
var proteccion = builder.Services.AddDataProtection().SetApplicationName("Lienzo").PersistKeysToFileSystem(Directory.CreateDirectory(Path.Combine(carpetaAjustes, "llaves")));
if (OperatingSystem.IsWindows()) proteccion.ProtectKeysWithDpapi();
builder.Services.AddSingleton(s => new AjustesIa(carpetaAjustes, s.GetRequiredService<IDataProtectionProvider>()));
builder.Services.AddSingleton<ProveedorCopilot>().AddSingleton<ProveedorClaude>();
builder.Services.AddSingleton<IProveedorIa>(s => s.GetRequiredService<ProveedorCopilot>()).AddSingleton<IProveedorIa>(s => s.GetRequiredService<ProveedorClaude>());
builder.Services.AddSingleton<ConexionClaudeEscritorio>().AddSingleton<MonitorMcp>();
builder.Services.AddMcpServer(o =>
{
    o.ServerInfo = new() { Name = "lienzo", Title = "Lienzo", Version = VersionLienzo.Actual };
    o.ServerInstructions = HerramientasLienzo.Instrucciones;
}).WithHttpTransport().WithTools<HerramientasLienzo>();

var app = builder.Build();

// Al servidor MCP solo se llega desde este equipo, y nunca desde una página web abierta en el navegador.
app.UseWhen(http => http.Request.Path.StartsWithSegments("/mcp"), rama => rama.Use(async (http, siguiente) =>
{
    var local = http.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip);
    if (!local || http.Request.Headers.Origin.Count > 0)
    {
        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    http.RequestServices.GetRequiredService<MonitorMcp>().Anotar(http.Request.Headers["X-Lienzo-Cliente"] == "escritorio");
    await siguiente(http);
}));
app.UseAntiforgery();
app.MapStaticAssets();

// Para reconocer a otro Lienzo abierto en el mismo puerto.
app.MapGet("/_lienzo", () => Results.Text($"lienzo {VersionLienzo.Actual}"));

app.MapGet("/archivos/{id}/imagenes/{fichero}", (string id, string fichero, Almacen almacen, HttpContext http) =>
{
    if (almacen.RutaImagen(id, $"imagenes/{fichero}") is not { } ruta) return Results.NotFound();
    http.Response.Headers.XContentTypeOptions = "nosniff";
    new FileExtensionContentTypeProvider().TryGetContentType(ruta, out var tipo);
    return Results.File(ruta, tipo ?? "application/octet-stream");
});

app.MapGet("/descargar/{id}/proyecto", (string id, Almacen almacen) => almacen.Abrir(id) is { } s
    ? Results.File(ExportadorProyecto.Zip(s.Documento, s.Datos, ruta => almacen.AbrirImagen(id, ruta)), "application/zip", $"{ExportadorProyecto.NombreProyecto(s.Documento)}.zip")
    : Results.NotFound());

app.MapMcp("/mcp").DisableAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
if (!instalado) { app.Run(); return 0; }

var direccion = $"http://localhost:{opciones.Puerto}";
try { await app.StartAsync(); }
catch (IOException)
{
    if (!await EsLienzo(direccion))
    {
        Console.Error.WriteLine($"El puerto {opciones.Puerto} está ocupado por otro programa. Prueba con: lienzo --puerto {opciones.Puerto + 1}");
        return 1;
    }
    if (opciones.Web is not null)
    {
        // El que está abierto no conoce esa carpeta.
        Console.Error.WriteLine($"Lienzo ya está abierto en {direccion}. Ciérralo, o abre esta web en otro puerto: lienzo --web \"{opciones.Web}\" --puerto {opciones.Puerto + 1}");
        return 1;
    }
    Console.WriteLine($"Lienzo ya está abierto en {direccion}");
    if (opciones.Navegador) Abrir(direccion);
    return 0;
}
Console.WriteLine($"Lienzo {VersionLienzo.Actual} en {direccion}  (Ctrl+C para cerrar)");
var almacenWebs = app.Services.GetRequiredService<Almacen>();
var inicio = direccion;
if (almacenWebs.CarpetaWeb is { } carpetaWeb)
{
    Console.WriteLine($"  La web de {carpetaWeb}");
    inicio = $"{direccion}/editar/{almacenWebs.IdEnlazado}{(opciones.Pagina is { } cual ? "?pagina=" + Uri.EscapeDataString(cual) : "")}";
    try
    {
        almacenWebs.Generar();
        if (ExportadorProyecto.Falta(carpetaWeb) is { } falta) Console.WriteLine($"  {falta}");
    }
    catch (Exception e) when (e is OperacionInvalida or IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"El código de la web no se ha puesto al día: {e.Message}"); }
}
else Console.WriteLine($"  Tus webs: {almacenWebs.Ubicacion}");
if (opciones.Navegador) Abrir(inicio);
await app.WaitForShutdownAsync();
return 0;

static async Task<bool> EsLienzo(string direccion)
{
    using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await http.GetStringAsync(direccion + "/_lienzo")).StartsWith("lienzo "); }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return false; }
}

static void Abrir(string direccion)
{
    try { using var _ = Process.Start(new ProcessStartInfo(direccion) { UseShellExecute = true }); }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { /* Sin navegador: la dirección ya se ha escrito. */ }
}
