using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lienzo.Nucleo;

public sealed record ResumenProyecto(string Id, string Nombre, DateTime Modificado);

/// <summary>Guarda cada proyecto en una carpeta: proyecto.json y sus imágenes. Guarda solo, poco después de cada cambio.</summary>
public sealed partial class Almacen(string carpeta) : IDisposable
{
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
        public readonly Lock Escritura = new();
        public string? Error;
        public bool Cerrado;
    }

    [GeneratedRegex(@"\A[a-z0-9]{10}\z")] private static partial Regex ReId();
    [GeneratedRegex(@"\Aimagenes/[a-z0-9]{10}\.[a-z]{3,4}\z")] private static partial Regex ReImagen();

    string Carpeta(string id) => ReId().IsMatch(id) ? Path.Combine(carpeta, id) : throw new OperacionInvalida("Identificador de proyecto no válido.");
    string Fichero(string id) => Path.Combine(Carpeta(id), "proyecto.json");

    public IReadOnlyList<ResumenProyecto> Listar()
    {
        if (!Directory.Exists(carpeta)) return [];
        var lista = new List<ResumenProyecto>();
        foreach (var dir in Directory.EnumerateDirectories(carpeta))
        {
            var id = Path.GetFileName(dir);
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
        return [.. lista.OrderByDescending(p => p.Modificado)];
    }

    public string Crear(Documento doc)
    {
        Motor.Validar(doc);
        var id = Bloque.NuevoId();
        Escribir(id, doc);
        return id;
    }

    public Sesion? Abrir(string id)
    {
        if (!ReId().IsMatch(id) || !File.Exists(Fichero(id))) return null;
        try { return abiertos.GetOrAdd(id, i => new(() => Cargar(i))).Value.Sesion; }
        catch { abiertos.TryRemove(id, out _); throw; }
    }

    Abierto Cargar(string id)
    {
        Documento doc;
        try { doc = JsonSerializer.Deserialize<Documento>(File.ReadAllBytes(Fichero(id)), Documento.Json) ?? throw new OperacionInvalida("El proyecto está vacío."); }
        catch (JsonException) { throw new OperacionInvalida("El archivo del proyecto está dañado."); }
        Motor.Validar(doc);
        var sesion = new Sesion(id, doc);
        Abierto abierto = null!;
        abierto = new Abierto(sesion, new Timer(_ => Guardar(abierto))) { Guardado = doc };
        sesion.Cambio += () => { if (!ReferenceEquals(sesion.Documento, abierto.Guardado)) abierto.Temporizador.Change(500, Timeout.Infinite); };
        return abierto;
    }

    void Guardar(Abierto a)
    {
        lock (a.Escritura)
        {
            var doc = a.Sesion.Documento;
            if (a.Cerrado || ReferenceEquals(doc, a.Guardado)) return;
            try { Escribir(a.Sesion.Id, doc); a.Guardado = doc; a.Error = null; }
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
    }

    /// <summary>Aparta un proyecto a la subcarpeta «papelera». No borra nada: se recupera moviendo la carpeta a su sitio.</summary>
    public void Apartar(string id)
    {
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
        if (!ReId().IsMatch(id) || !ReImagen().IsMatch(relativa)) return null;
        var ruta = Path.Combine(Carpeta(id), relativa);
        return File.Exists(ruta) ? ruta : null;
    }

    /// <summary>Guarda lo pendiente al cerrar el programa.</summary>
    public void Dispose()
    {
        foreach (var a in abiertos.Values.Where(a => a.IsValueCreated)) { a.Value.Temporizador.Dispose(); Guardar(a.Value); }
    }
}
