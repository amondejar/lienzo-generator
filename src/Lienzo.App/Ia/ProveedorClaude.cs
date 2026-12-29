using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Microsoft.Extensions.AI;

namespace Lienzo.App.Ia;

/// <summary>Claude por su API, con la clave de la persona. Se paga por uso, aparte de la suscripción.</summary>
public sealed class ProveedorClaude(AjustesIa ajustes, IConfiguration configuracion) : IProveedorIa
{
    public string Clave => "claude";
    public string Nombre => "Claude";

    AnthropicClient Cliente(string? clave = null) => new()
    {
        ApiKey = clave ?? ajustes.LeerClaveClaude() ?? throw new ErrorIa("Falta la clave de Claude. Ponla en Ajustes de IA."),
        // Dirección fija: si el equipo tiene otra en una variable de entorno, la clave de la persona no se envía allí.
        BaseUrl = configuracion["Lienzo:ApiClaude"] ?? "https://api.anthropic.com",
        Timeout = TimeSpan.FromMinutes(5),
    };

    public Task<EstadoIa> ComprobarAsync(CancellationToken c = default) => ComprobarAsync(null, c);

    /// <summary>Con una clave aún sin guardar, para no guardar una que no funciona.</summary>
    public async Task<EstadoIa> ComprobarAsync(string? clave, CancellationToken c = default)
    {
        if (clave is null && !ajustes.HayClaveClaude) return new(null, null, FaltaEntrar: true);
        if (clave is null && ajustes.LeerClaveClaude() is null) return new(null, "La clave guardada no se puede leer en este equipo. Ponla de nuevo.", FaltaEntrar: true);
        try { await Listar(clave, c); return new(null, null); }
        catch (ErrorIa e) { return new(null, e.Message); }
    }

    public Task<IReadOnlyList<ModeloIa>> ModelosAsync(CancellationToken c = default) => Listar(null, c);

    async Task<IReadOnlyList<ModeloIa>> Listar(string? clave, CancellationToken c)
    {
        try
        {
            using var cliente = Cliente(clave);
            var pagina = await cliente.Models.List(new() { Limit = 100 }, c);
            return [.. pagina.Items.Select(m => new ModeloIa(m.ID, m.DisplayName))];
        }
        catch (Exception e) when (Explicar(e) is { } motivo) { throw new ErrorIa(motivo, e); }
    }

    /// <summary>El modelo elegido o, si no hay, uno equilibrado de los que ofrece la cuenta.</summary>
    async Task<string> ModeloAsync(CancellationToken c)
    {
        if (ajustes.Modelo(Clave) is { } elegido) return elegido;
        var modelos = await Listar(null, c);
        var modelo = PorDefecto(modelos) ?? throw new ErrorIa("Tu cuenta de Claude no ofrece ningún modelo.");
        ajustes.PonerModelo(Clave, modelo);
        return modelo;
    }

    public static string? PorDefecto(IReadOnlyList<ModeloIa> modelos) => (modelos.FirstOrDefault(m => m.Id.Contains("sonnet")) ?? modelos.FirstOrDefault())?.Id;

    public IConversacionIa Conversar() => new Conversacion(this);

    sealed class Conversacion(ProveedorClaude p) : IConversacionIa
    {
        const int TurnosRecordados = 12;
        readonly List<(string Persona, string Ia)> antes = [];

        public async Task<string> EnviarAsync(string mensaje, string corto, RecibirPropuesta proponer, CancellationToken c)
        {
            try
            {
                using var anthropic = p.Cliente();
                using var chat = anthropic.AsIChatClient(await p.ModeloAsync(c), 16000).AsBuilder()
                    .UseFunctionInvocation(configure: f => { f.MaximumIterationsPerRequest = 6; f.AllowConcurrentInvocation = false; }).Build();
                var mensajes = new List<ChatMessage>
                {
                    // La guía es larga y siempre igual: guardada en caché, los siguientes mensajes salen más baratos.
                    new(ChatRole.System, [new TextContent(Instrucciones.Sistema).WithCacheControl(Ttl.Ttl5m)]),
                };
                foreach (var (persona, ia) in antes) { mensajes.Add(new(ChatRole.User, persona)); mensajes.Add(new(ChatRole.Assistant, ia)); }
                mensajes.Add(new(ChatRole.User, mensaje));

                var propuesto = "";
                var herramienta = AIFunctionFactory.Create((string resumen, JsonObject[] operaciones) =>
                {
                    propuesto = $" [Propuse: {resumen}]";
                    return proponer(resumen, operaciones);
                }, Instrucciones.NombreHerramienta, Instrucciones.DescripcionHerramienta);
                var respuesta = await chat.GetResponseAsync(mensajes, new ChatOptions { Tools = [herramienta] }, c);

                if (respuesta.FinishReason == ChatFinishReason.Length) throw new ErrorIa("La respuesta era demasiado larga y se cortó. Pide el cambio por partes.");
                var texto = respuesta.Messages.LastOrDefault(m => m.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(m.Text))?.Text.Trim();
                if (string.IsNullOrEmpty(texto)) texto = propuesto.Length > 0 ? "Aquí tienes la propuesta." : "Claude no ha dado ninguna respuesta. Prueba a pedirlo de otra manera.";
                antes.Add((corto, texto + propuesto));
                if (antes.Count > TurnosRecordados) antes.RemoveAt(0);
                return texto;
            }
            catch (Exception e) when (e is not OperationCanceledException || !c.IsCancellationRequested)
            {
                if (e is ErrorIa) throw;
                throw new ErrorIa(Explicar(e) ?? $"Claude ha devuelto un error: {e.Message}", e);
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    static string? Explicar(Exception e) => e switch
    {
        AnthropicUnauthorizedException => "La clave de Claude no es válida o se ha retirado.",
        AnthropicForbiddenException => "Esta clave no tiene permiso para usar la API de Claude.",
        AnthropicPaymentRequiredException => "La cuenta de la API de Claude no tiene saldo. Añádelo en platform.claude.com.",
        AnthropicBadRequestException b when b.Message.Contains("credit", StringComparison.OrdinalIgnoreCase) => "La cuenta de la API de Claude no tiene saldo. Añádelo en platform.claude.com.",
        AnthropicNotFoundException => "El modelo elegido ya no está disponible. Elige otro en Ajustes de IA.",
        AnthropicRateLimitException => "Has llegado al límite de uso de la API de Claude. Espera un momento y vuelve a intentarlo.",
        AnthropicOverloadedException or Anthropic5xxException => "Claude no está disponible ahora mismo. Vuelve a intentarlo en unos minutos.",
        AnthropicIOException or HttpRequestException or TimeoutException or TaskCanceledException => "No se puede llegar a api.anthropic.com. Puede que esta red lo bloquee: prueba con otra conexión.",
        AnthropicApiException a => $"Claude ha rechazado la petición: {a.Message}",
        _ => null,
    };
}
