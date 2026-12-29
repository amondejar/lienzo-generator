using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lienzo.Nucleo;

/// <summary>Cambios que sugiere una IA. No tocan el documento hasta que la persona los acepta.</summary>
/// <param name="Resultado">Cómo quedaría la página.</param>
/// <param name="Tocados">Bloques nuevos o cambiados, para señalarlos en el lienzo.</param>
/// <param name="Cambios">Lo mismo, contado en palabras.</param>
public sealed record Propuesta(
    string Id, string Autor, string Resumen, Documento Resultado,
    ImmutableHashSet<string> Tocados, ImmutableList<string> Cambios);

public enum EstadoPropuesta { Pendiente, Aceptada, Descartada, Sustituida }

/// <summary>
/// Convierte el JSON que escribe una IA en operaciones. Perdona lo que no cambia el significado
/// (identificadores que faltan, números sin comillas, el orden de los campos); de lo demás se encarga el motor.
/// </summary>
public static class LectorOperaciones
{
    public const int Maximo = 300;

    public static List<Operacion> Leer(IEnumerable<JsonNode?> operaciones)
    {
        var lista = new List<Operacion>();
        // Los nombres que la IA pone a sus bloques («nuevo1») se cambian por identificadores propios, para que nunca choquen.
        var propios = new Dictionary<string, string>();
        foreach (var nodo in operaciones)
        {
            var n = lista.Count + 1;
            if (n > Maximo) throw new OperacionInvalida($"Son demasiadas operaciones: el máximo es {Maximo}.");
            if (nodo is not JsonObject o) throw new OperacionInvalida($"Operación {n}: debe ser un objeto JSON.");
            try { lista.Add(Una(o, propios)); }
            catch (OperacionInvalida e) { throw new OperacionInvalida($"Operación {n}: {e.Message}"); }
        }
        return lista.Count > 0 ? lista : throw new OperacionInvalida("No hay ninguna operación.");
    }

    static Operacion Una(JsonObject o, Dictionary<string, string> propios) => Texto(o, "op") switch
    {
        "insertar" => new Insertar(Ref(o, "padreId", propios), LeerBloque(o["bloque"], 0, propios), Entero(o, "posicion")),
        "mover" => new Mover(Ref(o, "id", propios), Ref(o, "padreId", propios), Entero(o, "posicion") ?? int.MaxValue),
        "eliminar" => new Eliminar(Ref(o, "id", propios)),
        "propiedad" => new CambiarPropiedad(Ref(o, "id", propios), Exigir(o, "propiedad"), Texto(o, "valor")),
        "estilo" => new CambiarEstilo(Ref(o, "id", propios), Exigir(o, "propiedad"), Texto(o, "valor")),
        "pagina" => new CambiarPagina(Texto(o, "nombre"), Texto(o, "titulo"), Texto(o, "descripcion"), Texto(o, "ruta"), Texto(o, "tema")),
        var otra => throw new OperacionInvalida($"«op» debe ser insertar, mover, eliminar, propiedad, estilo o pagina, no «{otra}»."),
    };

    static Bloque LeerBloque(JsonNode? nodo, int nivel, Dictionary<string, string> propios)
    {
        if (nivel > 20) throw new OperacionInvalida("Hay demasiados bloques unos dentro de otros.");
        if (nodo is not JsonObject o) throw new OperacionInvalida("Falta «bloque» o no es un objeto.");
        var hijos = o["hijos"] switch
        {
            null => [],
            JsonArray a => a.Select(h => LeerBloque(h, nivel + 1, propios)).ToImmutableList(),
            _ => throw new OperacionInvalida("«hijos» debe ser una lista."),
        };
        var id = Bloque.NuevoId();
        if (Texto(o, "id") is { Length: > 0 } suyo && !propios.TryAdd(suyo, id)) throw new OperacionInvalida($"El id «{suyo}» está repetido.");
        return new Bloque(id, Exigir(o, "tipo"), Mapa(o, "props"), Mapa(o, "estilos"), hijos);
    }

    static ImmutableDictionary<string, string> Mapa(JsonObject o, string nombre)
    {
        if (o[nombre] is null) return ImmutableDictionary<string, string>.Empty;
        if (o[nombre] is not JsonObject mapa) throw new OperacionInvalida($"«{nombre}» debe ser un objeto con pares de nombre y valor.");
        var b = ImmutableDictionary.CreateBuilder<string, string>();
        foreach (var (clave, _) in mapa) if (Texto(mapa, clave) is { } v) b[clave] = v;
        return b.ToImmutable();
    }

    static string? Texto(JsonObject o, string nombre) => o[nombre] switch
    {
        null => null,
        JsonValue v => v.GetValueKind() switch
        {
            JsonValueKind.String => v.GetValue<string>(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => v.ToJsonString(),
        },
        _ => throw new OperacionInvalida($"«{nombre}» debe ser un texto."),
    };

    static string Exigir(JsonObject o, string nombre) => Texto(o, nombre) is { Length: > 0 } t ? t : throw new OperacionInvalida($"Falta «{nombre}».");

    static string Ref(JsonObject o, string nombre, Dictionary<string, string> propios) => Exigir(o, nombre) is var id ? propios.GetValueOrDefault(id, id) : id;

    static int? Entero(JsonObject o, string nombre) => Texto(o, nombre) is not { } t ? null
        : int.TryParse(t, out var n) ? n : throw new OperacionInvalida($"«{nombre}» debe ser un número entero.");
}

/// <summary>Cuenta en palabras lo que hace cada operación, para poder decidir sin leer JSON.</summary>
static class Relato
{
    public static string De(Operacion op, Documento antes) => op switch
    {
        Insertar i => $"Añade {Bloque(i.Bloque)}",
        Mover m => $"Mueve {Bloque(antes, m.Id)}",
        Eliminar e => $"Quita {Bloque(antes, e.Id)}",
        CambiarPropiedad c => Valor(antes, c.Id, c.Propiedad, c.Valor, estilo: false),
        CambiarEstilo c => Valor(antes, c.Id, c.Propiedad, c.Valor, estilo: true),
        CambiarPagina p => "Cambia " + string.Join(", ", new[]
        {
            p.Nombre is null ? null : "el nombre del proyecto", p.Titulo is null ? null : "el título de la pestaña",
            p.Descripcion is null ? null : "la descripción para buscadores", p.Ruta is null ? null : "la ruta",
            p.Tema is null ? null : $"el tema a {Catalogo.Temas.FirstOrDefault(t => t.Valor == p.Tema)?.Nombre}",
        }.OfType<string>()),
        _ => "Otro cambio",
    };

    static string Valor(Documento doc, string id, string nombre, string? valor, bool estilo)
    {
        var bloque = doc.Raiz.Buscar(id);
        var def = bloque is null ? null : (estilo ? Catalogo.De(bloque).Estilos : Catalogo.De(bloque).Props).FirstOrDefault(d => d.Nombre == nombre);
        var legible = valor is null ? "por defecto"
            : (def?.Opciones?.FirstOrDefault(o => o.Valor == valor) ?? (def?.Tipo == TipoValor.Color ? Catalogo.ColoresTema.FirstOrDefault(c => c.Valor == valor) : null))?.Nombre
            ?? (def?.Tipo == TipoValor.SiNo ? valor == "true" ? "Sí" : "No" : $"«{Corto(valor)}»");
        return $"{def?.Etiqueta ?? nombre} de {Bloque(doc, id)}: {legible}";
    }

    static string Bloque(Documento doc, string id) => doc.Raiz.Buscar(id) is { } b ? Bloque(b) : "un bloque";

    public static string Bloque(Bloque b)
    {
        var texto = b.Prop("Text") ?? b.Recorrer().FirstOrDefault(h => h.Tipo == "Titulo")?.Prop("Text");
        var nombre = Catalogo.Buscar(b.Tipo)?.Nombre ?? b.Tipo;
        return string.IsNullOrWhiteSpace(texto) ? nombre : $"{nombre} «{Corto(texto)}»";
    }

    static string Corto(string t) => t.ReplaceLineEndings(" ") is { Length: > 48 } largo ? largo[..46].TrimEnd() + "…" : t.ReplaceLineEndings(" ");
}
