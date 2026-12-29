using System.Globalization;

namespace Lienzo.App.Componentes.Piezas;

/// <summary>
/// Convierte lo que escribió la persona en lo que espera el servicio. Lo que no se entiende se pregunta otra vez, junto a su
/// campo: nunca se adivina.
/// </summary>
public sealed class LectorFormulario
{
    readonly Dictionary<string, string[]> fallos = [];

    /// <summary>Lo que hay que corregir, o null si está todo bien.</summary>
    public Respuesta? Fallos => fallos.Count == 0 ? null : new(false, null, fallos);

    public string? Texto(string campo, string? valor, bool obligatorio = false, int? minimo = null, int? maximo = null)
    {
        valor = valor?.ReplaceLineEndings("\n").Trim();
        if (valor?.Length < minimo && valor.Length > 0) fallos[campo] = [$"Escribe al menos {minimo} caracteres."];
        if (valor?.Length > maximo) fallos[campo] = [$"Escribe como mucho {maximo} caracteres."];
        if (!string.IsNullOrEmpty(valor)) return valor;
        if (obligatorio) fallos[campo] = ["Este dato es obligatorio."];
        return null;
    }

    public long? Entero(string campo, string? valor, bool obligatorio = false, decimal? minimo = null, decimal? maximo = null)
    {
        if (Texto(campo, valor, obligatorio) is not { } t) return null;
        if (long.TryParse(t.Replace(" ", ""), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)) return Entre(campo, n, minimo, maximo) ? n : null;
        fallos[campo] = ["Escribe un número entero, por ejemplo 12."];
        return null;
    }

    /// <summary>Vale coma o punto para los decimales. «1.234» puede ser mil doscientos o uno y pico, así que se pregunta.</summary>
    public decimal? Decimal(string campo, string? valor, bool obligatorio = false, decimal? minimo = null, decimal? maximo = null)
    {
        if (Texto(campo, valor, obligatorio) is not { } t) return null;
        t = t.Replace(" ", "").Replace("\u00a0", "");
        var separadores = t.Count(c => c is ',' or '.');
        var dudoso = separadores == 1 && t.IndexOf('.') is >= 0 and var i && t.Length - i == 4;
        if (separadores <= 1 && !dudoso && decimal.TryParse(t.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)) return Entre(campo, n, minimo, maximo) ? n : null;
        fallos[campo] = [dudoso ? $"¿Quieres decir {t.Replace(".", "")} o {t.Replace('.', ',')}? Escríbelo así." : "Escribe un número sin puntos de miles, por ejemplo 1250,50."];
        return null;
    }

    bool Entre(string campo, decimal n, decimal? minimo, decimal? maximo)
    {
        if (n < minimo) fallos[campo] = [$"El mínimo es {Formato.EnCampo(minimo)}."];
        if (n > maximo) fallos[campo] = [$"El máximo es {Formato.EnCampo(maximo)}."];
        return !(n < minimo || n > maximo);
    }

    public DateOnly? Fecha(string campo, string? valor, bool obligatorio = false)
    {
        if (Texto(campo, valor, obligatorio) is not { } t) return null;
        // El navegador envía siempre año-mes-día. Si no sabe elegir fechas, la persona la habrá escrito a su manera.
        if (DateOnly.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) || DateOnly.TryParseExact(t, ["d/M/yyyy", "d-M-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out f)) return f;
        fallos[campo] = ["Escribe una fecha, por ejemplo 5/2/2027."];
        return null;
    }

    /// <summary>Un día y una hora de la zona de la web.</summary>
    public DateTimeOffset? FechaHora(string campo, string? valor, bool obligatorio = false)
    {
        if (Texto(campo, valor, obligatorio) is not { } t) return null;
        if (!DateTime.TryParseExact(t, ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "d/M/yyyy H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var f)) fallos[campo] = ["Escribe un día y una hora, por ejemplo 5/2/2027 18:30."];
        else if (Formato.Zona.IsInvalidTime(f)) fallos[campo] = ["Esa hora no existe: ese día se adelanta el reloj."];
        else return new DateTimeOffset(f, Formato.Zona.GetUtcOffset(f)).ToUniversalTime();
        return null;
    }

    public bool SiNo(string campo, bool valor, bool obligatorio = false)
    {
        if (obligatorio && !valor) fallos[campo] = ["Hay que marcar esta casilla."];
        return valor;
    }
}

/// <summary>Cómo fue un envío.</summary>
/// <param name="Campos">Qué falla en cada campo.</param>
/// <param name="Id">El identificador de lo que se acaba de crear.</param>
public sealed record Respuesta(bool Bien, string? Mensaje = null, IReadOnlyDictionary<string, string[]>? Campos = null, string? Id = null)
{
    public static readonly Respuesta Hecho = new(true);

    public string? De(string campo) =>
        Campos?.Where(c => c.Key.Split('.', '[')[^1].Equals(campo, StringComparison.OrdinalIgnoreCase) || c.Key.Equals(campo, StringComparison.OrdinalIgnoreCase)).SelectMany(c => c.Value).FirstOrDefault();

    /// <summary>Lo que no se puede enseñar junto a un campo, porque el formulario no lo tiene.</summary>
    public string? General(params string[] conocidos)
    {
        if (Bien) return null;
        var sueltos = Campos?.Where(c => !conocidos.Any(k => ReferenceEquals(De(k), c.Value.FirstOrDefault()))).Select(c => $"{c.Key}: {string.Join(" ", c.Value)}").ToList() ?? [];
        if (sueltos.Count > 0) return string.Join(" ", sueltos);
        return Campos is { Count: > 0 } ? null : Mensaje ?? "No se ha podido hacer.";
    }
}

/// <summary>Lo que llega de un formulario que no está unido a ningún servicio, como uno de contacto.</summary>
/// <param name="Formulario">«contacto», por ejemplo: la dirección de su página y, si hay varios, su número.</param>
public sealed record EnvioFormulario(string Formulario, IReadOnlyDictionary<string, string?> Datos);

/// <summary>Escribe una clase con esta interfaz y regístrala en Program.cs para guardar o enviar por correo lo que llegue.</summary>
public interface IRecibeFormularios
{
    Task<Respuesta> RecibirAsync(EnvioFormulario envio, CancellationToken cancelar = default);
}

/// <summary>Mientras no haya otra, se dice la verdad: nadie va a leer ese mensaje.</summary>
public sealed class SinConectar : IRecibeFormularios
{
    public Task<Respuesta> RecibirAsync(EnvioFormulario envio, CancellationToken cancelar = default) =>
        Task.FromResult(new Respuesta(false, "Este formulario todavía no está conectado: no se ha enviado nada."));
}
