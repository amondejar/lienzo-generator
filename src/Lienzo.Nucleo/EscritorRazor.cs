using System.Globalization;
using System.Text;

namespace Lienzo.Nucleo;

/// <summary>Escribe un .razor. Primero el contenido, que descubre qué datos hacen falta; después, el código que los pide.</summary>
sealed class EscritorRazor(Documento doc, DatosWeb datos, Bloque zona)
{
    /// <summary>El elemento del que salen los huecos «{campo}» en este punto de la página.</summary>
    sealed record Contexto(string Clave, EntidadDatos Entidad, string Clase, string Variable, Dictionary<string, string> Nombres)
    {
        public required IReadOnlyDictionary<string, string> Propiedades { get; init; }
    }

    sealed class FormularioCs
    {
        public required string Nombre { get; init; }
        public string Propiedad => GeneradorRazor.Pascal(Nombre, "Formulario");
        public string Clase => Propiedad + "Datos";
        public string Respuesta => Nombre + "Respuesta";
        public List<(string Propiedad, string Dato, string Tipo, CampoDatos? Campo, bool Obligatorio)> Campos { get; } = [];
        public readonly NombresCs.Reparto Reparto = new(NombresCs.DeObjetos);
    }

    readonly List<LineaCodigo> lineas = [];
    readonly List<string> miembros = [], carga = [], metodos = [];
    readonly NombresCs.Reparto nombres = NombresCs.ParaPagina();
    bool usaApi, usaEnvios, usaNavegacion, usaHttp, usaHecho;
    Contexto? deLaPagina;
    int listas;

    bool PorId => zona.Prop("Ruta")?.EndsWith("/{id}", StringComparison.Ordinal) == true;
    static string Lit(string t) => GeneradorRazor.Literal(t);

    void L(string texto, int n = 0, string? id = null) => lineas.Add(new(new string(' ', n * 4) + texto, id));

    public IReadOnlyList<LineaCodigo> Escribir()
    {
        foreach (var h in zona.Hijos) { L(""); Pintar(h, 0, zona, null, null); }
        var cuerpo = lineas.ToList();
        lineas.Clear();

        if (zona.Tipo == Documento.Pagina)
        {
            L($"@page \"{zona.Prop("Ruta")!.Replace("{id}", "{Id}")}\"");
            if (datos.ConSesion && zona.Prop("SoloSesion") == "true") L("@attribute [Authorize]");
        }
        if (usaApi) L("@inject ClienteApi Api");
        if (usaEnvios) L("@inject IRecibeFormularios Envios");
        if (usaNavegacion) L("@inject NavigationManager Navegacion");
        if (zona.Tipo == Documento.Pagina)
        {
            if (lineas.Count > 1 || cuerpo.Count > 0) L("");
            var titulo = zona.Prop("Titulo") ?? doc.Nombre;
            L(deLaPagina is { } c && Huecos.Partir(titulo, c.Entidad).Any(x => x.Campo is not null)
                ? $"<PageTitle>@({c.Variable} is null ? {Lit(doc.Nombre)} : {Expresion(titulo, c)})</PageTitle>" : $"<PageTitle>@({Lit(titulo)})</PageTitle>");
            if (zona.Prop("Descripcion") is { Length: > 0 } descripcion) L($"<HeadContent><meta name=\"description\" content={GeneradorRazor.Atributo(descripcion)} /></HeadContent>");
        }
        lineas.AddRange(lineas.Count == 0 && cuerpo.Count > 0 ? cuerpo.Skip(1) : cuerpo);

        if (usaHecho) miembros.Insert(0, "[SupplyParameterFromQuery(Name = \"hecho\")] string? Hecho { get; set; }");
        if (usaHttp) miembros.Insert(0, "[CascadingParameter] HttpContext Http { get; set; } = default!;");
        if (PorId) miembros.Insert(0, "[Parameter] public string Id { get; set; } = \"\";");
        if (miembros.Count == 0 && carga.Count == 0) return lineas;
        L("");
        L("@code {");
        foreach (var m in miembros) L(m, 1);
        if (carga.Count > 0)
        {
            L("");
            var espera = carga.Any(c => c.Contains("await "));
            L(espera ? "protected override async Task OnInitializedAsync()" : "protected override void OnInitialized()", 1);
            L("{", 1);
            foreach (var c in carga) L(c, 2);
            L("}", 1);
        }
        foreach (var m in metodos) L(m, m.Length == 0 ? 0 : 1);
        L("}");
        return lineas;
    }

    // Textos con huecos.

    string Expresion(string texto, Contexto? c, bool enlace = false)
    {
        if (c is null) return Lit(texto);
        var trozos = Huecos.Partir(texto, c.Entidad);
        // «{web}» entero: la dirección es el dato. En cualquier otro sitio, el dato no puede cambiar a dónde lleva el enlace.
        if (enlace && trozos is [(null, { Formato: "web" } web)]) return $"Direccion({c.Variable}.{c.Propiedades[web.Nombre]})";
        var partes = trozos.Select(t => t.Campo is { } campo ? enlace ? $"EnEnlace({Dato(campo, c, crudo: true)})" : Dato(campo, c) : Lit(t.Fijo!)).ToList();
        return partes.Count switch { 0 => "\"\"", 1 => partes[0], _ => string.Join(" + ", partes) };
    }

    static string Dato(CampoDatos campo, Contexto c, bool crudo = false)
    {
        var valor = $"{c.Variable}.{c.Propiedades[campo.Nombre]}";
        if (!crudo && campo.Tipo == TipoDato.Opcion) return $"{c.Variable}.{c.Propiedades[campo.Nombre + "/nombre"]}";
        if (!crudo && c.Nombres.TryGetValue(campo.Nombre, out var mapa)) return $"Nombre({mapa}, {valor})";
        return $"Ver({valor})";
    }

    string AtributoTexto(string texto, Contexto? c) => c is not null && Huecos.Partir(texto, c.Entidad).Any(t => t.Campo is not null) ? $"\"@({Expresion(texto, c)})\"" : GeneradorRazor.Atributo(texto);

    string ExpresionEnlace(string enlace, Contexto? c)
    {
        enlace = GeneradorRazor.EnlaceFinal(enlace, doc, zona);
        if (c is not null && Huecos.Partir(enlace, c.Entidad).Any(t => t.Campo is not null)) return Expresion(enlace, c, enlace: true);
        // Sin ficha ni lista, {id} es el de la propia página.
        if (PorId && enlace.Contains("{id}")) return string.Join(" + EnEnlace(Id) + ", enlace.Split("{id}").Select(Lit)) is var e && e.EndsWith(" + \"\"", StringComparison.Ordinal) ? e[..^5] : e;
        return Lit(enlace);
    }

    string AtributoEnlace(string enlace, Contexto? c)
    {
        var e = ExpresionEnlace(enlace, c);
        var fijo = GeneradorRazor.EnlaceFinal(enlace, doc, zona);
        return e == Lit(fijo) ? GeneradorRazor.Atributo(fijo) : $"\"@({e})\"";
    }

    /// <summary>Todos los textos de un trozo de página, para saber qué nombres de otras entidades hay que pedir.</summary>
    static IEnumerable<string> Textos(Bloque b) =>
        Catalogo.De(b).Props.Where(p => p.Tipo is TipoValor.Texto or TipoValor.TextoLargo).Select(p => b.Prop(p.Nombre)).OfType<string>()
            .Concat(b.Tipo == "Lista" ? [] : b.Hijos.SelectMany(Textos));

    /// <summary>Pide los nombres de lo que se enseña por su identificador («{courtId}»).</summary>
    Dictionary<string, string> PedirNombres(Bloque b, EntidadDatos entidad, IReadOnlyDictionary<string, string> propiedades, string variable, Func<string, string> ids, string? titulo = null)
    {
        var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var usados = b.Hijos.SelectMany(Textos).Append(titulo ?? "").SelectMany(Huecos.Nombres).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var campo in usados.Select(entidad.Campo).OfType<CampoDatos>().Where(c => c.Referencia is not null))
        {
            if (datos.Buscar(campo.Referencia) is not { CampoTitulo: { } nombre } otra) continue;
            var v = nombres.Libre(variable + propiedades[campo.Nombre]);
            miembros.Add($"IReadOnlyDictionary<string, string> {v} = new Dictionary<string, string>();");
            carga.Add($"{v} = await Api.Nombres({Lit(datos.ServicioDe(campo.Referencia)!.Nombre)}, {Lit(otra.Ruta)}, {Lit(nombre.Nombre)}, {ids(propiedades[campo.Nombre])});");
            mapa[campo.Nombre] = v;
        }
        return mapa;
    }

    // Bloques.

    void Pintar(Bloque b, int n, Bloque padre, Contexto? c, FormularioCs? f)
    {
        switch (b.Tipo)
        {
            case "Separador": L($"<hr style=\"{GeneradorRazor.EstiloLinea(b)}\" />", n, b.Id); return;
            case "Lista": Lista(b, n, c); return;
            case "Ficha": Ficha(b, n); return;
            case "Formulario": Formulario(b, n, c); return;
            case "Operacion": Operacion(b, n, padre, c); return;
            case "Sesion":
                if (!datos.ConSesion) { Falta(b, n, "la web no tiene sesión"); return; }
                L($"<EntrarSalir Text={GeneradorRazor.Atributo(b.Prop("Text") ?? "Entrar")} TextoSalir={GeneradorRazor.Atributo(b.Prop("TextoSalir") ?? "Salir")} VerNombre=\"{b.Prop("VerNombre") ?? "false"}\"{Style(b, padre)} />", n, b.Id);
                return;
            case var tipo when Catalogo.EsCampo(tipo):
                if (f is not null) Campo(b, n, f);
                return;
        }

        var componente = GeneradorRazor.Componente(b.Tipo)!;
        var destino = b.Tipo == "Boton" ? b.Prop("Enlace") : null;
        if (!string.IsNullOrEmpty(destino)) componente = "BotonEnlace";
        var abre = new StringBuilder("<" + componente);
        foreach (var def in Catalogo.De(b).Props)
        {
            if (b.Prop(def.Nombre) is not { } v) continue;
            if (def.Nombre == "Enlace")
            {
                if (v.Length > 0) abre.Append(" Path=").Append(AtributoEnlace(v, c));
                continue;
            }
            abre.Append(' ').Append(def.Nombre).Append('=').Append(def.Tipo switch
            {
                TipoValor.Opcion => $"\"{def.Enumerado}.{v}\"",
                TipoValor.Enlace => AtributoEnlace(v, c),
                TipoValor.Texto or TipoValor.TextoLargo => AtributoTexto(v, c),
                _ => GeneradorRazor.Atributo(v),
            });
        }
        if (b.Tipo == "Imagen" && string.IsNullOrEmpty(b.Prop("Path"))) abre.Append($" Path=\"{GeneradorRazor.ImagenPendiente}\"");
        if (b.Tipo == "Aviso") abre.Append(" AllowClose=\"false\"");
        if (b.Tipo == "Enlace" && b.Prop("Path")?.StartsWith("/bff/", StringComparison.Ordinal) == true) abre.Append(" data-enhance-nav=\"false\"");
        if (b.Tipo == "Boton" && string.IsNullOrEmpty(destino) && f is not null) abre.Append(" ButtonType=\"ButtonType.Submit\"");
        abre.Append(Style(b, padre));

        if (b.Hijos.Count == 0) { L(abre + " />", n, b.Id); return; }
        L(abre + ">", n, b.Id);
        foreach (var h in b.Hijos) Pintar(h, n + 1, b, c, f);
        L($"</{componente}>", n, b.Id);
    }

    static string Style(Bloque b, Bloque padre) => GeneradorRazor.Estilo(b, padre) is { } e ? $" Style=\"{e}\"" : "";

    /// <summary>Un bloque a medio configurar no rompe la web: se queda en un comentario.</summary>
    void Falta(Bloque b, int n, string motivo) => L($"@* {Catalogo.De(b).Nombre}: {motivo}. *@", n, b.Id);

    static string Apilado(Bloque b, string gap, string? clase = null) => $"<RadzenStack{(clase is null ? "" : $" class=\"{clase}\"")}{(b.Prop("AlignItems") is { } a ? $" AlignItems=\"AlignItems.{a}\"" : "")} Gap=\"{b.Prop("Gap") ?? gap}\">";

    void Lista(Bloque b, int n, Contexto? padre)
    {
        var clave = b.Prop("Datos");
        if (datos.Buscar(clave) is not { } e) { Falta(b, n, "falta elegir de qué datos es"); return; }
        usaApi = true;
        var servicio = datos.ServicioDe(clave)!.Nombre;
        var clase = NombresCs.Clase(datos, clave!);
        var propiedades = NombresCs.Propiedades(clase, e.Campos);
        var uno = nombres.Libre(GeneradorRazor.Camel(GeneradorRazor.Pascal(e.Nombre, "elemento")));
        var lista = nombres.Libre(uno + "Lista");
        var sufijo = ++listas == 1 ? "" : listas.ToString(CultureInfo.InvariantCulture);
        var pagina = nombres.Libre(GeneradorRazor.Pascal(lista, "") + "Pagina");
        var conBuscador = b.Prop("Buscar") == "true" && e.Buscar;
        var buscar = conBuscador ? nombres.Libre(GeneradorRazor.Pascal(lista, "") + "Buscar") : null;
        var filtro = padre is not null && b.Prop("Relacion") is { } r && e.Filtros!.Contains(r, StringComparer.OrdinalIgnoreCase) ? e.Campo(r) : null;

        miembros.Add($"[SupplyParameterFromQuery(Name = \"pagina{sufijo}\")] string? {pagina} {{ get; set; }}");
        if (conBuscador) miembros.Add($"[SupplyParameterFromQuery(Name = \"buscar{sufijo}\")] string? {buscar} {{ get; set; }}");
        miembros.Add($"Listado<Datos.{clase}> {lista} = Listado<Datos.{clase}>.Vacio;");
        var orden = b.Prop("Orden") is { } o && e.Orden!.Contains(o.TrimStart('-'), StringComparer.OrdinalIgnoreCase) ? $", orden: {Lit(o)}" : "";
        carga.Add($"{lista} = await Api.Listar<Datos.{clase}>({Lit(servicio)}, {Lit(e.Ruta)}, {pagina}, {b.Prop("PorPagina") ?? "12"}{orden}{(conBuscador ? $", buscar: {buscar}" : "")}{(filtro is null ? "" : $", filtro: ({Lit(filtro.Nombre)}, Id)")});");
        var c = new Contexto(clave!, e, clase, uno, PedirNombres(b, e, propiedades, uno, p => $"{lista}.Elementos.Select(x => x.{p})")) { Propiedades = propiedades };

        L("<div class=\"pz-datos\">", n++, b.Id);
        if (conBuscador) L($"<Buscador Nombre=\"buscar{sufijo}\" Pagina=\"pagina{sufijo}\" Valor=\"@{buscar}\" />", n, b.Id);
        L($"@if ({lista}.Elementos.Count == 0)", n, b.Id);
        L("{", n);
        L($"<p class=\"pz-vacio\">@({lista}.Fallo ?? {Lit(b.Prop("SinDatos") ?? "Todavía no hay nada.")})</p>", n + 1, b.Id);
        L("}", n);
        L($"<div class=\"pz-lista\" style=\"{GeneradorRazor.EstiloLista(b)}\">", n, b.Id);
        L($"@foreach (var {uno} in {lista}.Elementos)", n + 1, b.Id);
        L("{", n + 1);
        L("<div class=\"pz-elemento\">", n + 2);
        foreach (var h in b.Hijos) Pintar(h, n + 3, b, c, null);
        L("</div>", n + 2);
        L("}", n + 1);
        L("</div>", n, b.Id);
        L($"<Paginador Nombre=\"pagina{sufijo}\" Actual=\"{lista}.Pagina\" PorPagina=\"{lista}.PorPagina\" Total=\"{lista}.Total\" />", n, b.Id);
        L("</div>", --n, b.Id);
    }

    void Ficha(Bloque b, int n)
    {
        var clave = b.Prop("Datos");
        if (datos.Buscar(clave) is not { } e) { Falta(b, n, "falta elegir de qué datos es"); return; }
        if (!PorId) { Falta(b, n, "la dirección de la página tiene que terminar en {id}"); return; }
        usaApi = usaHttp = true;
        var clase = NombresCs.Clase(datos, clave!);
        var propiedades = NombresCs.Propiedades(clase, e.Campos);
        var uno = nombres.Libre(GeneradorRazor.Camel(GeneradorRazor.Pascal(e.Nombre, "elemento")));
        var fallo = nombres.Libre(uno + "Fallo");
        miembros.Add($"Datos.{clase}? {uno};");
        miembros.Add($"string? {fallo};");
        carga.Add($"({uno}, {fallo}) = await Api.Ver<Datos.{clase}>({Lit(datos.ServicioDe(clave)!.Nombre)}, {Lit(e.Ruta)}, Id);");
        carga.Add($"if ({uno} is null) Http.Responder({fallo} is null ? 404 : 503);");
        var c = new Contexto(clave!, e, clase, uno, PedirNombres(b, e, propiedades, uno, p => $"{uno}?.{p}", deLaPagina is null ? zona.Prop("Titulo") : null)) { Propiedades = propiedades };
        deLaPagina ??= c;

        L($"@if ({uno} is null)", n, b.Id);
        L("{", n);
        L($"<p class=\"pz-vacio\">@({fallo} ?? {Lit(b.Prop("NoExiste") ?? "No lo encontramos. Puede que ya no exista.")})</p>", n + 1, b.Id);
        L("}", n);
        L("else", n);
        L("{", n);
        L(Apilado(b, "1rem", "pz-ficha"), n + 1, b.Id);
        foreach (var h in b.Hijos) Pintar(h, n + 2, b, c, null);
        L("</RadzenStack>", n + 1, b.Id);
        L("}", n);
    }

    void Operacion(Bloque b, int n, Bloque padre, Contexto? c)
    {
        if (c is null) { Falta(b, n, "tiene que ir dentro de una lista o de una ficha con datos"); return; }
        var accion = b.Prop("Accion");
        var op = c.Entidad.Operacion(accion);
        var borrar = accion == "borrar" && c.Entidad.Acciones!.Contains("borrar");
        if (op is null && !borrar) { Falta(b, n, "falta elegir qué hace"); return; }
        usaApi = usaNavegacion = true;
        var nombre = nombres.Libre(GeneradorRazor.Camel(GeneradorRazor.Pascal(accion!, "accion")) + c.Clase);
        var metodo = nombres.Libre("Al" + GeneradorRazor.Pascal(nombre, ""));
        var (respuesta, de) = (nombres.Libre(nombre + "Respuesta"), nombres.Libre(nombre + "De"));
        miembros.Add($"Respuesta? {respuesta};");
        miembros.Add($"string? {de};");

        var si = Condicion(c.Entidad, accion!, c);
        if (si is not null)
        {
            L($"@if ({si})", n, b.Id);
            L("{", n++);
        }
        var abre = new StringBuilder($"<BotonAccion Nombre=\"@({Lit(nombre + "-")} + {c.Variable}.Id)\" AlPulsar=\"@(() => {metodo}({c.Variable}))\"");
        foreach (var def in Catalogo.De(b).Props.Where(d => d.Nombre is not ("Accion" or "AlTerminar")))
            if (b.Prop(def.Nombre) is { Length: > 0 } v) abre.Append($" {def.Nombre}=").Append(def.Tipo == TipoValor.Opcion ? $"\"{def.Enumerado}.{v}\"" : AtributoTexto(v, c));
        L($"{abre} Fallo=\"@({de} == {c.Variable}.Id ? {respuesta}?.General() : null)\"{Style(b, padre)} />", n, b.Id);
        if (si is not null) L("}", --n);

        var destino = b.Prop("AlTerminar") is { Length: > 0 } fin ? $"Navegacion.NavigateTo({ExpresionEnlace(fin, c)})" : borrar && deLaPagina == c ? "Navegacion.NavigateTo(\"/\")" : "Navegacion.Recargar()";
        metodos.AddRange(["", $"async Task {metodo}(Datos.{c.Clase} {c.Variable})", "{",
            $"    {de} = {c.Variable}.Id;",
            $"    {respuesta} = await Api.Enviar(HttpMethod.{(borrar ? "Delete" : "Post")}, {Lit(datos.ServicioDe(c.Clave)!.Nombre)}, {Lit(c.Entidad.Ruta + "/")} + EnEnlace({c.Variable}.Id){(borrar ? "" : $" + {Lit("/" + op!.Ruta)}, new {{ }}")});",
            $"    if ({respuesta}.Bien) {destino};", "}"]);
    }

    /// <summary>Cuándo se enseña algo que se hace con un elemento: si está en el estado que toca y lo puede hacer quien mira.</summary>
    string? Condicion(EntidadDatos e, string accion, Contexto? c)
    {
        var partes = new List<string>();
        if (c is not null && e.Operacion(accion)?.Si is { } si) partes.Add($"Ver({c.Variable}.{c.Propiedades[si.Campo]}) is {(si.Valores.IsEmpty ? "null" : string.Join(" or ", si.Valores.Select(Lit)))}");
        if (datos.ConSesion && e.Roles?.GetValueOrDefault(accion) is { } roles) { usaHttp = true; partes.Add(roles.IsEmpty ? "false" : $"Http.Puede({string.Join(", ", roles.Select(Lit))})"); }
        return partes.Count == 0 ? null : string.Join(" && ", partes);
    }

    void Formulario(Bloque b, int n, Contexto? c)
    {
        var clave = b.Prop("Datos");
        var libre = string.IsNullOrEmpty(clave);
        EntidadDatos? e = null;
        OperacionDatos? op = null;
        var accion = b.Prop("Accion") ?? "crear";
        if (!libre)
        {
            if ((e = datos.Buscar(clave)) is null) { Falta(b, n, "sus datos ya no están en datos.json"); return; }
            op = e.Operacion(accion);
            if (op is null && (accion == "borrar" || !e.Acciones!.Contains(accion))) { Falta(b, n, "falta elegir qué hace al enviarlo"); return; }
            if (accion != "crear" && c?.Clave != clave) { Falta(b, n, "para cambiar algo tiene que ir dentro de su ficha"); return; }
        }
        var clase = libre ? null : NombresCs.Clase(datos, clave!);
        var f = new FormularioCs { Nombre = nombres.Libre(libre ? "formulario" : GeneradorRazor.Camel(GeneradorRazor.Pascal(accion, "accion")) + clase) };
        foreach (var x in new[] { f.Propiedad + "Datos", f.Respuesta, "Enviar" + f.Propiedad }) nombres.Libre(x);
        usaNavegacion = true;
        if (libre) usaEnvios = true; else usaApi = true;
        campos = op?.Campos ?? e?.Campos;

        var seQueda = string.IsNullOrEmpty(b.Prop("AlTerminar"));
        // El de crear se enseña siempre: es a lo que se ha venido, y el servicio dirá si no se puede.
        var si = e is null || accion == "crear" ? null : Condicion(e, accion, c);
        if (si is not null)
        {
            L($"@if ({si})", n, b.Id);
            L("{", n++);
        }
        L($"<form class=\"pz-formulario\" method=\"post\" @formname=\"{f.Nombre}\" @onsubmit=\"Enviar{f.Propiedad}\" data-enhance>", n, b.Id);
        L("<AntiforgeryToken />", n + 1);
        L(Apilado(b, "1rem"), n + 1, b.Id);
        var resultado = lineas.Count;
        foreach (var h in b.Hijos) Pintar(h, n + 2, b, c, f);
        L("</RadzenStack>", n + 1, b.Id);
        L("</form>", n, b.Id);
        campos = null;

        var conocidos = string.Join(", ", f.Campos.Select(x => Lit(x.Campo?.Nombre ?? x.Dato)));
        lineas.Insert(resultado, new(new string(' ', (n + 2) * 4) + $"<ResultadoFormulario Respuesta=\"{f.Respuesta}\" Campos=\"@([{conocidos}])\"{(seQueda ? $" Hecho=\"@(Hecho == \"{f.Nombre}\")\" Mensaje={GeneradorRazor.Atributo(b.Prop("Mensaje") ?? (libre ? "Hemos recibido tu mensaje." : "Guardado."))}" : "")} />", b.Id));
        if (seQueda) usaHecho = true;
        if (si is not null) L("}", --n);

        miembros.Add($"[SupplyParameterFromForm(Name = \"{f.Nombre}\", FormName = \"{f.Nombre}\")] {f.Clase}? {f.Propiedad} {{ get; set; }}");
        miembros.Add($"Respuesta? {f.Respuesta};");
        // Al cambiar algo, el formulario empieza con lo que hay ahora.
        var actuales = accion == "cambiar" ? f.Campos.Where(x => x.Campo is not null).Select(x => $"{x.Propiedad} = {(x.Tipo == "casilla" ? $"{c!.Variable}.{c.Propiedades[x.Campo!.Nombre]} == true" : $"EnCampo({c!.Variable}.{c.Propiedades[x.Campo!.Nombre]})")}").ToList() : [];
        carga.Add(actuales.Count == 0 ? $"{f.Propiedad} ??= new();" : $"{f.Propiedad} ??= {c!.Variable} is null ? new() : new() {{ {string.Join(", ", actuales)} }};");

        metodos.AddRange(["", $"async Task Enviar{f.Propiedad}()", "{", "    var leer = new LectorFormulario();"]);
        string Leer((string Propiedad, string Dato, string Tipo, CampoDatos? Campo, bool Obligatorio) x)
        {
            var metodo = x.Tipo switch { "entero" => "Entero", "decimal" => "Decimal", "fecha" => "Fecha", "fechaHora" => "FechaHora", "casilla" => "SiNo", _ => "Texto" };
            return $"leer.{metodo}({Lit(x.Campo?.Nombre ?? x.Dato)}, {f.Propiedad}!.{x.Propiedad}{(x.Obligatorio ? ", obligatorio: true" : "")}{Limites(x.Tipo, x.Campo)})";
        }
        if (libre)
        {
            metodos.AddRange(["    var datos = new Dictionary<string, string?>", "    {"]);
            foreach (var x in f.Campos) metodos.Add($"        [{Lit(x.Dato)}] = {(x.Tipo == "casilla" ? $"{Leer(x)} ? \"true\" : \"false\"" : x.Tipo is "fecha" or "decimal" ? $"EnCampo({Leer(x)})" : Leer(x))},");
            metodos.AddRange(["    };", $"    {f.Respuesta} = leer.Fallos ?? await Envios.RecibirAsync(new({Lit((zona.Prop("Ruta") ?? zona.Tipo.ToLowerInvariant()) + "#" + f.Nombre)}, datos), Http.RequestAborted);"]);
            usaHttp = true;
        }
        else
        {
            metodos.AddRange(["    var cuerpo = new", "    {"]);
            foreach (var campo in (op?.Campos ?? e!.Campos).Where(x => !x.SoloLectura && !x.Nombre.Equals("id", StringComparison.OrdinalIgnoreCase)))
            {
                var enFormulario = f.Campos.FirstOrDefault(x => ReferenceEquals(x.Campo, campo));
                var valor = enFormulario.Propiedad is not null ? Leer(enFormulario) : accion == "cambiar" ? $"{c!.Variable}!.{c.Propiedades[campo.Nombre]}" : PorDefecto(campo);
                if (valor is not null) metodos.Add($"        {NombresCs.Escapar(campo.Nombre)} = {valor},");
            }
            var ruta = accion == "crear" ? Lit(e!.Ruta) : $"{Lit(e!.Ruta + "/")} + EnEnlace(Id){(op is null ? "" : $" + {Lit("/" + op.Ruta)}")}";
            metodos.AddRange(["    };", $"    {f.Respuesta} = leer.Fallos ?? await Api.Enviar(HttpMethod.{(accion == "cambiar" ? "Put" : "Post")}, {Lit(datos.ServicioDe(clave)!.Nombre)}, {ruta}, cuerpo);"]);
            // Si el elemento ha desaparecido mientras tanto, no hay nada que cambiar.
            if (accion == "cambiar") metodos.Insert(metodos.LastIndexOf("    var leer = new LectorFormulario();"), $"    if ({c!.Variable} is null) return;");
        }
        var fin = seQueda ? $"Navegacion.VolverCon({Lit(f.Nombre)})" : $"Navegacion.NavigateTo({AlTerminar(b.Prop("AlTerminar")!, c, accion == "crear" && !libre ? f.Respuesta : null)})";
        metodos.AddRange([$"    if ({f.Respuesta}.Bien) {fin};", "}", "", $"sealed class {f.Clase}", "{"]);
        foreach (var x in f.Campos) metodos.Add($"    public {(x.Tipo == "casilla" ? "bool" : "string?")} {x.Propiedad} {{ get; set; }}");
        metodos.Add("}");
    }

    static string Limites(string tipo, CampoDatos? c)
    {
        static string N(string nombre, IFormattable? v, string final = "") => v is null ? "" : $", {nombre}: {v.ToString(null, CultureInfo.InvariantCulture)}{final}";
        return c is null ? "" : tipo switch
        {
            "entero" or "decimal" => N("minimo", c.Minimo, "m") + N("maximo", c.Maximo, "m"),
            "fecha" or "fechaHora" or "casilla" or "opcion" => "",
            _ => N("minimo", c.LargoMinimo) + N("maximo", c.LargoMaximo),
        };
    }

    /// <summary>Al crear, «/pedidos/{id}» lleva a lo que se acaba de crear.</summary>
    string AlTerminar(string enlace, Contexto? c, string? creado)
    {
        if (creado is null || !enlace.Contains("{id}")) return ExpresionEnlace(enlace, c);
        var e = string.Join($" + EnEnlace({creado}.Id ?? \"\") + ", enlace.Split("{id}").Select(Lit));
        return e.EndsWith(" + \"\"", StringComparison.Ordinal) ? e[..^5] : e;
    }

    /// <summary>Lo que se envía al crear si el formulario no lo pide.</summary>
    string? PorDefecto(CampoDatos campo)
    {
        if (campo.DeSesion is { } dato && datos.ConSesion) { usaHttp = true; return $"Http.User.FindFirst({Lit(dato)})?.Value"; }
        return campo.Inicial is not { } v ? null : campo.Tipo switch
        {
            TipoDato.Entero => long.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var e) ? $"{e}L" : null,
            TipoDato.Decimal => decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d.ToString(CultureInfo.InvariantCulture) + "m" : null,
            TipoDato.SiNo => v is "true" or "false" ? v : null,
            TipoDato.Otro => null,
            _ => Lit(v),
        };
    }

    IReadOnlyList<CampoDatos>? campos;

    void Campo(Bloque b, int n, FormularioCs f)
    {
        var dato = b.Prop("Dato") ?? b.Prop("Text") ?? "";
        var campo = campos?.FirstOrDefault(x => x.Nombre.Equals(dato, StringComparison.OrdinalIgnoreCase) && !x.SoloLectura && x.Tipo != TipoDato.Otro && f.Campos.All(y => y.Campo != x));
        if (campos is not null && campo is null) { Falta(b, n, "su dato no existe o ya está en el formulario"); return; }
        var tipo = GeneradorRazor.TipoDeEntrada(b, campo);
        var propiedad = f.Reparto.Libre(GeneradorRazor.Pascal(dato, "Campo"));
        var obligatorio = b.Prop("Obligatorio") == "true" || campo is { Obligatorio: true } && tipo != "casilla";
        f.Campos.Add((propiedad, propiedad, tipo, campo, obligatorio));

        var abre = new StringBuilder("<Campo");
        if (tipo != "texto") abre.Append($" Tipo=\"{tipo}\"");
        abre.Append($" Nombre=\"{f.Nombre}.{propiedad}\" Etiqueta={GeneradorRazor.Atributo(b.Prop("Text") ?? campo?.Nombrado ?? propiedad)}");
        abre.Append(tipo == "casilla" ? $" Valor=\"@({f.Propiedad}!.{propiedad} ? \"true\" : null)\"" : $" Valor=\"@{f.Propiedad}!.{propiedad}\"");
        if (obligatorio) abre.Append(" Obligatorio=\"true\"");
        if (campo?.LargoMaximo is { } maximo && tipo is not ("opcion" or "casilla")) abre.Append($" Maximo=\"{maximo}\"");
        if (tipo == "opcion") abre.Append($" Opciones=\"{Opciones(b, campo, f, propiedad)}\"");
        L($"{abre} Fallo=\"@{f.Respuesta}?.De({Lit(campo?.Nombre ?? propiedad)})\" />", n, b.Id);
    }

    string Opciones(Bloque b, CampoDatos? campo, FormularioCs f, string propiedad)
    {
        if (campo?.Referencia is { } otra)
        {
            if (datos.Buscar(otra) is not { CampoTitulo: { } titulo } e) return "@([])";
            usaApi = true;
            var v = nombres.Libre(f.Nombre + propiedad);
            miembros.Add($"IReadOnlyList<(string Valor, string Nombre)> {v} = [];");
            carga.Add($"{v} = await Api.Opciones({Lit(datos.ServicioDe(otra)!.Nombre)}, {Lit(e.Ruta)}, {Lit(titulo.Nombre)});");
            return "@" + v;
        }
        var fijas = campo is not null ? campo.Opciones!.Select(o => (o.Valor, o.Nombre)) : GeneradorRazor.OpcionesPropias(b).Select(o => (Valor: o, Nombre: o));
        var lista = nombres.Libre(f.Nombre + propiedad + "Opciones");
        miembros.Add($"static readonly IReadOnlyList<(string Valor, string Nombre)> {lista} = [{string.Join(", ", fijas.Select(o => $"({Lit(o.Valor)}, {Lit(o.Nombre)})"))}];");
        return "@" + lista;
    }
}
