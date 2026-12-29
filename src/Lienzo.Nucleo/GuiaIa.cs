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
        - {"op":"insertar","padreId":"raiz","posicion":1,"bloque":{"id":"nuevo1","tipo":"Seccion","props":{},"estilos":{},"hijos":[]}}
          «posicion» cuenta desde 0; sin ella, va al final. «id» es opcional: pónselo solo si vas a usar ese bloque en otra operación de la misma lista.
        - {"op":"propiedad","id":"…","propiedad":"Text","valor":"Hola"}   valor null = volver al valor por defecto
        - {"op":"estilo","id":"…","propiedad":"background-color","valor":"var(--rz-primary)"}
        - {"op":"mover","id":"…","padreId":"…","posicion":0}   la posición se cuenta con el bloque ya quitado de su sitio
        - {"op":"eliminar","id":"…"}
        - {"op":"pagina","titulo":"…","descripcion":"…","tema":"…"}   solo lo que cambie
        Todos los valores de props y estilos son textos: "6", "true".
        """;

    /// <summary>Catálogo de bloques, reglas de estructura y formato de las operaciones.</summary>
    public static readonly string Completa = Escribir();

    static string Escribir()
    {
        var t = new StringBuilder();
        t.AppendLine("""
            # Cómo es una página de Lienzo
            Una página es un árbol de bloques. La raíz tiene el id «raiz» y solo contiene bloques Seccion, que son franjas de lado a lado.
            Todo lo demás va dentro de una Seccion. Una Seccion no puede ir dentro de otra. Una Fila solo contiene Columna, y una Columna solo va dentro de una Fila.

            # Reglas
            - Usa solo los tipos, propiedades y valores de esta guía. No hay CSS ni HTML libre.
            - Cambia lo que se pide y nada más. Conserva los textos de la persona salvo que pida cambiarlos.
            - Prefiere los colores del tema (var(--rz-…)): cambian solos si se cambia de tema. Comprueba que el texto contrasta con su fondo.
            - Un solo Titulo con TagName H1 por página; después H2 y H3 en orden.
            - Los anchos de las columnas (SizeMD) de una Fila deben sumar 12. En móvil (Size) suele ir 12.
            - No inventes datos reales: precios, teléfonos, direcciones, opiniones ni cifras. Si faltan, escribe un texto que se note que hay que completar y dilo.
            - Para una imagen nueva no pongas Path: se elegirá después en el editor. Sí escribe AlternateText.
            - Un enlace #nombre necesita una Seccion con ese id en sus props.

            # Operaciones
            """);
        t.AppendLine(Formato);
        t.AppendLine().AppendLine("# Bloques");
        foreach (var d in Catalogo.Todos.Where(d => d.Tipo != Documento.TipoRaiz))
        {
            t.Append($"## {d.Tipo} ({d.Nombre}");
            if (d.SoloContiene is { } c) t.Append($"; solo contiene {c}");
            else if (d.Contenedor) t.Append("; puede contener bloques");
            if (d.SoloDentroDe is { } p) t.Append($"; solo dentro de {p}");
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
                TipoValor.TextoLargo => "texto; admite saltos de línea",
                _ => "texto",
            });
        }
    }

    static string Opciones(DefValor d) => string.Join(" | ", d.Opciones!.Select(o => $"{o.Valor} ({o.Nombre})"));

    /// <summary>La página en JSON, sin espacios de sobra.</summary>
    public static string Pagina(Documento doc) => JsonSerializer.Serialize(new { doc.Titulo, doc.Descripcion, doc.Ruta, doc.Tema, doc.Raiz }, Compacto);

    public static string Describir(Bloque b) => Relato.Bloque(b);
}
