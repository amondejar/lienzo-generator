using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Lienzo.Nucleo;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

/// <summary>Instala Lienzo.Cli desde un .nupkg, como hará cualquiera, y lo usa. Falla si falta algún archivo en el paquete.</summary>
static class PruebaPaquete
{
    public static async Task<int> Ejecutar(string origen)
    {
        var carpeta = Directory.CreateTempSubdirectory("lienzo-paquete-").FullName;
        Process? lienzo = null;
        try
        {
            var herramienta = Path.Combine(carpeta, "herramienta");
            await Orden("dotnet", ["tool", "install", "Lienzo.Cli", "--tool-path", herramienta, "--version", VersionLienzo.Actual, "--add-source", Path.GetFullPath(origen), "--ignore-failed-sources"], carpeta);
            var programa = Path.Combine(herramienta, OperatingSystem.IsWindows() ? "lienzo.exe" : "lienzo");
            Comprobar("Dice su versión", (await Orden(programa, ["--version"], carpeta)).Trim() == VersionLienzo.Actual);
            Comprobar("Rechaza una opción que no existe", await Codigo(programa, ["--inventada"], carpeta) == 1);

            var puerto = PuertoLibre();
            string[] args = ["--puerto", $"{puerto}", "--carpeta", "webs", "--sin-navegador"];
            lienzo = Arrancar(programa, args, carpeta);
            var direccion = $"http://localhost:{puerto}";
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new(direccion) };
            await Esperar(http, lienzo);

            Comprobar("La primera vez abre el asistente", (await http.GetAsync("/")).RequestMessage!.RequestUri!.AbsolutePath == "/asistente");
            var html = await http.GetStringAsync("/ajustes");
            var archivos = Regex.Matches(html, "(?:src|href)=\"([^\"]+\\.(?:js|css|svg))\"").Select(m => m.Groups[1].Value).Distinct().ToList();
            Comprobar($"Encuentra sus {archivos.Count} archivos de estilo y script", archivos.Count >= 5);
            foreach (var a in archivos)
            {
                using var r = await http.GetAsync("/" + a.TrimStart('/'));
                if (!r.IsSuccessStatusCode || (await r.Content.ReadAsByteArrayAsync()).Length == 0) throw new Exception($"Falta {a}: {(int)r.StatusCode}");
            }
            Comprobar("Un segundo Lienzo en el mismo puerto avisa y termina bien", await Codigo(programa, args, carpeta) == 0);

            // El asistente ya visto, para llegar a la portada.
            await Cerrar(lienzo);
            Directory.CreateDirectory(Path.Combine(carpeta, "ajustes"));
            await File.WriteAllTextAsync(Path.Combine(carpeta, "ajustes", "ajustes.json"), """{"AsistenteVisto":true}""");
            lienzo = Arrancar(programa, args, carpeta);
            await Esperar(http, lienzo);

            var ficha = Regex.Match(await http.GetStringAsync("/"), "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
            using var crear = await http.PostAsync("/", new FormUrlEncodedContent(new Dictionary<string, string> { ["_handler"] = "crear", ["__RequestVerificationToken"] = ficha, ["Clave"] = "taller" }));
            var id = crear.RequestMessage!.RequestUri!.AbsolutePath.Split('/')[^1];
            Comprobar("Crea una web en la carpeta elegida", crear.IsSuccessStatusCode && Directory.Exists(Path.Combine(carpeta, "webs", id)));
            Comprobar("Exporta el proyecto", (await http.GetByteArrayAsync($"/descargar/{id}/proyecto")).Length > 1000);

            var puente = Directory.EnumerateFiles(herramienta, "Lienzo.Puente.dll", SearchOption.AllDirectories).FirstOrDefault() ?? throw new Exception("El paquete no lleva el puente para Claude.");
            await using var mcp = await McpClient.CreateAsync(new StdioClientTransport(new()
            {
                Name = "lienzo", Command = "dotnet", Arguments = [puente, "--url", direccion + "/mcp"],
                EnvironmentVariables = new Dictionary<string, string?> { ["NO_PROXY"] = "localhost" },
            }));
            Comprobar("Claude ve sus seis herramientas por el puente", (await mcp.ListToolsAsync()).Count == 6);
            var lista = await mcp.CallToolAsync("listar_proyectos");
            Comprobar("Claude ve la web creada", lista.Content.OfType<TextContentBlock>().Single().Text.Contains(id));

            Console.WriteLine("\nEl paquete funciona.");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine($"  FALLA  {e.Message}");
            return 1;
        }
        finally
        {
            if (lienzo is not null) await Cerrar(lienzo);
            try { Directory.Delete(carpeta, recursive: true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* Windows puede tardar en soltar los archivos. */ }
        }
    }

    static void Comprobar(string nombre, bool bien)
    {
        if (!bien) throw new Exception(nombre);
        Console.WriteLine($"  bien   {nombre}");
    }

    static Process Arrancar(string programa, string[] args, string carpeta)
    {
        var inicio = new ProcessStartInfo(programa, args) { WorkingDirectory = carpeta, RedirectStandardOutput = true, RedirectStandardError = true };
        inicio.Environment["Lienzo__CarpetaAjustes"] = Path.Combine(carpeta, "ajustes");
        inicio.Environment.Remove("ASPNETCORE_ENVIRONMENT");
        var p = Process.Start(inicio)!;
        p.OutputDataReceived += (_, _) => { };
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) Console.WriteLine($"         {e.Data}"); };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        return p;
    }

    static async Task Esperar(HttpClient http, Process p)
    {
        for (var i = 0; i < 100; i++)
        {
            if (p.HasExited) throw new Exception($"Lienzo se ha cerrado al arrancar (código {p.ExitCode}).");
            try { if ((await http.GetStringAsync("/_lienzo")).EndsWith(VersionLienzo.Actual)) return; } catch (HttpRequestException) { }
            await Task.Delay(300);
        }
        throw new Exception("Lienzo no responde.");
    }

    static async Task Cerrar(Process p)
    {
        if (!p.HasExited) { p.Kill(entireProcessTree: true); await p.WaitForExitAsync(); }
        p.Dispose();
    }

    static async Task<int> Codigo(string programa, string[] args, string carpeta)
    {
        using var p = Arrancar(programa, args, carpeta);
        await p.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(30)).Token);
        return p.ExitCode;
    }

    static async Task<string> Orden(string programa, string[] args, string carpeta)
    {
        using var p = Process.Start(new ProcessStartInfo(programa, args) { WorkingDirectory = carpeta, RedirectStandardOutput = true, RedirectStandardError = true })!;
        var errores = p.StandardError.ReadToEndAsync();
        var salida = await p.StandardOutput.ReadToEndAsync();
        await p.WaitForExitAsync();
        return p.ExitCode == 0 ? salida : throw new Exception($"{programa} {string.Join(' ', args)}\n{salida}{await errores}");
    }

    static int PuertoLibre()
    {
        using var s = new TcpListener(IPAddress.Loopback, 0);
        s.Start();
        return ((IPEndPoint)s.LocalEndpoint).Port;
    }
}
