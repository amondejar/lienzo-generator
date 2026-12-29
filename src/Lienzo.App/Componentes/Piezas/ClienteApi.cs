using System.Net;
using System.Text.Json;

namespace Lienzo.App.Componentes.Piezas;

public sealed record Listado<T>(IReadOnlyList<T> Elementos, int Pagina, int PorPagina, int Total, string? Fallo = null)
{
    public static readonly Listado<T> Vacio = new([], 1, 1, 0);
    public bool HayMas => Pagina * PorPagina < Total;
}

/// <summary>Las peticiones a los servicios, con el permiso de quien pide la página. Un fallo se cuenta en la página; no la rompe.</summary>
public sealed class ClienteApi(IHttpClientFactory clientes, ILogger<ClienteApi> registro)
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    const string SinConexion = "Ahora mismo no podemos consultar estos datos. Inténtalo dentro de unos minutos.";

    sealed record Pagina<T>(List<T> Items, int Page, int PageSize, int Total);
    sealed record Problema(string? Title, string? Detail, Dictionary<string, string[]>? Errors);

    public async Task<Listado<T>> Listar<T>(string servicio, string ruta, string? pagina, int porPagina, string? orden = null, string? buscar = null, (string Campo, string? Valor)? filtro = null)
    {
        var numero = int.TryParse(pagina, out var n) && n > 0 ? n : 1;
        var consulta = $"{ruta}?page={numero}&pageSize={porPagina}";
        if (orden is not null) consulta += $"&sort={Uri.EscapeDataString(orden)}";
        if (!string.IsNullOrWhiteSpace(buscar)) consulta += $"&search={Uri.EscapeDataString(buscar.Trim())}";
        if (filtro is (var campo, var valor)) consulta += $"&{campo}={Uri.EscapeDataString(valor ?? "")}";
        var (p, fallo, _) = await Leer<Pagina<T>>(servicio, consulta);
        return p?.Items is null ? new([], numero, porPagina, 0, fallo ?? SinConexion) : new(p.Items, p.Page, p.PageSize, p.Total);
    }

    /// <summary>Un elemento. Sin elemento y sin fallo: no existe, o no es de quien lo pide.</summary>
    public async Task<(T? Elemento, string? Fallo)> Ver<T>(string servicio, string ruta, string id) where T : class
    {
        var (e, fallo, estado) = await Leer<T>(servicio, $"{ruta}/{Uri.EscapeDataString(id)}");
        return (e, estado is HttpStatusCode.NotFound or HttpStatusCode.BadRequest ? null : fallo);
    }

    /// <summary>Cómo se llama cada uno de esos elementos, para no enseñar su identificador.</summary>
    public async Task<IReadOnlyDictionary<string, string>> Nombres(string servicio, string ruta, string campo, params IEnumerable<string?> ids)
    {
        var pedidos = ids.OfType<string>().Distinct().Take(50).Select(async id => (id, nombre: Valor((await Leer<JsonElement?>(servicio, $"{ruta}/{Uri.EscapeDataString(id)}")).Item, campo)));
        return (await Task.WhenAll(pedidos)).Where(x => x.nombre is not null).ToDictionary(x => x.id, x => x.nombre!);
    }

    /// <summary>Los elementos entre los que se puede elegir en un formulario: los cien primeros.</summary>
    public async Task<IReadOnlyList<(string Valor, string Nombre)>> Opciones(string servicio, string ruta, string campo)
    {
        var (p, _, _) = await Leer<Pagina<JsonElement>>(servicio, $"{ruta}?page=1&pageSize=100");
        return [.. (p?.Items ?? []).Select(e => (Valor(e, "id") ?? "", Valor(e, campo) ?? "")).Where(o => o.Item1.Length > 0).OrderBy(o => o.Item2, StringComparer.Create(Formato.Idioma, ignoreCase: true))];
    }

    static string? Valor(JsonElement? e, string campo) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(campo, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : null;

    async Task<(T? Item, string? Fallo, HttpStatusCode? Estado)> Leer<T>(string servicio, string direccion)
    {
        try
        {
            using var r = await clientes.CreateClient(servicio).GetAsync(Desde(direccion));
            if (r.IsSuccessStatusCode) return (await r.Content.ReadFromJsonAsync<T>(Json), null, r.StatusCode);
            if ((int)r.StatusCode >= 500) registro.LogError("{Servicio} ha respondido {Estado} al leer {Ruta}.", servicio, (int)r.StatusCode, direccion.Split('?')[0]);
            return (default, Motivo(r.StatusCode) ?? SinConexion, r.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            registro.LogError(e, "No se ha podido leer {Ruta} de {Servicio}.", direccion.Split('?')[0], servicio);
            return (default, SinConexion, null);
        }
    }

    public async Task<Respuesta> Enviar(HttpMethod metodo, string servicio, string ruta, object? cuerpo = null)
    {
        try
        {
            using var peticion = new HttpRequestMessage(metodo, Desde(ruta)) { Content = cuerpo is null ? null : JsonContent.Create(cuerpo, options: Json) };
            using var r = await clientes.CreateClient(servicio).SendAsync(peticion);
            if (r.IsSuccessStatusCode) return new(true, Id: Valor(await Cuerpo<JsonElement?>(r), "id"));
            if ((int)r.StatusCode >= 500)
            {
                registro.LogError("{Servicio} ha respondido {Estado} a {Metodo} {Ruta}.", servicio, (int)r.StatusCode, metodo, ruta);
                return new(false, "No se ha podido guardar. Inténtalo dentro de unos minutos.");
            }
            var p = await Cuerpo<Problema>(r);
            return new(false, Motivo(r.StatusCode) ?? p?.Detail ?? p?.Title ?? "No se ha podido hacer.", p?.Errors);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            registro.LogError(e, "No se ha podido enviar {Metodo} {Ruta} a {Servicio}.", metodo, ruta, servicio);
            return new(false, "No sabemos si se ha guardado, porque se ha cortado la conexión. Compruébalo antes de repetirlo.");
        }
    }

    /// <summary>Lo que diga la respuesta, si dice algo que se entienda: que venga vacía no cambia si ha ido bien o mal.</summary>
    static async Task<T?> Cuerpo<T>(HttpResponseMessage r)
    {
        try { return JsonSerializer.Deserialize<T>(await r.Content.ReadAsStringAsync(), Json); }
        catch (JsonException) { return default; }
    }

    /// <summary>Desde la dirección del servicio, que puede llevar su propia ruta: https://ejemplo.com/servicios/pedidos.</summary>
    static string Desde(string ruta) => ruta.TrimStart('/');

    static string? Motivo(HttpStatusCode estado) => estado switch
    {
        HttpStatusCode.Unauthorized => "Entra con tu cuenta para continuar.",
        HttpStatusCode.Forbidden => "Tu cuenta no tiene permiso para esto.",
        HttpStatusCode.NotFound => "Ya no existe.",
        HttpStatusCode.TooManyRequests => "Hay demasiadas peticiones. Espera un momento.",
        _ => null,
    };
}
