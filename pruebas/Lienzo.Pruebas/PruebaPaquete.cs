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
            await ProbarWeb(programa, carpeta);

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

    /// <summary>La web de una carpeta, con datos y sesión: se genera, se compila con los paquetes de verdad y se abre.</summary>
    static async Task ProbarWeb(string programa, string carpeta)
    {
        var web = Path.Combine(carpeta, "Tienda.Web");
        Directory.CreateDirectory(Path.Combine(web, "diseno"));
        var plantilla = Plantillas.Paginas.First(p => p.Clave == "tienda");
        await File.WriteAllBytesAsync(Path.Combine(web, "diseno", "datos.json"), plantilla.Datos!());
        await File.WriteAllBytesAsync(Path.Combine(web, "diseno", "proyecto.json"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(plantilla.Crear("Tienda"), Documento.Json));
        await Orden(programa, ["--web", web, "--generar"], carpeta);
        Comprobar("Generar otra vez no cambia nada", (await Orden(programa, ["--web", web, "--generar"], carpeta)).Contains("ya estaba al día"));
        var plan = Path.Combine(carpeta, "plan.json");
        await File.WriteAllTextAsync(plan, """{"version":1,"grupos":[{"datos":"Catalog.Product","titulo":"Aceites"}]}""");
        await Orden(programa, ["--web", web, "--crear", plan], carpeta);
        Comprobar("Dice en JSON qué páginas tiene una web", (await Orden(programa, ["--web", web, "--paginas"], carpeta)).Contains("\"ruta\": \"/productos/{id}\""));
        await Orden("dotnet", ["build"], web);
        Comprobar("La web de una carpeta compila", true);

        var puerto = PuertoLibre();
        var inicio = new ProcessStartInfo("dotnet", ["run", "--no-build", "--no-launch-profile", "--urls", $"http://localhost:{puerto}"]) { WorkingDirectory = web, RedirectStandardOutput = true, RedirectStandardError = true };
        inicio.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        var p = Process.Start(inicio)!;
        try
        {
            p.OutputDataReceived += (_, _) => { };
            p.ErrorDataReceived += (_, _) => { };
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { BaseAddress = new($"http://localhost:{puerto}") };
            var html = "";
            for (var i = 0; i < 100 && html.Length == 0 && !p.HasExited; i++) { try { html = await http.GetStringAsync("/"); } catch (HttpRequestException) { await Task.Delay(300); } }
            Comprobar("Se abre, aunque sus servicios no estén", html.Contains("Aceite del molino a tu casa") && html.Contains("no podemos consultar"));
            foreach (var a in Regex.Matches(html, "(?:src|href)=\"([^\"]+\\.(?:js|css))\"").Select(m => m.Groups[1].Value).Distinct())
            {
                using var r = await http.GetAsync("/" + a.TrimStart('/'));
                if (!r.IsSuccessStatusCode) throw new Exception($"A la web le falta {a}: {(int)r.StatusCode}");
            }
            using var privada = await http.GetAsync("/pedidos");
            Comprobar("Una página privada manda a entrar", privada.Headers.Location?.ToString() == "/bff/login?returnUrl=%2Fpedidos");
        }
        finally { await Cerrar(p); }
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
