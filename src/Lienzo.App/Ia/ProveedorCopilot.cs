#pragma warning disable MCPSDK001 // Las cuentas del SDK de Copilot están marcadas como experimentales; es la única vía para iniciar sesión desde la aplicación.
using System.Text.Json.Nodes;
using Microsoft.Copilot;
using Microsoft.Copilot.Rpc;
using Microsoft.Extensions.AI;

namespace Lienzo.App.Ia;

/// <summary>
/// GitHub Copilot con la cuenta de la persona. Arranca vacío: sin herramientas de archivos, terminal ni red.
/// Lo único que puede hacer es llamar a proponer_cambios.
/// </summary>
public sealed class ProveedorCopilot(AjustesIa ajustes, IConfiguration configuracion, ILogger<ProveedorCopilot> registro) : IProveedorIa, IAsyncDisposable
{
    readonly SemaphoreSlim turno = new(1, 1);
    CopilotClient? cliente;
    string? Elegido => ajustes.Modelo(Clave);

    public string Clave => "copilot";
    public string Nombre => "Copilot";

    async Task<CopilotClient> ClienteAsync(CancellationToken c)
    {
        await turno.WaitAsync(c);
        try
        {
            if (cliente is not null) return cliente;
            var motor = BuscadorCopilot.Ruta(configuracion) ?? throw new FaltaCopilot();
            var carpeta = Path.Combine(ajustes.Carpeta, "copilot");
            Directory.CreateDirectory(carpeta);
            // Va en un proceso aparte: si falla, no se lleva por delante el editor.
            var nuevo = new CopilotClient(new CopilotClientOptions
            {
                Mode = CopilotClientMode.Empty,
                Runtime = RuntimeConnection.ForSpawnedStdio(path: motor, workingDirectory: carpeta, baseDirectory: carpeta),
                Observability = new() { Logger = registro, LogLevel = CopilotLogLevel.Error },
            });
            try { await nuevo.StartAsync(c); }
            catch { await nuevo.DisposeAsync(); throw; }
            return cliente = nuevo;
        }
        catch (Exception e) when (e is not (OperationCanceledException or ErrorIa))
        {
            registro.LogWarning(e, "No arranca el motor de Copilot");
            throw new ErrorIa("No arranca la Copilot CLI de este equipo. Puede ser antigua: actualízala y vuelve a comprobar.", e);
        }
        finally { turno.Release(); }
    }

    /// <summary>Al entrar o salir de una cuenta, el motor tiene que empezar de nuevo.</summary>
    async Task ReiniciarAsync()
    {
        await turno.WaitAsync();
        try
        {
            if (cliente is null) return;
            try { await cliente.DisposeAsync(); } catch (Exception e) { registro.LogDebug(e, "Al cerrar el motor de Copilot"); }
            cliente = null;
        }
        finally { turno.Release(); }
        Reiniciado?.Invoke();
    }
    event Action? Reiniciado;

    public async Task<EstadoIa> ComprobarAsync(CancellationToken c = default)
    {
        try
        {
            var estado = await (await ClienteAsync(c)).GetAuthStatusAsync(c);
            return estado.IsAuthenticated ? new(estado.Login ?? "tu cuenta de GitHub", null) : new(null, null, FaltaEntrar: true);
        }
        catch (FaltaCopilot) { return new(null, "Falta la Copilot CLI, el programa de GitHub que usa Lienzo para hablar con Copilot.") { FaltaInstalar = true }; }
        catch (Exception e) when (e is not OperationCanceledException) { return new(null, Explicar(e)); }
    }

    public async Task<IReadOnlyList<ModeloIa>> ModelosAsync(CancellationToken c = default)
    {
        try { return [.. (await (await ClienteAsync(c)).ListModelsAsync(c)).Select(m => new ModeloIa(m.Id, m.Name))]; }
        catch (Exception e) when (e is not OperationCanceledException) { throw new ErrorIa(Explicar(e), e); }
    }

    /// <param name="Codigo">Lo que hay que escribir en la web de GitHub.</param>
    public sealed record CodigoGitHub(string Codigo, string Direccion);

    /// <summary>Inicia sesión con un código: la contraseña se escribe solo en github.com, nunca en Lienzo.</summary>
    /// <param name="permitirArchivo">Se llama si el equipo no ofrece un almacén seguro y la sesión tendría que guardarse en un archivo.</param>
    public async Task EntrarAsync(Func<CodigoGitHub, Task> mostrar, Func<Task<bool>> permitirArchivo, CancellationToken c)
    {
        try
        {
            var api = (await ClienteAsync(c)).Rpc.Account.Authenticate;
            var flujo = await api.BeginAsync(new AccountAuthenticateBeginRequestGitHub { Method = AuthenticateMethod.DeviceCode }, c);
            var paso = await api.AdvanceAsync(flujo.FlowId, null, c);
            while (true)
            {
                switch (paso)
                {
                    case AccountAuthenticateStepDeviceCode d:
                        await mostrar(new(d.UserCode, d.VerificationUri));
                        paso = await api.AdvanceAsync(flujo.FlowId, null, c);
                        break;
                    case AccountAuthenticateStepPlaintextConsentRequired:
                        paso = await api.AdvanceAsync(flujo.FlowId, await permitirArchivo(), c);
                        break;
                    case AccountAuthenticateStepCompleted:
                        await ReiniciarAsync();
                        return;
                    case AccountAuthenticateStepFailed f:
                        throw new ErrorIa(f.Reason == AccountAuthenticateFailure.StorageDeclined ? "Sin guardar la sesión no se puede usar Copilot en Lienzo." : $"GitHub no ha completado el inicio de sesión. Si esta red bloquea webs, prueba con otra. Detalle: {f.Message}");
                    default:
                        throw new ErrorIa("GitHub pide un paso que Lienzo no conoce. Actualiza Lienzo.");
                }
            }
        }
        catch (Exception e) when (e is not (OperationCanceledException or ErrorIa)) { throw new ErrorIa(Explicar(e), e); }
    }

    public async Task SalirAsync(CancellationToken c = default)
    {
        try
        {
            var cuenta = (await ClienteAsync(c)).Rpc.Account;
            foreach (var u in await cuenta.GetAllUsersAsync(c)) await cuenta.LogoutAsync(authInfo: u.AuthInfo, cancellationToken: c);
        }
        catch (Exception e) when (e is not (OperationCanceledException or ErrorIa)) { throw new ErrorIa(Explicar(e), e); }
        await ReiniciarAsync();
    }

    public IConversacionIa Conversar() => new Conversacion(this);

    /// <summary>Opciones de cada conversación. Aquí se cierra todo lo que Copilot no necesita.</summary>
    public static CreateSessionOptions Opciones(string? modelo, AIFunction herramienta) => new()
    {
        ClientName = "Lienzo",
        Model = modelo,
        SystemMessage = new() { Mode = SystemMessageMode.Replace, Content = Instrucciones.Sistema },
        EnableConfigDiscovery = false,
        Tools = new() { Definitions = [herramienta], AvailableTools = new ToolSet().AddCustom(Instrucciones.NombreHerramienta) },
        // Nada debería pedir permiso; si algo lo pide, la respuesta es no.
        Permissions = new() { OnRequest = (_, _) => Task.FromResult(PermissionDecision.Reject("Lienzo no permite esta acción.")) },
    };

    sealed class Conversacion : IConversacionIa
    {
        readonly ProveedorCopilot p;
        CopilotSession? sesion;
        string? modelo;
        RecibirPropuesta? proponer;

        public Conversacion(ProveedorCopilot p) { this.p = p; p.Reiniciado += Olvidar; }
        void Olvidar() => sesion = null;

        public async Task<string> EnviarAsync(string mensaje, string corto, RecibirPropuesta recibir, CancellationToken c)
        {
            proponer = recibir;
            var propuesto = false;
            try
            {
                var cliente = await p.ClienteAsync(c);
                var elegido = p.Elegido;
                if (sesion is not null && modelo != elegido) { await sesion.DisposeAsync(); sesion = null; }
                modelo = elegido;
                sesion ??= await cliente.CreateSessionAsync(Opciones(elegido, CopilotTool.DefineTool(
                    (string resumen, JsonObject[] operaciones) => proponer is { } f ? f(resumen, operaciones) : "La petición se canceló.",
                    new CopilotToolOptions { SkipPermission = true },
                    new AIFunctionFactoryOptions { Name = Instrucciones.NombreHerramienta, Description = Instrucciones.DescripcionHerramienta })), c);
                proponer = (r, o) => { propuesto = true; return recibir(r, o); };

                var respuesta = await sesion.SendAndWaitAsync(new MessageOptions { Prompt = mensaje }, TimeSpan.FromMinutes(5), c);
                return respuesta?.Data.Content is { } t && !string.IsNullOrWhiteSpace(t) ? t.Trim()
                    : propuesto ? "Aquí tienes la propuesta." : "Copilot no ha dado ninguna respuesta. Prueba a pedirlo de otra manera.";
            }
            catch (OperationCanceledException) when (c.IsCancellationRequested)
            {
                try { if (sesion is not null) await sesion.AbortAsync(CancellationToken.None); } catch { sesion = null; }
                throw;
            }
            catch (Exception e) when (e is not ErrorIa) { throw new ErrorIa(Explicar(e), e); }
            finally { proponer = null; }
        }

        public async ValueTask DisposeAsync()
        {
            p.Reiniciado -= Olvidar;
            if (sesion is not null) try { await sesion.DisposeAsync(); } catch { /* El motor ya estaba cerrado. */ }
        }
    }

    static string Explicar(Exception e) => e switch
    {
        ErrorIa => e.Message,
        TimeoutException => "Copilot ha tardado demasiado. Vuelve a intentarlo o pide el cambio por partes.",
        _ when Contiene(e, "no_account", "not authenticated", "not logged in", "401") => "Falta iniciar sesión en GitHub. Hazlo en Ajustes de IA.",
        _ when Contiene(e, "402", "quota", "credit") => "Has gastado el cupo de tu plan de Copilot.",
        _ when Contiene(e, "rate_limited", "rate limit", "429") => "Copilot pide esperar un poco antes de seguir. Vuelve a intentarlo en unos minutos.",
        _ when Contiene(e, "policy", "403", "not licensed", "subscription") => $"Tu cuenta u organización no permite usar Copilot aquí. Copilot dice: {e.Message}",
        _ when Contiene(e, "fetch failed", "network", "connect", "dns", "timed out", "error sending request") => "No se puede llegar a los servidores de GitHub Copilot. Puede que esta red los bloquee: prueba con otra conexión.",
        _ => $"Copilot ha devuelto un error: {e.Message}",
    };

    static bool Contiene(Exception e, params string[] partes) => partes.Any(x => e.Message.Contains(x, StringComparison.OrdinalIgnoreCase));

    public async ValueTask DisposeAsync() { if (cliente is not null) try { await cliente.DisposeAsync(); } catch { /* Se está cerrando el programa. */ } }
}
