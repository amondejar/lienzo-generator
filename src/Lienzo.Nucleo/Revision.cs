namespace Lienzo.Nucleo;

public sealed record Observacion(string Mensaje, string? BloqueId);

/// <summary>Problemas de accesibilidad, buscadores, enlaces y datos que se pueden detectar sin IA.</summary>
public static class Revision
{
    /// <summary>Lo de una página, con la cabecera y el pie, que se ven en ella.</summary>
    public static IReadOnlyList<Observacion> Revisar(Documento doc, DatosWeb datos, Bloque pagina)
    {
        var suyos = pagina.Recorrer().Skip(1).ToList();
        var comunes = doc.ZonaCabecera.Recorrer().Skip(1).Concat(doc.ZonaPie.Recorrer().Skip(1)).ToList();
        if (suyos.Count + comunes.Count == 0) return [];
        var lista = new List<Observacion>();
        var h1 = suyos.Where(b => b.Tipo == "Titulo" && b.Prop("TagName") == "H1").ToList();
        if (h1.Count == 0 && suyos.Count > 0) lista.Add(new("Falta un título principal (h1).", suyos.FirstOrDefault(b => b.Tipo == "Titulo")?.Id));
        foreach (var b in h1.Skip(1)) lista.Add(new("Hay más de un título principal (h1).", b.Id));
        var privada = pagina.Prop("SoloSesion") == "true";
        if (!privada && string.IsNullOrWhiteSpace(pagina.Prop("Descripcion")) && pagina.Prop("Ruta")?.EndsWith("/{id}", StringComparison.Ordinal) != true) lista.Add(new("La página no tiene descripción para buscadores.", null));
        if (privada && !datos.ConSesion) lista.Add(new("La página es solo para quien ha entrado, pero la web no tiene sesión.", null));

        var anclas = suyos.Where(b => b.Prop("id") is { Length: > 0 }).ToLookup(b => b.Prop("id")!);
        foreach (var grupo in anclas.Where(g => g.Count() > 1)) lista.Add(new($"El nombre «{grupo.Key}» está en más de una sección.", grupo.Last().Id));
        var todas = doc.Raiz.Recorrer().Select(b => b.Prop("id")).OfType<string>().ToHashSet();
        if (pagina.Prop("Ruta") is { } mia && mia != "/" && !mia.EndsWith("/{id}", StringComparison.Ordinal)
            && !doc.Raiz.Recorrer().Any(b => new[] { b.Prop("Path"), b.Prop("Enlace"), b.Prop("AlTerminar") }.Any(e => e?.Split('#', '?')[0] == mia))) lista.Add(new("Ningún enlace lleva a esta página.", null));
        var rutas = doc.Paginas.Select(p => p.Prop("Ruta")!).ToHashSet();
        foreach (var b in suyos.Concat(comunes))
        {
            if (b.Tipo == "Imagen" && string.IsNullOrEmpty(b.Prop("Path"))) lista.Add(new("Falta elegir una imagen.", b.Id));
            else if (b.Tipo == "Imagen" && string.IsNullOrWhiteSpace(b.Prop("AlternateText"))) lista.Add(new("Una imagen no tiene descripción.", b.Id));
            if (b.Tipo is "Titulo" or "Texto" && b.Prop("Text") is { } escrito && Plantillas.DeEjemplo.Contains(escrito)) lista.Add(new($"«{escrito}» es un texto de ejemplo: cámbialo.", b.Id));
            if (b.Tipo is "Boton" or "Enlace" or "Operacion" && string.IsNullOrWhiteSpace(b.Prop("Text"))) lista.Add(new("Un botón o enlace no tiene texto.", b.Id));
            foreach (var enlace in new[] { b.Tipo == "Imagen" ? null : b.Prop("Path"), b.Prop("Enlace"), b.Prop("AlTerminar") }.OfType<string>()) Enlace(enlace, b);
        }

        var fuera = new Alrededor(null, null, false);
        foreach (var h in pagina.Hijos.Concat(doc.ZonaCabecera.Hijos).Concat(doc.ZonaPie.Hijos)) Datos(h, fuera);
        return lista;

        void Enlace(string enlace, Bloque b)
        {
            if (enlace.StartsWith('#')) { if (!todas.Contains(enlace[1..])) lista.Add(new($"El enlace {enlace} no lleva a ninguna sección.", b.Id)); return; }
            if (!enlace.StartsWith('/') || enlace.StartsWith("/bff/", StringComparison.Ordinal) || enlace.StartsWith("/backoffice", StringComparison.Ordinal)) return;
            var ruta = enlace.Split('#', '?')[0];
            // «/pedidos/{id}» y «/pedidos/123» llevan a la página de un pedido.
            var ficha = ruta[..(ruta.LastIndexOf('/') + 1)] + "{id}";
            if (!rutas.Contains(ruta) && !(ruta.Length > ficha.Length - 4 && rutas.Contains(ficha))) lista.Add(new($"No hay ninguna página en {ruta}.", b.Id));
        }

        void Datos(Bloque b, Alrededor a)
        {
            string? clave = b.Prop("Datos");
            var e = datos.Buscar(clave);
            var nombre = Catalogo.De(b).Nombre;
            if (!string.IsNullOrEmpty(clave) && e is null) lista.Add(new($"{nombre}: ya no hay datos de «{clave}».", b.Id));
            switch (b.Tipo)
            {
                case "Lista" or "Ficha" when string.IsNullOrEmpty(clave): lista.Add(new($"{nombre}: falta elegir de qué datos es.", b.Id)); break;
                case "Ficha" when pagina.Prop("Ruta")?.EndsWith("/{id}", StringComparison.Ordinal) != true: lista.Add(new("Ficha: la dirección de la página tiene que terminar en /{id}.", b.Id)); break;
                case "Sesion" when !datos.ConSesion: lista.Add(new("Entrar y salir: la web no tiene sesión.", b.Id)); break;
                case "Boton" when a.Formulario is null && string.IsNullOrEmpty(b.Prop("Enlace")): lista.Add(new("Un botón no lleva a ningún sitio.", b.Id)); break;
                case "Operacion": Operacion(b, a); break;
                case "Formulario": Formulario(b, e, a); break;
            }
            // Sin sesión, una lista privada sale siempre vacía.
            if (b.Tipo is "Lista" or "Ficha" && e is { Publica: false } && datos.ConSesion && !privada) lista.Add(new($"{e.EnPlural}: solo los ve quien ha entrado. Marca la página como «Solo para quien ha entrado».", b.Id));
            if (a.Entidad is { } de)
                foreach (var hueco in Catalogo.De(b).Props.Where(p => p.Tipo is TipoValor.Texto or TipoValor.TextoLargo or TipoValor.Enlace).Select(p => b.Prop(p.Nombre)).OfType<string>().SelectMany(Huecos.Nombres).Distinct())
                    if (Huecos.Campo(de, hueco) is null) lista.Add(new($"{de.Nombrada} no tiene el dato {{{hueco}}}.", b.Id));
            var dentro = b.Tipo switch
            {
                "Lista" => new(e, clave, true),
                "Ficha" => new(e, clave, false),
                "Formulario" => a with { Formulario = b },
                _ => a,
            };
            foreach (var h in b.Hijos) Datos(h, dentro);
        }

        void Operacion(Bloque b, Alrededor a)
        {
            if (a.Entidad is not { } e) return;
            var accion = b.Prop("Accion");
            if (e.Operacion(accion) is { } op) { if (op.Campos.Any(c => c.Obligatorio)) lista.Add(new($"{op.Nombrada} necesita datos: usa un formulario dentro de la ficha.", b.Id)); }
            else if (accion != "borrar" || !e.Acciones!.Contains("borrar")) lista.Add(new("Botón de operación: falta elegir qué hace.", b.Id));
            else if (!a.EnLista && string.IsNullOrEmpty(b.Prop("AlTerminar"))) lista.Add(new("Después de borrar, di a qué página ir.", b.Id));
        }

        void Formulario(Bloque b, EntidadDatos? e, Alrededor a)
        {
            var dentro = b.Recorrer().Skip(1).ToList();
            var campos = dentro.Where(x => Catalogo.EsCampo(x.Tipo)).ToList();
            if (!dentro.Any(x => x.Tipo == "Boton" && string.IsNullOrEmpty(x.Prop("Enlace")))) lista.Add(new("Un formulario no tiene botón para enviarlo.", b.Id));
            foreach (var x in campos.Where(x => string.IsNullOrWhiteSpace(x.Prop("Text")))) lista.Add(new("Un campo no tiene etiqueta.", x.Id));
            if (e is null) return;
            var accion = b.Prop("Accion") ?? "crear";
            var op = e.Operacion(accion);
            if (op is null && !(accion is "crear" or "cambiar" && e.Acciones!.Contains(accion))) { lista.Add(new("Formulario: falta elegir qué hace al enviarlo.", b.Id)); return; }
            if (accion != "crear" && a.Clave != b.Prop("Datos")) { lista.Add(new($"Este formulario cambia un elemento: ponlo dentro de la ficha de {e.Nombrada}.", b.Id)); return; }
            var suyos = (op?.Campos ?? e.Campos).Where(c => !c.SoloLectura).ToList();
            foreach (var x in campos)
                if (!suyos.Any(c => c.Nombre.Equals(x.Prop("Dato"), StringComparison.OrdinalIgnoreCase) && c.Tipo != TipoDato.Otro)) lista.Add(new($"{e.Nombrada} no tiene el dato «{x.Prop("Dato")}»: no se enviará.", x.Id));
            if (accion == "cambiar") return;
            foreach (var c in suyos.Where(c => c.Obligatorio && c.Inicial is null && (c.DeSesion is null || !datos.ConSesion) && c.Tipo != TipoDato.SiNo && !campos.Any(x => c.Nombre.Equals(x.Prop("Dato"), StringComparison.OrdinalIgnoreCase))))
                lista.Add(new($"El formulario no pide {c.Nombrado}, que es obligatorio.", b.Id));
        }
    }

    sealed record Alrededor(EntidadDatos? Entidad, string? Clave, bool EnLista) { public Bloque? Formulario { get; init; } }
}
