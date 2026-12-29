using System.Text;
using Lienzo.Nucleo;

namespace Lienzo.App.Ia;

/// <summary>La charla del panel de IA de un editor abierto. Convierte la respuesta en una propuesta que la persona decide.</summary>
public sealed class AsistenteIa(Sesion sesion, AjustesIa ajustes, IEnumerable<IProveedorIa> proveedores) : IAsyncDisposable
{
    public enum Voz { Persona, Ia, Error }
    public sealed record Mensaje(Voz Voz, string Texto, string? Autor = null, string? PropuestaId = null);

    readonly Dictionary<string, IConversacionIa> charlas = [];
    CancellationTokenSource? enCurso;
    string? ultimaPropuesta;

    public List<Mensaje> Mensajes { get; } = [];
    public bool Ocupado => enCurso is not null;
    public IReadOnlyList<IProveedorIa> Proveedores { get; } = [.. proveedores];
    public IProveedorIa Elegido => Proveedores.FirstOrDefault(p => p.Clave == ajustes.Preferida) ?? Proveedores[0];
    public event Action? Cambio;

    public async Task EnviarAsync(string peticion)
    {
        peticion = peticion.Trim();
        if (Ocupado || peticion.Length == 0) return;
        if (sesion.Propuesta is { } pendiente && pendiente.Autor != Elegido.Nombre)
        {
            Mensajes.Add(new(Voz.Error, $"Acepta o descarta primero la propuesta de {pendiente.Autor}."));
            Cambio?.Invoke();
            return;
        }
        var ia = Elegido;
        using var cancelar = enCurso = new CancellationTokenSource();
        Mensajes.Add(new(Voz.Persona, peticion));
        Cambio?.Invoke();
        string? propuestaId = null;
        try
        {
            if (!charlas.TryGetValue(ia.Clave, out var charla)) charlas[ia.Clave] = charla = ia.Conversar();
            var texto = await charla.EnviarAsync(Componer(peticion), peticion, (resumen, operaciones) =>
            {
                // Si la persona pulsó «Parar», lo que llegue tarde ya no se enseña.
                if (cancelar.IsCancellationRequested) return "La persona ha parado la petición. No propongas nada.";
                try
                {
                    var p = sesion.Proponer(ia.Nombre, resumen, LectorOperaciones.Leer(operaciones, sesion.Pagina.Id));
                    ultimaPropuesta = propuestaId = p.Id;
                    return $"Propuesta enviada con {p.Cambios.Count} cambios. La persona la está viendo. Termina con una o dos frases.";
                }
                catch (OperacionInvalida e) { return $"No se ha propuesto nada. {e.Message} Corrígelo y vuelve a enviar la lista completa."; }
            }, cancelar.Token);
            Mensajes.Add(new(Voz.Ia, texto, ia.Nombre, propuestaId));
        }
        catch (OperationCanceledException) { Mensajes.Add(new(Voz.Error, "Petición parada.")); }
        catch (ErrorIa e) { Mensajes.Add(new(Voz.Error, e.Message)); }
        finally { enCurso = null; }
        Cambio?.Invoke();
    }

    public void Parar() => enCurso?.Cancel();

    string Componer(string peticion)
    {
        var t = new StringBuilder();
        if (ultimaPropuesta is { } id)
            t.AppendLine(sesion.EstadoDe(id) switch
            {
                EstadoPropuesta.Aceptada => "Tu última propuesta se aceptó: ya está en la página.",
                EstadoPropuesta.Descartada => "Tu última propuesta se descartó: la página no la incluye.",
                EstadoPropuesta.Pendiente => "Tu última propuesta sigue sin responder. La página de abajo NO la incluye; si propones algo, sustituye a la anterior entera.",
                _ => "",
            }).AppendLine();
        t.Append("<web>").Append(GuiaIa.Web(sesion.Documento, sesion.Datos, sesion.Pagina)).AppendLine("</web>");
        t.AppendLine(sesion.Seleccion is { } s && sesion.Documento.Raiz.Buscar(s) is { } b ? $"<seleccion>{b.Id}: {GuiaIa.Describir(b)}</seleccion>" : "<seleccion>nada</seleccion>");
        return t.Append("<peticion>").Append(peticion).Append("</peticion>").ToString();
    }

    public async Task VaciarAsync()
    {
        if (Ocupado) return;
        Mensajes.Clear();
        ultimaPropuesta = null;
        await SoltarCharlas();
        Cambio?.Invoke();
    }

    async Task SoltarCharlas()
    {
        foreach (var c in charlas.Values) await c.DisposeAsync();
        charlas.Clear();
    }

    public async ValueTask DisposeAsync() { enCurso?.Cancel(); await SoltarCharlas(); }
}
