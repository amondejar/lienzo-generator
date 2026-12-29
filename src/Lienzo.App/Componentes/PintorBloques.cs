using Lienzo.Nucleo;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Radzen;
using Radzen.Blazor;

namespace Lienzo.App.Componentes;

/// <summary>
/// Dibuja un documento con los componentes reales de Radzen. En modo edición marca cada bloque con
/// data-bid para que lienzo.js sepa qué hay debajo del puntero; no añade elementos que cambien el diseño.
/// </summary>
public sealed class PintorBloques : ComponentBase
{
    [Parameter, EditorRequired] public Documento Documento { get; set; } = default!;
    [Parameter] public string? ProyectoId { get; set; }
    [Parameter] public bool Edicion { get; set; }
    /// <summary>Bloques que cambia una propuesta, para señalarlos.</summary>
    [Parameter] public IReadOnlySet<string>? Marcados { get; set; }
    [Parameter] public string RutaVista { get; set; } = "";
    [Inject] NavigationManager Navegacion { get; set; } = default!;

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
        foreach (var h in Documento.Raiz.Hijos) Pintar(b, h, Documento.Raiz);
    }

    void Pintar(RenderTreeBuilder b, Bloque q, Bloque padre)
    {
        b.OpenRegion(0);
        switch (q.Tipo)
        {
            case "Separador":
                b.OpenElement(0, "hr");
                b.SetKey(q.Id);
                Marcar(b, q);
                b.AddAttribute(5, "style", GeneradorRazor.EstiloLinea(q));
                b.CloseElement();
                break;
            case "CampoTexto": Campo<RadzenTextBox>(b, q); break;
            case "AreaTexto": Campo<RadzenTextArea>(b, q, ("Rows", 4)); break;
            case "Fecha": Campo<RadzenDatePicker<DateTime?>>(b, q, ("DateFormat", "dd/MM/yyyy")); break;
            case "Casilla":
                b.OpenComponent<RadzenStack>(0);
                b.SetKey(q.Id);
                Marcar(b, q);
                b.AddAttribute(5, "Orientation", Orientation.Horizontal);
                b.AddAttribute(6, "AlignItems", AlignItems.Center);
                b.AddAttribute(7, "Gap", "0.5rem");
                b.AddAttribute(8, "ChildContent", (RenderFragment)(c =>
                {
                    c.OpenComponent<RadzenCheckBox<bool>>(0);
                    c.AddAttribute(1, "Name", "c" + q.Id);
                    c.CloseComponent();
                    c.OpenComponent<RadzenLabel>(2);
                    c.AddAttribute(3, "Text", q.Prop("Text") ?? "");
                    c.AddAttribute(4, "Component", "c" + q.Id);
                    c.CloseComponent();
                }));
                b.CloseComponent();
                break;
            default: Simple(b, q, padre); break;
        }
        b.CloseRegion();
    }

    void Simple(RenderTreeBuilder b, Bloque q, Bloque padre)
    {
        b.OpenComponent(0, TipoRadzen(q.Tipo)!);
        b.SetKey(q.Id);
        Marcar(b, q);
        if (GeneradorRazor.Estilo(q, padre) is { } estilo) b.AddAttribute(6, "Style", estilo);
        if (q.Tipo == "Imagen") b.AddAttribute(7, "Path", Imagen(q.Prop("Path")));
        if (q.Tipo == "Boton" && !Edicion && q.Prop("Enlace") is { Length: > 0 } destino)
            b.AddAttribute(8, "Click", EventCallback.Factory.Create<MouseEventArgs>(this, () => Navegacion.NavigateTo(Enlace(destino))));

        // Cada propiedad del catálogo tiene siempre el mismo número de secuencia, exista o no en el bloque.
        var props = Catalogo.De(q).Props;
        for (var i = 0; i < props.Count; i++)
        {
            if (q.Prop(props[i].Nombre) is not { } v || props[i].Nombre == "Enlace" || props[i].Tipo == TipoValor.Imagen) continue;
#pragma warning disable ASP0006 // El número sale del catálogo, que es fijo: es tan estable como un literal.
            b.AddAttribute(10 + i, props[i].Nombre, props[i].Tipo switch
            {
                TipoValor.Opcion => Enum.Parse(Enumerados[props[i].Enumerado!], v),
                TipoValor.SiNo => v == "true",
                TipoValor.Numero => int.Parse(v),
                TipoValor.Enlace => Enlace(v),
                _ => (object)v,
            });
#pragma warning restore ASP0006
        }
        if (Catalogo.De(q).Contenedor)
            b.AddAttribute(50, "ChildContent", (RenderFragment)(c => { foreach (var h in q.Hijos) Pintar(c, h, q); }));
        b.CloseComponent();
    }

    void Campo<T>(RenderTreeBuilder b, Bloque q, (string, object)? extra = null) where T : IComponent
    {
        b.OpenComponent<RadzenFormField>(0);
        b.SetKey(q.Id);
        Marcar(b, q);
        b.AddAttribute(6, "Text", q.Prop("Text") ?? "");
        b.AddAttribute(7, "Component", "c" + q.Id);
        b.AddAttribute(8, "ChildContent", (RenderFragment)(c =>
        {
            c.OpenComponent<T>(0);
            c.AddAttribute(1, "Name", "c" + q.Id);
            if (extra is (var n, var v)) c.AddAttribute(2, n, v);
            c.CloseComponent();
        }));
        b.CloseComponent();
    }

    void Marcar(RenderTreeBuilder b, Bloque q)
    {
        if (!Edicion) return;
        b.AddAttribute(1, "data-bid", q.Id);
        b.AddAttribute(2, "data-tipo", q.Tipo);
        b.AddAttribute(3, "draggable", "true");
        if (Marcados?.Contains(q.Id) == true) b.AddAttribute(4, "data-propuesto", "");
        if (Catalogo.De(q).Contenedor && q.Hijos.Count == 0) b.AddAttribute(5, "data-vacio", "Suelta algo aquí");
    }

    string Imagen(string? ruta) => string.IsNullOrEmpty(ruta) ? GeneradorRazor.ImagenPendiente
        : ruta.StartsWith("imagenes/", StringComparison.Ordinal) && ProyectoId is not null ? $"archivos/{ProyectoId}/{ruta}" : ruta;

    // En la vista previa solo existe esta página: las rutas internas se quedan en ella.
    string Enlace(string e) => e.StartsWith('#') ? RutaVista + e : e.Contains(':') ? e : RutaVista;
}
