using System.Text.RegularExpressions;

namespace Lienzo.Nucleo;

public enum TipoValor { Texto, TextoLargo, Opcion, SiNo, Numero, Enlace, Imagen, Icono, Dato, Ancla, Color, Medida }

public sealed record Opcion(string Valor, string Nombre);

/// <param name="Nombre">Nombre real del parámetro de Radzen o de la propiedad CSS.</param>
/// <param name="Enumerado">Si es un enum de Radzen, su nombre, para generar <c>Enum.Valor</c>.</param>
public sealed record DefValor(
    string Nombre, string Etiqueta, TipoValor Tipo,
    IReadOnlyList<Opcion>? Opciones = null, string? Enumerado = null, int Min = 0, int Max = 0);

public sealed record DefBloque(
    string Tipo, string Nombre, string Icono, string Grupo,
    IReadOnlyList<DefValor> Props, IReadOnlyList<DefValor> Estilos,
    bool Contenedor = false, bool EnFila = false,
    string? SoloDentroDe = null, string? SoloContiene = null, string? PropTexto = null);

/// <summary>Los bloques que existen y lo que se puede cambiar en cada uno. Lienzo, panel, código e IA parten de aquí.</summary>
public static partial class Catalogo
{
    static Opcion[] O(params string[] pares) =>
        [.. Enumerable.Range(0, pares.Length / 2).Select(i => new Opcion(pares[i * 2], pares[i * 2 + 1]))];

    static DefValor Enum(string nombre, string etiqueta, string enumerado, params string[] pares) =>
        new(nombre, etiqueta, TipoValor.Opcion, O(pares), enumerado);

    static readonly string[] Colores =
        ["Primary", "Principal", "Secondary", "Secundario", "Base", "Neutro", "Light", "Claro", "Dark", "Oscuro",
         "Success", "Correcto", "Info", "Información", "Warning", "Aviso", "Danger", "Peligro"];

    static readonly string[] Variantes = ["Filled", "Relleno", "Flat", "Suave", "Outlined", "Contorno", "Text", "Sin fondo"];

    static readonly DefValor
        Fondo = new("background-color", "Fondo", TipoValor.Color),
        Color = new("color", "Color del texto", TipoValor.Color),
        Relleno = new("padding", "Espacio interior", TipoValor.Medida,
            O("0", "Ninguno", "0.75rem", "Pequeño", "1.5rem", "Medio", "2.5rem", "Grande", "4rem", "Muy grande")),
        Redondeo = new("border-radius", "Esquinas", TipoValor.Medida,
            O("0", "Rectas", "6px", "Suaves", "14px", "Redondeadas", "28px", "Muy redondas", "999px", "Píldora")),
        Separacion = new("Gap", "Separación", TipoValor.Medida,
            O("0", "Ninguna", "0.5rem", "Pequeña", "1rem", "Media", "2rem", "Grande", "3.5rem", "Muy grande")),
        AnchoMaximo = new("max-width", "Ancho máximo", TipoValor.Medida,
            O("28rem", "Estrecho", "42rem", "Cómodo para leer", "60rem", "Amplio", "100%", "Todo")),
        Alinear = Enum("AlignItems", "Alinear contenido", "AlignItems",
            "Normal", "Automático", "Start", "Al inicio", "Center", "Centrado", "End", "Al final", "Stretch", "Estirado"),
        Distribuir = Enum("JustifyContent", "Distribuir", "JustifyContent",
            "Normal", "Automático", "Start", "Al inicio", "Center", "Centrado", "End", "Al final", "SpaceBetween", "Separado a los extremos"),
        TextoAlineado = Enum("TextAlign", "Alineación", "TextAlign",
            "Left", "Izquierda", "Center", "Centro", "Right", "Derecha"),
        Dato = new("Dato", "Nombre del dato", TipoValor.Dato),
        Etiqueta = new("Text", "Etiqueta", TipoValor.Texto);

    public static readonly IReadOnlyList<DefBloque> Todos =
    [
        new(Documento.TipoRaiz, "Página", "web", "", [], [], Contenedor: true),

        new("Seccion", "Sección", "view_agenda", "Estructura",
            [Alinear, Separacion, new("id", "Nombre para enlaces (#)", TipoValor.Ancla)],
            [Fondo, Color,
             new("padding-block", "Aire arriba y abajo", TipoValor.Medida,
                O("0.75rem", "Mínimo", "2rem", "Compacto", "4rem", "Normal", "6rem", "Amplio", "9rem", "Muy amplio")),
             new("padding-inline", "Ancho del contenido", TipoValor.Medida,
                O("max(1.5rem, calc((100% - 44rem) / 2))", "Estrecho", "max(1.5rem, calc((100% - 70rem) / 2))", "Centrado", "1.5rem", "Todo el ancho"))],
            Contenedor: true),

        new("Fila", "Columnas", "view_column", "Estructura", [Separacion, Alinear], [], Contenedor: true, EnFila: true, SoloContiene: "Columna"),
        new("Columna", "Columna", "width_normal", "",
            [new("SizeMD", "Ancho en pantalla grande (de 12)", TipoValor.Numero, Min: 1, Max: 12),
             new("Size", "Ancho en móvil (de 12)", TipoValor.Numero, Min: 1, Max: 12)],
            [Fondo, Relleno, Redondeo], Contenedor: true, SoloDentroDe: "Fila"),
        new("Tarjeta", "Tarjeta", "crop_landscape", "Estructura",
            [Enum("Variant", "Aspecto", "Variant", "Filled", "Con sombra", "Flat", "Plana", "Outlined", "Contorno", "Text", "Sin marco")],
            [Fondo, Color, Relleno, Redondeo], Contenedor: true),
        new("Grupo", "Grupo", "dataset", "Estructura",
            [Enum("Orientation", "Dirección", "Orientation", "Horizontal", "En fila", "Vertical", "En columna"),
             Alinear, Distribuir, Separacion,
             Enum("Wrap", "Si no cabe", "FlexWrap", "Wrap", "Pasar a otra línea", "NoWrap", "Mantener en línea")],
            [Fondo, Relleno, Redondeo], Contenedor: true, EnFila: true),

        new("Titulo", "Título", "title", "Contenido",
            [new("Text", "Texto", TipoValor.TextoLargo),
             Enum("TextStyle", "Tamaño", "TextStyle", "DisplayH2", "Enorme", "DisplayH3", "Muy grande", "DisplayH4", "Grande", "H4", "Medio", "H5", "Pequeño", "H6", "Muy pequeño"),
             Enum("TagName", "Nivel (accesibilidad y SEO)", "TagName", "H1", "Principal (h1)", "H2", "Sección (h2)", "H3", "Apartado (h3)"),
             TextoAlineado],
            [Color, AnchoMaximo], PropTexto: "Text"),
        new("Texto", "Texto", "notes", "Contenido",
            [new("Text", "Texto", TipoValor.TextoLargo),
             Enum("TextStyle", "Tamaño", "TextStyle", "Subtitle1", "Destacado", "Body1", "Normal", "Body2", "Pequeño", "Caption", "Nota"),
             TextoAlineado],
            [Color, AnchoMaximo], PropTexto: "Text"),
        new("Boton", "Botón", "smart_button", "Contenido",
            [new("Text", "Texto", TipoValor.Texto), new("Enlace", "Al pulsar, ir a", TipoValor.Enlace),
             new("Icon", "Icono", TipoValor.Icono),
             Enum("ButtonStyle", "Color", "ButtonStyle", Colores), Enum("Variant", "Aspecto", "Variant", Variantes),
             Enum("Size", "Tamaño", "ButtonSize", "Small", "Pequeño", "Medium", "Medio", "Large", "Grande")],
            [Redondeo], PropTexto: "Text"),
        new("Enlace", "Enlace", "link", "Contenido",
            [new("Text", "Texto", TipoValor.Texto), new("Path", "Ir a", TipoValor.Enlace), new("Icon", "Icono", TipoValor.Icono)],
            [Color], PropTexto: "Text"),
        new("Imagen", "Imagen", "image", "Contenido",
            [new("Path", "Imagen", TipoValor.Imagen), new("AlternateText", "Descripción (para quien no la ve)", TipoValor.Texto)],
            [new("width", "Ancho", TipoValor.Medida, O("100%", "Todo", "50%", "La mitad", "16rem", "Mediano", "8rem", "Pequeño")),
             new("height", "Alto", TipoValor.Medida, O("auto", "Automático", "12rem", "Bajo", "20rem", "Medio", "30rem", "Alto")),
             Redondeo]),
        new("Icono", "Icono", "star", "Contenido",
            [new("Icon", "Icono", TipoValor.Icono)],
            [Color, new("font-size", "Tamaño", TipoValor.Medida, O("1.5rem", "Pequeño", "2.5rem", "Medio", "4rem", "Grande"))]),
        new("Distintivo", "Distintivo", "sell", "Contenido",
            [new("Text", "Texto", TipoValor.Texto), Enum("BadgeStyle", "Color", "BadgeStyle", Colores), Enum("Variant", "Aspecto", "Variant", Variantes),
             new("IsPill", "Forma de píldora", TipoValor.SiNo)], [], PropTexto: "Text"),
        new("Aviso", "Aviso", "info", "Contenido",
            [new("Title", "Título", TipoValor.Texto), new("Text", "Texto", TipoValor.TextoLargo),
             Enum("AlertStyle", "Color", "AlertStyle", Colores), Enum("Variant", "Aspecto", "Variant", Variantes),
             new("AllowClose", "Se puede cerrar", TipoValor.SiNo)], [], PropTexto: "Text"),
        new("Separador", "Línea", "horizontal_rule", "Contenido", [], [Color]),

        new("CampoTexto", "Campo de texto", "input", "Formulario", [Etiqueta, Dato], []),
        new("AreaTexto", "Texto largo", "text_fields", "Formulario", [Etiqueta, Dato], []),
        new("Fecha", "Fecha", "calendar_month", "Formulario", [Etiqueta, Dato], []),
        new("Casilla", "Casilla", "check_box", "Formulario", [Etiqueta, Dato], [], PropTexto: "Text"),
    ];

    static readonly Dictionary<string, DefBloque> PorTipo = Todos.ToDictionary(d => d.Tipo);

    public static DefBloque? Buscar(string tipo) => PorTipo.GetValueOrDefault(tipo);
    public static DefBloque De(Bloque b) => PorTipo[b.Tipo];

    /// <summary>Muestra de colores del tema: cambian solos al cambiar de tema.</summary>
    public static readonly IReadOnlyList<Opcion> ColoresTema = O(
        "var(--rz-primary)", "Principal", "var(--rz-primary-lighter)", "Principal claro", "var(--rz-primary-darker)", "Principal oscuro",
        "var(--rz-secondary)", "Secundario", "var(--rz-secondary-lighter)", "Secundario claro",
        "var(--rz-base-background-color)", "Fondo", "var(--rz-body-background-color)", "Fondo alterno", "var(--rz-base-400)", "Gris",
        "var(--rz-text-title-color)", "Texto intenso", "var(--rz-text-tertiary-color)", "Texto suave",
        "var(--rz-white)", "Blanco", "var(--rz-black)", "Negro");

    public static readonly IReadOnlyList<Opcion> Temas = O(
        "humanistic", "Humanista", "standard", "Estándar", "material", "Material", "software", "Software", "default", "Clásico",
        "humanistic-dark", "Humanista oscuro", "standard-dark", "Estándar oscuro", "material-dark", "Material oscuro", "software-dark", "Software oscuro", "dark", "Clásico oscuro");

    public static bool Acepta(string padre, string hijo)
    {
        if (Buscar(padre) is not { Contenedor: true } p || Buscar(hijo) is not { } h || hijo == Documento.TipoRaiz) return false;
        if (p.SoloContiene is { } solo && solo != hijo) return false;
        if (h.SoloDentroDe is { } dentro && dentro != padre) return false;
        // Las secciones son franjas de la página; lo demás siempre va dentro de una sección.
        return (hijo == "Seccion") == (padre == Documento.TipoRaiz);
    }

    /// <summary>Devuelve null si el valor es válido, o el motivo si no lo es.</summary>
    public static string? Validar(DefValor def, string valor)
    {
        if (valor.Length > 4000) return "El texto es demasiado largo.";
        return def.Tipo switch
        {
            TipoValor.Opcion => def.Opciones!.Any(o => o.Valor == valor) ? null : $"«{valor}» no es una opción de {def.Etiqueta}.",
            TipoValor.SiNo => valor is "true" or "false" ? null : "Debe ser true o false.",
            TipoValor.Numero => int.TryParse(valor, out var n) && n >= def.Min && n <= def.Max ? null : $"Debe ser un número entre {def.Min} y {def.Max}.",
            TipoValor.Enlace => EnlaceSeguro(valor) ? null : "Usa una ruta (/contacto), un ancla (#carta), una web https, un mailto: o un tel:.",
            TipoValor.Imagen => EnlaceSeguro(valor) && !valor.StartsWith('#') ? null : "Usa una imagen subida o una dirección https.",
            TipoValor.Icono => ReIcono().IsMatch(valor) ? null : "El nombre del icono solo lleva minúsculas, números y guion bajo.",
            TipoValor.Dato => ReDato().IsMatch(valor) ? null : "Empieza por una letra y usa solo letras sin acento y números.",
            TipoValor.Ancla => ReAncla().IsMatch(valor) ? null : "Usa minúsculas sin acento, números y guiones, empezando por una letra.",
            TipoValor.Color => ReColor().IsMatch(valor) ? null : "No reconozco ese color.",
            TipoValor.Medida => def.Opciones?.Any(o => o.Valor == valor) == true || ReMedida().IsMatch(valor) ? null : "Usa una medida como 24px, 2rem o 50%.",
            _ => null,
        };
    }

    public static bool EnlaceSeguro(string v)
    {
        if (v.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\') || v.StartsWith("//")) return false;
        var dosPuntos = v.IndexOf(':');
        if (dosPuntos < 0 || v.IndexOfAny(['/', '?', '#']) is >= 0 and var i && i < dosPuntos) return true;
        return v[..dosPuntos].ToLowerInvariant() is "http" or "https" or "mailto" or "tel";
    }

    [GeneratedRegex(@"\A[a-z0-9_]{1,60}\z")] private static partial Regex ReIcono();
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9]{0,40}\z")] private static partial Regex ReDato();
    [GeneratedRegex(@"\A[a-z][a-z0-9-]{0,40}\z")] private static partial Regex ReAncla();
    [GeneratedRegex(@"\A(#([0-9a-fA-F]{3,4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})|var\(--rz-[a-z0-9-]+\)|rgba?\([0-9., %]+\)|transparent)\z")] private static partial Regex ReColor();
    [GeneratedRegex(@"\A(0|\d{1,4}(\.\d{1,3})?(px|rem|em|%|vh|vw))\z")] private static partial Regex ReMedida();
    [GeneratedRegex(@"\A/([a-z0-9-]+(/[a-z0-9-]+)*)?\z")] private static partial Regex ReRuta();
    public static bool RutaValida(string ruta) => ReRuta().IsMatch(ruta);
}
