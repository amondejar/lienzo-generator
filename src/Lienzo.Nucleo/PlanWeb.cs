using System.Collections.Immutable;
using System.Text.Json;

namespace Lienzo.Nucleo;

/// <summary>
/// Un encargo de páginas: qué quiere la persona que tenga su web, dicho con sus datos y sus nombres. Lo escribe otro programa
/// (Stratum, a partir de los permisos de cada servicio) y Lienzo lo convierte en páginas enlazadas entre sí.
/// </summary>
/// <param name="Inicio">Textos para la portada. Solo sustituyen a los de ejemplo: lo que haya escrito la persona se queda.</param>
public sealed record PlanWeb(int Version, PortadaPlan? Inicio = null, ImmutableList<GrupoPlan>? Grupos = null)
{
    public static PlanWeb Leer(byte[] json)
    {
        PlanWeb? p;
        try { p = JsonSerializer.Deserialize<PlanWeb>(json, Documento.Json); }
        catch (JsonException e) { throw new OperacionInvalida($"El plan de páginas no se puede leer{(e.LineNumber is { } l ? $": mira la línea {l + 1}" : "")}."); }
        if (p is null || p.Version != 1) throw new OperacionInvalida("Este plan de páginas es de otra versión: actualiza Lienzo.");
        foreach (var g in p.Grupos ?? [])
            if (g is null || string.IsNullOrWhiteSpace(g.Datos) || string.IsNullOrWhiteSpace(g.Titulo)) throw new OperacionInvalida("Cada grupo del plan necesita «datos» y «titulo».");
        return p;
    }
}

/// <param name="Boton">El grupo al que lleva el botón principal: a crear uno, si se puede, o a su lista.</param>
public sealed record PortadaPlan(string? Titulo = null, string? Texto = null, string? Boton = null);

/// <summary>Las páginas de una entidad: su lista, la de cada elemento y la de crear uno.</summary>
/// <param name="Datos">«Servicio.Entidad».</param>
/// <param name="Titulo">El de la lista, y el de su enlace en el menú: «Mis reservas».</param>
/// <param name="Detalle">El de la página de un elemento. Sin él, el dato que lo nombra.</param>
/// <param name="Crear">El de la página de crear uno («Reservar»). Sin él, no se hace.</param>
/// <param name="Cambiar">En la página de un elemento, un formulario para cambiarlo. Su título.</param>
/// <param name="Tarjeta">Los datos de cada elemento de la lista, el primero como título.</param>
/// <param name="Ocultos">Datos que no se enseñan ni se piden.</param>
/// <param name="Operaciones">Las que se ofrecen en la página de un elemento. Sin decirlo, todas las que no piden datos.</param>
/// <param name="Antes">Otro grupo que hace falta haber rellenado antes de crear uno de este.</param>
public sealed record GrupoPlan(string Datos, string Titulo, string? Detalle = null, string? Crear = null, string? Cambiar = null, string? Vacio = null,
    ImmutableList<string>? Tarjeta = null, ImmutableList<string>? Ocultos = null, bool Menu = true, int Columnas = 3, ImmutableList<string>? Operaciones = null, string? Antes = null, string? AvisoAntes = null);

/// <summary>Cómo está una página, para enseñarlo fuera de Lienzo.</summary>
/// <param name="Nombre">Para leerlo en una lista: el título o, si sale de los datos («{name}»), «Cada pista».</param>
/// <param name="Datos">De qué es cada lista, ficha y formulario: «lista», «ficha», «crear», «cambiar» o una operación.</param>
public sealed record EstadoPagina(string Id, string Nombre, string Titulo, string Ruta, bool SoloSesion, bool EnMenu, IReadOnlyList<UsoDatos> Datos, IReadOnlyList<string> Avisos);
public sealed record UsoDatos(string Datos, string Uso);
public sealed record EstadoWeb(int Version, string Nombre, string Proyecto, IReadOnlyList<EstadoPagina> Paginas);

public static class Encargo
{
    /// <summary>Las operaciones que hacen lo que pide el plan. Lo que ya está hecho se salta.</summary>
    public static IReadOnlyList<Operacion> Operaciones(Documento doc, DatosWeb datos, PlanWeb plan)
    {
        var ops = new List<Operacion>();
        var inicial = doc;
        void Hacer(Operacion op) { doc = Motor.Aplicar(doc, op); ops.Add(op); }
        string Libre(string ruta, string final = "") => new Sesion("x", doc).RutaLibre(ruta, final);

        var rutas = new Dictionary<string, (string Lista, string? Crear)>();
        var pendientes = new List<(GrupoPlan Grupo, string Lista, string Ficha, string? Crear)>();
        // Primero las direcciones de todas: unas enlazan con otras.
        var usadas = new HashSet<string>();
        string Reservar(string ruta, string final = "")
        {
            var libre = Libre(ruta, final);
            for (var i = 2; !usadas.Add(libre); i++) libre = Libre($"{ruta}-{i}", final);
            return libre;
        }
        foreach (var g in plan.Grupos ?? [])
        {
            var e = datos.Buscar(g.Datos) ?? throw new OperacionInvalida($"No hay datos de «{g.Datos}».");
            if (RutaDe(doc, g.Datos, "Lista") is { } hecha) { rutas[g.Datos] = (hecha, RutaDe(doc, g.Datos, "crear")); continue; }
            var lista = Reservar("/" + Sesion.Slug(g.Titulo));
            var crear = g.Crear is null || !e.Acciones!.Contains("crear") ? null : Reservar("/" + Sesion.Slug(g.Crear));
            pendientes.Add((g, lista, Reservar(lista, "/{id}"), crear));
            rutas[g.Datos] = (lista, crear);
        }

        foreach (var (g, lista, ficha, crear) in pendientes)
            foreach (var p in Plantillas.PaginasDelGrupo(datos, g, lista, ficha, crear, g.Antes is not { } a ? null : rutas.TryGetValue(a, out var r) ? r.Crear ?? r.Lista : RutaDe(doc, a, "crear"))) Hacer(new Insertar(Documento.IdRaiz, p));
        foreach (var op in Menu(doc, [.. pendientes.Where(p => p.Grupo.Menu).Select(p => (p.Grupo.Titulo, p.Lista))])) Hacer(op);
        if (plan.Inicio is { } inicio)
        {
            (string, string)? boton = plan.Grupos?.FirstOrDefault(g => g.Datos == inicio.Boton) is { } g && rutas.TryGetValue(g.Datos, out var r)
                ? r.Crear is { } crear ? (g.Crear ?? g.Titulo, crear) : (g.Titulo, r.Lista) : null;
            foreach (var op in Portada(doc, inicio, boton)) Hacer(op);
        }
        Motor.Validar(doc);
        return ReferenceEquals(doc, inicial) ? [] : ops;
    }

    /// <summary>La página que ya tiene la lista de esos datos, o el formulario que los crea.</summary>
    static string? RutaDe(Documento doc, string clave, string que) => doc.Paginas.FirstOrDefault(p => p.Recorrer().Any(b => b.Prop("Datos") == clave
        && (que == "Lista" ? b.Tipo == "Lista" : b.Tipo == "Formulario" && b.Prop("Accion") == que)))?.Prop("Ruta");

    /// <summary>Enlaces nuevos en la cabecera: junto a los que haya, o delante de «Entrar».</summary>
    static IEnumerable<Operacion> Menu(Documento doc, IReadOnlyList<(string Texto, string Ruta)> enlaces)
    {
        var cabecera = doc.ZonaCabecera;
        var puestos = cabecera.Recorrer().Select(b => b.Prop("Path")).ToHashSet();
        var nuevos = enlaces.Where(e => !puestos.Contains(e.Ruta)).Select(e => Plantillas.EnlaceA(e.Texto, e.Ruta)).ToList();
        if (nuevos.Count == 0) yield break;
        var ultimo = cabecera.Recorrer().LastOrDefault(b => b.Tipo == "Enlace");
        if (ultimo is not null && doc.Raiz.PadreDe(ultimo.Id) is { } junto)
        {
            var lugar = junto.Hijos.FindIndex(h => h.Id == ultimo.Id) + 1;
            foreach (var n in nuevos) yield return new Insertar(junto.Id, n, lugar++);
            yield break;
        }
        if (cabecera.Recorrer().FirstOrDefault(b => b.Tipo == "Sesion") is { } entrar && doc.Raiz.PadreDe(entrar.Id) is { Tipo: "Grupo" } fila)
        {
            var menu = Plantillas.GrupoDeMenu(nuevos);
            var lugar = fila.Hijos.FindIndex(h => h.Id == entrar.Id);
            yield return new Insertar(fila.Id, menu, lugar);
            yield return new Mover(entrar.Id, menu.Id, nuevos.Count);
            yield break;
        }
        if (cabecera.Recorrer().LastOrDefault(b => b.Tipo == "Grupo") is { } grupo) yield return new Insertar(grupo.Id, Plantillas.GrupoDeMenu(nuevos));
        else yield return new Insertar(cabecera.Id, Plantillas.SeccionDeMenu(nuevos));
    }

    static IEnumerable<Operacion> Portada(Documento doc, PortadaPlan inicio, (string Texto, string Ruta)? boton)
    {
        if (doc.PaginaConRuta("/") is not { } pagina) yield break;
        var titulo = pagina.Recorrer().FirstOrDefault(b => b.Tipo == "Titulo" && b.Prop("Text") == Plantillas.TituloDeEjemplo);
        var texto = pagina.Recorrer().FirstOrDefault(b => b.Tipo == "Texto" && b.Prop("Text") == Plantillas.TextoDeEjemplo);
        if (titulo is not null && inicio.Titulo is { Length: > 0 } t) yield return new CambiarPropiedad(titulo.Id, "Text", t);
        if (texto is not null && inicio.Texto is { Length: > 0 } x)
        {
            yield return new CambiarPropiedad(texto.Id, "Text", x);
            if (string.IsNullOrWhiteSpace(pagina.Prop("Descripcion"))) yield return new CambiarPropiedad(pagina.Id, "Descripcion", x.Length > 160 ? x[..160] : x);
        }
        // El botón va con la portada de ejemplo. En una que ya es suya, lo pone la persona donde quiera.
        if (boton is { } b && titulo is not null && doc.Raiz.PadreDe(titulo.Id) is { } seccion && !seccion.Recorrer().Any(h => h.Tipo == "Boton")) yield return new Insertar(seccion.Id, Plantillas.BotonA(b.Texto, b.Ruta));
    }

    /// <summary>Cómo llamar a una página en una lista: su título o, si sale de los datos («{name}»), «Cada pista».</summary>
    public static string NombreDe(DatosWeb datos, Bloque pagina)
    {
        var titulo = pagina.Prop("Titulo") ?? "";
        return Huecos.Tiene(titulo) && datos.Buscar(pagina.Recorrer().FirstOrDefault(b => b.Tipo == "Ficha")?.Prop("Datos")) is { } e && e.Nombrada is { Length: > 1 } n
            ? "Cada " + (char.IsUpper(n[1]) ? n : char.ToLowerInvariant(n[0]) + n[1..]) : titulo;
    }

    public static EstadoWeb Estado(Documento doc, DatosWeb datos, string proyecto)
    {
        var menu = doc.ZonaCabecera.Recorrer().Concat(doc.ZonaPie.Recorrer()).SelectMany(b => new[] { b.Prop("Path"), b.Prop("Enlace") }).OfType<string>().Select(e => e.Split('#', '?')[0]).ToHashSet();
        return new(1, doc.Nombre, proyecto, [.. doc.Paginas.Select(p => new EstadoPagina(p.Id, NombreDe(datos, p), p.Prop("Titulo") ?? "", p.Prop("Ruta")!, p.Prop("SoloSesion") == "true", menu.Contains(p.Prop("Ruta")!),
            [.. p.Recorrer().Where(b => b.Tipo is "Lista" or "Ficha" or "Formulario" && b.Prop("Datos") is { Length: > 0 })
                .Select(b => new UsoDatos(b.Prop("Datos")!, b.Tipo == "Formulario" ? b.Prop("Accion") ?? "crear" : b.Tipo.ToLowerInvariant())).Distinct()],
            [.. Revision.Revisar(doc, datos, p).Select(o => o.Mensaje).Distinct().OrderBy(m => m.Contains("buscadores", StringComparison.Ordinal))]))]);
    }
}
