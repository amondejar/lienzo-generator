using Lienzo.App.Componentes.Piezas;
using Lienzo.Nucleo;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Radzen;
using Radzen.Blazor;

namespace Lienzo.App.Componentes;

/// <summary>
/// Dibuja una página, la cabecera o el pie con los mismos componentes que la web, y con datos de muestra. En modo edición marca
/// cada bloque con data-bid para que lienzo.js sepa qué hay debajo del puntero; no añade elementos que cambien el diseño.
/// </summary>
public sealed class PintorBloques : ComponentBase
{
    [Parameter, EditorRequired] public Documento Documento { get; set; } = default!;
    /// <summary>La página, la cabecera o el pie que se dibuja.</summary>
    [Parameter, EditorRequired] public Bloque Zona { get; set; } = default!;
    [Parameter] public DatosWeb Datos { get; set; } = DatosWeb.Ninguno;
    [Parameter] public string? ProyectoId { get; set; }
    [Parameter] public bool Edicion { get; set; }
    /// <summary>Bloques que cambia una propuesta, para señalarlos.</summary>
    [Parameter] public IReadOnlySet<string>? Marcados { get; set; }
    /// <summary>Delante de los enlaces entre páginas, en la vista previa.</summary>
    [Parameter] public string RutaVista { get; set; } = "";

    /// <summary>El elemento de muestra del que salen los huecos «{campo}», y los campos que admite el formulario que lo rodea.</summary>
    readonly record struct Contexto(EntidadDatos? Entidad, int Numero, IReadOnlyList<CampoDatos>? Campos, bool EnFormulario, bool Copia);

    static readonly Dictionary<string, Type> Tipos = new()
    {
        ["RadzenStack"] = typeof(RadzenStack), ["RadzenRow"] = typeof(RadzenRow), ["RadzenColumn"] = typeof(RadzenColumn), ["RadzenCard"] = typeof(RadzenCard),
        ["RadzenText"] = typeof(RadzenText), ["RadzenButton"] = typeof(RadzenButton), ["RadzenLink"] = typeof(RadzenLink), ["RadzenImage"] = typeof(RadzenImage),
        ["RadzenIcon"] = typeof(RadzenIcon), ["RadzenBadge"] = typeof(RadzenBadge), ["RadzenAlert"] = typeof(RadzenAlert),
    };

    static readonly Dictionary<string, Type> Enumerados = new()
    {
        ["AlignItems"] = typeof(AlignItems), ["JustifyContent"] = typeof(JustifyContent), ["TextAlign"] = typeof(TextAlign), ["Variant"] = typeof(Variant),
        ["Orientation"] = typeof(Orientation), ["FlexWrap"] = typeof(FlexWrap), ["TextStyle"] = typeof(TextStyle), ["TagName"] = typeof(TagName),
        ["ButtonStyle"] = typeof(ButtonStyle), ["ButtonSize"] = typeof(ButtonSize), ["BadgeStyle"] = typeof(BadgeStyle), ["AlertStyle"] = typeof(AlertStyle),
    };

    /// <summary>Tipo de componente de Radzen de un bloque. Las pruebas lo usan para comprobar que el catálogo existe de verdad.</summary>
    public static Type? TipoRadzen(string tipoBloque) => GeneradorRazor.Componente(tipoBloque) is { } n ? Tipos[n] : null;
    public static Type TipoEnumerado(string nombre) => Enumerados[nombre];

    protected override void BuildRenderTree(RenderTreeBuilder b)
    {
        foreach (var h in Zona.Hijos) Pintar(b, h, Zona, default);
    }

    void Pintar(RenderTreeBuilder b, Bloque q, Bloque padre, Contexto c)
    {
        b.OpenRegion(0);
        switch (q.Tipo)
        {
            case "Separador":
                b.OpenElement(0, "hr");
                b.SetKey(q.Id);
                Marcar(b, q, c);
                b.AddAttribute(6, "style", GeneradorRazor.EstiloLinea(q));
                b.CloseElement();
                break;
            case "Lista": Lista(b, q, c); break;
            case "Ficha": Apilado(b, q, c, new Contexto(Datos.Buscar(q.Prop("Datos")), 0, null, false, c.Copia), "pz-ficha"); break;
            case "Formulario":
                b.OpenElement(0, "form");
                b.SetKey(q.Id);
                Marcar(b, q, c);
                b.AddAttribute(6, "class", "pz-formulario");
                b.AddAttribute(7, "onsubmit", "return false");   // Aquí no hay a quién enviarlo.
                b.OpenRegion(8);
                var e = Datos.Buscar(q.Prop("Datos"));
                Apilado(b, q, null, c with { EnFormulario = true, Campos = e?.Operacion(q.Prop("Accion"))?.Campos ?? e?.Campos }, null);
                b.CloseRegion();
                b.CloseElement();
                break;
            case "Operacion":
                b.OpenComponent<BotonAccion>(0);
                b.SetKey(q.Id);
                Marcar(b, q, c);
                b.AddAttribute(6, "Nombre", "o" + q.Id);
                b.AddAttribute(7, "AlPulsar", EventCallback.Factory.Create(this, () => { }));
                Propiedades(b, q, c, ["Accion", "AlTerminar"]);
                if (GeneradorRazor.Estilo(q, padre) is { } deAccion) b.AddAttribute(40, "Style", deAccion);
                b.CloseComponent();
                break;
            case "Sesion":
                b.OpenComponent<EntrarSalir>(0);
                b.SetKey(q.Id);
                Marcar(b, q, c);
                b.AddAttribute(6, "Dentro", true);
                b.AddAttribute(7, "Nombre", "Ana");
                Propiedades(b, q, c, []);
                if (GeneradorRazor.Estilo(q, padre) is { } deSesion) b.AddAttribute(40, "Style", deSesion);
                b.CloseComponent();
                break;
            case var tipo when Catalogo.EsCampo(tipo): Campo(b, q, c); break;
            default: Simple(b, q, padre, c); break;
        }
        b.CloseRegion();
    }

    void Simple(RenderTreeBuilder b, Bloque q, Bloque padre, Contexto c)
    {
        var destino = q.Tipo == "Boton" ? q.Prop("Enlace") : null;
        b.OpenComponent(0, string.IsNullOrEmpty(destino) ? TipoRadzen(q.Tipo)! : typeof(BotonEnlace));
        b.SetKey(q.Id);
        Marcar(b, q, c);
        if (GeneradorRazor.Estilo(q, padre) is { } estilo) b.AddAttribute(6, "Style", estilo);
        if (q.Tipo == "Imagen") b.AddAttribute(7, "Path", Imagen(q.Prop("Path")));
        if (q.Tipo == "Aviso") b.AddAttribute(8, "AllowClose", false);
        if (!string.IsNullOrEmpty(destino)) b.AddAttribute(9, "Path", Enlace(Rellenar(destino, c)));
        Propiedades(b, q, c, ["Enlace"]);
        if (Catalogo.De(q).Contenedor)
            b.AddAttribute(50, "ChildContent", (RenderFragment)(d => { foreach (var h in q.Hijos) Pintar(d, h, q, c); }));
        b.CloseComponent();
    }

    /// <summary>Las del catálogo, menos las que no son del componente. Cada una tiene siempre el mismo número, exista o no en el bloque.</summary>
    void Propiedades(RenderTreeBuilder b, Bloque q, Contexto c, string[] menos)
    {
        var props = Catalogo.De(q).Props;
        for (var i = 0; i < props.Count; i++)
        {
            if (q.Prop(props[i].Nombre) is not { } v || menos.Contains(props[i].Nombre) || props[i].Tipo == TipoValor.Imagen) continue;
#pragma warning disable ASP0006 // El número sale del catálogo, que es fijo: es tan estable como un literal.
            b.AddAttribute(10 + i, props[i].Nombre, props[i].Tipo switch
            {
                TipoValor.Opcion => Enum.Parse(Enumerados[props[i].Enumerado!], v),
                TipoValor.SiNo => v == "true",
                TipoValor.Numero => int.Parse(v),
                TipoValor.Enlace => Enlace(Rellenar(v, c)),
                TipoValor.Texto or TipoValor.TextoLargo => Rellenar(v, c),
                _ => (object)v,
            });
#pragma warning restore ASP0006
        }
    }

    void Apilado(RenderTreeBuilder b, Bloque q, Contexto? marca, Contexto dentro, string? clase)
    {
        b.OpenComponent<RadzenStack>(0);
        b.SetKey(q.Id);
        if (marca is { } m) Marcar(b, q, m);
        if (clase is not null) b.AddAttribute(6, "class", clase);
        if (q.Prop("AlignItems") is { } a) b.AddAttribute(7, "AlignItems", Enum.Parse<AlignItems>(a));
        b.AddAttribute(8, "Gap", q.Prop("Gap") ?? "1rem");
        b.AddAttribute(9, "ChildContent", (RenderFragment)(d => { foreach (var h in q.Hijos) Pintar(d, h, q, dentro); }));
        b.CloseComponent();
    }

    void Lista(RenderTreeBuilder b, Bloque q, Contexto c)
    {
        var e = Datos.Buscar(q.Prop("Datos"));
        b.OpenElement(0, "div");
        b.SetKey(q.Id);
        Marcar(b, q, c);
        b.AddAttribute(6, "class", "pz-datos");
        if (q.Prop("Buscar") == "true" && e?.Buscar == true) { b.OpenComponent<Buscador>(7); b.CloseComponent(); }
        b.OpenElement(8, "div");
        b.AddAttribute(9, "class", "pz-lista");
        b.AddAttribute(10, "style", GeneradorRazor.EstiloLista(q));
        for (var i = 0; i < (e is null || q.Hijos.Count == 0 ? 1 : Muestra.Elementos); i++)
        {
            // Solo se edita el primero: los demás enseñan cómo quedará la lista.
            var copia = c.Copia || i > 0;
            b.OpenElement(11, "div");
            b.SetKey(i);
            b.AddAttribute(12, "class", Edicion && i > 0 ? "pz-elemento lz-copia" : "pz-elemento");
            b.OpenRegion(13);
            foreach (var h in q.Hijos) Pintar(b, h, q, new Contexto(e, i, null, false, copia));
            b.CloseRegion();
            b.CloseElement();
        }
        b.CloseElement();
        b.CloseElement();
    }

    void Campo(RenderTreeBuilder b, Bloque q, Contexto c)
    {
        var campo = c.Campos?.FirstOrDefault(x => x.Nombre.Equals(q.Prop("Dato"), StringComparison.OrdinalIgnoreCase));
        var tipo = GeneradorRazor.TipoDeEntrada(q, campo);
        b.OpenComponent<Campo>(0);
        b.SetKey(q.Id);
        Marcar(b, q, c);
        b.AddAttribute(6, "Tipo", tipo);
        b.AddAttribute(7, "Nombre", "c" + q.Id);
        b.AddAttribute(8, "Etiqueta", q.Prop("Text") ?? campo?.Nombrado ?? "");
        if (tipo == "opcion")
            b.AddAttribute(9, "Opciones", (IReadOnlyList<(string, string)>)[.. campo switch
            {
                { Referencia: not null } => Enumerable.Range(0, Muestra.Elementos).Select(i => Ver(Muestra.Valor(campo, i, Datos))).Select(n => (n, n)),
                not null => campo.Opciones!.Select(o => (o.Valor, o.Nombre)),
                null => GeneradorRazor.OpcionesPropias(q).Select(o => (o, o)),
            }]);
        b.CloseComponent();
    }

    void Marcar(RenderTreeBuilder b, Bloque q, Contexto c)
    {
        if (!Edicion || c.Copia) return;
        b.AddAttribute(1, "data-bid", q.Id);
        b.AddAttribute(2, "data-tipo", q.Tipo);
        b.AddAttribute(3, "draggable", "true");
        if (Marcados?.Contains(q.Id) == true) b.AddAttribute(4, "data-propuesto", "");
        if (Catalogo.De(q).Contenedor && q.Hijos.Count == 0) b.AddAttribute(5, "data-vacio", "Suelta algo aquí");
    }

    string Rellenar(string texto, Contexto c) => c.Entidad is not { } e ? texto
        : string.Concat(Huecos.Partir(texto, e).Select(t => t.Fijo ?? Ver(Muestra.Valor(t.Campo!, c.Numero, Datos))));

    /// <summary>El título de la pestaña, relleno como lo estará en la web: con el elemento de su ficha.</summary>
    public static string Titulo(Bloque pagina, DatosWeb datos) =>
        pagina.Prop("Titulo") is not { } t ? "" : datos.Buscar(pagina.Recorrer().FirstOrDefault(b => b.Tipo == "Ficha")?.Prop("Datos")) is not { } e ? t
        : string.Concat(Huecos.Partir(t, e).Select(x => x.Fijo ?? Ver(Muestra.Valor(x.Campo!, 0, datos))));

    static string Ver(object? v) => v switch
    {
        long n => Formato.Ver(n), decimal d => Formato.Ver(d), bool s => Formato.Ver(s), DateOnly f => Formato.Ver(f), DateTimeOffset h => Formato.Ver(h), _ => v as string ?? "",
    };

    string Imagen(string? ruta) => string.IsNullOrEmpty(ruta) ? GeneradorRazor.ImagenPendiente
        : ruta.StartsWith("imagenes/", StringComparison.Ordinal) && ProyectoId is not null ? $"archivos/{ProyectoId}/{ruta}" : ruta;

    /// <summary>En la vista previa, los enlaces entre páginas se quedan en ella.</summary>
    string Enlace(string e)
    {
        e = GeneradorRazor.EnlaceFinal(e, Documento, Zona);
        return RutaVista.Length == 0 || !e.StartsWith('/') || e.StartsWith("/bff/", StringComparison.Ordinal) ? e : RutaVista + (e == "/" ? "" : e);
    }
}
