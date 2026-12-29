using System.Globalization;

namespace Lienzo.App.Componentes.Piezas;

/// <summary>Cómo se escriben los datos en la página: con el idioma y la hora de la web, no los del servidor.</summary>
public static class Formato
{
    public static CultureInfo Idioma { get; set; } = CultureInfo.GetCultureInfo("es-ES");
    public static TimeZoneInfo Zona { get; set; } = TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Madrid", out var madrid) ? madrid : TimeZoneInfo.Utc;

    public static string Ver(string? v) => v ?? "";
    public static string Ver(long? v) => v?.ToString("N0", Idioma) ?? "";
    public static string Ver(decimal? v) => v?.ToString("#,##0.00######", Idioma) ?? "";
    public static string Ver(bool? v) => v switch { true => "Sí", false => "No", _ => "" };
    public static string Ver(DateOnly? v) => v?.ToString("d", Idioma) ?? "";
    public static string Ver(DateTimeOffset? v) => v is { } f ? TimeZoneInfo.ConvertTime(f, Zona).ToString("g", Idioma) : "";

    /// <summary>El nombre de algo a partir de su identificador.</summary>
    public static string Nombre(IReadOnlyDictionary<string, string> nombres, string? id) => id is not null && nombres.TryGetValue(id, out var n) ? n : "";

    /// <summary>Un dato dentro de una dirección, sin que pueda cambiar a dónde lleva.</summary>
    public static string EnEnlace(string v) => Uri.EscapeDataString(v).Replace("%40", "@");

    /// <summary>Un dato que es él mismo una dirección: solo vale si es de una web.</summary>
    public static string Direccion(string? v) => Uri.TryCreate(v, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" ? u.AbsoluteUri : "#";

    // Lo mismo, como lo necesitan los campos de un formulario.
    public static string? EnCampo(string? v) => v;
    public static string? EnCampo(long? v) => v?.ToString(CultureInfo.InvariantCulture);
    public static string? EnCampo(decimal? v) => v?.ToString("0.########", Idioma);
    public static string? EnCampo(DateOnly? v) => v?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string? EnCampo(DateTimeOffset? v) => v is { } f ? TimeZoneInfo.ConvertTime(f, Zona).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture) : null;
}
