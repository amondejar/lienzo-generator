using System.Collections.Immutable;
using System.Text.Json;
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

/// <summary>Un proyecto de Lienzo. En la fase 1 contiene una sola página.</summary>
public sealed record Documento(
    int Version,
    string Nombre,
    string Titulo,
    string Descripcion,
    string Ruta,
    string Tema,
    Bloque Raiz)
{
    public const string IdRaiz = "raiz";
    public const string TipoRaiz = "Pagina";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static Documento Vacio(string nombre) => new(1, nombre, nombre, "", "/", "humanistic",
        new Bloque(IdRaiz, TipoRaiz, ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, string>.Empty, []));
}
