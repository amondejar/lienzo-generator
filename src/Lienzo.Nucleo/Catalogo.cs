using System.Text.RegularExpressions;

namespace Lienzo.Nucleo;

public enum TipoValor { Texto, TextoLargo, Opcion, SiNo, Numero, Enlace, Imagen, Icono, Dato, Ancla, Color, Medida, Ruta, Entidad, Campo, Accion, Orden }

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

/// <param name="NuncaEn">Bloques que no pueden rodearlo, ni de cerca ni de lejos.</param>
/// <param name="Necesita">Alguno de estos bloques tiene que rodearlo.</param>
public sealed record ReglaBloque(string[] NuncaEn, string[] Necesita);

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
        Etiqueta = new("Text", "Etiqueta", TipoValor.Texto),
        Obligatorio = new("Obligatorio", "Es obligatorio", TipoValor.SiNo),
        Datos = new("Datos", "Datos de", TipoValor.Entidad);

    static readonly DefValor[] AspectoBoton =
    [
        new("Icon", "Icono", TipoValor.Icono),
        Enum("ButtonStyle", "Color", "ButtonStyle", Colores), Enum("Variant", "Aspecto", "Variant", Variantes),
        Enum("Size", "Tamaño", "ButtonSize", "Small", "Pequeño", "Medium", "Medio", "Large", "Grande"),
    ];

    public static readonly IReadOnlyList<DefBloque> Todos =
    [
        new(Documento.TipoRaiz, "Web", "language", "", [], [], Contenedor: true, SoloContiene: Documento.Pagina),
        new(Documento.Pagina, "Página", "web", "",
            [new("Titulo", "Título de la pestaña", TipoValor.Texto), new("Descripcion", "Descripción para buscadores", TipoValor.TextoLargo),
             new("Ruta", "Dirección", TipoValor.Ruta), new("SoloSesion", "Solo para quien ha entrado", TipoValor.SiNo)],
            [], Contenedor: true, SoloDentroDe: Documento.TipoRaiz, SoloContiene: "Seccion"),
        new(Documento.Cabecera, "Cabecera", "toolbar", "", [], [], Contenedor: true, SoloContiene: "Seccion"),
        new(Documento.Pie, "Pie", "call_to_action", "", [], [], Contenedor: true, SoloContiene: "Seccion"),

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
             .. AspectoBoton],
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
             Enum("AlertStyle", "Color", "AlertStyle", Colores), Enum("Variant", "Aspecto", "Variant", Variantes)], [], PropTexto: "Text"),
        new("Separador", "Línea", "horizontal_rule", "Contenido", [], [Color]),

        new("Formulario", "Formulario", "dynamic_form", "Formulario",
            [Datos, new("Accion", "Al enviar", TipoValor.Accion), new("AlTerminar", "Después, ir a", TipoValor.Enlace),
             new("Mensaje", "Si se queda en la página, decir", TipoValor.Texto), Separacion, Alinear], [], Contenedor: true),
        new("CampoTexto", "Campo de texto", "input", "Formulario", [Etiqueta, Dato, Obligatorio], [], PropTexto: "Text"),
        new("AreaTexto", "Texto largo", "text_fields", "Formulario", [Etiqueta, Dato, Obligatorio], [], PropTexto: "Text"),
        new("Numero", "Número", "pin", "Formulario", [Etiqueta, Dato, Obligatorio], [], PropTexto: "Text"),
        new("Fecha", "Fecha", "calendar_month", "Formulario", [Etiqueta, Dato, Obligatorio], [], PropTexto: "Text"),
        new("Opcion", "Lista de opciones", "arrow_drop_down_circle", "Formulario",
            [Etiqueta, Dato, new("Opciones", "Opciones, una por línea", TipoValor.TextoLargo), Obligatorio], [], PropTexto: "Text"),
        new("Casilla", "Casilla", "check_box", "Formulario", [Etiqueta, Dato, Obligatorio], [], PropTexto: "Text"),

        new("Lista", "Lista", "view_list", "Datos",
            [Datos, Enum("Columnas", "En pantalla grande", "", "1", "Uno debajo de otro", "2", "De dos en dos", "3", "De tres en tres", "4", "De cuatro en cuatro"),
             Separacion, new("Orden", "Ordenar por", TipoValor.Orden), new("PorPagina", "Cuántos por página", TipoValor.Numero, Min: 1, Max: 50),
             new("Buscar", "Con buscador", TipoValor.SiNo), new("Relacion", "Solo los de esta ficha, por", TipoValor.Campo),
             new("SinDatos", "Si no hay ninguno, decir", TipoValor.Texto)], [], Contenedor: true),
        new("Ficha", "Ficha", "badge", "Datos",
            [Datos, new("NoExiste", "Si no existe, decir", TipoValor.Texto), Separacion, Alinear], [], Contenedor: true),
        new("Operacion", "Botón de operación", "task_alt", "Datos",
            [new("Text", "Texto", TipoValor.Texto), new("Accion", "Al pulsar", TipoValor.Accion), new("Preguntar", "Preguntar antes", TipoValor.Texto),
             new("AlTerminar", "Después, ir a", TipoValor.Enlace), .. AspectoBoton], [], PropTexto: "Text"),
        new("Sesion", "Entrar y salir", "account_circle", "Datos",
            [new("Text", "Texto para entrar", TipoValor.Texto), new("TextoSalir", "Texto para salir", TipoValor.Texto), new("VerNombre", "Enseñar quién ha entrado", TipoValor.SiNo)], [Color], PropTexto: "Text"),
    ];

    static readonly Dictionary<string, DefBloque> PorTipo = Todos.ToDictionary(d => d.Tipo);

    public static DefBloque? Buscar(string tipo) => PorTipo.GetValueOrDefault(tipo);
    public static DefBloque De(Bloque b) => PorTipo[b.Tipo];

    static readonly string[] Zonas = [Documento.Cabecera, Documento.Pie];
    static readonly Dictionary<string, ReglaBloque> Reglas = new()
    {
        ["Formulario"] = new(["Formulario", "Lista"], []),
        ["Lista"] = new(["Lista", "Formulario", .. Zonas], []),
        ["Ficha"] = new(["Ficha", "Lista", "Formulario", .. Zonas], []),
        ["Operacion"] = new(["Formulario"], ["Lista", "Ficha"]),
    };
    static readonly ReglaBloque ReglaCampo = new(["Lista"], ["Formulario"]), SinReglas = new([], []);

    public static bool EsCampo(string tipo) => tipo is "CampoTexto" or "AreaTexto" or "Numero" or "Fecha" or "Opcion" or "Casilla";
    public static bool EsZona(string tipo) => tipo is Documento.TipoRaiz or Documento.Pagina or Documento.Cabecera or Documento.Pie;
    public static ReglaBloque Regla(string tipo) => EsCampo(tipo) ? ReglaCampo : Reglas.GetValueOrDefault(tipo, SinReglas);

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

    /// <summary>Si un tipo de bloque puede ir directamente dentro de otro.</summary>
    public static bool Acepta(string padre, string hijo)
    {
        if (Buscar(padre) is not { Contenedor: true } p || Buscar(hijo) is not { } h) return false;
        if (p.SoloContiene is { } solo && solo != hijo) return false;
        if (h.SoloDentroDe is { } dentro && dentro != padre) return false;
        // Las secciones son franjas de la página; lo demás siempre va dentro de una sección.
        return hijo is not (Documento.TipoRaiz or Documento.Cabecera or Documento.Pie) && (hijo == "Seccion") == (padre is Documento.Pagina or Documento.Cabecera or Documento.Pie);
    }

    /// <summary>Por qué un bloque no puede estar rodeado de esos otros, o null si puede.</summary>
    public static string? Impedimento(string tipo, IReadOnlyCollection<string> alrededor)
    {
        var regla = Regla(tipo);
        string Nombre(string t) => Buscar(t)!.Nombre;
        if (regla.NuncaEn.FirstOrDefault(alrededor.Contains) is { } malo) return $"{Nombre(tipo)} no puede ir dentro de {Nombre(malo)}.";
        return regla.Necesita.Length == 0 || regla.Necesita.Any(alrededor.Contains) ? null : $"{Nombre(tipo)} tiene que ir dentro de {string.Join(" o ", regla.Necesita.Select(Nombre))}.";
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
            TipoValor.Ruta => RutaValida(valor) ? null : "Empieza por / y usa minúsculas sin acento, números y guiones: /contacto. Para la página de un elemento, termina en {id}: /pedidos/{id}.",
            TipoValor.Entidad => ReEntidad().IsMatch(valor) ? null : "Se escribe Servicio.Entidad.",
            TipoValor.Campo or TipoValor.Accion => ReDato().IsMatch(valor) ? null : "Ese nombre no es válido.",
            TipoValor.Orden => ReOrden().IsMatch(valor) ? null : "Es el nombre de un campo, con - delante para el orden inverso.",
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
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9]{0,79}\z")] private static partial Regex ReDato();
    [GeneratedRegex(@"\A[a-z][a-z0-9-]{0,40}\z")] private static partial Regex ReAncla();
    [GeneratedRegex(@"\A(#([0-9a-fA-F]{3,4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})|var\(--rz-[a-z0-9-]+\)|rgba?\([0-9., %]+\)|transparent)\z")] private static partial Regex ReColor();
    [GeneratedRegex(@"\A(0|\d{1,4}(\.\d{1,3})?(px|rem|em|%|vh|vw))\z")] private static partial Regex ReMedida();
    [GeneratedRegex(@"\A/([a-z0-9-]+(/[a-z0-9-]+)*(/\{id\})?)?\z")] private static partial Regex ReRuta();
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9]{0,79}\.[A-Za-z][A-Za-z0-9]{0,79}\z")] private static partial Regex ReEntidad();
    [GeneratedRegex(@"\A-?[A-Za-z][A-Za-z0-9]{0,79}\z")] private static partial Regex ReOrden();
    // Las que atiende el gateway o el propio servidor no pueden ser páginas.
    public static bool RutaValida(string ruta) => ReRuta().IsMatch(ruta) && ruta.Length <= 200 && ruta.Split('/')[1] is not ("bff" or "api" or "backoffice" or "lienzo" or "imagenes");
}
