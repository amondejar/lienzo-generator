using Lienzo.Nucleo;

namespace Lienzo.App;

/// <summary>Lo que se escribe detrás de «lienzo» en el terminal.</summary>
public sealed record Opciones(string? Carpeta = null, int Puerto = 5080, bool Navegador = true, bool Ayuda = false, bool Version = false, string? Web = null, bool Generar = false, string? Crear = null, bool Paginas = false, string? Pagina = null)
{
    public const string Texto = """
        Lienzo, editor visual de páginas web.

          lienzo                      Abre Lienzo en el navegador
          lienzo --carpeta <ruta>     Dónde guardar las webs (por defecto, Lienzo en tus Documentos)
          lienzo --web <ruta>         Diseña la web de esa carpeta, por ejemplo la de tu repositorio, y escribe allí su código
          lienzo --web <ruta> --generar   Escribe su código y termina, sin abrir nada
          lienzo --web <ruta> --crear <plan.json>   Hace las páginas de un plan y termina (docs/plan.md)
          lienzo --web <ruta> --paginas   Dice en JSON qué páginas hay y qué le falta a cada una
          lienzo --web <ruta> --pagina <id>   Abre el editor en esa página (su id o su dirección)
          lienzo --puerto <número>    Otro puerto (por defecto, 5080)
          lienzo --sin-navegador      No abre el navegador
          lienzo --version            Enseña la versión
        """;

    public static Opciones Leer(string[] args)
    {
        var o = new Opciones();
        for (var i = 0; i < args.Length; i++)
        {
            string Valor() => i + 1 < args.Length ? args[++i] : throw new OperacionInvalida($"Falta el valor de {args[i]}.");
            o = args[i] switch
            {
                "--carpeta" => o with { Carpeta = Path.GetFullPath(Valor()) },
                "--web" => o with { Web = Path.GetFullPath(Valor()) },
                "--generar" => o with { Generar = true },
                "--crear" => o with { Crear = Path.GetFullPath(Valor()) },
                "--paginas" => o with { Paginas = true },
                "--pagina" => o with { Pagina = Valor() },
                "--puerto" => o with { Puerto = int.TryParse(Valor(), out var p) && p is > 0 and < 65536 ? p : throw new OperacionInvalida("El puerto debe ser un número entre 1 y 65535.") },
                "--sin-navegador" => o with { Navegador = false },
                "--version" or "-v" => o with { Version = true },
                "--ayuda" or "--help" or "-h" => o with { Ayuda = true },
                var otra => throw new OperacionInvalida($"No conozco «{otra}». Escribe lienzo --ayuda para ver las opciones."),
            };
        }
        if (o.Web is null && (o.Generar ? "--generar" : o.Crear is not null ? "--crear" : o.Paginas ? "--paginas" : o.Pagina is not null ? "--pagina" : null) is { } sola) throw new OperacionInvalida($"{sola} necesita --web <ruta>.");
        return o;
    }

    /// <summary>Documentos/Lienzo. Si el sistema no tiene carpeta de documentos, Lienzo en la carpeta de la persona.</summary>
    public static string CarpetaPorDefecto => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } documentos ? documentos : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Lienzo");
}
