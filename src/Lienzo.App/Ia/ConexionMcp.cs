using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lienzo.Mcp;

namespace Lienzo.App.Ia;

/// <summary>Recuerda cuándo ha hablado con Lienzo cada programa externo, para confirmar que la conexión funciona.</summary>
public sealed class MonitorMcp
{
    public DateTime? Escritorio { get; private set; }
    public DateTime? Otro { get; private set; }
    public event Action? Cambio;

    public void Anotar(bool escritorio)
    {
        if (escritorio) Escritorio = DateTime.Now; else Otro = DateTime.Now;
        Cambio?.Invoke();
    }
}

/// <summary>
/// Añade Lienzo a la configuración de Claude de escritorio. Solo escribe cuando la persona lo pide,
/// deja una copia del archivo al lado y no toca nada más de lo que haya en él.
/// </summary>
public sealed class ConexionClaudeEscritorio(AjustesIa ajustes, IConfiguration configuracion)
{
    const string NombreFichero = "claude_desktop_config.json", Entrada = "lienzo";
    static readonly JsonSerializerOptions Escribir = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly JsonDocumentOptions Leer = new() { CommentHandling = JsonCommentHandling.Disallow };

    /// <summary>Archivos de configuración que existen, o la carpeta de Claude donde crearlo. El usado más recientemente va primero.</summary>
    public IReadOnlyList<string> Ficheros()
    {
        if (configuracion["Lienzo:ConfiguracionClaude"] is { Length: > 0 } fijo) return [fijo];
        var carpetas = new List<string>();
        var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows())
        {
            var datos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Claude-Data");
            if (Directory.Exists(datos)) try { carpetas.AddRange(Directory.EnumerateDirectories(datos)); } catch (UnauthorizedAccessException) { }
            carpetas.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude"));
        }
        else if (OperatingSystem.IsMacOS()) carpetas.Add(Path.Combine(perfil, "Library", "Application Support", "Claude"));
        else carpetas.Add(Path.Combine(perfil, ".config", "Claude"));

        var ficheros = carpetas.Where(Directory.Exists).Select(c => Path.Combine(c, NombreFichero)).ToList();
        var existentes = ficheros.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).ToList();
        return existentes.Count > 0 ? existentes : ficheros;
    }

    /// <summary>El puente se copia a la carpeta de la persona: así Claude no bloquea los archivos al recompilar Lienzo.</summary>
    string RutaPuente()
    {
        var origen = Path.Combine(AppContext.BaseDirectory, "puente");
        const string programa = "Lienzo.Puente.dll";
        if (!File.Exists(Path.Combine(origen, programa))) throw new ErrorIa("Falta el puente para Claude. Vuelve a compilar Lienzo.");
        var destino = Path.Combine(ajustes.Carpeta, "puente", Version(origen));
        if (!File.Exists(Path.Combine(destino, programa)))
        {
            Directory.CreateDirectory(destino);
            // El programa va el último: si la copia se corta a medias, la próxima vez se repite.
            foreach (var f in Directory.EnumerateFiles(origen).OrderBy(f => Path.GetFileName(f) == programa)) File.Copy(f, Path.Combine(destino, Path.GetFileName(f)), overwrite: true);
        }
        return Path.Combine(destino, programa);
    }

    static string Version(string carpeta)
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach (var f in Directory.EnumerateFiles(carpeta, "*.dll").Order(StringComparer.Ordinal)) h.AppendData(File.ReadAllBytes(f));
        return Convert.ToHexStringLower(h.GetHashAndReset())[..12];
    }

    public JsonObject Bloque(string direccionMcp) => new() { ["command"] = RutaDotnet(), ["args"] = new JsonArray(RutaPuente(), "--url", direccionMcp) };

    /// <summary>El dotnet que está ejecutando Lienzo, con su ruta: Claude puede no tenerlo en su PATH.</summary>
    static string RutaDotnet()
    {
        var programa = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        // …/dotnet/shared/Microsoft.NETCore.App/10.0.x/
        var raiz = new DirectoryInfo(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory()).Parent?.Parent?.Parent;
        return raiz is not null && File.Exists(Path.Combine(raiz.FullName, programa)) ? Path.Combine(raiz.FullName, programa) : "dotnet";
    }

    /// <summary>Lo que habría que pegar a mano.</summary>
    public string Texto(string direccionMcp) => new JsonObject { ["mcpServers"] = new JsonObject { [Entrada] = Bloque(direccionMcp) } }.ToJsonString(Escribir);

    /// <returns>null si no está; si está, si apunta al puente y la dirección de ahora.</returns>
    public bool? AlDia(string fichero, string direccionMcp)
    {
        try
        {
            if (!File.Exists(fichero) || Abrir(fichero)["mcpServers"]?[Entrada] is not JsonObject actual) return null;
            return JsonNode.DeepEquals(actual, Bloque(direccionMcp));
        }
        catch (Exception e) when (e is ErrorIa or IOException or UnauthorizedAccessException) { return null; }
    }

    /// <returns>La copia de seguridad, o null si el archivo no existía.</returns>
    public string? Conectar(string fichero, string direccionMcp) => Cambiar(fichero, raiz =>
    {
        if (raiz["mcpServers"] is null) raiz["mcpServers"] = new JsonObject();
        if (raiz["mcpServers"] is not JsonObject servidores) throw new ErrorIa("El archivo de Claude tiene un formato que Lienzo no entiende. No he cambiado nada.");
        servidores[Entrada] = Bloque(direccionMcp);
    });

    public string? Desconectar(string fichero) => Cambiar(fichero, raiz => (raiz["mcpServers"] as JsonObject)?.Remove(Entrada));

    static JsonObject Abrir(string fichero)
    {
        try
        {
            var texto = File.ReadAllText(fichero);
            return string.IsNullOrWhiteSpace(texto) ? [] : JsonNode.Parse(texto, documentOptions: Leer) as JsonObject ?? throw new JsonException();
        }
        catch (JsonException e) { throw new ErrorIa("El archivo de Claude tiene un error de escritura (JSON) y no lo he tocado. Corrígelo o añade Lienzo a mano.", e); }
    }

    static string? Cambiar(string fichero, Action<JsonObject> cambio)
    {
        try
        {
            var existia = File.Exists(fichero);
            var raiz = existia ? Abrir(fichero) : [];
            cambio(raiz);
            string? copia = null;
            if (existia) File.Copy(fichero, copia = $"{fichero}.copia-{DateTime.Now:yyyyMMddHHmmssfff}");
            var temporal = fichero + ".lienzo-tmp";
            File.WriteAllText(temporal, raiz.ToJsonString(Escribir));
            File.Move(temporal, fichero, overwrite: true);
            return copia;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new ErrorIa($"No se pudo cambiar el archivo de Claude: {e.Message}", e); }
    }
}
