namespace Lienzo.App.Ia;

/// <summary>
/// Encuentra la Copilot CLI instalada. Mira también el PATH que Windows tiene ahora: si se instaló con Lienzo abierto,
/// este programa aún conserva el antiguo.
/// </summary>
public static class BuscadorCopilot
{
    public const string ComoInstalar = "winget install GitHub.Copilot";
    public const string ComoInstalarNpm = "npm install -g @github/copilot";

    public static string? Ruta(IConfiguration configuracion)
    {
        foreach (var fija in new[] { configuracion["Lienzo:MotorCopilot"], Environment.GetEnvironmentVariable("COPILOT_CLI_PATH") })
            if (fija is { Length: > 0 } && File.Exists(fija)) return fija;
        string[] nombres = OperatingSystem.IsWindows() ? ["copilot.exe", "copilot.cmd", "copilot.bat"] : ["copilot"];
        return Carpetas().SelectMany(c => nombres.Select(n => Path.Combine(c, n))).FirstOrDefault(File.Exists);
    }

    static IEnumerable<string> Carpetas()
    {
        var rutas = new List<string?> { Environment.GetEnvironmentVariable("PATH") };
        if (OperatingSystem.IsWindows())
        {
            rutas.Add(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User));
            rutas.Add(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine));
        }
        var carpetas = rutas.OfType<string>().SelectMany(r => r.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(c => Environment.ExpandEnvironmentVariables(c.Trim('"'))).ToList();
        // Donde los dejan sus instaladores, por si no llegaron al PATH.
        if (OperatingSystem.IsWindows())
        {
            carpetas.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links"));
            carpetas.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm"));
        }
        else
        {
            var persona = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            carpetas.AddRange(["/opt/homebrew/bin", "/usr/local/bin", Path.Combine(persona, ".local", "bin"), Path.Combine(persona, ".npm-global", "bin")]);
        }
        return carpetas.Where(c => c.Length > 0).Distinct();
    }
}
