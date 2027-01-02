namespace Lienzo.Nucleo;

public sealed record Plantilla(string Clave, string Nombre, string Icono, string Descripcion, Func<Bloque> Crear);

/// <summary>Bloques con contenido inicial, secciones hechas y páginas de partida.</summary>
public static class Plantillas
{
    const string Centrado = "max(1.5rem, calc((100% - 70rem) / 2))", Estrecho = "max(1.5rem, calc((100% - 44rem) / 2))";
    public const string TituloDeEjemplo = "Di en una frase qué ofreces", TextoDeEjemplo = "Añade aquí el detalle que ayuda a decidirse.";
    /// <summary>Textos que están para sustituirlos: si siguen en la web, se avisa.</summary>
    public static readonly IReadOnlySet<string> DeEjemplo = new HashSet<string>
    {
        TituloDeEjemplo, TextoDeEjemplo, "Explícalo en una o dos frases.", "Primer servicio", "Segundo servicio", "Tercer servicio", "Cuenta tu historia",
        "Quién eres, desde cuándo y por qué lo haces así.", "Escribe un título", "Haz doble clic para escribir aquí.", "Tu marca", "Tu marca. Calle Ejemplo 1, tu ciudad.",
    };
    const string Principal = "var(--rz-primary)", Suave = "var(--rz-body-background-color)", Papel = "var(--rz-base-background-color)";

    static Bloque B(string tipo, (string, string)[]? props = null, (string, string)[]? estilos = null, params Bloque[] hijos) =>
        Bloque.Crear(tipo, props, estilos, hijos);

    static Bloque Titulo(string texto, string tam = "DisplayH4", string nivel = "H2", string alinear = "Left", string? color = null) =>
        B("Titulo", [("Text", texto), ("TextStyle", tam), ("TagName", nivel), ("TextAlign", alinear)], color is null ? null : [("color", color)]);
    static Bloque Texto(string texto, string tam = "Body1", string alinear = "Left", string? color = null, string? ancho = null) =>
        B("Texto", [("Text", texto), ("TextStyle", tam), ("TextAlign", alinear)],
            [.. color is null ? [] : new[] { ("color", color) }, .. ancho is null ? [] : new[] { ("max-width", ancho) }]);
    static Bloque Boton(string texto, string enlace, string estilo = "Primary", string variante = "Filled", string? icono = null) =>
        B("Boton", [("Text", texto), ("Enlace", enlace), ("ButtonStyle", estilo), ("Variant", variante), ("Size", "Large"),
            .. icono is null ? [] : new[] { ("Icon", icono) }]);
    static Bloque Columna(int ancho, params Bloque[] hijos) => B("Columna", [("Size", "12"), ("SizeMD", $"{ancho}")], null, hijos);
    static Bloque Fila(params Bloque[] columnas) => B("Fila", [("Gap", "2rem"), ("AlignItems", "Normal")], null, columnas);
    static Bloque Grupo(string alinear, params Bloque[] hijos) =>
        B("Grupo", [("Orientation", "Horizontal"), ("AlignItems", "Center"), ("JustifyContent", alinear), ("Gap", "1rem"), ("Wrap", "Wrap")], null, hijos);
    static Bloque Tarjeta(params Bloque[] hijos) => B("Tarjeta", [("Variant", "Outlined")], [("padding", "1.5rem")], hijos);
    static Bloque Seccion(string? id, string aire, string? fondo, string alinear, params Bloque[] hijos) =>
        B("Seccion", [("AlignItems", alinear), ("Gap", "1rem"), .. id is null ? [] : new[] { ("id", id) }],
            [("padding-block", aire), ("padding-inline", Centrado), .. fondo is null ? [] : new[] { ("background-color", fondo) }], hijos);
    static Bloque Campo(string tipo, string etiqueta, string dato) => B(tipo, [("Text", etiqueta), ("Dato", dato)]);

    /// <summary>Un bloque recién sacado de la paleta, con algo dentro para que se vea.</summary>
    public static Bloque Nuevo(string tipo) => tipo switch
    {
        "Seccion" => Seccion(null, "4rem", null, "Normal"),
        "Fila" => Fila(Columna(6), Columna(6)),
        "Columna" => Columna(6),
        "Tarjeta" => Tarjeta(),
        "Grupo" => Grupo("Normal"),
        "Titulo" => Titulo("Escribe un título"),
        "Texto" => Texto("Haz doble clic para escribir aquí."),
        "Boton" => B("Boton", [("Text", "Botón"), ("ButtonStyle", "Primary"), ("Variant", "Filled"), ("Size", "Medium")]),
        "Enlace" => B("Enlace", [("Text", "Enlace"), ("Path", "/")]),
        "Imagen" => B("Imagen", [("AlternateText", "")], [("width", "100%"), ("height", "20rem"), ("border-radius", "14px")]),
        "Icono" => B("Icono", [("Icon", "star")], [("font-size", "2.5rem"), ("color", Principal)]),
        "Distintivo" => B("Distintivo", [("Text", "Nuevo"), ("BadgeStyle", "Primary"), ("Variant", "Filled"), ("IsPill", "true")]),
        "Aviso" => B("Aviso", [("Title", "Un aviso"), ("Text", "Explica aquí qué pasa."), ("AlertStyle", "Info"), ("Variant", "Flat")]),
        "Separador" => B("Separador"),
        "Formulario" => Formulario(Campo("CampoTexto", "Nombre", "Nombre"), Enviar("Enviar")),
        "CampoTexto" => Campo(tipo, "Nombre", "Nombre"),
        "Numero" => Campo(tipo, "Cantidad", "Cantidad"),
        "Opcion" => B(tipo, [("Text", "Elige una opción"), ("Dato", "Opcion"), ("Opciones", "Primera\nSegunda")]),
        "AreaTexto" => Campo(tipo, "Mensaje", "Mensaje"),
        "Fecha" => Campo(tipo, "Fecha", "Fecha"),
        "Casilla" => Campo(tipo, "Acepto las condiciones", "Acepto"),
        "Lista" => B(tipo, [("Columnas", "3"), ("Gap", "1rem")]),
        "Ficha" => B(tipo, [("Gap", "1rem")]),
        "Operacion" => B(tipo, [("Text", "Confirmar"), ("ButtonStyle", "Primary"), ("Variant", "Filled"), ("Size", "Medium")]),
        "Sesion" => B(tipo, [("Text", "Entrar"), ("TextoSalir", "Salir"), ("VerNombre", "true")]),
        Documento.Pagina => Documento.NuevaPagina("Página nueva", "/pagina-nueva"),
        _ => throw new OperacionInvalida($"No existe el bloque «{tipo}»."),
    };

    static Bloque Formulario(params Bloque[] hijos) => B("Formulario", [("Gap", "1rem")], null, hijos);
    static Bloque Obligatorio(Bloque campo) => campo with { Props = campo.Props.SetItem("Obligatorio", "true") };
    static Bloque Enviar(string texto) => B("Boton", [("Text", texto), ("ButtonStyle", "Primary"), ("Variant", "Filled"), ("Size", "Large")]);

    static Bloque Cabecera(string marca, params (string Texto, string Enlace)[] enlaces) => Seccion(null, "0.75rem", null, "Normal",
        Grupo("SpaceBetween", Titulo(marca, "H5", "H2"),
            Grupo("End", [.. enlaces.Select(e => B("Enlace", [("Text", e.Texto), ("Path", e.Enlace)]))])));

    static Bloque Ventaja(string icono, string titulo, string texto) => Columna(4, Tarjeta(
        B("Icono", [("Icon", icono)], [("font-size", "2.5rem"), ("color", Principal)]), Titulo(titulo, "H5", "H3"), Texto(texto)));

    static Bloque Contacto(string titulo, string texto, params Bloque[] campos) => B("Seccion",
        [("AlignItems", "Normal"), ("Gap", "1rem"), ("id", "contacto")], [("padding-block", "6rem"), ("padding-inline", Estrecho)],
        [Titulo(titulo), Texto(texto), Formulario(campos)]);

    static Bloque Pie(string texto) => Seccion(null, "2rem", Suave, "Center", Texto(texto, "Body2", "Center"));

    public static readonly IReadOnlyList<Plantilla> Secciones =
    [
        new("cabecera", "Cabecera", "toolbar", "Nombre y menú", () => Cabecera("Tu marca", ("Servicios", "#servicios"), ("Contacto", "#contacto"))),
        new("portada", "Portada", "featured_video", "Título grande, texto y botón", () => Seccion(null, "9rem", Suave, "Center",
            Titulo(TituloDeEjemplo, "DisplayH2", "H1", "Center"),
            Texto(TextoDeEjemplo, "Subtitle1", "Center", ancho: "42rem"),
            Boton("Empezar", "#contacto"))),
        new("tarjetas", "Tres tarjetas", "view_week", "Servicios o ventajas", () => Seccion("servicios", "6rem", null, "Normal",
            Titulo("Qué hacemos"),
            Fila(Ventaja("bolt", "Primer servicio", "Explícalo en una o dos frases."), Ventaja("favorite", "Segundo servicio", "Explícalo en una o dos frases."), Ventaja("verified", "Tercer servicio", "Explícalo en una o dos frases.")))),
        new("imagen-texto", "Imagen y texto", "art_track", "Dos columnas", () => Seccion(null, "6rem", null, "Normal",
            Fila(Columna(6, Nuevo("Imagen")), Columna(6, Titulo("Cuenta tu historia"), Texto("Quién eres, desde cuándo y por qué lo haces así."), B("Enlace", [("Text", "Saber más"), ("Path", "/")]))))),
        new("llamada", "Llamada a la acción", "campaign", "Franja de color con botón", () => Seccion(null, "4rem", Principal, "Center",
            Titulo("¿Hablamos?", "DisplayH4", "H2", "Center", "var(--rz-on-primary)"), Boton("Escríbenos", "#contacto", "Light"))),
        new("contacto", "Contacto", "contact_mail", "Formulario", () => Contacto("Escríbenos", "Te respondemos en un día laborable.",
            Obligatorio(Campo("CampoTexto", "Nombre", "Nombre")), Obligatorio(Campo("CampoTexto", "Correo electrónico", "Correo")), Obligatorio(Campo("AreaTexto", "Mensaje", "Mensaje")),
            Obligatorio(Campo("Casilla", "Acepto la política de privacidad", "Acepto")), Enviar("Enviar"))),
        new("pie", "Pie de página", "call_to_action", "Datos y cierre", () => Pie("Tu marca. Calle Ejemplo 1, tu ciudad.")),
    ];

    /// <summary>Con lo que empieza una web enlazada a una carpeta: cabecera, portada y pie.</summary>
    public static Documento Primera(string nombre, DatosWeb datos) => Documento.Con(nombre, "standard",
        [Seccion(null, "0.75rem", null, "Normal", Grupo("SpaceBetween", [Titulo(nombre, "H5", "H2"), .. datos.ConSesion ? new[] { Nuevo("Sesion") } : []]))],
        [Pagina(nombre, "/", "", Seccion(null, "9rem", Suave, "Center", Titulo(TituloDeEjemplo, "DisplayH2", "H1", "Center"), Texto(TextoDeEjemplo, "Subtitle1", "Center", ancho: "42rem")))],
        [Pie(nombre)]);

    /// <param name="Datos">Los servicios de ejemplo con los que se diseña, o null si no usa datos.</param>
    public sealed record WebDePartida(string Clave, string Nombre, string Descripcion, Func<string, Documento> Crear, Func<byte[]>? Datos = null);

    public static readonly IReadOnlyList<WebDePartida> Paginas =
    [
        new("cafeteria", "Cafetería", "Portada, carta y reservas", n => Cafeteria(n)),
        new("taller", "Taller de bicicletas", "Servicios y cita previa", n => Taller(n)),
        new("tienda", "Tienda con pedidos", "Varias páginas con datos de ejemplo", n => Tienda(n), DatosTienda),
        new("blanco", "En blanco", "Empieza desde cero", Documento.Vacio),
    ];

    /// <summary>El datos.json de la tienda de ejemplo: sirve también para ver cómo se escribe uno.</summary>
    public static byte[] DatosTienda()
    {
        using var origen = typeof(Plantillas).Assembly.GetManifestResourceStream("ejemplos/tienda.json")!;
        using var copia = new MemoryStream();
        origen.CopyTo(copia);
        return copia.ToArray();
    }

    static Bloque Pagina(string titulo, string ruta, string descripcion, params Bloque[] secciones) =>
        Documento.NuevaPagina(titulo, ruta, secciones) is var p ? p with { Props = p.Props.SetItem("Descripcion", descripcion) } : p;
    static Bloque SoloSesion(Bloque pagina) => pagina with { Props = pagina.Props.SetItem("SoloSesion", "true") };

    static Bloque Producto(string nombre, string precio, string texto) => Columna(4, Tarjeta(
        Grupo("SpaceBetween", Titulo(nombre, "H5", "H3"), B("Distintivo", [("Text", precio), ("BadgeStyle", "Primary"), ("Variant", "Flat"), ("IsPill", "true")])), Texto(texto)));

    static Documento Cafeteria(string nombre) => Documento.Con(nombre, "humanistic",
        [Cabecera("Café Nómada", ("Carta", "#carta"), ("Reservas", "#contacto"))],
        [Pagina(nombre, "/", "Café recién tostado en tu barrio",
        Seccion(null, "9rem", "var(--rz-primary-darker)", "Center",
            Titulo("Café recién tostado", "DisplayH2", "H1", "Center", "var(--rz-white)"),
            Texto("Tostamos los martes y servimos toda la semana, a dos calles del mercado.", "Subtitle1", "Center", "var(--rz-white)", "42rem"),
            Boton("Ver la carta", "#carta", "Light")),
        Seccion("carta", "6rem", null, "Normal", Titulo("La carta"),
            Fila(Producto("Espresso", "1,60 €", "Mezcla de la casa, con notas de cacao."), Producto("Filtro", "2,80 €", "Origen único. Pregunta cuál hay hoy."), Producto("Tarta del día", "3,90 €", "La horneamos aquí cada mañana."))),
        Seccion(null, "6rem", Suave, "Normal",
            Fila(Columna(6, Nuevo("Imagen")), Columna(6, Titulo("Tostamos en el local"), Texto("La tostadora está detrás de la barra. Si vienes un martes por la mañana, puedes ver el proceso y llevarte el café aún templado.")))),
        Contacto("Reserva mesa", "Para grupos de más de seis personas.",
            Obligatorio(Campo("CampoTexto", "Nombre", "Nombre")), Obligatorio(Campo("CampoTexto", "Teléfono", "Telefono")), Obligatorio(Campo("Fecha", "Día", "Dia")), Enviar("Pedir reserva")))],
        [Pie("Café Nómada. Abierto de martes a domingo, de 8:00 a 20:00.")]);

    static Documento Taller(string nombre) => Documento.Con(nombre, "standard",
        [Cabecera("Taller Piñón", ("Servicios", "#servicios"), ("Pedir cita", "#contacto"))],
        [Pagina(nombre, "/", "Reparación de bicicletas con cita previa",
        Seccion(null, "6rem", Suave, "Normal",
            Fila(Columna(7, Titulo("Tu bici lista en 48 horas", "DisplayH3", "H1"), Texto("Reparamos bicicletas urbanas, de carretera y eléctricas. Te damos el precio antes de empezar.", "Subtitle1"),
                    Grupo("Normal", Boton("Pedir cita", "#contacto", icono: "event"), Boton("Llamar", "tel:+34600000000", "Base", "Outlined", "call"))),
                 Columna(5, Nuevo("Imagen")))),
        Seccion("servicios", "6rem", Papel, "Normal", Titulo("Servicios"),
            Fila(Ventaja("build", "Puesta a punto", "Frenos, cambios y presión. Desde 35 €."), Ventaja("tire_repair", "Pinchazos", "En el momento, sin cita. 12 €."), Ventaja("electric_bike", "Eléctricas", "Diagnóstico de motor y batería. 25 €."))),
        Contacto("Pide cita", "Te confirmamos la hora por teléfono.",
            Obligatorio(Campo("CampoTexto", "Nombre", "Nombre")), Obligatorio(Campo("CampoTexto", "Teléfono", "Telefono")), Campo("Fecha", "Día preferido", "Dia"), Campo("AreaTexto", "Qué le pasa a la bici", "Averia"), Enviar("Pedir cita")))],
        [Pie("Taller Piñón. De lunes a viernes, de 9:30 a 19:00.")]);

    static Documento Tienda(string nombre)
    {
        var datos = DatosWeb.Leer(DatosTienda());
        const string productos = "Catalog.Product", pedidos = "Orders.Order";
        return Documento.Con(nombre, "standard",
            [Seccion(null, "0.75rem", null, "Normal", Grupo("SpaceBetween", Titulo("Almazara Sur", "H5", "H2"),
                Grupo("End", B("Enlace", [("Text", "Productos"), ("Path", "/")]), B("Enlace", [("Text", "Mis pedidos"), ("Path", "/pedidos")]), Nuevo("Sesion"))))],
            [
                Pagina(nombre, "/", "Aceite de oliva virgen extra, del molino a tu casa",
                    Seccion(null, "6rem", Suave, "Center", Titulo("Aceite del molino a tu casa", "DisplayH2", "H1", "Center"),
                        Texto("Prensado en frío y enviado la misma semana.", "Subtitle1", "Center", ancho: "42rem")),
                    Seccion("productos", "4rem", null, "Normal", Titulo("Productos"),
                        B("Lista", [("Datos", productos), ("Columnas", "3"), ("Gap", "1.5rem"), ("Orden", "name"), ("Buscar", "true"), ("SinDatos", "Ahora mismo no hay productos.")], null,
                            Tarjeta(Titulo("{name}", "H5", "H3"), Texto("{description}", "Body2"), Texto("{price} €", "Subtitle1"),
                                B("Boton", [("Text", "Ver"), ("Enlace", "/productos/{id}"), ("ButtonStyle", "Primary"), ("Variant", "Outlined"), ("Size", "Medium")]))))),
                Pagina("{name}", "/productos/{id}", "",
                    Seccion(null, "4rem", null, "Normal", B("Ficha", [("Datos", productos), ("Gap", "1rem")], null,
                        Titulo("{name}", "DisplayH4", "H1"), Texto("{description}", ancho: "42rem"), Texto("{price} €", "Subtitle1"),
                        Boton("Hacer un pedido", "/pedidos/nuevo")))),
                SoloSesion(Pagina("Mis pedidos", "/pedidos", "",
                    Seccion(null, "4rem", null, "Normal", Titulo("Mis pedidos", nivel: "H1"), Boton("Nuevo pedido", "/pedidos/nuevo", icono: "add"),
                        B("Lista", [("Datos", pedidos), ("Columnas", "1"), ("Gap", "1rem"), ("Orden", "-createdAt"), ("SinDatos", "Todavía no has hecho ningún pedido.")], null,
                            Tarjeta(Grupo("SpaceBetween", Titulo("Pedido {number}", "H5", "H2"), B("Distintivo", [("Text", "{status}"), ("BadgeStyle", "Info"), ("Variant", "Flat"), ("IsPill", "true")])),
                                Texto("{total} € · {createdAt}", "Body2"), B("Enlace", [("Text", "Ver el pedido"), ("Path", "/pedidos/{id}")])))))),
                SoloSesion(Pagina("Pedido {number}", "/pedidos/{id}", "",
                    Seccion(null, "4rem", null, "Normal", B("Ficha", [("Datos", pedidos), ("Gap", "1rem"), ("NoExiste", "Ese pedido no existe o no es tuyo.")], null,
                        Titulo("Pedido {number}", nivel: "H1"), Texto("Se envía a {address}."), Texto("{total} €", "Subtitle1"),
                        B("Distintivo", [("Text", "{status}"), ("BadgeStyle", "Info"), ("Variant", "Flat"), ("IsPill", "true")]),
                        B("Operacion", [("Text", "Confirmar pedido"), ("Accion", "Confirm"), ("Preguntar", "¿Confirmas el pedido {number}?"), ("ButtonStyle", "Primary"), ("Variant", "Filled"), ("Size", "Medium")]))))),
                SoloSesion(Pagina("Nuevo pedido", "/pedidos/nuevo", "",
                    Contacto("Nuevo pedido", "Lo preparamos en cuanto lo confirmes.") is var s ? s with { Props = s.Props.Remove("id"), Hijos = [s.Hijos[0] with { Props = s.Hijos[0].Props.SetItem("TagName", "H1") }, s.Hijos[1], FormularioDe(datos, pedidos, "crear", "/pedidos/{id}")] } : s)),
            ],
            [Pie("Almazara Sur. Aceite de la sierra.")]);
    }

    // Bloques hechos a partir de los datos: lo que se pone al elegir una entidad.

    static IEnumerable<CampoDatos> ParaEnsenar(EntidadDatos e) => Huecos.Visibles(e).Where(c => c != e.CampoTitulo && c.Tipo != TipoDato.TextoLargo && (c.Tipo != TipoDato.Id || c.Referencia is not null));

    static Bloque Resumen(CampoDatos c) => Texto($"{c.Nombrado}: {{{c.Nombre}}}", "Body2");
    static string Hueco(EntidadDatos e) => e.CampoTitulo is { } t ? $"{{{t.Nombre}}}" : e.Nombrada;

    public static Bloque ListaDe(DatosWeb datos, string clave, string? ficha = null)
    {
        var e = Exigir(datos, clave);
        return B("Lista", [("Datos", clave), ("Columnas", "3"), ("Gap", "1rem"), ("SinDatos", "Todavía no hay nada."), .. e.Buscar ? [("Buscar", "true")] : Array.Empty<(string, string)>()], null,
            Tarjeta([Titulo(Hueco(e), "H5", "H3"), .. ParaEnsenar(e).Take(3).Select(Resumen), .. ficha is null ? [] : new[] { B("Enlace", [("Text", "Ver"), ("Path", ficha)]) }]));
    }

    public static Bloque FichaDe(DatosWeb datos, string clave)
    {
        var e = Exigir(datos, clave);
        return B("Ficha", [("Datos", clave), ("Gap", "1rem")], null,
            [Titulo(Hueco(e), "DisplayH4", "H1"), .. Huecos.Visibles(e).Where(c => c != e.CampoTitulo && (c.Tipo != TipoDato.Id || c.Referencia is not null)).Select(c => Texto($"{c.Nombrado}: {{{c.Nombre}}}")),
             .. e.Operaciones!.Where(o => !o.Campos.Any(c => c.Obligatorio)).Select(o => OperacionDe(o.Nombre, o.Nombrada))]);
    }

    public static Bloque OperacionDe(string accion, string texto) => B("Operacion", [("Text", texto), ("Accion", accion), ("ButtonStyle", accion == "borrar" ? "Danger" : "Primary"), ("Variant", accion == "borrar" ? "Outlined" : "Filled"), ("Size", "Medium"),
        .. accion == "borrar" ? new[] { ("Preguntar", "¿Seguro que quieres borrarlo?") } : []]);

    /// <param name="accion">«crear», «cambiar» o el nombre de una operación.</param>
    public static Bloque FormularioDe(DatosWeb datos, string clave, string accion, string? alTerminar = null, string? boton = null)
    {
        var e = Exigir(datos, clave);
        var op = e.Operacion(accion);
        var campos = (op?.Campos ?? e.Campos).Where(c => !c.SoloLectura && c.Tipo != TipoDato.Otro && !c.Nombre.Equals("id", StringComparison.OrdinalIgnoreCase)
            && (c.Tipo != TipoDato.Id || c.Referencia is not null)
            // Lo que ya se sabe al crear no se pregunta.
            && (accion != "crear" || c.Inicial is null && (c.DeSesion is null || !datos.ConSesion)));
        return B("Formulario", [("Datos", clave), ("Accion", accion), ("Gap", "1rem"), .. alTerminar is null ? [] : new[] { ("AlTerminar", alTerminar) }], null,
            [.. campos.Select(CampoDe), Enviar(boton ?? op?.Nombrada ?? (accion == "crear" ? "Guardar" : "Guardar los cambios"))]);
    }

    public static Bloque CampoDe(CampoDatos c) => Campo(c.Tipo switch
    {
        TipoDato.TextoLargo => "AreaTexto", TipoDato.Entero or TipoDato.Decimal => "Numero", TipoDato.Fecha or TipoDato.FechaHora => "Fecha",
        TipoDato.SiNo => "Casilla", TipoDato.Opcion => "Opcion", TipoDato.Id when c.Referencia is not null => "Opcion", _ => "CampoTexto",
    }, c.Nombrado, c.Nombre);

    /// <summary>Las páginas de una entidad: su lista, la ficha de cada elemento y, si se puede, la de crear uno.</summary>
    public static IReadOnlyList<Bloque> PaginasDe(DatosWeb datos, string clave, Func<string, string, string> rutaLibre)
    {
        var e = Exigir(datos, clave);
        var lista = rutaLibre("/" + Sesion.Slug(e.EnPlural), "");
        var paginas = new List<Bloque>();
        var ficha = rutaLibre(lista, "/{id}");
        var puedeCrear = e.Acciones!.Contains("crear");
        var crear = puedeCrear ? rutaLibre(lista + "/crear", "") : null;
        var tituloLista = Titulo(e.EnPlural, nivel: "H1");
        paginas.Add(Pagina(e.EnPlural, lista, "", Seccion(null, "4rem", null, "Normal", [tituloLista, .. crear is null ? [] : new[] { Boton("Crear", crear, icono: "add") }, ListaDe(datos, clave, ficha)])));
        paginas.Add(Pagina(Hueco(e), ficha, "", Seccion(null, "4rem", null, "Normal", FichaDe(datos, clave))));
        if (crear is not null) paginas.Add(Pagina($"Crear: {e.Nombrada}", crear, "", B("Seccion", [("AlignItems", "Normal"), ("Gap", "1rem")], [("padding-block", "4rem"), ("padding-inline", Estrecho)],
            Titulo($"Crear: {e.Nombrada}", nivel: "H1"), FormularioDe(datos, clave, "crear", ficha))));
        return datos.ConSesion && !e.Publica ? [.. paginas.Select(SoloSesion)] : crear is not null && datos.ConSesion ? [paginas[0], paginas[1], SoloSesion(paginas[2])] : paginas;
    }

    // Lo que se hace con un encargo (PlanWeb).

    internal static Bloque EnlaceA(string texto, string ruta) => B("Enlace", [("Text", texto), ("Path", ruta)]);
    internal static Bloque BotonA(string texto, string ruta) => Boton(texto, ruta);
    internal static Bloque GrupoDeMenu(IEnumerable<Bloque> enlaces) => Grupo("End", [.. enlaces]);
    internal static Bloque SeccionDeMenu(IEnumerable<Bloque> enlaces) => Seccion(null, "0.75rem", null, "Normal", GrupoDeMenu(enlaces));

    /// <summary>Las páginas de un grupo del plan, con los nombres que dice, enlazadas entre ellas.</summary>
    internal static IReadOnlyList<Bloque> PaginasDelGrupo(DatosWeb datos, GrupoPlan g, string lista, string ficha, string? crear, string? antes)
    {
        var e = Exigir(datos, g.Datos);
        bool SeVe(CampoDatos c) => !(g.Ocultos ?? []).Contains(c.Nombre, StringComparer.OrdinalIgnoreCase);
        var tarjeta = (g.Tarjeta ?? []).Select(e.Campo).OfType<CampoDatos>().Where(c => c.Tipo != TipoDato.Otro).ToList();
        if (tarjeta.Count == 0) tarjeta = [.. new[] { e.CampoTitulo }.OfType<CampoDatos>(), .. ParaEnsenar(e).Where(SeVe).Take(3)];
        string Solo(CampoDatos c) => $"{{{c.Nombre}}}";
        var detalle = g.Detalle ?? Hueco(e);
        var paginas = new List<Bloque>
        {
            Pagina(g.Titulo, lista, e.Publica ? g.Titulo : "", Seccion(null, "4rem", null, "Normal",
            [
                Titulo(g.Titulo, nivel: "H1"), .. crear is null ? [] : new[] { Boton(g.Crear!, crear, icono: "add") },
                B("Lista", [("Datos", g.Datos), ("Columnas", $"{Math.Clamp(g.Columnas, 1, 4)}"), ("Gap", "1rem"), ("SinDatos", g.Vacio ?? "Todavía no hay nada."), .. e.Buscar && e.Publica ? [("Buscar", "true")] : Array.Empty<(string, string)>()], null,
                    Tarjeta([Titulo(tarjeta.Count > 0 ? Solo(tarjeta[0]) : e.Nombrada, "H5", "H2"), .. tarjeta.Skip(1).Select(Resumen), EnlaceA("Ver", ficha)])),
            ])),
            Pagina(detalle, ficha, "", Seccion(null, "4rem", null, "Normal", EnlaceA("← " + g.Titulo, lista), B("Ficha", [("Datos", g.Datos), ("Gap", "1rem")], null,
            [
                Titulo(detalle, "DisplayH4", "H1"),
                .. Huecos.Visibles(e).Where(c => SeVe(c) && (c != e.CampoTitulo || g.Detalle is not null) && (c.Tipo != TipoDato.Id || c.Referencia is not null)).Select(c => Texto($"{c.Nombrado}: {Solo(c)}")),
                .. e.Operaciones!.Where(o => !o.Campos.Any(c => c.Obligatorio) && (g.Operaciones is null || g.Operaciones.Contains(o.Nombre, StringComparer.OrdinalIgnoreCase))).Select(o => OperacionDe(o.Nombre, o.Nombrada)),
                .. g.Cambiar is { Length: > 0 } cambiar && e.Acciones!.Contains("cambiar") ? new[] { Titulo(cambiar, "H5", "H2"), SoloLoSuyo(FormularioDe(datos, g.Datos, "cambiar"), g, e) } : [],
            ]))),
        };
        if (crear is not null) paginas.Add(Pagina(g.Crear!, crear, datos.ConSesion ? "" : g.Crear!, B("Seccion", [("AlignItems", "Normal"), ("Gap", "1rem")], [("padding-block", "4rem"), ("padding-inline", Estrecho)],
        [
            Titulo(g.Crear!, nivel: "H1"),
            .. antes is null ? [] : new[] { Grupo("Normal", Texto(g.AvisoAntes ?? "¿Es la primera vez? Antes hacen falta tus datos."), EnlaceA("Rellenarlos", antes)) },
            SinOcultos(FormularioDe(datos, g.Datos, "crear", ficha, g.Crear!.Contains(' ') ? null : g.Crear), g, e),
        ])));
        return datos.ConSesion && !e.Publica ? [.. paginas.Select(SoloSesion)] : crear is not null && datos.ConSesion ? [paginas[0], paginas[1], SoloSesion(paginas[2])] : paginas;
    }

    /// <summary>Al cambiar algo, lo que no se pide se queda como estaba: ni de quién es, ni su estado, ni lo oculto.</summary>
    static Bloque SoloLoSuyo(Bloque formulario, GrupoPlan g, EntidadDatos e) => formulario with
    {
        Hijos = [.. formulario.Hijos.Where(h => h.Prop("Dato") is not { } d || !(g.Ocultos ?? []).Contains(d, StringComparer.OrdinalIgnoreCase) && e.Campo(d) is { DeSesion: null, Inicial: null })],
    };

    /// <summary>Lo obligatorio que nadie más rellena se pide aunque esté oculto: sin ello, el servicio no lo aceptaría.</summary>
    static Bloque SinOcultos(Bloque formulario, GrupoPlan g, EntidadDatos e) => formulario with
    {
        Hijos = [.. formulario.Hijos.Where(h => h.Prop("Dato") is not { } d || !(g.Ocultos ?? []).Contains(d, StringComparer.OrdinalIgnoreCase)
            || e.Campo(d) is { Obligatorio: true, DeSesion: null, Inicial: null })],
    };

    /// <summary>
    /// Lo que hay que hacer cuando la persona elige de qué datos es un bloque, o qué hace: además de apuntarlo, lo deja relleno
    /// con lo que le falte. No quita nada que haya puesto ella.
    /// </summary>
    public static IReadOnlyList<Operacion> AlElegir(Documento doc, DatosWeb datos, Bloque b, string propiedad, string? valor)
    {
        var ops = new List<Operacion> { new CambiarPropiedad(b.Id, propiedad, valor) };
        var clave = propiedad == "Datos" ? valor : b.Prop("Datos");
        if (b.Tipo == "Operacion")
        {
            // El texto sigue a la operación mientras la persona no lo cambie.
            var de = doc.Ancestros(b.Id).LastOrDefault(a => a.Tipo is "Lista" or "Ficha");
            var suya = datos.Buscar(de?.Prop("Datos"));
            string? Texto(string? accion) => accion == "borrar" ? "Borrar" : suya?.Operacion(accion)?.Nombrada;
            if (propiedad == "Accion" && Texto(valor) is { } nuevo && (b.Prop("Text") is null or "" or "Confirmar" || b.Prop("Text") == Texto(b.Prop("Accion")))) ops.Add(new CambiarPropiedad(b.Id, "Text", nuevo));
            return ops;
        }
        if (datos.Buscar(clave) is not { } e) return ops;
        if (b.Tipo is "Lista" or "Ficha")
        {
            if (b.Hijos.Count > 0) return ops;
            var hecha = b.Tipo == "Lista" ? ListaDe(datos, clave!, RutaDeFicha(doc, clave!)) : FichaDe(datos, clave!);
            ops.AddRange(hecha.Props.Where(p => p.Key != "Datos" && !b.Props.ContainsKey(p.Key)).Select(p => new CambiarPropiedad(b.Id, p.Key, p.Value)));
            ops.AddRange(hecha.Hijos.Select(h => new Insertar(b.Id, h)));
            return ops;
        }
        if (b.Tipo != "Formulario") return ops;
        var accion = propiedad == "Accion" ? valor : b.Prop("Accion");
        if (accion is null || e.Operacion(accion) is null && !e.Acciones!.Contains(accion))
        {
            accion = e.Acciones!.Contains("crear") ? "crear" : e.Operaciones!.FirstOrDefault()?.Nombre;
            if (accion is null) return ops;
            ops.Add(new CambiarPropiedad(b.Id, "Accion", accion));
        }
        var campos = b.Recorrer().Where(x => Catalogo.EsCampo(x.Tipo)).ToList();
        // El campo con el que nace un formulario, si sigue tal cual y aquí no pinta nada.
        var suyos = e.Operacion(accion)?.Campos ?? e.Campos;
        foreach (var x in campos.Where(x => x.Prop("Dato") == "Nombre" && x.Prop("Text") == "Nombre" && suyos.All(c => !c.Nombre.Equals("Nombre", StringComparison.OrdinalIgnoreCase)))) ops.Add(new Eliminar(x.Id));
        var quitados = ops.Count(o => o is Eliminar);
        var boton = b.Hijos.FindIndex(h => h.Tipo == "Boton" && string.IsNullOrEmpty(h.Prop("Enlace")));
        var posicion = boton < 0 ? b.Hijos.Count - quitados : boton - quitados;
        foreach (var nuevo in FormularioDe(datos, clave!, accion).Hijos.Where(h => h.Tipo != "Boton" && !campos.Any(x => h.Prop("Dato")!.Equals(x.Prop("Dato"), StringComparison.OrdinalIgnoreCase)))) ops.Add(new Insertar(b.Id, nuevo, Math.Max(posicion++, 0)));
        if (boton < 0) ops.Add(new Insertar(b.Id, Enviar("Guardar")));
        return ops;
    }

    /// <summary>La página que ya enseña un elemento de esos datos, si la hay.</summary>
    public static string? RutaDeFicha(Documento doc, string clave) =>
        doc.Paginas.FirstOrDefault(p => p.Prop("Ruta")!.EndsWith("/{id}", StringComparison.Ordinal) && p.Recorrer().Any(b => b.Tipo == "Ficha" && b.Prop("Datos") == clave))?.Prop("Ruta");

    static EntidadDatos Exigir(DatosWeb datos, string clave) => datos.Buscar(clave) ?? throw new OperacionInvalida($"No hay datos de «{clave}».");
}
