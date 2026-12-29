using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Lienzo.App.Ia;

/// <summary>
/// Preferencias de IA de esta persona en este equipo. Viven fuera de los proyectos, así que nunca viajan
/// en una web exportada. La clave de Claude se guarda cifrada.
/// </summary>
public sealed class AjustesIa
{
    sealed record Datos(bool AsistenteVisto = false, string? Preferida = null, Dictionary<string, string>? Modelos = null, string? ClaveClaude = null, string? FinalClave = null);

    readonly Lock candado = new();
    readonly IDataProtector cifrado;
    readonly string fichero;
    Datos datos;

    public string Carpeta { get; }
    /// <summary>Avisa a los paneles abiertos. Puede llegar desde otro hilo.</summary>
    public event Action? Cambio;

    public AjustesIa(string carpeta, IDataProtectionProvider proteccion)
    {
        Carpeta = carpeta;
        fichero = Path.Combine(carpeta, "ajustes.json");
        cifrado = proteccion.CreateProtector("Lienzo.ClaveClaude");
        try { datos = File.Exists(fichero) ? JsonSerializer.Deserialize<Datos>(File.ReadAllBytes(fichero)) ?? new() : new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { datos = new(); }
    }

    /// <summary>Carpeta de datos de la persona: %LOCALAPPDATA%\Lienzo en Windows.</summary>
    public static string CarpetaPorDefecto => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "Lienzo");

    public bool AsistenteVisto { get => datos.AsistenteVisto; set => Guardar(d => d with { AsistenteVisto = value }); }
    public string? Preferida { get => datos.Preferida; set => Guardar(d => d with { Preferida = value }); }
    public string? Modelo(string proveedor) => datos.Modelos?.GetValueOrDefault(proveedor);
    public void PonerModelo(string proveedor, string? modelo) => Guardar(d =>
    {
        var m = new Dictionary<string, string>(d.Modelos ?? []);
        if (modelo is null) m.Remove(proveedor); else m[proveedor] = modelo;
        return d with { Modelos = m };
    });

    public bool HayClaveClaude => datos.ClaveClaude is not null;
    /// <summary>Los últimos cuatro caracteres, para reconocerla sin enseñarla.</summary>
    public string? FinalClaveClaude => datos.FinalClave;

    public string? LeerClaveClaude()
    {
        if (datos.ClaveClaude is not { } c) return null;
        // Si los ajustes vienen de otro equipo u otro usuario, no se puede descifrar: se pide de nuevo.
        try { return cifrado.Unprotect(c); } catch (CryptographicException) { return null; }
    }

    public void PonerClaveClaude(string? clave) => Guardar(d => d with
    {
        ClaveClaude = clave is null ? null : cifrado.Protect(clave), FinalClave = clave is { Length: > 12 } ? clave[^4..] : null,
    });

    void Guardar(Func<Datos, Datos> cambio)
    {
        lock (candado)
        {
            var nuevos = cambio(datos);
            Directory.CreateDirectory(Carpeta);
            var temporal = fichero + ".tmp";
            File.WriteAllBytes(temporal, JsonSerializer.SerializeToUtf8Bytes(nuevos));
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporal, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Move(temporal, fichero, overwrite: true);
            datos = nuevos;
        }
        Cambio?.Invoke();
    }
}
