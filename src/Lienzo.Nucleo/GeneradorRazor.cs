using System.Globalization;
using System.Text;

namespace Lienzo.Nucleo;

/// <param name="BloqueId">Bloque que produjo la línea, para enlazar código y lienzo.</param>
public sealed record LineaCodigo(string Texto, string? BloqueId);

/// <summary>Convierte un documento en una página .razor que usa componentes de Radzen Blazor.</summary>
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

    public static bool EsCampo(string tipo) => tipo is "CampoTexto" or "AreaTexto" or "Fecha" or "Casilla";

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
        var enVertical = padre?.Tipo is ("Tarjeta" or "Columna") || (padre?.Tipo == "Seccion" || padre?.Prop("Orientation") == "Vertical") && padre!.Prop("AlignItems") is (null or "Normal");
        if (enVertical && b.Tipo is ("Boton" or "Enlace" or "Icono" or "Distintivo")) css.Add("place-self: start");
        return css.Count == 0 ? null : string.Join("; ", css);
    }

    public static IReadOnlyList<LineaCodigo> Generar(Documento doc)
    {
        var g = new Escritor(doc);
        return g.Escribir();
    }

    public static string Texto(Documento doc) => string.Join("\n", Generar(doc).Select(l => l.Texto)) + "\n";

    /// <summary>Los enlaces #ancla se resuelven contra la página, porque Blazor los interpreta desde la raíz del sitio.</summary>
    public static string EnlaceFinal(string enlace, string ruta) => enlace.StartsWith('#') ? ruta + enlace : enlace;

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

    /// <summary>Valor de un atributo de texto. Si lleva algo que Razor podría interpretar, sale como cadena de C#.</summary>
    static string Atributo(string valor)
    {
        if (!valor.Any(c => c is '"' or '@' or '&' or '<' or '>' or '\\' || char.IsControl(c) || c is '\u2028' or '\u2029' or '\u0085')) return $"\"{valor}\"";
        return $"\"@({Literal(valor)})\"";
    }

    static string Literal(string valor)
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

    sealed class Escritor(Documento doc)
    {
        readonly List<LineaCodigo> lineas = [];
        readonly List<(string Nombre, string Tipo)> datos = [];
        bool usaNavegacion, usaEnviar;

        void L(string texto, int sangria = 0, string? id = null) => lineas.Add(new(new string(' ', sangria * 4) + texto, id));

        public IReadOnlyList<LineaCodigo> Escribir()
        {
            foreach (var h in doc.Raiz.Hijos) { L(""); Pintar(h, 0, doc.Raiz, seccion: h); }
            var cuerpo = lineas.ToList();
            lineas.Clear();

            L($"@page \"{doc.Ruta}\"");
            if (usaNavegacion) L("@inject NavigationManager Navegacion");
            L("");
            L($"<PageTitle>@({Literal(doc.Titulo)})</PageTitle>");
            if (doc.Descripcion.Length > 0) L($"<HeadContent><meta name=\"description\" content={Atributo(doc.Descripcion)} /></HeadContent>");
            lineas.AddRange(cuerpo);

            if (datos.Count == 0) return lineas;
            L("");
            L("@code {");
            L("readonly DatosPagina datos = new();", 1);
            if (usaEnviar)
            {
                L("");
                L("void Enviar()", 1);
                L("{", 1);
                L("// Aquí tienes lo que escribió la persona en «datos». Guárdalo o envíalo.", 2);
                L("}", 1);
            }
            L("");
            L("sealed class DatosPagina", 1);
            L("{", 1);
            foreach (var (nombre, tipo) in datos) L($"public {tipo} {nombre} {{ get; set; }}", 2);
            L("}", 1);
            L("}");
            return lineas;
        }

        string Dato(Bloque b, string tipo)
        {
            var nombre = Pascal(b.Prop("Dato") ?? b.Prop("Text") ?? "", "Campo");
            // Nombres que ya existen en todos los objetos de C#.
            if (nombre is "DatosPagina" or "Equals" or "GetHashCode" or "GetType" or "ToString" or "Finalize" or "MemberwiseClone" or "ReferenceEquals") nombre += "Campo";
            var candidato = nombre;
            for (var i = 2; datos.Any(d => d.Nombre == candidato); i++) candidato = nombre + i;
            datos.Add((candidato, tipo));
            return candidato;
        }

        void Pintar(Bloque b, int n, Bloque padre, Bloque seccion)
        {
            switch (b.Tipo)
            {
                case "Separador":
                    L($"<hr style=\"{EstiloLinea(b)}\" />", n, b.Id);
                    return;
                case "CampoTexto": Campo(b, n, "RadzenTextBox", "string?", ""); return;
                case "AreaTexto": Campo(b, n, "RadzenTextArea", "string?", " Rows=\"4\""); return;
                case "Fecha": Campo(b, n, "RadzenDatePicker", "DateTime?", " DateFormat=\"dd/MM/yyyy\""); return;
                case "Casilla":
                {
                    var dato = Dato(b, "bool");
                    L("<RadzenStack Orientation=\"Orientation.Horizontal\" AlignItems=\"AlignItems.Center\" Gap=\"0.5rem\">", n, b.Id);
                    L($"<RadzenCheckBox @bind-Value=\"datos.{dato}\" Name=\"{dato}\" />", n + 1, b.Id);
                    L($"<RadzenLabel Text={Atributo(b.Prop("Text") ?? "")} Component=\"{dato}\" />", n + 1, b.Id);
                    L("</RadzenStack>", n, b.Id);
                    return;
                }
            }

            var componente = Componentes[b.Tipo];
            var abre = new StringBuilder("<" + componente);
            foreach (var def in Catalogo.De(b).Props)
            {
                if (b.Prop(def.Nombre) is not { } v) continue;
                if (def.Nombre == "Enlace")
                {
                    if (v.Length == 0) continue;
                    usaNavegacion = true;
                    abre.Append($" Click=\"@(() => Navegacion.NavigateTo({Literal(EnlaceFinal(v, doc.Ruta))}))\"");
                    continue;
                }
                abre.Append(' ').Append(def.Nombre).Append('=').Append(def.Tipo switch
                {
                    TipoValor.Opcion => $"\"{def.Enumerado}.{v}\"",
                    TipoValor.Enlace => Atributo(EnlaceFinal(v, doc.Ruta)),
                    _ => Atributo(v),
                });
            }
            if (b.Tipo == "Imagen" && string.IsNullOrEmpty(b.Prop("Path"))) abre.Append($" Path=\"{ImagenPendiente}\"");
            if (b.Tipo == "Boton" && string.IsNullOrEmpty(b.Prop("Enlace")) && seccion.Recorrer().Any(x => EsCampo(x.Tipo)))
            {
                usaEnviar = true;
                abre.Append(" Click=\"@Enviar\"");
            }
            if (Estilo(b, padre) is { } estilo) abre.Append($" Style=\"{estilo}\"");

            if (b.Hijos.Count == 0) { L(abre + " />", n, b.Id); return; }
            L(abre + ">", n, b.Id);
            foreach (var h in b.Hijos) Pintar(h, n + 1, b, seccion);
            L($"</{componente}>", n, b.Id);
        }

        void Campo(Bloque b, int n, string componente, string tipo, string extra)
        {
            var dato = Dato(b, tipo);
            L($"<RadzenFormField Text={Atributo(b.Prop("Text") ?? "")} Component=\"{dato}\">", n, b.Id);
            L($"<{componente} @bind-Value=\"datos.{dato}\" Name=\"{dato}\"{extra} />", n + 1, b.Id);
            L("</RadzenFormField>", n, b.Id);
        }
    }

    public static string EstiloLinea(Bloque b) =>
        $"border: 0; border-top: 1px solid {b.Estilos.GetValueOrDefault("color", "var(--rz-base-300)")}; width: 100%; margin: 0";
}
