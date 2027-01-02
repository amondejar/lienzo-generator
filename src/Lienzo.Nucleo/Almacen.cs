using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lienzo.Nucleo;

public sealed record ResumenProyecto(string Id, string Nombre, DateTime Modificado);

/// <summary>
/// Guarda cada proyecto en una carpeta: proyecto.json, datos.json si usa servicios, y sus imágenes. Guarda solo, poco después de
/// cada cambio.
/// </summary>
/// <param name="web">Carpeta de un proyecto de .NET. Su diseño se guarda en «diseno» y la web se escribe al lado, cada vez que se guarda.</param>
public sealed partial class Almacen(string carpeta, string? web = null) : IDisposable
{
    /// <summary>El nombre de la carpeta del diseño dentro de una web enlazada.</summary>
    public const string CarpetaDiseno = "diseno";
    /// <summary>El proyecto enlazado a una carpeta, o null.</summary>
    public string? IdEnlazado { get; } = web is null ? null : Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(web))))[..10];
    public string? CarpetaWeb => web;

    readonly ConcurrentDictionary<string, Lazy<Abierto>> abiertos = new();

    /// <summary>Dónde se guardan las webs.</summary>
    public string Ubicacion => carpeta;

    public const long MaxImagen = 10 * 1024 * 1024;
    static readonly string[] Extensiones = [".png", ".jpg", ".jpeg", ".webp", ".gif", ".avif"];

    sealed class Abierto(Sesion sesion, Timer temporizador)
    {
        public Sesion Sesion => sesion;
        public Timer Temporizador => temporizador;
        public Documento? Guardado;
        public DateTime FechaDatos;
        public DateTime FechaDiseno;
        public bool DatosMirados;
        public string? ErrorDatos;
        public readonly Lock Escritura = new();
        public string? Error;
        public bool Cerrado;
    }

    [GeneratedRegex(@"\A[a-z0-9]{10}\z")] private static partial Regex ReId();
    [GeneratedRegex(@"\Aimagenes/[a-z0-9]{10}\.[a-z]{3,4}\z")] private static partial Regex ReImagen();

    string Carpeta(string id) => id == IdEnlazado ? Path.Combine(web!, CarpetaDiseno) : ReId().IsMatch(id) ? Path.Combine(carpeta, id) : throw new OperacionInvalida("Identificador de proyecto no válido.");
    string FicheroDatos(string id) => Path.Combine(Carpeta(id), "datos.json");
    string Fichero(string id) => Path.Combine(Carpeta(id), "proyecto.json");

    public IReadOnlyList<ResumenProyecto> Listar()
    {
        var lista = new List<ResumenProyecto>();
        var carpetas = (Directory.Exists(carpeta) ? Directory.EnumerateDirectories(carpeta) : []).Select(d => (Id: Path.GetFileName(d), Dir: d));
        if (IdEnlazado is { } enlazado) carpetas = carpetas.Append((enlazado, Carpeta(enlazado)));
        foreach (var (id, dir) in carpetas)
        {
            var fichero = Path.Combine(dir, "proyecto.json");
            if (!ReId().IsMatch(id) || !File.Exists(fichero)) continue;
            try
            {
                using var json = JsonDocument.Parse(File.ReadAllBytes(fichero));
                lista.Add(new(id, json.RootElement.GetProperty("nombre").GetString() ?? "Sin nombre", File.GetLastWriteTime(fichero)));
            }
            catch (Exception e) when (e is JsonException or IOException or KeyNotFoundException or InvalidOperationException)
            {
                // Un proyecto dañado no debe impedir ver los demás.
                lista.Add(new(id, "Proyecto dañado", File.GetLastWriteTime(fichero)));
            }
        }
        return [.. lista.OrderByDescending(p => p.Id == IdEnlazado).ThenByDescending(p => p.Modificado)];
    }

    public string Crear(Documento doc, byte[]? datos = null)
    {
        Motor.Validar(doc);
        var id = Bloque.NuevoId();
        if (datos is not null) { Directory.CreateDirectory(Carpeta(id)); File.WriteAllBytes(FicheroDatos(id), datos); }
        Escribir(id, doc);
        return id;
    }

    /// <summary>Abre la web enlazada. Si la carpeta aún no tiene diseño, empieza uno sencillo.</summary>
    public Sesion AbrirEnlazada()
    {
        var id = IdEnlazado ?? throw new InvalidOperationException("No hay ninguna web enlazada.");
        if (!File.Exists(Fichero(id)))
        {
            var datos = File.Exists(FicheroDatos(id)) ? DatosWeb.Leer(File.ReadAllBytes(FicheroDatos(id))) : DatosWeb.Ninguno;
            Escribir(id, Plantillas.Primera(Path.GetFileName(Path.GetFullPath(web!).TrimEnd('/', '\\')).Split('.')[0], datos));
        }
        return Abrir(id)!;
    }

    /// <summary>Escribe el código de la web enlazada, aunque el diseño no haya cambiado. Devuelve lo que ha cambiado.</summary>
    public IReadOnlyList<string> Generar()
    {
        var s = AbrirEnlazada();
        return ErrorDatos(s.Id) is { } error ? throw new OperacionInvalida(error) : ExportadorProyecto.Escribir(web!, s.Documento, s.Datos, r => AbrirImagen(s.Id, r));
    }

    /// <summary>Hace las páginas que pide un plan en la web enlazada, y escribe su código. Devuelve cuántas.</summary>
    public int Encargar(PlanWeb plan)
    {
        var s = AbrirEnlazada();
        if (ErrorDatos(s.Id) is { } error) throw new OperacionInvalida(error);
        var antes = s.Documento.Paginas.Count();
        s.Ejecutar(Encargo.Operaciones(s.Documento, s.Datos, plan));
        if (abiertos.TryGetValue(s.Id, out var a)) { Guardar(a.Value); if (a.Value.Error is { } fallo) throw new IOException(fallo); }
        Generar();
        return s.Documento.Paginas.Count() - antes;
    }

    /// <summary>Qué páginas tiene la web enlazada y qué le falta a cada una.</summary>
    public EstadoWeb EstadoEnlazada()
    {
        var s = AbrirEnlazada();
        return Encargo.Estado(s.Documento, s.Datos, s.Id);
    }

    public Sesion? Abrir(string id)
    {
        if (!ReId().IsMatch(id) || !File.Exists(Fichero(id))) return null;
        try
        {
            var a = abiertos.GetOrAdd(id, i => new(() => Cargar(i))).Value;
            MirarDatos(a);
            return a.Sesion;
        }
        catch { abiertos.TryRemove(id, out _); throw; }
    }

    Abierto Cargar(string id)
    {
        Documento doc;
        try { doc = Conversor.Leer(File.ReadAllBytes(Fichero(id))); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { throw new OperacionInvalida("El archivo del proyecto está dañado."); }
        Motor.Validar(doc);
        var sesion = new Sesion(id, doc);
        Abierto abierto = null!;
        abierto = new Abierto(sesion, new Timer(_ => Guardar(abierto))) { Guardado = doc };
        // El archivo de datos de una web enlazada lo puede cambiar otro programa mientras se diseña.
        abierto.FechaDiseno = File.GetLastWriteTimeUtc(Fichero(id));
        if (id == IdEnlazado) vigia ??= new Timer(_ => { MirarDiseno(abierto); MirarDatos(abierto); }, null, 2000, 2000);
        sesion.Cambio += () => { if (!ReferenceEquals(sesion.Documento, abierto.Guardado)) abierto.Temporizador.Change(500, Timeout.Infinite); };
        return abierto;
    }

    Timer? vigia;

    /// <summary>
    /// Otro programa también puede poner páginas en la web enlazada (lienzo --crear): se enseñan sin cerrar el editor, como un
    /// paso más que se puede deshacer. Si aquí hay algo sin guardar, manda lo de aquí.
    /// </summary>
    void MirarDiseno(Abierto a)
    {
        lock (a.Escritura)
        {
            var fichero = Fichero(a.Sesion.Id);
            if (a.Cerrado || !File.Exists(fichero) || File.GetLastWriteTimeUtc(fichero) is var fecha && fecha == a.FechaDiseno) return;
            if (!ReferenceEquals(a.Sesion.Documento, a.Guardado)) return;
            try
            {
                var doc = Conversor.Leer(File.ReadAllBytes(fichero));
                Motor.Validar(doc);
                a.FechaDiseno = File.GetLastWriteTimeUtc(fichero);
                a.Guardado = doc;
                if (!a.Sesion.Recibir(doc)) a.Guardado = a.Sesion.Documento;
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or OperacionInvalida or IOException or UnauthorizedAccessException) { /* A medio escribir, o dañado: se sigue con lo de aquí. */ }
        }
    }

    /// <summary>Lee datos.json si ha cambiado. Si no es válido, se sigue con los de antes y se dice por qué.</summary>
    void MirarDatos(Abierto a)
    {
        lock (a.Escritura)
        {
            var fichero = FicheroDatos(a.Sesion.Id);
            var fecha = File.Exists(fichero) ? File.GetLastWriteTimeUtc(fichero) : default;
            var cambiado = a.DatosMirados;
            a.DatosMirados = true;
            if (a.Cerrado || fecha == a.FechaDatos) return;
            a.FechaDatos = fecha;
            try
            {
                var datos = fecha == default ? DatosWeb.Ninguno : DatosWeb.Leer(File.ReadAllBytes(fichero));
                a.ErrorDatos = null;
                a.Sesion.PonerDatos(datos);
                if (cambiado && a.Sesion.Id == IdEnlazado) ExportadorProyecto.Escribir(web!, a.Sesion.Documento, datos, r => AbrirImagen(a.Sesion.Id, r));
            }
            catch (Exception e) when (e is OperacionInvalida or IOException or UnauthorizedAccessException) { a.ErrorDatos = e.Message; }
        }
        EstadoGuardado?.Invoke(a.Sesion.Id);
    }

    /// <summary>Cambia los datos de un proyecto. El archivo se comprueba antes de guardarlo.</summary>
    public void GuardarDatos(string id, byte[] json)
    {
        DatosWeb.Leer(json);
        File.WriteAllBytes(FicheroDatos(id), json);
        Abrir(id);
    }

    public string? ErrorDatos(string id) => abiertos.TryGetValue(id, out var a) && a.IsValueCreated ? a.Value.ErrorDatos : null;

    void Guardar(Abierto a)
    {
        lock (a.Escritura)
        {
            var doc = a.Sesion.Documento;
            if (a.Cerrado || ReferenceEquals(doc, a.Guardado)) return;
            try { Escribir(a.Sesion.Id, doc); a.Guardado = doc; a.FechaDiseno = File.GetLastWriteTimeUtc(Fichero(a.Sesion.Id)); a.Error = null; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { a.Error = e.Message; }
        }
        EstadoGuardado?.Invoke(a.Sesion.Id);
    }

    /// <summary>Avisa cuando termina un guardado, bien o mal.</summary>
    public event Action<string>? EstadoGuardado;

    public (bool Guardado, string? Error) Estado(string id) =>
        abiertos.TryGetValue(id, out var a) ? (ReferenceEquals(a.Value.Guardado, a.Value.Sesion.Documento), a.Value.Error) : (true, null);

    void Escribir(string id, Documento doc)
    {
        Directory.CreateDirectory(Carpeta(id));
        var temporal = Fichero(id) + ".tmp";
        File.WriteAllBytes(temporal, JsonSerializer.SerializeToUtf8Bytes(doc, Documento.Json));
        File.Move(temporal, Fichero(id), overwrite: true);
        if (id == IdEnlazado && abiertos.TryGetValue(id, out var a) && a.IsValueCreated) ExportadorProyecto.Escribir(web!, doc, a.Value.Sesion.Datos, r => AbrirImagen(id, r));
    }

    /// <summary>Aparta un proyecto a la subcarpeta «papelera». No borra nada: se recupera moviendo la carpeta a su sitio.</summary>
    public void Apartar(string id)
    {
        if (id == IdEnlazado) throw new OperacionInvalida("Esta web está en su propia carpeta: bórrala desde allí.");
        if (!File.Exists(Fichero(id))) return;
        if (abiertos.TryRemove(id, out var a) && a.IsValueCreated)
        {
            Guardar(a.Value);
            lock (a.Value.Escritura) a.Value.Cerrado = true;
        }
        var papelera = Path.Combine(carpeta, "papelera");
        Directory.CreateDirectory(papelera);
        Directory.Move(Carpeta(id), Path.Combine(papelera, $"{id}-{DateTime.Now:yyyyMMddHHmmss}"));
    }

    public async Task<string> GuardarImagen(string id, string nombre, Stream contenido)
    {
        var ext = Path.GetExtension(nombre).ToLowerInvariant();
        if (!Extensiones.Contains(ext)) throw new OperacionInvalida("Usa una imagen PNG, JPG, WebP, GIF o AVIF.");
        var relativa = $"imagenes/{Bloque.NuevoId()}{ext}";
        var destino = Path.Combine(Carpeta(id), relativa);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        await using var f = File.Create(destino);
        await contenido.CopyToAsync(f);
        return relativa;
    }

    public string? RutaImagen(string id, string relativa)
    {
        if (!ReId().IsMatch(id) || relativa is null || !ReImagen().IsMatch(relativa)) return null;
        var ruta = Path.Combine(Carpeta(id), relativa);
        return File.Exists(ruta) ? ruta : null;
    }

    /// <summary>Una imagen de la web, o la que se enseña mientras no se elige una.</summary>
    public Stream? AbrirImagen(string id, string relativa) =>
        relativa == GeneradorRazor.ImagenPendiente ? typeof(Almacen).Assembly.GetManifestResourceStream(relativa) : RutaImagen(id, relativa) is { } ruta ? File.OpenRead(ruta) : null;

    /// <summary>Guarda lo pendiente al cerrar el programa.</summary>
    public void Dispose()
    {
        vigia?.Dispose();
        foreach (var a in abiertos.Values.Where(a => a.IsValueCreated)) { a.Value.Temporizador.Dispose(); Guardar(a.Value); }
    }
}
