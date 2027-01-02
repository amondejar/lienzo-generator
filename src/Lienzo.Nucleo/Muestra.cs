using System.Globalization;

namespace Lienzo.Nucleo;

/// <summary>Datos inventados, y siempre los mismos, para diseñar sin tener los servicios en marcha.</summary>
public static class Muestra
{
    public const int Elementos = 3;
    static readonly DateTimeOffset Dia = new(2027, 2, 5, 17, 30, 0, TimeSpan.Zero);

    /// <summary>«Pista 1» dice más que «Nombre 1».</summary>
    static bool EsNombre(CampoDatos c) => c.Nombre.ToLowerInvariant() is "name" or "title" or "nombre" or "titulo";

    /// <summary>El valor de un campo en el elemento número <paramref name="i"/>, con su tipo: el lienzo le da formato igual que la web.</summary>
    public static object? Valor(CampoDatos c, int i, DatosWeb datos)
    {
        var ejemplo = c.Ejemplos is { Count: > 0 } e ? e[i % e.Count] : null;
        return c.Tipo switch
        {
            TipoDato.Entero => long.TryParse(ejemplo, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : (i + 1) * 3L,
            TipoDato.Decimal => decimal.TryParse(ejemplo, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : Math.Clamp(12.5m * (i + 1), c.Minimo ?? decimal.MinValue, c.Maximo ?? decimal.MaxValue),
            TipoDato.SiNo => i % 2 == 0,
            TipoDato.Fecha => DateOnly.TryParseExact(ejemplo, "yyyy-MM-dd", out var f) ? f : DateOnly.FromDateTime(Dia.DateTime).AddDays(i),
            TipoDato.FechaHora => DateTimeOffset.TryParse(ejemplo, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var h) ? h : Dia.AddDays(i),
            TipoDato.Opcion => c.Opciones![i % c.Opciones.Count].Nombre,
            TipoDato.Id => datos.Buscar(c.Referencia) is { CampoTitulo: { } titulo } otra ? titulo.Tipo == TipoDato.Id ? otra.Nombrada : Valor(titulo, i, datos) is var v && Equals(v, $"{titulo.Nombrado} {i + 1}") ? $"{otra.Nombrada} {i + 1}" : v : $"{i + 1}",
            _ => ejemplo ?? (c.Formato switch { "correo" => $"persona{i + 1}@example.com", "web" => "https://example.com", "telefono" => "600 000 000", _ => $"{(EsNombre(c) ? datos.Entidades.Select(e => e.Entidad).FirstOrDefault(e => ReferenceEquals(e.CampoTitulo, c))?.Nombrada : null) ?? c.Nombrado} {i + 1}" }),
        };
    }
}
