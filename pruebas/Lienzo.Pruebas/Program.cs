// Pruebas sin dependencias: dotnet run --project pruebas/Lienzo.Pruebas
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lienzo.App.Componentes;
using Lienzo.App.Componentes.Piezas;
using Lienzo.App.Ia;
using Lienzo.Mcp;
using Lienzo.Nucleo;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

if (args is ["paquete", var origen]) return await PruebaPaquete.Ejecutar(origen);

var fallos = 0;
void Prueba(string nombre, Action cuerpo)
{
    try { cuerpo(); Console.WriteLine($"  bien   {nombre}"); }
    catch (Exception e) { fallos++; Console.WriteLine($"  FALLO  {nombre}\n         {e.Message}"); }
}
static void Cierto(bool c, string m) { if (!c) throw new Exception(m); }
static void Igual<T>(T esperado, T real) => Cierto(Equals(esperado, real), $"Se esperaba «{esperado}» y salió «{real}».");
static void Rechaza(Action a) { try { a(); } catch (OperacionInvalida) { return; } throw new Exception("Debía rechazarse y se aceptó."); }

static (Sesion s, Bloque seccion, Bloque titulo) Base()
{
    var titulo = Plantillas.Nuevo("Titulo");
    var seccion = Plantillas.Nuevo("Seccion");
    var s = new Sesion("x", Documento.Vacio("Prueba"));
    s.Ejecutar(new Insertar(s.Pagina.Id, seccion), new Insertar(seccion.Id, titulo));
    return (s, seccion, titulo);
}
// La página que se está viendo, y todo el código de una web.
static Bloque Pagina(Sesion s) => s.Documento.Paginas.First();
static string Razor(Sesion s) => GeneradorRazor.Texto(s.Documento, s.Datos, Pagina(s));
static string Todo(Documento doc, DatosWeb datos) => string.Join("\n", ExportadorProyecto.Archivos(doc, datos, "Prueba.Web", _ => null).Select(a => $"== {a.Ruta}\n{System.Text.Encoding.UTF8.GetString(a.Contenido)}"));
static DatosWeb Tienda() => DatosWeb.Leer(Plantillas.DatosTienda());

Prueba("Cada propiedad del catálogo existe en el componente de Radzen, con el tipo correcto", () =>
{
    foreach (var def in Catalogo.Todos.Where(d => PintorBloques.TipoRadzen(d.Tipo) is not null))
        foreach (var p in def.Props.Where(p => p.Nombre is not ("Enlace" or "id")))
        {
            var real = PintorBloques.TipoRadzen(def.Tipo)!.GetProperty(p.Nombre);
            Cierto(real?.GetCustomAttribute<ParameterAttribute>() is not null, $"{def.Tipo}.{p.Nombre} no es un parámetro.");
            var tipo = Nullable.GetUnderlyingType(real!.PropertyType) ?? real.PropertyType;
            if (p.Tipo == TipoValor.Opcion)
            {
                Igual(PintorBloques.TipoEnumerado(p.Enumerado!), tipo);
                foreach (var o in p.Opciones!) Cierto(Enum.IsDefined(tipo, o.Valor), $"{tipo.Name}.{o.Valor} no existe.");
            }
            else Igual(p.Tipo switch { TipoValor.SiNo => typeof(bool), TipoValor.Numero => typeof(int), _ => typeof(string) }, tipo);
        }
});
Prueba("Las opciones del catálogo pasan su propia validación", () =>
{
    foreach (var def in Catalogo.Todos)
        foreach (var p in def.Props.Concat(def.Estilos))
            foreach (var o in p.Opciones ?? []) Igual(null, Catalogo.Validar(p, o.Valor));
    foreach (var c in Catalogo.ColoresTema) Igual(null, Catalogo.Validar(new("x", "x", TipoValor.Color), c.Valor));
    foreach (var t in Catalogo.Temas) Cierto(Radzen.Themes.All.Any(x => x.Value == t.Valor && !x.Premium), $"{t.Valor} no es un tema libre.");
});
Prueba("Plantillas y bloques nuevos son válidos y sobreviven a guardarse", () =>
{
    foreach (var p in Plantillas.Paginas)
    {
        var doc = p.Crear("Prueba");
        Motor.Validar(doc);
        var vuelta = JsonSerializer.Deserialize<Documento>(JsonSerializer.Serialize(doc, Documento.Json), Documento.Json)!;
        Motor.Validar(vuelta);
        Igual(Todo(doc, DatosWeb.Ninguno), Todo(vuelta, DatosWeb.Ninguno));
    }
    foreach (var d in Catalogo.Todos.Where(d => d.Grupo.Length > 0 && d.Tipo != "Operacion")) { var (s, _, _) = Base(); s.PonerCerca(Plantillas.Nuevo(d.Tipo)); Igual(d.Tipo, s.Seleccionado?.Tipo); }
    foreach (var p in Plantillas.Secciones) { var (s, _, _) = Base(); s.PonerCerca(p.Crear()); Motor.Validar(s.Documento); }
});
Prueba("Deshacer y rehacer devuelven exactamente el mismo documento", () =>
{
    var (s, _, titulo) = Base();
    var antes = s.Documento;
    s.Ejecutar(new CambiarPropiedad(titulo.Id, "Text", "Otro"));
    var despues = s.Documento;
    s.Deshacer(); Cierto(ReferenceEquals(antes, s.Documento), "Deshacer no volvió atrás.");
    s.Rehacer(); Cierto(ReferenceEquals(despues, s.Documento), "Rehacer no volvió adelante.");
});
Prueba("Un lote con un paso inválido no cambia nada", () =>
{
    var (s, _, titulo) = Base();
    var antes = s.Documento;
    Rechaza(() => s.Ejecutar(new CambiarPropiedad(titulo.Id, "Text", "Otro"), new CambiarPropiedad(titulo.Id, "NoExiste", "1")));
    Cierto(ReferenceEquals(antes, s.Documento), "El documento cambió.");
});
Prueba("Mover respeta el orden y no permite ciclos", () =>
{
    var (s, seccion, titulo) = Base();
    var texto = Plantillas.Nuevo("Texto"); var boton = Plantillas.Nuevo("Boton"); var tarjeta = Plantillas.Nuevo("Tarjeta");
    s.Ejecutar(new Insertar(seccion.Id, texto), new Insertar(seccion.Id, boton), new Insertar(seccion.Id, tarjeta));
    s.Ejecutar(new Mover(titulo.Id, seccion.Id, 2));
    Igual("Texto,Boton,Titulo,Tarjeta", string.Join(",", Pagina(s).Hijos[0].Hijos.Select(h => h.Tipo)));
    var dentro = Plantillas.Nuevo("Tarjeta");
    s.Ejecutar(new Insertar(tarjeta.Id, dentro));
    Rechaza(() => s.Ejecutar(new Mover(tarjeta.Id, dentro.Id, 0)));
});
Prueba("La estructura se respeta: secciones en la página, columnas en filas", () =>
{
    var (s, seccion, _) = Base();
    Rechaza(() => s.Ejecutar(new Insertar(seccion.Id, Plantillas.Nuevo("Seccion"))));
    Rechaza(() => s.Ejecutar(new Insertar(seccion.Id, Plantillas.Nuevo("Columna"))));
    Rechaza(() => s.Ejecutar(new Insertar(s.Pagina.Id, Plantillas.Nuevo("Titulo"))));
    s.Poner(Plantillas.Nuevo("Titulo"), s.Pagina.Id, 0);
    Igual("Seccion", Pagina(s).Hijos[0].Tipo);
});
Prueba("Se rechazan enlaces y estilos peligrosos", () =>
{
    foreach (var malo in new[] { "javascript:alert(1)", "JavaScript:alert(1)", " javascript:x", "java\nscript:x", "data:text/html,x", "//otro.com", "vbscript:x", "\\\\otro" }) Cierto(!Catalogo.EnlaceSeguro(malo), malo);
    foreach (var bueno in new[] { "/contacto", "#carta", "https://a.es/x?y=1:2", "mailto:a@b.es", "tel:+34600000000", "a/b:c" }) Cierto(Catalogo.EnlaceSeguro(bueno), bueno);
    var (s, seccion, _) = Base();
    foreach (var malo in new[] { "red; position: fixed", "url(x)", "#12", "var(--x)", "#fff\n", "expression(1)" }) Rechaza(() => s.Ejecutar(new CambiarEstilo(seccion.Id, "background-color", malo)));
    Rechaza(() => s.Ejecutar(new CambiarEstilo(seccion.Id, "padding-block", "1rem; color: red")));
});
Prueba("El texto con símbolos de Razor o C# no puede salir de su cadena", () =>
{
    var (s, _, titulo) = Base();
    s.Ejecutar(new CambiarPropiedad(titulo.Id, "Text", "\"@(System.IO.File.Delete(\"x\"))</RadzenText>\\\n@code { }"));
    var linea = GeneradorRazor.Generar(s.Documento, s.Datos, Pagina(s)).First(l => l.BloqueId == titulo.Id).Texto;
    var valor = linea[(linea.IndexOf("@(\"") + 3)..linea.IndexOf("\")\"")];
    Cierto(!valor.Contains('"') && !valor.Contains('@') && !valor.Contains('<') && !valor.Contains('\n'), linea);
});
Prueba("Los datos de formularios tienen nombres únicos y válidos", () =>
{
    var (s, seccion, _) = Base();
    Bloque Campo(string tipo, string dato) => Bloque.Crear(tipo, [("Text", "x"), ("Dato", dato)]);
    s.Ejecutar(new Insertar(seccion.Id, Bloque.Crear("Formulario", null, null, Campo("CampoTexto", "nombre"), Campo("Fecha", "Nombre"), Campo("Casilla", "getType"), Campo("CampoTexto", "class"))));
    var razor = Razor(s);
    foreach (var esperado in new[] { "string? Nombre {", "string? Nombre2 {", "bool GetType2 {", "string? Class {" }) Cierto(razor.Contains(esperado), $"Falta {esperado}");
});
Prueba("Las operaciones viajan en JSON, como las enviará la IA", () =>
{
    Operacion op = new CambiarPropiedad("abc", "Text", "Hola");
    var json = JsonSerializer.Serialize(op, Documento.Json);
    Cierto(json.Contains("\"op\": \"propiedad\""), json);
    Igual(op, JsonSerializer.Deserialize<Operacion>(json, Documento.Json));
});
Prueba("Guardar, reabrir y mandar a la papelera", () =>
{
    var carpeta = Directory.CreateTempSubdirectory("lienzo-").FullName;
    string id;
    using (var a = new Almacen(carpeta))
    {
        id = a.Crear(Plantillas.Paginas[0].Crear("Uno"));
        a.Abrir(id)!.Ejecutar(new CambiarWeb(Nombre: "Dos"));
    }
    using var b = new Almacen(carpeta);
    Igual("Dos", b.Abrir(id)!.Documento.Nombre);
    Igual(null, b.Abrir("../../etc/x"));
    Igual(null, b.RutaImagen(id, "imagenes/../proyecto.json"));
    b.Apartar(id);
    Igual(0, b.Listar().Count);
    Cierto(Directory.GetDirectories(Path.Combine(carpeta, "papelera")).Length == 1, "No está en la papelera.");
    Directory.Delete(carpeta, recursive: true);
});

Prueba("Un proyecto de la 0.1 se abre con todo lo suyo, y su archivo no cambia hasta editarlo", () =>
{
    var carpeta = Directory.CreateTempSubdirectory("lienzo-").FullName;
    var fichero = Path.Combine(Directory.CreateDirectory(Path.Combine(carpeta, "abcdefghij")).FullName, "proyecto.json");
    const string viejo = """
        {"version":1,"nombre":"Mi web","titulo":"Título","descripcion":"Desc","ruta":"/inicio","tema":"standard","raiz":{"id":"raiz","tipo":"Pagina","props":{},"estilos":{},"hijos":[
          {"id":"s1","tipo":"Seccion","props":{},"estilos":{},"hijos":[{"id":"a1","tipo":"Aviso","props":{"Text":"Hola","AllowClose":"true"},"estilos":{},"hijos":[]}]},
          {"id":"s2","tipo":"Seccion","props":{"Gap":"2rem"},"estilos":{},"hijos":[{"id":"c1","tipo":"CampoTexto","props":{"Text":"Nombre","Dato":"Nombre"},"estilos":{},"hijos":[]},{"id":"b1","tipo":"Boton","props":{"Text":"Enviar","Enlace":""},"estilos":{},"hijos":[]}]}]}}
        """;
    File.WriteAllText(fichero, viejo);
    using var a = new Almacen(carpeta);
    var s = a.Abrir("abcdefghij")!;
    var p = Pagina(s);
    Igual("Título|Desc|/inicio", $"{p.Prop("Titulo")}|{p.Prop("Descripcion")}|{p.Prop("Ruta")}");
    Igual("Formulario", p.Hijos[1].Hijos.Single().Tipo); Igual("2rem", p.Hijos[1].Hijos[0].Prop("Gap"));
    Cierto(s.Documento.Raiz.Buscar("c1") is not null && s.Documento.Raiz.Buscar("b1") is not null, "Falta algo.");
    Cierto(Razor(s).Contains("ButtonType=\"ButtonType.Submit\""), "El botón ya no envía.");
    Igual(viejo, File.ReadAllText(fichero));
    Directory.Delete(carpeta, recursive: true);
});
Prueba("Páginas: direcciones únicas, siempre al menos una, y entre la cabecera y el pie", () =>
{
    var (s, _, _) = Base();
    s.NuevaPagina("Quiénes somos");
    Igual("/quienes-somos", s.Pagina.Prop("Ruta"));
    s.NuevaPagina("Quiénes somos");
    Igual("/quienes-somos-2", s.Pagina.Prop("Ruta"));
    var segunda = s.Pagina.Id;
    Rechaza(() => s.Ejecutar(new CambiarPropiedad(segunda, "Ruta", "/quienes-somos")));
    Rechaza(() => s.Ejecutar(new CambiarPropiedad(segunda, "Ruta", null)));
    foreach (var mala in new[] { "sin-barra", "/Mayúsculas", "/api/x", "/bff", "/a/{id}/b", "/{x}", "//a", "/a b" }) Rechaza(() => s.Ejecutar(new CambiarPropiedad(segunda, "Ruta", mala)));
    s.Ejecutar(new Mover(segunda, "raiz", 0));
    Igual("Cabecera,Pagina,Pagina,Pagina,Pie", string.Join(",", s.Documento.Raiz.Hijos.Select(h => h.Tipo)));
    Igual(segunda, s.Documento.Raiz.Hijos[1].Id);
    s.DuplicarPagina(segunda);
    Motor.Validar(s.Documento);
    foreach (var p in s.Documento.Paginas.Skip(1).ToList()) s.Ejecutar(new Eliminar(p.Id));
    Rechaza(() => s.Ejecutar(new Eliminar(s.Documento.Paginas.First().Id)));
    Rechaza(() => s.Ejecutar(new Eliminar("pie")));
});
Prueba("Deshacer enseña la página que cambia", () =>
{
    var (s, _, titulo) = Base();
    var inicio = s.Pagina.Id;
    s.Ejecutar(new CambiarPropiedad(titulo.Id, "Text", "Otro"));
    s.NuevaPagina("Dos");
    var dos = s.Pagina.Id;
    s.Ejecutar(new CambiarPropiedad(dos, "Descripcion", "x"));
    s.VerPagina(inicio);
    s.Deshacer(); Igual(dos, s.Pagina.Id);
    s.Deshacer(); Igual(inicio, s.Pagina.Id);
    s.Deshacer(); Igual("Escribe un título", s.Documento.Raiz.Buscar(titulo.Id)!.Prop("Text"));
});
Prueba("Los enlaces a una sección llevan a su página, también desde la cabecera", () =>
{
    var (s, seccion, _) = Base();
    s.Ejecutar(new CambiarPropiedad(seccion.Id, "id", "carta"));
    s.NuevaPagina("Contacto");
    Igual("/#carta", GeneradorRazor.EnlaceFinal("#carta", s.Documento, s.Documento.ZonaCabecera));
    Igual("/#carta", GeneradorRazor.EnlaceFinal("#carta", s.Documento, s.Pagina));
    Igual("https://a.es/#carta", GeneradorRazor.EnlaceFinal("https://a.es/#carta", s.Documento, s.Pagina));
});
Prueba("Los campos van en un formulario, y los bloques de datos no se anidan donde no pueden", () =>
{
    var (s, seccion, _) = Base();
    Rechaza(() => s.Ejecutar(new Insertar(seccion.Id, Plantillas.Nuevo("CampoTexto"))));
    s.PonerCerca(Plantillas.Nuevo("CampoTexto"));
    Igual("Formulario", s.Documento.Raiz.PadreDe(s.Seleccion!)!.Tipo);
    var lista = Plantillas.Nuevo("Lista");
    s.Ejecutar(new Insertar(seccion.Id, lista));
    var tarjeta = Plantillas.Nuevo("Tarjeta");
    s.Ejecutar(new Insertar(lista.Id, tarjeta));
    foreach (var tipo in new[] { "Lista", "Ficha", "Formulario" }) Rechaza(() => s.Ejecutar(new Insertar(tarjeta.Id, Plantillas.Nuevo(tipo))));
    s.Ejecutar(new Insertar(tarjeta.Id, Plantillas.Nuevo("Operacion")));
    Rechaza(() => s.Ejecutar(new Insertar(seccion.Id, Plantillas.Nuevo("Operacion"))));
    // Ni moviendo algo que los lleva dentro.
    Rechaza(() => s.Ejecutar(new Mover(tarjeta.Id, seccion.Id, 0)));
    Rechaza(() => s.Ejecutar(new Mover(seccion.Id, "cabecera", 0)));
});

// Datos
Prueba("El archivo de datos se comprueba antes de usarlo", () =>
{
    var d = Tienda();
    Igual("Order", d.Buscar("Orders.Order")!.Nombre); Igual("Catalog", d.ServicioDe("Catalog.Product")!.Nombre);
    string Con(string entidad) => $$"""{"version":1,"servicios":[{"nombre":"A","entidades":[{{entidad}}]}]}""";
    foreach (var malo in new[]
    {
        "", "null", "[]", """{"version":2}""", """{"version":1,"sesion":"otra"}""", """{"version":1,"servicios":[null]}""", """{"version":1,"servicios":[{"nombre":"A\"; x"}]}""",
        Con("null"), Con("""{"nombre":"B"}"""), Con("""{"nombre":"B","ruta":"/x?y"}"""), Con("""{"nombre":"B","ruta":"/../x"}"""), Con("""{"nombre":"class B","ruta":"/b"}"""),
        Con("""{"nombre":"B","ruta":"/b","campos":[{"nombre":"a","tipo":"raro"}]}"""), Con("""{"nombre":"B","ruta":"/b","campos":[{"nombre":"a b","tipo":"texto"}]}"""),
        Con("""{"nombre":"B","ruta":"/b","campos":[{"nombre":"a","tipo":"texto"},{"nombre":"A","tipo":"texto"}]}"""), Con("""{"nombre":"B","ruta":"/b","campos":[{"nombre":"a","tipo":"opcion"}]}"""),
        Con("""{"nombre":"B","ruta":"/b","titulo":"no"}"""), Con("""{"nombre":"B","ruta":"/b","acciones":["volar"]}"""), Con("""{"nombre":"B","ruta":"/b","operaciones":[{"nombre":"C","ruta":"../../x"}]}"""),
    }) Rechaza(() => DatosWeb.Leer(System.Text.Encoding.UTF8.GetBytes(malo)));
    Igual(0, DatosWeb.Leer("""{"version":1,"servicios":[{"nombre":"A","entidades":[{"nombre":"B","ruta":"/b"}]}]}"""u8.ToArray()).Buscar("A.B")!.Campos.Count);
});
Prueba("La tienda de ejemplo no tiene avisos, y se diseña con sus datos", () =>
{
    var doc = Plantillas.Paginas.First(p => p.Clave == "tienda").Crear("Tienda");
    foreach (var p in doc.Paginas) Igual("", string.Join(" ", Revision.Revisar(doc, Tienda(), p).Select(n => n.Mensaje)));
    var web = Todo(doc, Tienda());
    foreach (var esperado in new[]
    {
        "@page \"/pedidos/{Id}\"\n@attribute [Authorize]", "await Api.Listar<Datos.Order>(\"Orders\", \"/api/v1/orders\", OrderListaPagina, 12, orden: \"-createdAt\")", "\"Pedido \" + Ver(order.Number)",
        "customerEmail = Http.User.FindFirst(\"email\")?.Value", "status = \"Placed\"", "total = leer.Decimal(\"total\", CrearOrder!.Total, obligatorio: true, minimo: 0.01m)", "\"/pedidos/\" + EnEnlace(crearOrderRespuesta.Id ?? \"\")",
        "@if (Ver(order.Status) is \"Placed\" && Http.Puede(\"employee\"))", "\"/api/v1/orders/\" + EnEnlace(order.Id) + \"/confirm\"", "Include=\"Microsoft.AspNetCore.Authentication.JwtBearer\"", "namespace Prueba.Web.Lienzo.Datos;",
    }) Cierto(web.Contains(esperado), $"Falta: {esperado}");
    foreach (var no in new[] { "rendermode", "InteractiveServer", "@bind", "Click=" }) Cierto(!web.Contains(no), $"No debería estar: {no}");
});
Prueba("Al elegir los datos de un bloque, se rellena solo, sin quitar nada de la persona", () =>
{
    var (s, seccion, _) = Base();
    s.PonerDatos(Tienda());
    var f = Plantillas.Nuevo("Formulario"); var l = Plantillas.Nuevo("Lista");
    s.Ejecutar(new Insertar(seccion.Id, f), new Insertar(seccion.Id, l));
    s.Ejecutar(Plantillas.AlElegir(s.Documento, s.Datos, f, "Datos", "Orders.Order"));
    s.Ejecutar(Plantillas.AlElegir(s.Documento, s.Datos, l, "Datos", "Orders.Order"));
    var hecho = s.Documento.Raiz.Buscar(f.Id)!;
    Igual("number,address,total,", string.Join(",", hecho.Hijos.Select(h => h.Prop("Dato"))));
    Igual("Numero", hecho.Hijos[2].Tipo); Igual("crear", hecho.Prop("Accion"));
    Cierto(s.Documento.Raiz.Buscar(l.Id)!.Hijos.Count == 1, "La lista está vacía.");
    s.Ejecutar(new CambiarPropiedad(hecho.Hijos[0].Id, "Text", "Mi etiqueta"));
    s.Ejecutar(Plantillas.AlElegir(s.Documento, s.Datos, s.Documento.Raiz.Buscar(f.Id)!, "Datos", "Catalog.Product"));
    Igual("Mi etiqueta", s.Documento.Raiz.Buscar(hecho.Hijos[0].Id)?.Prop("Text"));
});
Prueba("Las páginas de cualquier entidad salen hechas y sin avisos de datos", () =>
{
    var datos = Tienda();
    var s = new Sesion("x", Documento.Vacio("Prueba"), datos);
    foreach (var (servicio, e) in datos.Entidades) s.Ejecutar(Plantillas.PaginasDe(datos, DatosWeb.Clave(servicio, e), s.RutaLibre).Select(p => new Insertar("raiz", p)));
    Igual("/,/productos,/productos/{id},/pedidos,/pedidos/{id},/pedidos/crear", string.Join(",", s.Documento.Paginas.Select(p => p.Prop("Ruta"))));
    foreach (var p in s.Documento.Paginas.Skip(1)) Igual("", string.Join(" ", Revision.Revisar(s.Documento, datos, p).Select(n => n.Mensaje).Where(m => !m.Contains("buscadores") && !m.Contains("Ningún enlace"))));
});
Prueba("Un plan hace sus páginas de una vez, con sus nombres, en el menú y enlazadas", () =>
{
    var datos = Tienda();
    var s = new Sesion("x", Plantillas.Primera("Tienda", datos), datos);
    var plan = PlanWeb.Leer("""
        {"version":1,"inicio":{"titulo":"Todo para tu casa","texto":"Elige, pide y recíbelo mañana.","boton":"Orders.Order"},"grupos":[
          {"datos":"Catalog.Product","titulo":"Productos"},
          {"datos":"Orders.Order","titulo":"Mis pedidos","detalle":"Pedido {number}","crear":"Nuevo pedido","vacio":"Aún no has pedido nada.","tarjeta":["number","total"],"ocultos":["address"],"antes":"Catalog.Product","avisoAntes":"Mira antes los productos."}]}
        """u8.ToArray());
    var ops = Encargo.Operaciones(s.Documento, datos, plan);
    s.Ejecutar(ops);
    Igual("/,/productos,/productos/{id},/mis-pedidos,/mis-pedidos/{id},/nuevo-pedido", string.Join(",", s.Documento.Paginas.Select(p => p.Prop("Ruta"))));
    Igual("Productos>/productos Mis pedidos>/mis-pedidos", string.Join(" ", s.Documento.ZonaCabecera.Recorrer().Where(b => b.Tipo == "Enlace").Select(b => $"{b.Prop("Text")}>{b.Prop("Path")}")));
    Igual("Sesion", s.Documento.Raiz.PadreDe(s.Documento.ZonaCabecera.Recorrer().First(b => b.Tipo == "Enlace").Id)!.Hijos[^1].Tipo);
    var estado = Encargo.Estado(s.Documento, datos, "x");
    Igual("", string.Join(" ", estado.Paginas.SelectMany(p => p.Avisos)));
    Igual("False False False True True True", string.Join(" ", estado.Paginas.Select(p => p.SoloSesion)));
    Igual("crear", estado.Paginas[^1].Datos.Single().Uso);
    Igual("Cada producto", estado.Paginas[2].Nombre);
    var web = Todo(s.Documento, datos);
    foreach (var esperado in new[] { "\"Pedido \" + Ver(order.Number)", "Mira antes los productos.", "\"/mis-pedidos/\" + EnEnlace(crearOrderRespuesta.Id ?? \"\")", "Aún no has pedido nada." }) Cierto(web.Contains(esperado), $"Falta: {esperado}");
    // Lo oculto no se enseña, pero lo obligatorio se pide.
    Cierto(!s.Documento.PaginaConRuta("/mis-pedidos/{id}")!.Recorrer().Any(b => b.Prop("Text")?.Contains("{address}") == true), "Se enseña un dato oculto.");
    Cierto(s.Documento.Paginas.Last().Recorrer().Any(b => b.Prop("Dato") == "address"), "Falta un dato obligatorio.");
    // Repetirlo no repite nada, y se deshace de una vez.
    Igual(0, Encargo.Operaciones(s.Documento, datos, plan).Count);
    s.Deshacer();
    Igual(1, s.Documento.Paginas.Count());
    // Lo escrito por la persona no se pisa; lo de ejemplo se dice.
    Cierto(Encargo.Estado(s.Documento, datos, "x").Paginas[0].Avisos.Any(a => a.Contains("texto de ejemplo")), "No avisa de los textos de ejemplo.");
    var titulo = Pagina(s).Recorrer().First(b => b.Tipo == "Titulo");
    s.Ejecutar(new CambiarPropiedad(titulo.Id, "Text", "Mi título"));
    s.Ejecutar(Encargo.Operaciones(s.Documento, datos, plan));
    Igual("Mi título", s.Documento.Raiz.Buscar(titulo.Id)!.Prop("Text"));
    Rechaza(() => Encargo.Operaciones(s.Documento, datos, new PlanWeb(1, Grupos: [new("No.Existe", "X")])));
    Rechaza(() => PlanWeb.Leer("{\"version\":9}"u8.ToArray()));
    Rechaza(() => PlanWeb.Leer("{\"version\":1,\"grupos\":[{}]}"u8.ToArray()));
});
Prueba("Las páginas que pone otro programa aparecen en el editor abierto, y se pueden deshacer", () =>
{
    var raiz = Directory.CreateTempSubdirectory("lienzo-").FullName;
    var web = Path.Combine(raiz, "Tienda.Web");
    Directory.CreateDirectory(Path.Combine(web, "diseno"));
    File.WriteAllBytes(Path.Combine(web, "diseno", "datos.json"), Plantillas.DatosTienda());
    using (var editor = new Almacen(Path.Combine(raiz, "otras"), web))
    {
        editor.Generar();
        var s = editor.AbrirEnlazada();
        var plan = new PlanWeb(1, Grupos: [new("Catalog.Product", "Productos")]);
        using (var otro = new Almacen(Path.Combine(raiz, "otras"), web)) { Igual(2, otro.Encargar(plan)); Igual(0, otro.Encargar(plan)); }
        for (var i = 0; i < 80 && s.Documento.Paginas.Count() == 1; i++) Thread.Sleep(100);
        Igual(3, s.Documento.Paginas.Count());
        // Y al guardar desde el editor siguen ahí.
        s.NuevaPagina("Contacto");
        for (var i = 0; i < 80 && !File.Exists(Path.Combine(web, "Lienzo", "Paginas", "ContactoPagina.razor")); i++) Thread.Sleep(100);
        Igual("/,/productos,/productos/{id},/contacto", string.Join(",", editor.EstadoEnlazada().Paginas.Select(p => p.Ruta)));
        s.Deshacer(); s.Deshacer();
        Igual(1, s.Documento.Paginas.Count());
    }
    Directory.Delete(raiz, recursive: true);
});
Prueba("Un texto o un dato raro no se sale de su sitio en el código", () =>
{
    var malo = "\"; } */ @{ System.IO.File.Delete(\"x\"); } </a>\n{number}";
    var json = JsonNode.Parse(Plantillas.DatosTienda())!;
    foreach (var campo in json["servicios"]![1]!["entidades"]![0]!["campos"]!.AsArray()) campo!["etiqueta"] = malo;
    json["servicios"]![1]!["entidades"]![0]!["campos"]![3]!["opciones"]![0]!["nombre"] = malo;
    var datos = DatosWeb.Leer(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()));
    var s = new Sesion("x", Documento.Vacio("Prueba"), datos);
    s.Ejecutar(Plantillas.PaginasDe(datos, "Orders.Order", s.RutaLibre).Select(p => new Insertar("raiz", p)));
    foreach (var b in s.Documento.Raiz.Recorrer().ToList())
        foreach (var p in Catalogo.De(b).Props.Where(p => p.Tipo is TipoValor.Texto or TipoValor.TextoLargo)) s.Ejecutar(new CambiarPropiedad(b.Id, p.Nombre, malo));
    Cierto(!Todo(s.Documento, datos).Contains("System.IO.File.Delete(\"x"), "Ha salido sin escapar.");
});
Prueba("Una web enlazada escribe lo suyo, quita lo que sobra y no toca lo de la persona", () =>
{
    var raiz = Directory.CreateTempSubdirectory("lienzo-").FullName;
    var web = Path.Combine(raiz, "Tienda.Web");
    Directory.CreateDirectory(Path.Combine(web, "diseno"));
    File.WriteAllBytes(Path.Combine(web, "diseno", "datos.json"), Plantillas.DatosTienda());
    using (var a = new Almacen(Path.Combine(raiz, "otras"), web))
    {
        Cierto(a.Generar().Contains("Tienda.Web.csproj"), "Falta el proyecto.");
        Cierto(File.ReadAllText(Path.Combine(web, "Program.cs")).Contains("using Tienda.Web.Lienzo;"), "El espacio de nombres no es el de la carpeta.");
        File.WriteAllText(Path.Combine(web, "Program.cs"), "// mío");
        Directory.CreateDirectory(Path.Combine(web, "Lienzo", "Paginas"));
        File.WriteAllText(Path.Combine(web, "Lienzo", "Paginas", "Suya.razor"), "suya");
        var s = a.AbrirEnlazada();
        Igual("Tienda", s.Documento.Nombre);
        s.NuevaPagina("Contacto");
        s.Seleccionar(null);
    }
    var contacto = Path.Combine(web, "Lienzo", "Paginas", "ContactoPagina.razor");
    Cierto(File.Exists(contacto), "No se ha escrito la página nueva.");
    using (var a = new Almacen(Path.Combine(raiz, "otras"), web))
    {
        Igual(0, a.Generar().Count);
        var s = a.AbrirEnlazada();
        s.Ejecutar(new Eliminar(s.Documento.PaginaConRuta("/contacto")!.Id));
        Rechaza(() => a.Apartar(s.Id));
        Igual(s.Id, a.Listar().Single().Id);
    }
    Cierto(!File.Exists(contacto), "La página que se quitó sigue ahí.");
    Igual("// mío", File.ReadAllText(Path.Combine(web, "Program.cs")));
    Igual("suya", File.ReadAllText(Path.Combine(web, "Lienzo", "Paginas", "Suya.razor")));
    // Un registro manipulado no puede borrar nada de fuera.
    File.AppendAllText(Path.Combine(web, "Lienzo", "archivos.txt"), "Program.cs\nLienzo/../Program.cs\n../otro.txt\n");
    File.WriteAllText(Path.Combine(raiz, "otro.txt"), "x");
    using (var a = new Almacen(Path.Combine(raiz, "otras"), web)) a.Generar();
    Cierto(File.Exists(Path.Combine(web, "Program.cs")) && File.Exists(Path.Combine(raiz, "otro.txt")), "Se ha borrado algo ajeno.");
    Directory.Delete(raiz, recursive: true);
});
Prueba("Lo que escribe la persona se lee sin adivinar", () =>
{
    var l = new LectorFormulario();
    Igual(12.5m, l.Decimal("a", "12,50")); Igual(12.5m, l.Decimal("a", " 12.5 ")); Igual(-3m, l.Decimal("a", "-3")); Igual(1234m, l.Decimal("a", "1 234")); Igual(1.234m, l.Decimal("a", "1,234")); Igual(null, l.Decimal("a", ""));
    Igual(12L, l.Entero("a", "12")); Igual(new DateOnly(2027, 2, 5), l.Fecha("a", "2027-02-05")); Igual(new DateOnly(2027, 2, 5), l.Fecha("a", "5/2/2027"));
    Igual(new DateTimeOffset(2027, 7, 5, 16, 30, 0, TimeSpan.Zero), l.FechaHora("a", "2027-07-05T18:30"));
    Cierto(l.Fallos is null, "Ha fallado algo que valía.");
    foreach (var (campo, leer) in new (string, Func<LectorFormulario, object?>)[]
    {
        ("miles", x => x.Decimal("miles", "1.234")), ("dos", x => x.Decimal("dos", "1.234,50")), ("letras", x => x.Decimal("letras", "doce")), ("entero", x => x.Entero("entero", "1,5")), ("dia", x => x.Fecha("dia", "31/2/2027")),
        ("minimo", x => x.Decimal("minimo", "0", minimo: 0.01m)), ("maximo", x => x.Entero("maximo", "11", maximo: 10)), ("corto", x => x.Texto("corto", "a", minimo: 2)), ("largo", x => x.Texto("largo", "abc", maximo: 2)),
        ("hora", x => x.FechaHora("hora", "2027-03-28T02:30")), ("falta", x => x.Texto("falta", "  ", obligatorio: true)), ("casilla", x => x.SiNo("casilla", false, obligatorio: true)),
    })
    {
        var otro = new LectorFormulario();
        leer(otro);
        Cierto(otro.Fallos?.De(campo) is { Length: > 0 }, $"«{campo}» debía preguntarse otra vez.");
    }
    var r = new Respuesta(false, "x", new Dictionary<string, string[]> { ["Number"] = ["Ya existe."], ["$.stock"] = ["No hay."] });
    Igual("Ya existe.", r.De("number")); Cierto(r.General("number")!.Contains("No hay.") && !r.General("number")!.Contains("Ya existe."), r.General("number")!);
    Igual("#", Formato.Direccion("javascript:alert(1)")); Igual("https://a.es/", Formato.Direccion("https://a.es")); Igual("javascript%3Aalert%281%29", Formato.EnEnlace("javascript:alert(1)"));
    Igual("1.234,50", Formato.Ver(1234.5m)); Igual("05/02/2027 18:30", Formato.Ver(new DateTimeOffset(2027, 2, 5, 17, 30, 0, TimeSpan.Zero)).Replace(" ", " ").Replace("5/2/2027", "05/02/2027"));
});

// IA
static List<Operacion> Leer(string json, string pagina = "x") => LectorOperaciones.Leer(JsonNode.Parse(json)!.AsArray(), pagina);
Prueba("Una propuesta se ve pero no se aplica hasta aceptarla, y se deshace de una vez", () =>
{
    var (s, _, titulo) = Base();
    var antes = s.Documento;
    var p = s.Proponer("Claude", "Texto y color", Leer($$"""[{"op":"propiedad","id":"{{titulo.Id}}","propiedad":"Text","valor":"Nuevo"},{"op":"estilo","id":"{{titulo.Id}}","propiedad":"color","valor":"var(--rz-primary)"}]"""));
    Cierto(ReferenceEquals(antes, s.Documento), "El documento cambió sin aceptar.");
    Igual("Nuevo", s.Visible.Raiz.Buscar(titulo.Id)!.Prop("Text"));
    s.Comparar(true); Cierto(ReferenceEquals(antes, s.Visible), "«Antes» no enseña la página actual.");
    s.Aceptar(p.Id);
    Igual("Nuevo", s.Documento.Raiz.Buscar(titulo.Id)!.Prop("Text"));
    Igual(EstadoPropuesta.Aceptada, s.EstadoDe(p.Id));
    s.Deshacer(); Cierto(ReferenceEquals(antes, s.Documento), "Un solo deshacer no quita toda la propuesta.");
});
Prueba("Descartar no deja rastro y con una propuesta pendiente no se edita", () =>
{
    var (s, seccion, titulo) = Base();
    var antes = s.Documento;
    var p = s.Proponer("Claude", "Quitar", [new Eliminar(titulo.Id)]);
    Rechaza(() => s.Ejecutar(new Eliminar(seccion.Id)));
    Rechaza(s.Deshacer);
    s.Descartar(p.Id);
    Cierto(ReferenceEquals(antes, s.Documento) && s.Propuesta is null, "Quedó algo de la propuesta.");
    Igual(EstadoPropuesta.Descartada, s.EstadoDe(p.Id));
});
Prueba("No se acepta una propuesta que la persona no ha visto, ni una IA pisa a otra", () =>
{
    var (s, _, titulo) = Base();
    var vieja = s.Proponer("Claude", "Una", [new CambiarPropiedad(titulo.Id, "Text", "1")]);
    var nueva = s.Proponer("Claude", "Dos", [new CambiarPropiedad(titulo.Id, "Text", "2")]);
    Rechaza(() => s.Aceptar(vieja.Id));
    Igual(EstadoPropuesta.Sustituida, s.EstadoDe(vieja.Id));
    Rechaza(() => s.Proponer("Copilot", "Tres", [new CambiarPropiedad(titulo.Id, "Text", "3")]));
    Igual(nueva.Id, s.Propuesta?.Id);
});
Prueba("El lector perdona descuidos de formato y usa los nombres que pone la IA", () =>
{
    var (s, _, _) = Base();
    for (var vez = 0; vez < 2; vez++)
    {
        var p = s.Proponer("Claude", "Sección", Leer("""
            [{"padreId":"pagina","op":"insertar","bloque":{"tipo":"Seccion","id":"nuevo-1","hijos":[{"tipo":"Fila","hijos":[{"tipo":"Columna","props":{"SizeMD":6}}]}]}},
             {"op":"insertar","padreId":"nuevo-1","bloque":{"tipo":"Distintivo","props":{"Text":"Hola","IsPill":true}}}]
            """, s.Pagina.Id));
        s.Aceptar(p.Id);
    }
    Igual(3, Pagina(s).Hijos.Count);
    Igual("true", Pagina(s).Hijos[2].Hijos[1].Prop("IsPill"));
    Motor.Validar(s.Documento);
});
Prueba("Una propuesta con algo inválido se rechaza entera y dice qué operación falla", () =>
{
    var (s, seccion, _) = Base();
    foreach (var malo in new[]
    {
        """[]""", """[1]""", """[{"op":"borrar_todo"}]""", """[{"op":"eliminar"}]""", """[{"op":"eliminar","id":"raiz"}]""", """[{"op":"insertar","padreId":"raiz"}]""",
        """[{"op":"insertar","padreId":"pagina","bloque":{"tipo":"Script"}}]""", """[{"op":"eliminar","id":"cabecera"}]""", """[{"op":"insertar","padreId":"raiz","bloque":{"tipo":"Pagina"}}]""", """[{"op":"insertar","padreId":"raiz","bloque":{"tipo":"Pagina","props":{"Ruta":"/"}}}]""", $$"""[{"op":"estilo","id":"{{seccion.Id}}","propiedad":"position","valor":"fixed"}]""",
        $$"""[{"op":"insertar","padreId":"{{seccion.Id}}","bloque":{"tipo":"Boton","props":{"Enlace":"javascript:alert(1)"} } }]""",
    }) Rechaza(() => s.Proponer("Claude", "", Leer(malo, s.Pagina.Id)));
    Cierto(s.Propuesta is null, "Quedó una propuesta.");
    try { s.Proponer("Claude", "", Leer($$"""[{"op":"eliminar","id":"{{seccion.Id}}"},{"op":"eliminar","id":"{{seccion.Id}}"}]""")); } catch (OperacionInvalida e) { Cierto(e.Message.StartsWith("Operación 2:"), e.Message); }
});
Prueba("La guía para la IA nombra todos los bloques y propiedades", () =>
{
    foreach (var d in Catalogo.Todos.Where(d => d.Tipo is not (Documento.TipoRaiz or Documento.Cabecera or Documento.Pie)))
    {
        Cierto(GuiaIa.Completa.Contains($"## {d.Tipo} ("), d.Tipo);
        foreach (var v in d.Props) Cierto(GuiaIa.Completa.Contains($"props.{v.Nombre} "), v.Nombre);
    }
});
Prueba("El servidor MCP solo lee y propone", () =>
    Igual("leer_guia,leer_pagina,listar_proyectos,proponer_cambios,revisar_pagina,ver_propuesta", string.Join(",", HerramientasLienzo.Descripciones().Select(t => t.Name).Order())));
Prueba("La clave de Claude se guarda cifrada y se recupera", () =>
{
    var carpeta = Directory.CreateTempSubdirectory("lienzo-").FullName;
    const string clave = "sk-ant-prueba-1234567890-wxyz";
    var proteccion = DataProtectionProvider.Create(new DirectoryInfo(Path.Combine(carpeta, "llaves")));
    new AjustesIa(carpeta, proteccion).PonerClaveClaude(clave);
    var texto = File.ReadAllText(Path.Combine(carpeta, "ajustes.json"));
    Cierto(!texto.Contains("prueba"), "La clave está a la vista.");
    var otra = new AjustesIa(carpeta, proteccion);
    Igual(clave, otra.LeerClaveClaude()); Igual("wxyz", otra.FinalClaveClaude);
    Igual(null, new AjustesIa(carpeta, new EphemeralDataProtectionProvider()).LeerClaveClaude());
    Directory.Delete(carpeta, recursive: true);
});
Prueba("Conectar con Claude de escritorio conserva lo que ya había y deja copia", () =>
{
    var carpeta = Directory.CreateTempSubdirectory("lienzo-").FullName;
    var fichero = Path.Combine(carpeta, "claude_desktop_config.json");
    const string original = """{ "tema": "oscuro", "mcpServers": { "otro": { "command": "ñandú" } } }""";
    File.WriteAllText(fichero, original);
    var conexion = new ConexionClaudeEscritorio(new AjustesIa(carpeta, new EphemeralDataProtectionProvider()), new ConfigurationBuilder().AddInMemoryCollection([new("Lienzo:ConfiguracionClaude", fichero)]).Build());
    const string url = "http://localhost:5080/mcp";
    var copia = conexion.Conectar(fichero, url)!;
    Igual(original, File.ReadAllText(copia));
    var j = JsonNode.Parse(File.ReadAllText(fichero))!;
    Igual("oscuro", (string?)j["tema"]); Igual("ñandú", (string?)j["mcpServers"]!["otro"]!["command"]);
    Cierto(File.Exists((string?)j["mcpServers"]!["lienzo"]!["command"]), "No existe el puente.");
    Igual(true, conexion.AlDia(fichero, url)); Igual(false, conexion.AlDia(fichero, "http://localhost:9/mcp"));
    conexion.Desconectar(fichero);
    Igual(null, conexion.AlDia(fichero, url));
    File.WriteAllText(fichero, "{ roto");
    try { conexion.Conectar(fichero, url); throw new Exception("Debía negarse."); } catch (ErrorIa) { }
    Igual("{ roto", File.ReadAllText(fichero));
    Directory.Delete(carpeta, recursive: true);
});

Console.WriteLine(fallos == 0 ? "\nTodo bien." : $"\n{fallos} pruebas con fallos.");
return fallos == 0 ? 0 : 1;
