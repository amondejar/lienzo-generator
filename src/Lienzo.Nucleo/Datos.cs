using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lienzo.Nucleo;

/// <summary>
/// Los servicios de los que la web saca sus datos: qué hay, qué se puede hacer y cómo se valida. Es un archivo, datos.json,
/// junto al diseño. Lo escribe otro programa (Stratum) o la persona; Lienzo solo lo lee.
/// </summary>
/// <param name="Sesion">«gateway»: quien entra llega con su token en cada petición, puesto por un gateway. Sin valor: la web no tiene sesión.</param>
public sealed record DatosWeb(int Version, string? Sesion, ImmutableList<ServicioDatos> Servicios)
{
    public const string PorGateway = "gateway";
    public static readonly DatosWeb Ninguno = new(1, null, []);

    public bool ConSesion => Sesion == PorGateway;
    public IEnumerable<(ServicioDatos Servicio, EntidadDatos Entidad)> Entidades => Servicios.SelectMany(s => s.Entidades.Select(e => (s, e)));

    /// <param name="clave">«Servicio.Entidad», por ejemplo Orders.Order.</param>
    public EntidadDatos? Buscar(string? clave) => clave is null ? null : Entidades.FirstOrDefault(x => Clave(x.Servicio, x.Entidad) == clave).Entidad;
    public ServicioDatos? ServicioDe(string? clave) => clave is null ? null : Entidades.FirstOrDefault(x => Clave(x.Servicio, x.Entidad) == clave).Servicio;
    public static string Clave(ServicioDatos s, EntidadDatos e) => $"{s.Nombre}.{e.Nombre}";
    public string ClaveDe(EntidadDatos entidad) => Entidades.Where(x => ReferenceEquals(x.Entidad, entidad)).Select(x => Clave(x.Servicio, x.Entidad)).First();

    public static DatosWeb Leer(byte[] json)
    {
        DatosWeb? d;
        try { d = JsonSerializer.Deserialize<DatosWeb>(json, Documento.Json); }
        catch (JsonException e) { throw new OperacionInvalida(e.LineNumber is { } linea ? $"El archivo de datos no se puede leer: mira la línea {linea + 1}." : "El archivo de datos no se puede leer."); }
        d = d is null ? throw new OperacionInvalida("El archivo de datos está vacío.") : d with { Servicios = [.. (d.Servicios ?? []).Select(s => s is null ? null! : s with { Entidades = [.. (s.Entidades ?? []).Select(e => e is null ? null! : e.Completa())] })] };
        ComprobadorDatos.Comprobar(d);
        return d;
    }
}

public sealed record ServicioDatos(string Nombre, ImmutableList<EntidadDatos> Entidades);

/// <param name="Ruta">Dónde está su API: GET (lista, con page, pageSize, sort y search), GET /id, POST, PUT /id y DELETE /id.</param>
/// <param name="Titulo">El campo que nombra a cada elemento («number»): se enseña en lugar de su identificador.</param>
/// <param name="Publica">Se puede leer sin iniciar sesión.</param>
/// <param name="Acciones">De «crear», «cambiar» y «borrar», las que se ofrecen en la web.</param>
/// <param name="Orden">Campos por los que se puede ordenar.</param>
/// <param name="Roles">Quién puede hacer cada acción u operación, para no enseñar lo que no se puede usar («*»: quien haya entrado). Sin ella, se enseña siempre. Quien lo comprueba de verdad es el servicio.</param>
/// <param name="Filtros">Campos que son un filtro de la lista: ?customerId=…</param>
public sealed record EntidadDatos(
    string Nombre, string? Etiqueta, string? Plural, string Ruta, ImmutableList<CampoDatos> Campos,
    string? Titulo = null, bool Publica = false, ImmutableList<string>? Acciones = null, ImmutableList<OperacionDatos>? Operaciones = null,
    ImmutableList<string>? Orden = null, ImmutableList<string>? Filtros = null, bool Buscar = false, ImmutableDictionary<string, ImmutableList<string>>? Roles = null)
{
    public string Nombrada => Etiqueta ?? Nombre;
    public string EnPlural => Plural ?? Nombrada;
    public CampoDatos? Campo(string? nombre) => nombre is null ? null : Campos.FirstOrDefault(c => c.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase));
    public OperacionDatos? Operacion(string? nombre) => nombre is null ? null : Operaciones!.FirstOrDefault(o => o.Nombre == nombre);
    /// <summary>El campo que mejor nombra a cada elemento.</summary>
    public CampoDatos? CampoTitulo => Campo(Titulo) ?? Campos.FirstOrDefault(c => c.Tipo == TipoDato.Texto);

    /// <summary>Lo que falte, con su valor por defecto: quien escribe el archivo no tiene que poner listas vacías.</summary>
    internal EntidadDatos Completa() => this with
    {
        Campos = [.. (Campos ?? []).Select(c => c is null ? null! : c with { Opciones = c.Opciones ?? [], Ejemplos = c.Ejemplos ?? [] })], Acciones = Acciones ?? [], Orden = Orden ?? [], Filtros = Filtros ?? [],
        Operaciones = [.. (Operaciones ?? []).Select(o => o is null ? null! : o with { Campos = [.. (o.Campos ?? []).Select(c => c is null ? null! : c with { Opciones = c.Opciones ?? [], Ejemplos = c.Ejemplos ?? [] })] })],
    };
}

public static class TipoDato
{
    public const string Texto = "texto", TextoLargo = "textoLargo", Entero = "entero", Decimal = "decimal", SiNo = "siNo",
        Fecha = "fecha", FechaHora = "fechaHora", Opcion = "opcion", Id = "id", Otro = "otro";
    public static readonly string[] Todos = [Texto, TextoLargo, Entero, Decimal, SiNo, Fecha, FechaHora, Opcion, Id, Otro];
}

/// <param name="Nombre">Como viaja en el JSON de la API.</param>
/// <param name="Tipo">Uno de <see cref="TipoDato"/>. «otro» (listas, objetos): no se enseña, pero al cambiar un elemento se conserva.</param>
/// <param name="SoloLectura">Lo pone el servicio: no se envía.</param>
/// <param name="Referencia">En un «id»: a qué entidad apunta, «Servicio.Entidad».</param>
/// <param name="Inicial">Lo que se envía al crear si el formulario no lo pide.</param>
/// <param name="DeSesion">Lo que se envía al crear si el formulario no lo pide: ese dato de quien ha entrado («email»).</param>
public sealed record CampoDatos(
    string Nombre, string? Etiqueta, string Tipo, bool Obligatorio = false, bool SoloLectura = false,
    int? LargoMinimo = null, int? LargoMaximo = null, decimal? Minimo = null, decimal? Maximo = null, string? Formato = null,
    ImmutableList<Opcion>? Opciones = null, string? Referencia = null, string? Inicial = null, string? DeSesion = null, ImmutableList<string>? Ejemplos = null)
{
    public string Nombrado => Etiqueta ?? Nombre;
}

/// <summary>Algo que se hace con un elemento: POST {ruta de la entidad}/{id}/{Ruta}, con sus campos.</summary>
/// <param name="Si">Solo se ofrece cuando ese campo tiene uno de esos valores.</param>
public sealed record OperacionDatos(string Nombre, string? Etiqueta, string Ruta, ImmutableList<CampoDatos> Campos, CondicionDatos? Si = null)
{
    public string Nombrada => Etiqueta ?? Nombre;
}

public sealed record CondicionDatos(string Campo, ImmutableList<string> Valores);

/// <summary>
/// Con estos nombres se escribe código y se hacen peticiones, así que se comprueba todo antes de aceptar el archivo.
/// Las etiquetas son texto libre: se escapan donde se escriben.
/// </summary>
static partial class ComprobadorDatos
{
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9]{0,79}\z")] private static partial Regex ReNombre();
    [GeneratedRegex(@"\A(/[A-Za-z0-9_-]+)+\z")] private static partial Regex ReRuta();
    [GeneratedRegex(@"\A[A-Za-z0-9_-]+(/[A-Za-z0-9_-]+)*\z")] private static partial Regex ReTramo();
    [GeneratedRegex(@"\A[A-Za-z0-9_:/.-]{1,120}\z")] private static partial Regex ReDeSesion();

    public static void Comprobar(DatosWeb d)
    {
        if (d.Version != 1) throw Mal($"usa la versión {d.Version}, que este Lienzo no conoce");
        if (d.Sesion is not (null or DatosWeb.PorGateway)) throw Mal($"«sesion» solo puede ser «{DatosWeb.PorGateway}»");
        if (d.Servicios.Contains(null!)) throw Mal("hay un servicio vacío");
        Distintos(d.Servicios.Select(s => s.Nombre), "servicio");
        foreach (var s in d.Servicios)
        {
            Nombre(s.Nombre, "servicio");
            if (s.Entidades.Contains(null!)) throw Mal($"{s.Nombre} tiene una entidad vacía");
            Distintos(s.Entidades.Select(e => e.Nombre), $"entidad de {s.Nombre}");
            foreach (var e in s.Entidades) Entidad(d, s, e);
        }
    }

    static void Entidad(DatosWeb d, ServicioDatos s, EntidadDatos e)
    {
        Nombre(e.Nombre, "entidad");
        if (e.Ruta is null || !ReRuta().IsMatch(e.Ruta)) throw Mal($"la ruta de {e.Nombre} no es válida");
        Campos(d, e.Nombre, e.Campos);
        foreach (var a in e.Acciones!) if (a is not ("crear" or "cambiar" or "borrar")) throw Mal($"{e.Nombre} tiene una acción desconocida, «{a}»");
        foreach (var c in e.Orden!.Concat(e.Filtros!).Append(e.Titulo)) if (c is not null && e.Campo(c) is null && !(e.Orden!.Contains(c) && ReNombre().IsMatch(c))) throw Mal($"{e.Nombre} no tiene el campo «{c}»");
        foreach (var (accion, roles) in e.Roles ?? ImmutableDictionary<string, ImmutableList<string>>.Empty)
            if (roles is null || roles.Any(r => string.IsNullOrWhiteSpace(r) || r.Length > 200)) throw Mal($"los roles de «{accion}» en {e.Nombre} no son válidos");
        if (e.Operaciones!.Contains(null!)) throw Mal($"{e.Nombre} tiene una operación vacía");
        Distintos(e.Operaciones!.Select(o => o.Nombre), $"operación de {e.Nombre}");
        foreach (var o in e.Operaciones!)
        {
            Nombre(o.Nombre, "operación");
            if (o.Nombre is "crear" or "cambiar" or "borrar") throw Mal($"una operación no puede llamarse «{o.Nombre}»");
            if (o.Ruta is null || !ReTramo().IsMatch(o.Ruta)) throw Mal($"la ruta de {o.Nombre} no es válida");
            Campos(d, o.Nombre, o.Campos);
            if (o.Si is { } si && (e.Campo(si.Campo) is null || si.Valores is null)) throw Mal($"la condición de {o.Nombre} no es válida");
        }
    }

    static void Campos(DatosWeb d, string de, ImmutableList<CampoDatos> campos)
    {
        if (campos.Contains(null!)) throw Mal($"{de} tiene un campo vacío");
        Distintos(campos.Select(c => c.Nombre), $"campo de {de}");
        foreach (var c in campos)
        {
            Nombre(c.Nombre, "campo");
            if (!TipoDato.Todos.Contains(c.Tipo)) throw Mal($"{de}.{c.Nombre} tiene un tipo desconocido, «{c.Tipo}»");
            if (c.Referencia is not null && (c.Tipo != TipoDato.Id || c.Referencia.Split('.') is not [var s, var e] || !ReNombre().IsMatch(s) || !ReNombre().IsMatch(e))) throw Mal($"la referencia de {de}.{c.Nombre} no es válida");
            if (c.Tipo == TipoDato.Opcion && (c.Opciones is { IsEmpty: true } || c.Opciones!.Any(o => o?.Valor is null || o.Nombre is null))) throw Mal($"{de}.{c.Nombre} no tiene opciones válidas");
            if (c.Formato is not (null or "correo" or "web" or "telefono")) throw Mal($"{de}.{c.Nombre} tiene un formato desconocido");
            if (c.DeSesion is not null && !ReDeSesion().IsMatch(c.DeSesion)) throw Mal($"«deSesion» de {de}.{c.Nombre} no es válido");
        }
    }

    static void Nombre(string? n, string que) { if (n is null || !ReNombre().IsMatch(n)) throw Mal($"«{n}» no vale como nombre de {que}: empieza por una letra y usa solo letras sin acento y números"); }
    static void Distintos(IEnumerable<string> nombres, string que)
    {
        // Sin distinguir mayúsculas: en el código, los dos acabarían llamándose igual.
        if (nombres.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } g) throw Mal($"hay más de un {que} «{g.Key}»");
    }
    static OperacionInvalida Mal(string motivo) => new($"El archivo de datos no es válido: {motivo}.");
}

/// <summary>Los huecos de un texto, «Pedido {number}», y los datos de ejemplo con los que se ven en el lienzo.</summary>
public static partial class Huecos
{
    [GeneratedRegex(@"\{([A-Za-z][A-Za-z0-9]*)\}")] private static partial Regex Re();

    public static bool Tiene(string? texto) => texto is not null && Re().IsMatch(texto);

    /// <summary>Parte un texto en trozos fijos y campos. Lo que no es un campo de la entidad se queda como está escrito.</summary>
    public static IReadOnlyList<(string? Fijo, CampoDatos? Campo)> Partir(string texto, EntidadDatos entidad)
    {
        var trozos = new List<(string?, CampoDatos?)>();
        var fin = 0;
        foreach (Match m in Re().Matches(texto))
        {
            if (Campo(entidad, m.Groups[1].Value) is not { Tipo: not TipoDato.Otro } campo) continue;
            if (m.Index > fin) trozos.Add((texto[fin..m.Index], null));
            trozos.Add((null, campo));
            fin = m.Index + m.Length;
        }
        if (fin < texto.Length) trozos.Add((texto[fin..], null));
        return trozos;
    }

    public static IEnumerable<string> Nombres(string texto) => Re().Matches(texto).Select(m => m.Groups[1].Value);

    /// <summary>El identificador no hace falta declararlo: lo tienen todas.</summary>
    static readonly CampoDatos Id = new("id", "Identificador", TipoDato.Id, SoloLectura: true, Opciones: [], Ejemplos: []);
    public static CampoDatos? Campo(EntidadDatos entidad, string? nombre) => entidad.Campo(nombre) ?? (nombre?.Equals("id", StringComparison.OrdinalIgnoreCase) == true ? Id : null);
    public static IEnumerable<CampoDatos> Visibles(EntidadDatos entidad) => entidad.Campos.Where(c => c.Tipo != TipoDato.Otro && !c.Nombre.Equals("id", StringComparison.OrdinalIgnoreCase));
}
