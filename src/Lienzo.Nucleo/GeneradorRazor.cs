using System.Globalization;
using System.Text;

namespace Lienzo.Nucleo;

/// <param name="BloqueId">Bloque que produjo la línea, para enlazar código y lienzo.</param>
public sealed record LineaCodigo(string Texto, string? BloqueId);

/// <summary>
/// Escribe el .razor de una página, de la cabecera o del pie. Lo que sale no necesita una conexión permanente: enlaces,
/// formularios que se envían y datos que se leen al pedir la página.
/// </summary>
public static class GeneradorRazor
{
    /// <summary>Imagen que se muestra mientras no se elige una.</summary>
    public const string ImagenPendiente = "imagenes/pendiente.svg";

    static readonly Dictionary<string, string> Componentes = new()
    {
        ["Seccion"] = "RadzenStack", ["Fila"] = "RadzenRow", ["Columna"] = "RadzenColumn", ["Tarjeta"] = "RadzenCard", ["Grupo"] = "RadzenStack",
        ["Titulo"] = "RadzenText", ["Texto"] = "RadzenText", ["Boton"] = "RadzenButton", ["Enlace"] = "RadzenLink", ["Imagen"] = "RadzenImage",
        ["Icono"] = "RadzenIcon", ["Distintivo"] = "RadzenBadge", ["Aviso"] = "RadzenAlert",
    };

    /// <summary>Componente de Radzen que dibuja el bloque, o null si se compone de varios.</summary>
    public static string? Componente(string tipo) => Componentes.GetValueOrDefault(tipo);

    /// <summary>El CSS del bloque, en el orden del catálogo. Lo usan el lienzo y el código, así que siempre coinciden.</summary>
    public static string? Estilo(Bloque b, Bloque? padre)
    {
        var css = Catalogo.De(b).Estilos.Where(e => b.Estilos.ContainsKey(e.Nombre)).Select(e => $"{e.Nombre}: {b.Estilos[e.Nombre]}").ToList();
        if (b.Prop("Text")?.Contains('\n') == true) css.Add("white-space: pre-line");
        if (b.Tipo == "Imagen") css.Add("object-fit: cover");
        if (b.Tipo is "Titulo" or "Texto")
        {
            css.Add("margin-block: 0");
            if (b.Estilos.ContainsKey("max-width") && b.Prop("TextAlign") == "Center") css.Add("margin-inline: auto");
        }
        // Tarjetas y columnas separan lo que contienen; un botón no se estira salvo que se pida.
        if (b.Tipo is "Tarjeta" or "Columna")
        {
            css.Add("display: grid; grid-template-columns: minmax(0, 1fr); gap: 0.75rem");
            if (b.Hijos.Count > 1) css.Add("align-content: start");
        }
        var enVertical = padre?.Tipo is ("Tarjeta" or "Columna" or "Lista") || (padre?.Tipo is "Seccion" or "Formulario" or "Ficha" || padre?.Prop("Orientation") == "Vertical") && padre!.Prop("AlignItems") is (null or "Normal");
        if (enVertical && b.Tipo is ("Boton" or "Enlace" or "Icono" or "Distintivo" or "Operacion" or "Sesion")) css.Add("place-self: start");
        return css.Count == 0 ? null : string.Join("; ", css);
    }

    public static string EstiloLinea(Bloque b) =>
        $"border: 0; border-top: 1px solid {b.Estilos.GetValueOrDefault("color", "var(--rz-base-300)")}; width: 100%; margin: 0";

    public static string EstiloLista(Bloque b) => $"--pz-columnas: {b.Prop("Columnas") ?? "1"}; gap: {b.Prop("Gap") ?? "1rem"}";

    /// <summary>Qué control pide un dato. Si el campo es de una entidad, manda su tipo; si no, el del bloque.</summary>
    public static string TipoDeEntrada(Bloque b, CampoDatos? campo) => campo?.Tipo switch
    {
        TipoDato.Entero => "entero", TipoDato.Decimal => "decimal", TipoDato.SiNo => "casilla", TipoDato.Fecha => "fecha", TipoDato.FechaHora => "fechaHora", TipoDato.Opcion => "opcion",
        TipoDato.Id => campo.Referencia is null ? "texto" : "opcion",
        TipoDato.TextoLargo => "largo",
        TipoDato.Texto when b.Tipo == "AreaTexto" => "largo",
        TipoDato.Texto => campo.Formato ?? "texto",
        _ => b.Tipo switch
        {
            "AreaTexto" => "largo", "Numero" => "decimal", "Fecha" => "fecha", "Opcion" => "opcion", "Casilla" => "casilla",
            _ => (b.Prop("Dato") ?? "").ToLowerInvariant() switch { "correo" or "email" => "correo", "telefono" or "movil" => "telefono", _ => "texto" },
        },
    };

    /// <summary>Las opciones escritas a mano, una por línea.</summary>
    public static IReadOnlyList<string> OpcionesPropias(Bloque b) => (b.Prop("Opciones") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <param name="zona">Una página, la cabecera o el pie.</param>
    public static IReadOnlyList<LineaCodigo> Generar(Documento doc, DatosWeb datos, Bloque zona) => new EscritorRazor(doc, datos, zona).Escribir();

    public static string Texto(Documento doc, DatosWeb datos, Bloque zona) => string.Join("\n", Generar(doc, datos, zona).Select(l => l.Texto)) + "\n";

    /// <summary>
    /// Un enlace #ancla, con la dirección de la página que tiene esa sección: Blazor los interpreta desde la raíz del sitio, y en
    /// la cabecera tienen que funcionar desde cualquier página.
    /// </summary>
    public static string EnlaceFinal(string enlace, Documento doc, Bloque zona)
    {
        if (!enlace.StartsWith('#')) return enlace;
        bool Tiene(Bloque z) => z.Recorrer().Any(b => b.Prop("id") == enlace[1..]);
        var pagina = zona.Tipo == Documento.Pagina && (Tiene(zona) || !doc.Paginas.Any(Tiene)) ? zona : doc.Paginas.FirstOrDefault(Tiene) ?? doc.Paginas.First();
        return pagina.Prop("Ruta") + enlace;
    }

    public static string Pascal(string texto, string siVacio)
    {
        var sb = new StringBuilder();
        var mayuscula = true;
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (!char.IsAsciiLetterOrDigit(c)) { mayuscula = true; continue; }
            if (sb.Length == 0 && char.IsAsciiDigit(c)) sb.Append('P');
            sb.Append(mayuscula ? char.ToUpperInvariant(c) : c);
            mayuscula = false;
        }
        return sb.Length == 0 ? siVacio : sb.ToString();
    }

    public static string Camel(string pascal) => pascal.Length == 0 ? pascal : char.ToLowerInvariant(pascal[0]) + pascal[1..];

    /// <summary>Valor de un atributo de texto. Si lleva algo que Razor podría interpretar, sale como cadena de C#.</summary>
    internal static string Atributo(string valor)
    {
        if (!valor.Any(c => c is '"' or '@' or '&' or '<' or '>' or '\\' || char.IsControl(c) || c is '\u2028' or '\u2029' or '\u0085')) return $"\"{valor}\"";
        return $"\"@({Literal(valor)})\"";
    }

    internal static string Literal(string valor)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in valor)
            sb.Append(c switch
            {
                '\n' => "\\n",
                '"' or '\\' or '@' or '&' or '<' or '>' or '\u2028' or '\u2029' or '\u0085' => $"\\u{(int)c:X4}",
                _ when char.IsControl(c) => $"\\u{(int)c:X4}",
                _ => c.ToString(),
            });
        return sb.Append('"').ToString();
    }
}
