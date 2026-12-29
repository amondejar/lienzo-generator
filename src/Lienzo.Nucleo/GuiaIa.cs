using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lienzo.Nucleo;

/// <summary>Lo que una IA necesita saber para proponer cambios. Sale del catálogo, así que nunca se queda atrás.</summary>
public static class GuiaIa
{
    static readonly JsonSerializerOptions Compacto = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public const string Formato = """
        Lista de operaciones, en orden. Se aplican todas o ninguna. Cada una es un objeto con «op»:
        - {"op":"insertar","padreId":"pagina","posicion":1,"bloque":{"id":"nuevo1","tipo":"Seccion","props":{},"estilos":{},"hijos":[]}}
          «pagina» es la página que se está viendo. «posicion» cuenta desde 0; sin ella, va al final. «id» es opcional: pónselo solo si vas a usar ese bloque en otra operación de la misma lista.
        - {"op":"propiedad","id":"…","propiedad":"Text","valor":"Hola"}   valor null = volver al valor por defecto
        - {"op":"estilo","id":"…","propiedad":"background-color","valor":"var(--rz-primary)"}
        - {"op":"mover","id":"…","padreId":"…","posicion":0}   la posición se cuenta con el bloque ya quitado de su sitio
        - {"op":"eliminar","id":"…"}
        - {"op":"web","nombre":"…","tema":"…"}   lo de toda la web; solo lo que cambie
        El título, la dirección (Ruta) y la descripción de una página son props de su bloque Pagina: se cambian con «propiedad» y su id.
        Para una página nueva, inserta en «raiz» un bloque Pagina con Titulo, Ruta y Descripcion, y sus secciones en «hijos».
        Todos los valores de props y estilos son textos: "6", "true".
        """;

    /// <summary>Catálogo de bloques, reglas de estructura y formato de las operaciones.</summary>
    public static readonly string Completa = Escribir();

    static string Escribir()
    {
        var t = new StringBuilder();
        t.AppendLine("""
            # Cómo es una web de Lienzo
            Una web tiene páginas, y una cabecera (id «cabecera») y un pie (id «pie») que se ven en todas. Los tres solo contienen bloques Seccion, que son franjas de lado a lado.
            Todo lo demás va dentro de una Seccion. Una Seccion no puede ir dentro de otra. Una Fila solo contiene Columna, y una Columna solo va dentro de una Fila.
            Recibes la página que se está viendo entera, la cabecera, el pie y la lista de las demás páginas.

            # Reglas
            - Usa solo los tipos, propiedades y valores de esta guía. No hay CSS ni HTML libre.
            - Cambia lo que se pide y nada más. Conserva los textos de la persona salvo que pida cambiarlos.
            - Prefiere los colores del tema (var(--rz-…)): cambian solos si se cambia de tema. Comprueba que el texto contrasta con su fondo.
            - Un solo Titulo con TagName H1 por página; después H2 y H3 en orden.
            - Los anchos de las columnas (SizeMD) de una Fila deben sumar 12. En móvil (Size) suele ir 12.
            - No inventes datos reales: precios, teléfonos, direcciones, opiniones ni cifras. Si faltan, escribe un texto que se note que hay que completar y dilo.
            - Para una imagen nueva no pongas Path: se elegirá después en el editor. Sí escribe AlternateText.
            - Un enlace #nombre necesita una Seccion con ese id en sus props. Un enlace a otra página es su dirección: /contacto.
            - Los campos van siempre dentro de un Formulario, que necesita un Boton sin Enlace para enviarse.
            - Un menú o un pie que deban verse en todas las páginas van en «cabecera» o en «pie», no en una página.

            # Datos de los servicios
            Si la web tiene datos, los recibes en <datos>: qué entidades hay («Servicio.Entidad»), sus campos y sus operaciones. No inventes otros. Si no hay <datos>, no uses Lista, Ficha, Operacion ni Formulario con Datos.
            - Lista repite lo que contiene una vez por elemento. Ficha enseña uno: su página tiene una Ruta que termina en /{id}.
            - Dentro de una Lista o una Ficha, los textos y enlaces pueden llevar campos entre llaves: "Pedido {number}", "/pedidos/{id}". Un campo con «referencia» se ve con el nombre de lo que señala.
            - Formulario con Datos: cada campo lleva en Dato el nombre del campo de la entidad. Accion es crear, cambiar o el nombre de una operación. Cambiar y las operaciones van dentro de la Ficha de esa entidad.
            - Operacion es un botón para una operación sin datos que rellenar, o para borrar: dentro de una Lista o una Ficha.

            # Operaciones
            """);
        t.AppendLine(Formato);
        t.AppendLine().AppendLine("# Bloques");
        foreach (var d in Catalogo.Todos.Where(d => d.Tipo is not (Documento.TipoRaiz or Documento.Cabecera or Documento.Pie)))
        {
            t.Append($"## {d.Tipo} ({d.Nombre}");
            if (d.SoloContiene is { } c) t.Append($"; solo contiene {c}");
            else if (d.Contenedor) t.Append("; puede contener bloques");
            if (d.SoloDentroDe is { } p) t.Append($"; solo dentro de {(p == Documento.TipoRaiz ? "«raiz»" : p)}");
            var regla = Catalogo.Regla(d.Tipo);
            if (regla.Necesita.Length > 0) t.Append($"; siempre dentro de {string.Join(" o ", regla.Necesita)}");
            if (regla.NuncaEn.Length > 0) t.Append($"; nunca dentro de {string.Join(", ", regla.NuncaEn)}");
            t.AppendLine(")");
            Valores(t, "props", d.Props);
            Valores(t, "estilos", d.Estilos);
        }
        t.AppendLine().AppendLine("# Colores del tema");
        t.AppendLine(string.Join(", ", Catalogo.ColoresTema.Select(c => $"{c.Valor} = {c.Nombre}")) + ", var(--rz-on-primary) = texto sobre el color principal. También vale #rrggbb.");
        t.AppendLine().AppendLine("# Temas").AppendLine(string.Join(", ", Catalogo.Temas.Select(x => $"{x.Valor} = {x.Nombre}")));
        return t.ToString();
    }

    static void Valores(StringBuilder t, string grupo, IReadOnlyList<DefValor> defs)
    {
        foreach (var d in defs)
        {
            t.Append($"- {grupo}.{d.Nombre} ({d.Etiqueta}): ").AppendLine(d.Tipo switch
            {
                TipoValor.Opcion => Opciones(d),
                TipoValor.Medida => $"{Opciones(d)}; o una medida como 24px, 2rem o 50%",
                TipoValor.SiNo => "true | false",
                TipoValor.Numero => $"entero de {d.Min} a {d.Max}",
                TipoValor.Color => "color",
                TipoValor.Icono => "nombre de Material Symbols, por ejemplo star",
                TipoValor.Enlace => "/ruta, #ancla, https://…, mailto: o tel:",
                TipoValor.Imagen => "https://… o una imagen ya subida (imagenes/…)",
                TipoValor.Dato => "identificador sin acentos ni espacios, por ejemplo Correo",
                TipoValor.Ancla => "minúsculas sin acento, números y guiones",
                TipoValor.Ruta => "dirección: /contacto, o /pedidos/{id} para la página de un elemento",
                TipoValor.Entidad => "Servicio.Entidad, de <datos>",
                TipoValor.Campo => "nombre de un campo",
                TipoValor.Orden => "nombre de un campo, con - delante para el orden inverso",
                TipoValor.Accion => d.Etiqueta == "Al enviar" ? "crear | cambiar | una operación" : "una operación | borrar",
                TipoValor.TextoLargo => "texto; admite saltos de línea",
                _ => "texto",
            });
        }
    }

    static string Opciones(DefValor d) => string.Join(" | ", d.Opciones!.Select(o => $"{o.Valor} ({o.Nombre})"));

    /// <summary>La web en JSON, sin espacios de sobra: entera, la página que se está viendo; de las demás, solo lo necesario para enlazarlas.</summary>
    public static string Web(Documento doc, DatosWeb datos, Bloque pagina)
    {
        var web = JsonSerializer.Serialize(new
        {
            doc.Nombre, doc.Tema, pagina, cabecera = doc.ZonaCabecera, pie = doc.ZonaPie,
            otrasPaginas = doc.Paginas.Where(p => p.Id != pagina.Id).Select(p => new { p.Id, titulo = p.Prop("Titulo"), ruta = p.Prop("Ruta"), secciones = p.Hijos.Select(h => h.Prop("id")).OfType<string>() }),
        }, Compacto);
        return datos.Servicios.Count == 0 ? web : $"{web}\n<datos>{Datos(datos)}</datos>";
    }

    static string Datos(DatosWeb datos) => JsonSerializer.Serialize(datos.Entidades.Select(x => new
    {
        datos = DatosWeb.Clave(x.Servicio, x.Entidad), x.Entidad.Etiqueta, publica = x.Entidad.Publica, acciones = x.Entidad.Acciones,
        campos = x.Entidad.Campos.Where(c => c.Tipo != TipoDato.Otro).Select(c => new { c.Nombre, c.Etiqueta, c.Tipo, obligatorio = c.Obligatorio ? true : (bool?)null, soloLectura = c.SoloLectura ? true : (bool?)null, c.Referencia, opciones = c.Opciones is { Count: > 0 } ? c.Opciones : null }),
        operaciones = x.Entidad.Operaciones!.Select(o => new { o.Nombre, o.Etiqueta, campos = o.Campos.Select(c => c.Nombre) }),
        ordenarPor = x.Entidad.Orden, filtros = x.Entidad.Filtros, buscador = x.Entidad.Buscar,
    }), Compacto);

    public static string Describir(Bloque b) => Relato.Bloque(b);
}
