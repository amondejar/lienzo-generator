using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Lienzo.Nucleo;

/// <summary>Un elemento de la página. Es inmutable: cada cambio crea un árbol nuevo que comparte lo que no cambió.</summary>
public sealed record Bloque(
    string Id,
    string Tipo,
    ImmutableDictionary<string, string> Props,
    ImmutableDictionary<string, string> Estilos,
    ImmutableList<Bloque> Hijos)
{
    public static string NuevoId() => Guid.NewGuid().ToString("N")[..10];

    public static Bloque Crear(
        string tipo,
        IEnumerable<(string, string)>? props = null,
        IEnumerable<(string, string)>? estilos = null,
        params Bloque[] hijos) => new(
            NuevoId(), tipo,
            (props ?? []).ToImmutableDictionary(p => p.Item1, p => p.Item2),
            (estilos ?? []).ToImmutableDictionary(p => p.Item1, p => p.Item2),
            [.. hijos]);

    public string? Prop(string nombre) => Props.GetValueOrDefault(nombre);

    public Bloque? Buscar(string id)
    {
        if (Id == id) return this;
        foreach (var h in Hijos)
            if (h.Buscar(id) is { } encontrado) return encontrado;
        return null;
    }

    public Bloque? PadreDe(string id)
    {
        foreach (var h in Hijos)
        {
            if (h.Id == id) return this;
            if (h.PadreDe(id) is { } padre) return padre;
        }
        return null;
    }

    public Bloque Reemplazar(string id, Func<Bloque, Bloque> cambio)
    {
        if (Id == id) return cambio(this);
        for (var i = 0; i < Hijos.Count; i++)
        {
            var nuevo = Hijos[i].Reemplazar(id, cambio);
            if (!ReferenceEquals(nuevo, Hijos[i])) return this with { Hijos = Hijos.SetItem(i, nuevo) };
        }
        return this;
    }

    public Bloque Clonar() => this with { Id = NuevoId(), Hijos = [.. Hijos.Select(h => h.Clonar())] };

    public IEnumerable<Bloque> Recorrer() => Hijos.SelectMany(h => h.Recorrer()).Prepend(this);
}

/// <summary>
/// Una web de Lienzo. Todo está en un solo árbol: la raíz contiene la cabecera, las páginas y el pie, en ese orden.
/// Así las mismas operaciones sirven para un botón y para una página entera.
/// </summary>
public sealed record Documento(int Version, string Nombre, string Tema, Bloque Raiz)
{
    public const int VersionActual = 2;
    public const string IdRaiz = "raiz", TipoRaiz = "Web";
    public const string Cabecera = "Cabecera", Pie = "Pie", Pagina = "Pagina";
    public const string IdCabecera = "cabecera", IdPie = "pie";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [JsonIgnore] public IEnumerable<Bloque> Paginas => Raiz.Hijos.Where(h => h.Tipo == Pagina);
    [JsonIgnore] public Bloque ZonaCabecera => Raiz.Hijos[0];
    [JsonIgnore] public Bloque ZonaPie => Raiz.Hijos[^1];

    /// <summary>La página, la cabecera o el pie donde está un bloque (o él mismo, si es una de esas zonas).</summary>
    public Bloque? ZonaDe(string id) => Raiz.Hijos.FirstOrDefault(z => z.Buscar(id) is not null);

    public Bloque? PaginaConRuta(string ruta) => Paginas.FirstOrDefault(p => p.Prop("Ruta") == ruta);

    /// <summary>Lo que rodea a un bloque, de fuera adentro, sin contarlo a él.</summary>
    public IReadOnlyList<Bloque> Ancestros(string id)
    {
        var lista = new List<Bloque>();
        for (var b = Raiz.PadreDe(id); b is not null; b = Raiz.PadreDe(b.Id)) lista.Insert(0, b);
        return lista;
    }

    public static Bloque NuevaPagina(string titulo, string ruta, params IEnumerable<Bloque> secciones) =>
        Bloque.Crear(Pagina, [("Titulo", titulo), ("Descripcion", ""), ("Ruta", ruta)], null, [.. secciones]);

    static Bloque Zona(string id, string tipo) => new(id, tipo, ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, string>.Empty, []);

    public static Documento Vacio(string nombre) => Con(nombre, "humanistic", [], [NuevaPagina(nombre, "/")], []);

    public static Documento Con(string nombre, string tema, IEnumerable<Bloque> cabecera, IEnumerable<Bloque> paginas, IEnumerable<Bloque> pie) =>
        new(VersionActual, nombre, tema, Zona(IdRaiz, TipoRaiz) with
        {
            Hijos = [Zona(IdCabecera, Cabecera) with { Hijos = [.. cabecera] }, .. paginas, Zona(IdPie, Pie) with { Hijos = [.. pie] }],
        });
}

/// <summary>Abre los proyectos de versiones anteriores. Nunca escribe: el archivo cambia cuando la persona guarda algo.</summary>
public static class Conversor
{
    /// <summary>De la 0.1 (una página, con los campos sueltos en su sección) a la 0.2.</summary>
    public static Documento Leer(byte[] json)
    {
        var nodo = JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Vacío.");
        if ((int?)nodo["version"] != 1) return nodo.Deserialize<Documento>(Documento.Json) ?? throw new JsonException("Vacío.");
        var raiz = nodo["raiz"].Deserialize<Bloque>(Documento.Json) ?? throw new JsonException("Sin página.");
        string Dato(string nombre) => (string?)nodo[nombre] ?? "";
        var pagina = Documento.NuevaPagina(Dato("titulo"), Dato("ruta") is { Length: > 0 } r ? r : "/", raiz.Hijos.Select(Convertir));
        pagina = pagina with { Props = pagina.Props.SetItem("Descripcion", Dato("descripcion")) };
        return Documento.Con(Dato("nombre"), Dato("tema"), [], [pagina], []);
    }

    static Bloque Convertir(Bloque seccion)
    {
        // Un aviso ya no se puede cerrar: haría falta una conexión permanente.
        static Bloque SinCerrar(Bloque b) => b with { Props = b.Tipo == "Aviso" ? b.Props.Remove("AllowClose") : b.Props, Hijos = [.. b.Hijos.Select(SinCerrar)] };
        seccion = SinCerrar(seccion);
        if (!seccion.Recorrer().Any(b => Catalogo.EsCampo(b.Tipo))) return seccion;
        // Antes la sección hacía de formulario; ahora es un bloque, con la misma separación para que se vea igual.
        var props = new[] { "Gap", "AlignItems" }.Where(seccion.Props.ContainsKey).Select(n => (n, seccion.Props[n]));
        return seccion with { Hijos = [Bloque.Crear("Formulario", props, null, [.. seccion.Hijos])] };
    }
}
