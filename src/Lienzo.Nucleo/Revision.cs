namespace Lienzo.Nucleo;

public sealed record Observacion(string Mensaje, string? BloqueId);

/// <summary>Problemas habituales de accesibilidad y SEO que se pueden detectar sin IA.</summary>
public static class Revision
{
    public static IReadOnlyList<Observacion> Revisar(Documento doc)
    {
        var bloques = doc.Raiz.Recorrer().Skip(1).ToList();
        if (bloques.Count == 0) return [];
        var lista = new List<Observacion>();
        var h1 = bloques.Where(b => b.Tipo == "Titulo" && b.Prop("TagName") == "H1").ToList();
        if (h1.Count == 0) lista.Add(new("Falta un título principal (h1).", bloques.FirstOrDefault(b => b.Tipo == "Titulo")?.Id));
        foreach (var b in h1.Skip(1)) lista.Add(new("Hay más de un título principal (h1).", b.Id));
        if (string.IsNullOrWhiteSpace(doc.Descripcion)) lista.Add(new("La página no tiene descripción para buscadores.", null));

        var anclas = bloques.Where(b => b.Prop("id") is { Length: > 0 }).ToLookup(b => b.Prop("id")!);
        foreach (var grupo in anclas.Where(g => g.Count() > 1)) lista.Add(new($"El nombre «{grupo.Key}» está en más de una sección.", grupo.Last().Id));
        foreach (var b in bloques)
        {
            if (b.Tipo == "Imagen" && string.IsNullOrEmpty(b.Prop("Path"))) lista.Add(new("Falta elegir una imagen.", b.Id));
            else if (b.Tipo == "Imagen" && string.IsNullOrWhiteSpace(b.Prop("AlternateText"))) lista.Add(new("Una imagen no tiene descripción.", b.Id));
            var enlace = b.Prop("Path") ?? b.Prop("Enlace");
            if (b.Tipo is "Enlace" or "Boton" && enlace?.StartsWith('#') == true && !anclas.Contains(enlace[1..])) lista.Add(new($"El enlace {enlace} no lleva a ninguna sección.", b.Id));
            if (b.Tipo is "Boton" or "Enlace" && string.IsNullOrWhiteSpace(b.Prop("Text"))) lista.Add(new("Un botón o enlace no tiene texto.", b.Id));
        }
        return lista;
    }
}
