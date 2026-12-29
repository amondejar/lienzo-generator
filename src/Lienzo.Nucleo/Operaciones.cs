using System.Text.Json.Serialization;

namespace Lienzo.Nucleo;

/// <summary>
/// La única forma de cambiar un documento. El lienzo, el panel y el teclado crean operaciones,
/// y la IA propone esta misma lista en JSON.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "op")]
[JsonDerivedType(typeof(Insertar), "insertar")]
[JsonDerivedType(typeof(Mover), "mover")]
[JsonDerivedType(typeof(Eliminar), "eliminar")]
[JsonDerivedType(typeof(CambiarPropiedad), "propiedad")]
[JsonDerivedType(typeof(CambiarEstilo), "estilo")]
[JsonDerivedType(typeof(CambiarPagina), "pagina")]
public abstract record Operacion;

/// <param name="Posicion">Lugar entre los hijos del padre; null para ponerlo al final.</param>
public sealed record Insertar(string PadreId, Bloque Bloque, int? Posicion = null) : Operacion;
/// <param name="Posicion">Lugar en el destino, contado con el bloque ya retirado de su sitio.</param>
public sealed record Mover(string Id, string PadreId, int Posicion) : Operacion;
public sealed record Eliminar(string Id) : Operacion;
/// <param name="Valor">null para volver al valor por defecto.</param>
public sealed record CambiarPropiedad(string Id, string Propiedad, string? Valor) : Operacion;
public sealed record CambiarEstilo(string Id, string Propiedad, string? Valor) : Operacion;
public sealed record CambiarPagina(string? Nombre = null, string? Titulo = null, string? Descripcion = null, string? Ruta = null, string? Tema = null) : Operacion;

public sealed class OperacionInvalida(string mensaje) : Exception(mensaje);

public static class Motor
{
    const int MaxBloques = 2000, MaxNiveles = 20;

    public static Documento Aplicar(Documento doc, Operacion op) => op switch
    {
        Insertar i => Insertar(doc, i.PadreId, i.Bloque, i.Posicion),
        Mover m => Mover(doc, m),
        Eliminar e => doc with { Raiz = Quitar(doc.Raiz, e.Id) },
        CambiarPropiedad c => Cambiar(doc, c.Id, c.Propiedad, c.Valor, estilo: false),
        CambiarEstilo c => Cambiar(doc, c.Id, c.Propiedad, c.Valor, estilo: true),
        CambiarPagina p => Pagina(doc, p),
        _ => throw new OperacionInvalida("Operación desconocida."),
    };

    static Documento Insertar(Documento doc, string padreId, Bloque nuevo, int? posicion)
    {
        var padre = Exigir(doc, padreId);
        if (!Catalogo.Acepta(padre.Tipo, nuevo.Tipo))
            throw new OperacionInvalida($"{Nombre(nuevo.Tipo)} no puede ir dentro de {Nombre(padre.Tipo)}.");
        ValidarArbol(nuevo);
        var usados = doc.Raiz.Recorrer().Select(b => b.Id).ToHashSet();
        if (nuevo.Recorrer().Any(b => !usados.Add(b.Id))) throw new OperacionInvalida("Hay identificadores de bloque repetidos.");
        if (usados.Count > MaxBloques) throw new OperacionInvalida($"La página ha llegado al máximo de {MaxBloques} bloques.");
        var pos = Math.Clamp(posicion ?? padre.Hijos.Count, 0, padre.Hijos.Count);
        var raiz = doc.Raiz.Reemplazar(padreId, p => p with { Hijos = p.Hijos.Insert(pos, nuevo) });
        if (Niveles(raiz) > MaxNiveles) throw new OperacionInvalida("Hay demasiados bloques unos dentro de otros.");
        return doc with { Raiz = raiz };
    }

    static Documento Mover(Documento doc, Mover m)
    {
        var bloque = Exigir(doc, m.Id);
        if (bloque.Buscar(m.PadreId) is not null) throw new OperacionInvalida("Un bloque no puede ir dentro de sí mismo.");
        return Insertar(doc with { Raiz = Quitar(doc.Raiz, m.Id) }, m.PadreId, bloque, m.Posicion);
    }

    static Bloque Quitar(Bloque raiz, string id)
    {
        var padre = raiz.PadreDe(id) ?? throw new OperacionInvalida("Ese bloque ya no existe o no se puede quitar.");
        return raiz.Reemplazar(padre.Id, p => p with { Hijos = p.Hijos.RemoveAll(h => h.Id == id) });
    }

    static Documento Cambiar(Documento doc, string id, string nombre, string? valor, bool estilo)
    {
        var bloque = Exigir(doc, id);
        ValidarValor(bloque.Tipo, nombre, valor, estilo);
        return doc with
        {
            Raiz = doc.Raiz.Reemplazar(id, b => estilo
                ? b with { Estilos = valor is null ? b.Estilos.Remove(nombre) : b.Estilos.SetItem(nombre, valor) }
                : b with { Props = valor is null ? b.Props.Remove(nombre) : b.Props.SetItem(nombre, valor) })
        };
    }

    static Documento Pagina(Documento doc, CambiarPagina p)
    {
        if (p.Nombre is { } nombre && (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 80)) throw new OperacionInvalida("El nombre debe tener entre 1 y 80 caracteres.");
        if (p.Titulo?.Length > 200 || p.Descripcion?.Length > 500) throw new OperacionInvalida("El título o la descripción son demasiado largos.");
        if (p.Ruta is { } ruta && !Catalogo.RutaValida(ruta)) throw new OperacionInvalida("La ruta empieza por / y usa minúsculas, números y guiones. Por ejemplo: /contacto.");
        if (p.Tema is { } tema && Catalogo.Temas.All(t => t.Valor != tema)) throw new OperacionInvalida("Ese tema no existe.");
        return doc with
        {
            Nombre = p.Nombre?.Trim() ?? doc.Nombre, Titulo = p.Titulo ?? doc.Titulo, Descripcion = p.Descripcion ?? doc.Descripcion,
            Ruta = p.Ruta ?? doc.Ruta, Tema = p.Tema ?? doc.Tema,
        };
    }

    /// <summary>Comprueba un documento entero, por ejemplo al abrirlo desde disco.</summary>
    public static void Validar(Documento doc)
    {
        if (doc.Version != 1) throw new OperacionInvalida($"El proyecto usa la versión {doc.Version}, que este programa no conoce.");
        if (doc.Raiz is not { Id: Documento.IdRaiz, Tipo: Documento.TipoRaiz, Hijos: not null }) throw new OperacionInvalida("El proyecto no tiene una página válida.");
        if (doc.Nombre is null || doc.Titulo is null || doc.Descripcion is null || doc.Ruta is null || doc.Tema is null) throw new OperacionInvalida("Faltan datos de la página.");
        Pagina(doc, new CambiarPagina(doc.Nombre, doc.Titulo, doc.Descripcion, doc.Ruta, doc.Tema));
        var vacio = doc with { Raiz = doc.Raiz with { Hijos = [] } };
        foreach (var hijo in doc.Raiz.Hijos) vacio = Insertar(vacio, Documento.IdRaiz, hijo, null);
    }

    static void ValidarArbol(Bloque b, int nivel = 0)
    {
        if (nivel > MaxNiveles) throw new OperacionInvalida("Hay demasiados bloques unos dentro de otros.");
        if (b is not { Id: not null, Tipo: not null, Props: not null, Estilos: not null, Hijos: not null }) throw new OperacionInvalida("Hay un bloque incompleto.");
        if (b.Id.Length is 0 or > 40 || !b.Id.All(char.IsAsciiLetterOrDigit)) throw new OperacionInvalida("Hay un identificador de bloque no válido.");
        foreach (var (n, v) in b.Props) ValidarValor(b.Tipo, n, v, estilo: false);
        foreach (var (n, v) in b.Estilos) ValidarValor(b.Tipo, n, v, estilo: true);
        foreach (var h in b.Hijos)
        {
            if (h?.Tipo is null || !Catalogo.Acepta(b.Tipo, h.Tipo)) throw new OperacionInvalida($"{Nombre(h?.Tipo ?? "?")} no puede ir dentro de {Nombre(b.Tipo)}.");
            ValidarArbol(h, nivel + 1);
        }
    }

    static void ValidarValor(string tipo, string nombre, string? valor, bool estilo)
    {
        var def = Catalogo.Buscar(tipo) ?? throw new OperacionInvalida($"No existe el bloque «{tipo}».");
        var dv = (estilo ? def.Estilos : def.Props).FirstOrDefault(d => d.Nombre == nombre)
            ?? throw new OperacionInvalida($"{def.Nombre} no tiene «{nombre}».");
        if (valor is not null && Catalogo.Validar(dv, valor) is { } motivo) throw new OperacionInvalida($"{dv.Etiqueta}: {motivo}");
    }

    static Bloque Exigir(Documento doc, string id) => doc.Raiz.Buscar(id) ?? throw new OperacionInvalida("Ese bloque ya no existe.");
    static int Niveles(Bloque b) => 1 + (b.Hijos.Count == 0 ? 0 : b.Hijos.Max(Niveles));
    static string Nombre(string tipo) => Catalogo.Buscar(tipo)?.Nombre ?? tipo;
}
