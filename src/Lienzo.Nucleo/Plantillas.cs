namespace Lienzo.Nucleo;

public sealed record Plantilla(string Clave, string Nombre, string Icono, string Descripcion, Func<Bloque> Crear);

/// <summary>Bloques con contenido inicial, secciones hechas y páginas de partida.</summary>
public static class Plantillas
{
    const string Centrado = "max(1.5rem, calc((100% - 70rem) / 2))", Estrecho = "max(1.5rem, calc((100% - 44rem) / 2))";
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
        "Aviso" => B("Aviso", [("Title", "Un aviso"), ("Text", "Explica aquí qué pasa."), ("AlertStyle", "Info"), ("Variant", "Flat"), ("AllowClose", "false")]),
        "Separador" => B("Separador"),
        "CampoTexto" => Campo(tipo, "Nombre", "Nombre"),
        "AreaTexto" => Campo(tipo, "Mensaje", "Mensaje"),
        "Fecha" => Campo(tipo, "Fecha", "Fecha"),
        "Casilla" => Campo(tipo, "Acepto las condiciones", "Acepto"),
        _ => throw new OperacionInvalida($"No existe el bloque «{tipo}»."),
    };

    static Bloque Cabecera(string marca, params (string Texto, string Enlace)[] enlaces) => Seccion(null, "0.75rem", null, "Normal",
        Grupo("SpaceBetween", Titulo(marca, "H5", "H2"),
            Grupo("End", [.. enlaces.Select(e => B("Enlace", [("Text", e.Texto), ("Path", e.Enlace)]))])));

    static Bloque Ventaja(string icono, string titulo, string texto) => Columna(4, Tarjeta(
        B("Icono", [("Icon", icono)], [("font-size", "2.5rem"), ("color", Principal)]), Titulo(titulo, "H5", "H3"), Texto(texto)));

    static Bloque Contacto(string titulo, string texto, params Bloque[] campos) => B("Seccion",
        [("AlignItems", "Normal"), ("Gap", "1rem"), ("id", "contacto")], [("padding-block", "6rem"), ("padding-inline", Estrecho)],
        [Titulo(titulo), Texto(texto), .. campos]);

    static Bloque Pie(string texto) => Seccion(null, "2rem", Suave, "Center", Texto(texto, "Body2", "Center"));

    public static readonly IReadOnlyList<Plantilla> Secciones =
    [
        new("cabecera", "Cabecera", "toolbar", "Nombre y menú", () => Cabecera("Tu marca", ("Servicios", "#servicios"), ("Contacto", "#contacto"))),
        new("portada", "Portada", "featured_video", "Título grande, texto y botón", () => Seccion(null, "9rem", Suave, "Center",
            Titulo("Di en una frase qué ofreces", "DisplayH2", "H1", "Center"),
            Texto("Añade aquí el detalle que ayuda a decidirse.", "Subtitle1", "Center", ancho: "42rem"),
            Boton("Empezar", "#contacto"))),
        new("tarjetas", "Tres tarjetas", "view_week", "Servicios o ventajas", () => Seccion("servicios", "6rem", null, "Normal",
            Titulo("Qué hacemos"),
            Fila(Ventaja("bolt", "Primer servicio", "Explícalo en una o dos frases."), Ventaja("favorite", "Segundo servicio", "Explícalo en una o dos frases."), Ventaja("verified", "Tercer servicio", "Explícalo en una o dos frases.")))),
        new("imagen-texto", "Imagen y texto", "art_track", "Dos columnas", () => Seccion(null, "6rem", null, "Normal",
            Fila(Columna(6, Nuevo("Imagen")), Columna(6, Titulo("Cuenta tu historia"), Texto("Quién eres, desde cuándo y por qué lo haces así."), B("Enlace", [("Text", "Saber más"), ("Path", "/")]))))),
        new("llamada", "Llamada a la acción", "campaign", "Franja de color con botón", () => Seccion(null, "4rem", Principal, "Center",
            Titulo("¿Hablamos?", "DisplayH4", "H2", "Center", "var(--rz-on-primary)"), Boton("Escríbenos", "#contacto", "Light"))),
        new("contacto", "Contacto", "contact_mail", "Formulario", () => Contacto("Escríbenos", "Te respondemos en un día laborable.",
            Campo("CampoTexto", "Nombre", "Nombre"), Campo("CampoTexto", "Correo electrónico", "Correo"), Campo("AreaTexto", "Mensaje", "Mensaje"),
            Campo("Casilla", "Acepto la política de privacidad", "Acepto"), Boton("Enviar", ""))),
        new("pie", "Pie de página", "call_to_action", "Datos y cierre", () => Pie("Tu marca. Calle Ejemplo 1, tu ciudad.")),
    ];

    public static readonly IReadOnlyList<(string Clave, string Nombre, string Descripcion, Func<string, Documento> Crear)> Paginas =
    [
        ("cafeteria", "Cafetería", "Portada, carta y reservas", n => Pagina(n, "humanistic", "Café recién tostado en tu barrio", Cafeteria())),
        ("taller", "Taller de bicicletas", "Servicios y cita previa", n => Pagina(n, "standard", "Reparación de bicicletas con cita previa", Taller())),
        ("blanco", "En blanco", "Empieza desde cero", Documento.Vacio),
    ];

    static Documento Pagina(string nombre, string tema, string descripcion, Bloque[] secciones)
    {
        var doc = Documento.Vacio(nombre) with { Tema = tema, Descripcion = descripcion };
        return doc with { Raiz = doc.Raiz with { Hijos = [.. secciones] } };
    }

    static Bloque Producto(string nombre, string precio, string texto) => Columna(4, Tarjeta(
        Grupo("SpaceBetween", Titulo(nombre, "H5", "H3"), B("Distintivo", [("Text", precio), ("BadgeStyle", "Primary"), ("Variant", "Flat"), ("IsPill", "true")])), Texto(texto)));

    static Bloque[] Cafeteria() =>
    [
        Cabecera("Café Nómada", ("Carta", "#carta"), ("Reservas", "#contacto")),
        Seccion(null, "9rem", "var(--rz-primary-darker)", "Center",
            Titulo("Café recién tostado", "DisplayH2", "H1", "Center", "var(--rz-white)"),
            Texto("Tostamos los martes y servimos toda la semana, a dos calles del mercado.", "Subtitle1", "Center", "var(--rz-white)", "42rem"),
            Boton("Ver la carta", "#carta", "Light")),
        Seccion("carta", "6rem", null, "Normal", Titulo("La carta"),
            Fila(Producto("Espresso", "1,60 €", "Mezcla de la casa, con notas de cacao."), Producto("Filtro", "2,80 €", "Origen único. Pregunta cuál hay hoy."), Producto("Tarta del día", "3,90 €", "La horneamos aquí cada mañana."))),
        Seccion(null, "6rem", Suave, "Normal",
            Fila(Columna(6, Nuevo("Imagen")), Columna(6, Titulo("Tostamos en el local"), Texto("La tostadora está detrás de la barra. Si vienes un martes por la mañana, puedes ver el proceso y llevarte el café aún templado.")))),
        Contacto("Reserva mesa", "Para grupos de más de seis personas.",
            Campo("CampoTexto", "Nombre", "Nombre"), Campo("CampoTexto", "Teléfono", "Telefono"), Campo("Fecha", "Día", "Dia"), Boton("Pedir reserva", "")),
        Pie("Café Nómada. Abierto de martes a domingo, de 8:00 a 20:00."),
    ];

    static Bloque[] Taller() =>
    [
        Cabecera("Taller Piñón", ("Servicios", "#servicios"), ("Pedir cita", "#contacto")),
        Seccion(null, "6rem", Suave, "Normal",
            Fila(Columna(7, Titulo("Tu bici lista en 48 horas", "DisplayH3", "H1"), Texto("Reparamos bicicletas urbanas, de carretera y eléctricas. Te damos el precio antes de empezar.", "Subtitle1"),
                    Grupo("Normal", Boton("Pedir cita", "#contacto", icono: "event"), Boton("Llamar", "tel:+34600000000", "Base", "Outlined", "call"))),
                 Columna(5, Nuevo("Imagen")))),
        Seccion("servicios", "6rem", Papel, "Normal", Titulo("Servicios"),
            Fila(Ventaja("build", "Puesta a punto", "Frenos, cambios y presión. Desde 35 €."), Ventaja("tire_repair", "Pinchazos", "En el momento, sin cita. 12 €."), Ventaja("electric_bike", "Eléctricas", "Diagnóstico de motor y batería. 25 €."))),
        Contacto("Pide cita", "Te confirmamos la hora por teléfono.",
            Campo("CampoTexto", "Nombre", "Nombre"), Campo("CampoTexto", "Teléfono", "Telefono"), Campo("Fecha", "Día preferido", "Dia"), Campo("AreaTexto", "Qué le pasa a la bici", "Averia"), Boton("Pedir cita", "")),
        Pie("Taller Piñón. De lunes a viernes, de 9:30 a 19:00."),
    ];
}
