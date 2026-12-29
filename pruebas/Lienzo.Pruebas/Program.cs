// Pruebas sin dependencias: dotnet run --project pruebas/Lienzo.Pruebas
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lienzo.App.Componentes;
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
    s.Ejecutar(new Insertar("raiz", seccion), new Insertar(seccion.Id, titulo));
    return (s, seccion, titulo);
}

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
        Igual(GeneradorRazor.Texto(doc), GeneradorRazor.Texto(vuelta));
    }
    foreach (var d in Catalogo.Todos.Where(d => d.Grupo.Length > 0)) { var (s, _, _) = Base(); s.PonerCerca(Plantillas.Nuevo(d.Tipo)); Igual(d.Tipo, s.Seleccionado?.Tipo); }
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
    Igual("Texto,Boton,Titulo,Tarjeta", string.Join(",", s.Documento.Raiz.Hijos[0].Hijos.Select(h => h.Tipo)));
    var dentro = Plantillas.Nuevo("Tarjeta");
    s.Ejecutar(new Insertar(tarjeta.Id, dentro));
    Rechaza(() => s.Ejecutar(new Mover(tarjeta.Id, dentro.Id, 0)));
});
Prueba("La estructura se respeta: secciones en la página, columnas en filas", () =>
{
    var (s, seccion, _) = Base();
    Rechaza(() => s.Ejecutar(new Insertar(seccion.Id, Plantillas.Nuevo("Seccion"))));
    Rechaza(() => s.Ejecutar(new Insertar(seccion.Id, Plantillas.Nuevo("Columna"))));
    Rechaza(() => s.Ejecutar(new Insertar("raiz", Plantillas.Nuevo("Titulo"))));
    s.Poner(Plantillas.Nuevo("Titulo"), "raiz", 0);
    Igual("Seccion", s.Documento.Raiz.Hijos[0].Tipo);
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
    var linea = GeneradorRazor.Generar(s.Documento).First(l => l.BloqueId == titulo.Id).Texto;
    var valor = linea[(linea.IndexOf("@(\"") + 3)..linea.IndexOf("\")\"")];
    Cierto(!valor.Contains('"') && !valor.Contains('@') && !valor.Contains('<') && !valor.Contains('\n'), linea);
});
Prueba("Los datos de formularios tienen nombres únicos y válidos", () =>
{
    var (s, seccion, _) = Base();
    Bloque Campo(string tipo, string dato) => Bloque.Crear(tipo, [("Text", "x"), ("Dato", dato)]);
    s.Ejecutar(new[] { Campo("CampoTexto", "nombre"), Campo("Fecha", "Nombre"), Campo("Casilla", "getType"), Campo("CampoTexto", "class") }.Select(b => new Insertar(seccion.Id, b)));
    var razor = GeneradorRazor.Texto(s.Documento);
    foreach (var esperado in new[] { "string? Nombre {", "DateTime? Nombre2 {", "bool GetTypeCampo {", "string? Class {" }) Cierto(razor.Contains(esperado), $"Falta {esperado}");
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
        a.Abrir(id)!.Ejecutar(new CambiarPagina(Nombre: "Dos"));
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

// IA
static List<Operacion> Leer(string json) => LectorOperaciones.Leer(JsonNode.Parse(json)!.AsArray());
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
            [{"padreId":"raiz","op":"insertar","bloque":{"tipo":"Seccion","id":"nuevo-1","hijos":[{"tipo":"Fila","hijos":[{"tipo":"Columna","props":{"SizeMD":6}}]}]}},
             {"op":"insertar","padreId":"nuevo-1","bloque":{"tipo":"Distintivo","props":{"Text":"Hola","IsPill":true}}}]
            """));
        s.Aceptar(p.Id);
    }
    Igual(3, s.Documento.Raiz.Hijos.Count);
    Igual("true", s.Documento.Raiz.Hijos[2].Hijos[1].Prop("IsPill"));
    Motor.Validar(s.Documento);
});
Prueba("Una propuesta con algo inválido se rechaza entera y dice qué operación falla", () =>
{
    var (s, seccion, _) = Base();
    foreach (var malo in new[]
    {
        """[]""", """[1]""", """[{"op":"borrar_todo"}]""", """[{"op":"eliminar"}]""", """[{"op":"eliminar","id":"raiz"}]""", """[{"op":"insertar","padreId":"raiz"}]""",
        """[{"op":"insertar","padreId":"raiz","bloque":{"tipo":"Script"}}]""", $$"""[{"op":"estilo","id":"{{seccion.Id}}","propiedad":"position","valor":"fixed"}]""",
        $$"""[{"op":"insertar","padreId":"{{seccion.Id}}","bloque":{"tipo":"Boton","props":{"Enlace":"javascript:alert(1)"} } }]""",
    }) Rechaza(() => s.Proponer("Claude", "", Leer(malo)));
    Cierto(s.Propuesta is null, "Quedó una propuesta.");
    try { s.Proponer("Claude", "", Leer($$"""[{"op":"eliminar","id":"{{seccion.Id}}"},{"op":"eliminar","id":"{{seccion.Id}}"}]""")); } catch (OperacionInvalida e) { Cierto(e.Message.StartsWith("Operación 2:"), e.Message); }
});
Prueba("La guía para la IA nombra todos los bloques y propiedades", () =>
{
    foreach (var d in Catalogo.Todos.Where(d => d.Tipo != Documento.TipoRaiz))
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
