using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace Lienzo.App.Componentes.Piezas;

/// <summary>Cómo responde una página, y a dónde se va después de enviar algo. Siempre se redirige: así, recargar no lo repite.</summary>
public static class NavegacionWeb
{
    // Solo la ruta: detrás de un gateway, la dirección completa podría no ser la que ve la persona.
    static string Ruta(string direccion) => new Uri(direccion).PathAndQuery;

    /// <summary>La misma página, diciendo que ese formulario se ha enviado.</summary>
    public static void VolverCon(this NavigationManager navegacion, string hecho) => navegacion.NavigateTo(Ruta(navegacion.GetUriWithQueryParameter("hecho", hecho)));

    public static void Recargar(this NavigationManager navegacion) => navegacion.NavigateTo(Ruta(navegacion.Uri));

    /// <summary>Si quien pide la página ha entrado y tiene alguno de esos roles («*»: cualquiera). Solo decide qué se enseña: quien lo comprueba es el servicio.</summary>
    public static bool Puede(this HttpContext http, params string[] roles) => http.User.Identity?.IsAuthenticated == true && (roles.Contains("*") || roles.Any(r => Roles(http.User).Contains(r, StringComparer.OrdinalIgnoreCase)));

    /// <summary>Cada proveedor los pone en un sitio: realm_access.roles (Keycloak), roles o role.</summary>
    static IEnumerable<string> Roles(ClaimsPrincipal quien)
    {
        foreach (var c in quien.Claims)
        {
            if (c.Type is "roles" or "role" or ClaimTypes.Role) yield return c.Value;
            if (c.Type != "realm_access") continue;
            using var json = JsonDocument.Parse(c.Value);
            if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array) continue;
            foreach (var r in roles.EnumerateArray()) if (r.GetString() is { } rol) yield return rol;
        }
    }

    /// <summary>
    /// Responde con ese estado (404 si algo no existe) y con esta misma página. Se pone al empezar a responder: si se pusiera
    /// antes, Blazor la cambiaría por la de «no encontrada».
    /// </summary>
    public static void Responder(this HttpContext http, int estado) => http.Response.OnStarting(() =>
    {
        http.Response.StatusCode = estado;
        return Task.CompletedTask;
    });
}
