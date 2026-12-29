using System.Collections.Immutable;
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
[JsonDerivedType(typeof(CambiarWeb), "web")]
public abstract record Operacion;

/// <param name="Posicion">Lugar entre los hijos del padre; null para ponerlo al final.</param>
public sealed record Insertar(string PadreId, Bloque Bloque, int? Posicion = null) : Operacion;
/// <param name="Posicion">Lugar en el destino, contado con el bloque ya retirado de su sitio.</param>
public sealed record Mover(string Id, string PadreId, int Posicion) : Operacion;
public sealed record Eliminar(string Id) : Operacion;
/// <param name="Valor">null para volver al valor por defecto.</param>
public sealed record CambiarPropiedad(string Id, string Propiedad, string? Valor) : Operacion;
public sealed record CambiarEstilo(string Id, string Propiedad, string? Valor) : Operacion;
/// <summary>Lo que es de toda la web. Lo de cada página (título, dirección…) son propiedades de su bloque.</summary>
public sealed record CambiarWeb(string? Nombre = null, string? Tema = null) : Operacion;

public sealed class OperacionInvalida(string mensaje) : Exception(mensaje);

public static class Motor
{
    const int MaxBloques = 5000, MaxNiveles = 24, MaxPaginas = 100;

    public static Documento Aplicar(Documento doc, Operacion op)
    {
        var nuevo = Hacer(doc, op);
        // Solo estos cambios pueden dejar dos páginas con la misma dirección, o ninguna.
        if (op is Nucleo.Insertar or Nucleo.Mover or Eliminar || op is CambiarPropiedad { Propiedad: "Ruta" }) ExigirPaginas(nuevo);
        return nuevo;
    }

    static Documento Hacer(Documento doc, Operacion op) => op switch
    {
        Insertar i => Insertar(doc, i.PadreId, i.Bloque, i.Posicion),
        Mover m => Mover(doc, m),
        Eliminar e => doc with { Raiz = Quitar(doc, e.Id) },
        CambiarPropiedad c => Cambiar(doc, c.Id, c.Propiedad, c.Valor, estilo: false),
        CambiarEstilo c => Cambiar(doc, c.Id, c.Propiedad, c.Valor, estilo: true),
        CambiarWeb w => Web(doc, w),
        _ => throw new OperacionInvalida("Operación desconocida."),
    };

    static Documento Insertar(Documento doc, string padreId, Bloque nuevo, int? posicion)
    {
        var padre = Exigir(doc, padreId);
        if (!Catalogo.Acepta(padre.Tipo, nuevo.Tipo))
            throw new OperacionInvalida($"{Nombre(nuevo.Tipo)} no puede ir dentro de {Nombre(padre.Tipo)}.");
        ValidarArbol(nuevo, [.. doc.Ancestros(padreId).Append(padre).Select(b => b.Tipo)]);
        var usados = doc.Raiz.Recorrer().Select(b => b.Id).ToHashSet();
        if (nuevo.Recorrer().Any(b => !usados.Add(b.Id))) throw new OperacionInvalida("Hay identificadores de bloque repetidos.");
        if (usados.Count > MaxBloques) throw new OperacionInvalida($"La web ha llegado al máximo de {MaxBloques} bloques.");
        // Las páginas van siempre entre la cabecera y el pie.
        var (min, max) = padre.Tipo == Documento.TipoRaiz ? (1, padre.Hijos.Count - 1) : (0, padre.Hijos.Count);
        var pos = Math.Clamp(posicion ?? max, min, max);
        var raiz = doc.Raiz.Reemplazar(padreId, p => p with { Hijos = p.Hijos.Insert(pos, nuevo) });
        if (Niveles(raiz) > MaxNiveles) throw new OperacionInvalida("Hay demasiados bloques unos dentro de otros.");
        return doc with { Raiz = raiz };
    }

    static Documento Mover(Documento doc, Mover m)
    {
        var bloque = Exigir(doc, m.Id);
        if (bloque.Buscar(m.PadreId) is not null) throw new OperacionInvalida("Un bloque no puede ir dentro de sí mismo.");
        return Insertar(doc with { Raiz = Quitar(doc, m.Id) }, m.PadreId, bloque, m.Posicion);
    }

    static Bloque Quitar(Documento doc, string id)
    {
        if (id is Documento.IdCabecera or Documento.IdPie) throw new OperacionInvalida("La cabecera y el pie no se quitan: se vacían.");
        var padre = doc.Raiz.PadreDe(id) ?? throw new OperacionInvalida("Ese bloque ya no existe o no se puede quitar.");
        return doc.Raiz.Reemplazar(padre.Id, p => p with { Hijos = p.Hijos.RemoveAll(h => h.Id == id) });
    }

    static Documento Cambiar(Documento doc, string id, string nombre, string? valor, bool estilo)
    {
        var bloque = Exigir(doc, id);
        ValidarValor(bloque.Tipo, nombre, valor, estilo);
        if (valor is null && bloque.Tipo == Documento.Pagina && nombre == "Ruta") throw new OperacionInvalida("Una página necesita una dirección.");
        return doc with
        {
            Raiz = doc.Raiz.Reemplazar(id, b => estilo
                ? b with { Estilos = valor is null ? b.Estilos.Remove(nombre) : b.Estilos.SetItem(nombre, valor) }
                : b with { Props = valor is null ? b.Props.Remove(nombre) : b.Props.SetItem(nombre, valor) })
        };
    }

    static Documento Web(Documento doc, CambiarWeb w)
    {
        if (w.Nombre is { } nombre && (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 80)) throw new OperacionInvalida("El nombre debe tener entre 1 y 80 caracteres.");
        if (w.Tema is { } tema && Catalogo.Temas.All(t => t.Valor != tema)) throw new OperacionInvalida("Ese tema no existe.");
        return doc with { Nombre = w.Nombre?.Trim() ?? doc.Nombre, Tema = w.Tema ?? doc.Tema };
    }

    static void ExigirPaginas(Documento doc)
    {
        var paginas = doc.Paginas.ToList();
        if (paginas.Count == 0) throw new OperacionInvalida("Una web necesita al menos una página.");
        if (paginas.Count > MaxPaginas) throw new OperacionInvalida($"El máximo es de {MaxPaginas} páginas.");
        if (paginas.FirstOrDefault(p => string.IsNullOrEmpty(p.Prop("Ruta"))) is not null) throw new OperacionInvalida("Una página necesita una dirección (Ruta).");
        if (paginas.GroupBy(p => p.Prop("Ruta")).FirstOrDefault(g => g.Count() > 1) is { } repetida) throw new OperacionInvalida($"Ya hay una página en {repetida.Key}.");
    }

    /// <summary>Comprueba un documento entero, por ejemplo al abrirlo desde disco.</summary>
    public static void Validar(Documento doc)
    {
        if (doc.Version != Documento.VersionActual) throw new OperacionInvalida($"El proyecto usa la versión {doc.Version}, que este programa no conoce.");
        if (doc.Raiz is not { Id: Documento.IdRaiz, Tipo: Documento.TipoRaiz, Hijos.Count: >= 3 } raiz || raiz.Hijos.Any(h => h?.Hijos is null)
            || raiz.Hijos[0] is not { Id: Documento.IdCabecera, Tipo: Documento.Cabecera } || raiz.Hijos[^1] is not { Id: Documento.IdPie, Tipo: Documento.Pie })
            throw new OperacionInvalida("El proyecto no tiene páginas válidas.");
        if (doc.Nombre is null || doc.Tema is null) throw new OperacionInvalida("Faltan datos de la web.");
        Web(doc, new CambiarWeb(doc.Nombre, doc.Tema));
        var copia = doc with { Raiz = raiz with { Hijos = [raiz.Hijos[0] with { Hijos = [] }, raiz.Hijos[^1] with { Hijos = [] }] } };
        foreach (var zona in new[] { raiz.Hijos[0], raiz.Hijos[^1] })
            foreach (var hijo in zona.Hijos) copia = Insertar(copia, zona.Id, hijo, null);
        foreach (var pagina in raiz.Hijos.Skip(1).SkipLast(1)) copia = Insertar(copia, Documento.IdRaiz, pagina, null);
        ExigirPaginas(copia);
    }

    static void ValidarArbol(Bloque b, ImmutableList<string> alrededor)
    {
        if (alrededor.Count > MaxNiveles) throw new OperacionInvalida("Hay demasiados bloques unos dentro de otros.");
        if (b is not { Id: not null, Tipo: not null, Props: not null, Estilos: not null, Hijos: not null }) throw new OperacionInvalida("Hay un bloque incompleto.");
        if (b.Id.Length is 0 or > 40 || !b.Id.All(char.IsAsciiLetterOrDigit)) throw new OperacionInvalida("Hay un identificador de bloque no válido.");
        if (Catalogo.Buscar(b.Tipo) is null) throw new OperacionInvalida($"No existe el bloque «{b.Tipo}».");
        if (Catalogo.Impedimento(b.Tipo, alrededor) is { } motivo) throw new OperacionInvalida(motivo);
        foreach (var (n, v) in b.Props) ValidarValor(b.Tipo, n, v, estilo: false);
        foreach (var (n, v) in b.Estilos) ValidarValor(b.Tipo, n, v, estilo: true);
        var dentro = alrededor.Add(b.Tipo);
        foreach (var h in b.Hijos)
        {
            if (h?.Tipo is null || !Catalogo.Acepta(b.Tipo, h.Tipo)) throw new OperacionInvalida($"{Nombre(h?.Tipo ?? "?")} no puede ir dentro de {Nombre(b.Tipo)}.");
            ValidarArbol(h, dentro);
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
