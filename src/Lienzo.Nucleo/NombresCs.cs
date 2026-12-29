namespace Lienzo.Nucleo;

/// <summary>Los nombres de C# de los datos: siempre válidos y sin repetir, vengan como vengan en datos.json.</summary>
static class NombresCs
{
    static readonly HashSet<string> Palabras = [.. ("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while "
        + "await async var dynamic nameof when where yield value field record required init with and or not managed unmanaged nint nuint").Split(' ')];
    /// <summary>Lo que ya tiene cualquier objeto o componente, y lo que usan las páginas.</summary>
    public static readonly string[] DeObjetos = ["Equals", "GetHashCode", "GetType", "ToString", "Finalize", "MemberwiseClone", "ReferenceEquals", "EqualityContract", "PrintMembers", "Clone", "Deconstruct"];
    static readonly string[] DePaginas = ["Api", "Navegacion", "Http", "Envios", "Id", "Hecho", "leer", "cuerpo", "id", "Datos", "Assets", "AssignedRenderMode", "RendererInfo", "StateHasChanged", "InvokeAsync", "Dispose", "Attach",
        "BuildRenderTree", "OnInitialized", "OnInitializedAsync", "OnParametersSet", "OnParametersSetAsync", "OnAfterRender", "OnAfterRenderAsync", "SetParametersAsync", "ShouldRender", "DispatchExceptionAsync", "Ver", "Nombre", "EnEnlace", "EnCampo", "Direccion", "Idioma", "Zona", "args"];

    public static string Escapar(string nombre) => Palabras.Contains(nombre) ? "@" + nombre : nombre;

    /// <summary>Reparte nombres sin repetir ninguno.</summary>
    public sealed class Reparto(params IEnumerable<string> ocupados)
    {
        readonly HashSet<string> usados = new(ocupados, StringComparer.OrdinalIgnoreCase);
        public string Libre(string nombre)
        {
            var libre = Palabras.Contains(nombre) ? nombre + "Dato" : nombre;
            for (var i = 2; !usados.Add(libre); i++) libre = nombre + i;
            return libre;
        }
    }

    public static Reparto ParaPagina() => new(DeObjetos.Concat(DePaginas));

    /// <summary>Clase de cada entidad. Si dos servicios tienen una con el mismo nombre, lleva delante el del servicio.</summary>
    public static string Clase(DatosWeb datos, string clave)
    {
        var (servicio, entidad) = datos.Entidades.First(x => DatosWeb.Clave(x.Servicio, x.Entidad) == clave);
        var pascal = GeneradorRazor.Pascal(entidad.Nombre, "Dato");
        var repetida = datos.Entidades.Count(x => GeneradorRazor.Pascal(x.Entidad.Nombre, "Dato").Equals(pascal, StringComparison.OrdinalIgnoreCase)) > 1;
        // Estos chocarían con lo que usa el propio archivo de datos.
        return repetida ? GeneradorRazor.Pascal(servicio.Nombre, "Servicio") + pascal : DeObjetos.Contains(pascal) || pascal is "JsonPropertyName" or "JsonElement" or "DateOnly" or "DateTimeOffset" or "IReadOnlyList" ? pascal + "Dato" : pascal;
    }

    /// <summary>Propiedad de cada campo (y, en las opciones, la de su nombre legible).</summary>
    public static IReadOnlyDictionary<string, string> Propiedades(string clase, IEnumerable<CampoDatos> campos)
    {
        var reparto = new Reparto(DeObjetos.Append(clase).Append("Id"));
        var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["id"] = "Id" };
        foreach (var c in campos.Where(c => !c.Nombre.Equals("id", StringComparison.OrdinalIgnoreCase)))
        {
            mapa[c.Nombre] = reparto.Libre(GeneradorRazor.Pascal(c.Nombre, "Campo"));
            if (c.Tipo == TipoDato.Opcion) mapa[c.Nombre + "/nombre"] = reparto.Libre(mapa[c.Nombre] + "Nombre");
            if (c.Tipo == TipoDato.Opcion) mapa[c.Nombre + "/opciones"] = reparto.Libre(mapa[c.Nombre] + "Opciones");
        }
        return mapa;
    }

    public static string TipoCs(CampoDatos c) => c.Tipo switch
    {
        TipoDato.Entero => "long?", TipoDato.Decimal => "decimal?", TipoDato.SiNo => "bool?", TipoDato.Fecha => "DateOnly?", TipoDato.FechaHora => "DateTimeOffset?", TipoDato.Otro => "JsonElement?", _ => "string?",
    };
}
