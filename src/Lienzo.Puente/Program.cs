// Puente para programas que solo hablan MCP por entrada y salida estándar, como Claude de escritorio.
// Recibe las peticiones y las pasa a Lienzo, que está abierto en este mismo equipo. No guarda ni decide nada.
using Lienzo.Mcp;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

var direccion = new Uri(args is ["--url", var u, ..] ? u : "http://localhost:5080/mcp");
if (!direccion.IsLoopback)
{
    Console.Error.WriteLine("El puente solo se conecta a Lienzo en este mismo equipo.");
    return 1;
}

McpClient? lienzo = null;
var turno = new SemaphoreSlim(1, 1);

async Task<McpClient> Conectar(CancellationToken c)
{
    await turno.WaitAsync(c);
    try
    {
        return lienzo ??= await McpClient.CreateAsync(new HttpClientTransport(new()
        {
            Endpoint = direccion,
            TransportMode = HttpTransportMode.StreamableHttp,
            ConnectionTimeout = TimeSpan.FromSeconds(5),
            AdditionalHeaders = new Dictionary<string, string> { ["X-Lienzo-Cliente"] = "escritorio" },
        }), new McpClientOptions { ClientInfo = new() { Name = "claude-escritorio", Title = "Claude", Version = Lienzo.Nucleo.VersionLienzo.Actual } }, cancellationToken: c);
    }
    finally { turno.Release(); }
}

async Task Olvidar()
{
    if (Interlocked.Exchange(ref lienzo, null) is not { } viejo) return;
    try { await viejo.DisposeAsync(); } catch { /* Ya estaba cortado. */ }
}

// Avisa a Lienzo de que Claude ha arrancado el puente, para que su asistente lo confirme. Si Lienzo está cerrado, no pasa nada.
_ = Task.Run(async () => { try { await (await Conectar(default)).ListToolsAsync(); } catch { await Olvidar(); } });

await using var servidor = McpServer.Create(new StdioServerTransport("lienzo"), new McpServerOptions
{
    ServerInfo = new() { Name = "lienzo", Title = "Lienzo", Version = Lienzo.Nucleo.VersionLienzo.Actual },
    ServerInstructions = HerramientasLienzo.Instrucciones,
    Capabilities = new() { Tools = new() },
    Handlers = new()
    {
        ListToolsHandler = (_, _) => ValueTask.FromResult(new ListToolsResult { Tools = HerramientasLienzo.Descripciones() }),
        CallToolHandler = async (peticion, c) =>
        {
            // Lienzo pudo cerrarse y volver a abrirse: si la conexión guardada falla, se intenta una vez más con otra nueva.
            for (var intento = 1; ; intento++)
            {
                try { return await (await Conectar(c)).CallToolAsync(peticion.Params!, c); }
                catch (Exception e) when (e is HttpRequestException or IOException or TimeoutException or OperationCanceledException && !c.IsCancellationRequested)
                {
                    await Olvidar();
                    if (intento == 1 && peticion.Params!.Name != "proponer_cambios") continue;
                    return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = "Lienzo no responde. Pide a la persona que lo abra en este equipo y vuelve a intentarlo." }] };
                }
                catch (McpException e) { return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = e.Message }] }; }
            }
        },
    },
});
await servidor.RunAsync();
await Olvidar();
return 0;
