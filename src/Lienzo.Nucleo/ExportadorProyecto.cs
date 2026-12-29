using System.IO.Compression;
using System.Text;

namespace Lienzo.Nucleo;

/// <summary>Empaqueta la página en un proyecto Blazor para .NET 10 que se abre y se ejecuta sin Lienzo.</summary>
public static class ExportadorProyecto
{
    public const string VersionRadzen = "13.9.0";

    public static string NombreProyecto(Documento doc) => GeneradorRazor.Pascal(doc.Nombre, "MiWeb") + "Web";

    public static string NombrePagina(Documento doc) => doc.Ruta == "/" ? "Inicio" : GeneradorRazor.Pascal(doc.Ruta, "Pagina") + "Pagina";

    /// <param name="abrirImagen">Abre una imagen por su ruta relativa (imagenes/foto.jpg), o devuelve null si no existe.</param>
    public static byte[] Zip(Documento doc, Func<string, Stream?> abrirImagen)
    {
        var p = NombreProyecto(doc);
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Archivo(string ruta, string contenido)
            {
                using var w = new StreamWriter(zip.CreateEntry($"{p}/{ruta}").Open(), new UTF8Encoding(false));
                w.Write(contenido);
            }

            Archivo($"{p}.csproj", $"""
                <Project Sdk="Microsoft.NET.Sdk.Web">

                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>enable</ImplicitUsings>
                  </PropertyGroup>

                  <ItemGroup>
                    <PackageReference Include="Radzen.Blazor" Version="{VersionRadzen}" />
                  </ItemGroup>

                </Project>

                """);
            Archivo("Program.cs", $"""
                using {p}.Components;
                using Radzen;

                var builder = WebApplication.CreateBuilder(args);
                builder.Services.AddRazorComponents().AddInteractiveServerComponents();
                builder.Services.AddRadzenComponents();

                var app = builder.Build();
                if (!app.Environment.IsDevelopment()) app.UseHsts();
                app.UseHttpsRedirection();
                app.UseAntiforgery();
                app.MapStaticAssets();
                app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
                app.Run();

                """);
            Archivo("Properties/launchSettings.json", """
                {
                  "profiles": {
                    "http": {
                      "commandName": "Project",
                      "launchBrowser": true,
                      "applicationUrl": "http://localhost:5090",
                      "environmentVariables": { "ASPNETCORE_ENVIRONMENT": "Development" }
                    }
                  }
                }

                """);
            Archivo("Components/_Imports.razor", $"""
                @using Microsoft.AspNetCore.Components.Routing
                @using Microsoft.AspNetCore.Components.Web
                @using static Microsoft.AspNetCore.Components.Web.RenderMode
                @using {p}.Components
                @using Radzen
                @using Radzen.Blazor

                """);
            Archivo("Components/App.razor", $"""
                <!DOCTYPE html>
                <html lang="es">
                <head>
                    <meta charset="utf-8" />
                    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                    <base href="/" />
                    <RadzenTheme Theme="{doc.Tema}" @rendermode="InteractiveServer" />
                    <link rel="stylesheet" href="@Assets["app.css"]" />
                    <HeadOutlet @rendermode="InteractiveServer" />
                </head>
                <body>
                    <Routes @rendermode="InteractiveServer" />
                    <script src="@Assets["_framework/blazor.web.js"]"></script>
                    <script src="@Assets["_content/Radzen.Blazor/Radzen.Blazor.js"]"></script>
                </body>
                </html>

                """);
            Archivo("Components/Routes.razor", """
                <Router AppAssembly="typeof(Program).Assembly">
                    <Found Context="ruta">
                        <RouteView RouteData="ruta" DefaultLayout="typeof(MainLayout)" />
                    </Found>
                </Router>

                """);
            Archivo("Components/MainLayout.razor", """
                @inherits LayoutComponentBase

                <RadzenComponents />
                <main>@Body</main>

                """);
            Archivo("wwwroot/app.css", CssPagina);
            Archivo($"Components/Pages/{NombrePagina(doc)}.razor", GeneradorRazor.Texto(doc));

            var imagenes = doc.Raiz.Recorrer().Where(b => b.Tipo == "Imagen")
                .Select(b => b.Prop("Path") is { Length: > 0 } r ? r : GeneradorRazor.ImagenPendiente)
                .Where(r => r.StartsWith("imagenes/", StringComparison.Ordinal)).Distinct();
            foreach (var ruta in imagenes)
            {
                using var origen = abrirImagen(ruta);
                if (origen is null) continue;
                using var destino = zip.CreateEntry($"{p}/wwwroot/{ruta}").Open();
                origen.CopyTo(destino);
            }
        }
        return memoria.ToArray();
    }

    /// <summary>Estilos mínimos que comparten el lienzo y la web exportada.</summary>
    public const string CssPagina = """
        html { scroll-behavior: smooth; }
        body { margin: 0; background: var(--rz-base-background-color); color: var(--rz-text-color); font-family: var(--rz-text-font-family); }
        .rz-text { text-wrap: pretty; overflow-wrap: break-word; }
        img { max-width: 100%; display: block; }
        @media (max-width: 767px) {
            .rz-text-display-h2 { font-size: 2.5rem; line-height: 1.1; }
            .rz-text-display-h3 { font-size: 2.125rem; line-height: 1.15; }
            .rz-text-display-h4 { font-size: 1.75rem; line-height: 1.2; }
        }
        @media (prefers-reduced-motion: reduce) { html { scroll-behavior: auto; } }

        """;
}
