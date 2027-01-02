namespace Lienzo.Nucleo;

/// <summary>Un proyecto abierto: documento, selección e historial. El editor y el lienzo comparten la misma instancia.</summary>
public sealed class Sesion(string id, Documento documento, DatosWeb? datos = null)
{
    const int MaxHistorial = 200;
    readonly Lock candado = new();
    readonly LinkedList<Documento> atras = [];
    readonly Stack<Documento> adelante = [];

    public string Id { get; } = id;
    public Documento Documento { get; private set; } = documento;
    public string? Seleccion { get; private set; }
    /// <summary>Los servicios que conoce la web. Vienen de datos.json y no forman parte del historial.</summary>
    public DatosWeb Datos { get; private set; } = datos ?? DatosWeb.Ninguno;
    string paginaId = documento.Paginas.First().Id;
    /// <summary>La página que se está viendo en el lienzo.</summary>
    public Bloque Pagina => Visible.Paginas.FirstOrDefault(p => p.Id == paginaId) ?? Visible.Paginas.First();
    public bool PuedeDeshacer => atras.Count > 0;
    public bool PuedeRehacer => adelante.Count > 0;
    public Bloque? Seleccionado => Seleccion is { } s ? Visible.Raiz.Buscar(s) : null;

    /// <summary>Lo que ha sugerido una IA y espera una decisión. Mientras exista, la página no se puede editar.</summary>
    public Propuesta? Propuesta { get; private set; }
    /// <summary>Con una propuesta pendiente, enseñar la página como está ahora.</summary>
    public bool VerAntes { get; private set; }
    /// <summary>Lo que se dibuja: la propuesta si la hay, o el documento.</summary>
    public Documento Visible => Propuesta is { } p && !VerAntes ? p.Resultado : Documento;
    readonly Dictionary<string, EstadoPropuesta> decisiones = [];

    /// <summary>Avisa a todas las vistas. Puede llegar desde otro hilo.</summary>
    public event Action? Cambio;

    /// <summary>Aplica varias operaciones como un solo paso del historial: o entran todas o ninguna.</summary>
    public void Ejecutar(params IEnumerable<Operacion> operaciones)
    {
        lock (candado)
        {
            ExigirSinPropuesta();
            var nuevo = operaciones.Aggregate(Documento, Motor.Aplicar);
            if (ReferenceEquals(nuevo, Documento)) return;
            Avanzar(nuevo);
        }
        Cambio?.Invoke();
    }

    /// <summary>El diseño que ha escrito otro programa, como un paso más del historial. Con una propuesta pendiente, no.</summary>
    internal bool Recibir(Documento nuevo)
    {
        lock (candado)
        {
            if (Propuesta is not null) return false;
            Avanzar(nuevo);
        }
        Cambio?.Invoke();
        return true;
    }

    public void Deshacer()
    {
        lock (candado)
        {
            ExigirSinPropuesta();
            if (atras.Last is not { } ultimo) return;
            atras.RemoveLast();
            adelante.Push(Documento);
            Volver(ultimo.Value);
        }
        Cambio?.Invoke();
    }

    public void Rehacer()
    {
        lock (candado)
        {
            ExigirSinPropuesta();
            if (!adelante.TryPop(out var siguiente)) return;
            atras.AddLast(Documento);
            Volver(siguiente);
        }
        Cambio?.Invoke();
    }

    /// <summary>Las páginas, la cabecera y el pie no se seleccionan: sin selección, el panel enseña la página.</summary>
    public void Seleccionar(string? id)
    {
        var zona = id is null ? null : Visible.ZonaDe(id);
        if (zona is null || zona.Id == id) id = null;
        var pagina = zona?.Tipo == Documento.Pagina ? zona.Id : paginaId;
        if (Seleccion == id && pagina == paginaId) return;
        (Seleccion, paginaId) = (id, pagina);
        Cambio?.Invoke();
    }

    public void VerPagina(string id)
    {
        if (Pagina.Id == id || Visible.Paginas.All(p => p.Id != id)) return;
        (Seleccion, paginaId) = (null, id);
        Cambio?.Invoke();
    }

    public void PonerDatos(DatosWeb nuevos)
    {
        Datos = nuevos;
        Cambio?.Invoke();
    }

    /// <summary>Al deshacer o rehacer se enseña la página que cambia: si no, parecería que no ha pasado nada.</summary>
    void Volver(Documento doc)
    {
        var antes = Documento.Paginas.ToDictionary(p => p.Id);
        var cambiadas = doc.Paginas.Where(p => !antes.TryGetValue(p.Id, out var a) || !ReferenceEquals(a, p)).Select(p => p.Id).ToList();
        if (cambiadas.Count > 0 && !cambiadas.Contains(paginaId)) paginaId = cambiadas[0];
        Fijar(doc);
    }

    void Fijar(Documento doc)
    {
        Documento = doc;
        RevisarSeleccion();
    }

    void RevisarSeleccion()
    {
        if (Seleccionado is null) Seleccion = null;
        paginaId = Pagina.Id;
    }

    // Propuestas de la IA.

    /// <summary>Comprueba los cambios y los deja a la vista, sin aplicarlos. Una propuesta nueva del mismo autor sustituye a la anterior.</summary>
    public Propuesta Proponer(string autor, string resumen, IReadOnlyList<Operacion> operaciones)
    {
        Propuesta nueva;
        lock (candado)
        {
            if (Propuesta is { } otra && otra.Autor != autor)
                throw new OperacionInvalida($"Ya hay una propuesta de {otra.Autor} sin responder. La persona tiene que aceptarla o descartarla antes en Lienzo.");
            var doc = Documento;
            var cambios = new List<string>();
            var tocados = new HashSet<string>();
            for (var i = 0; i < operaciones.Count; i++)
            {
                var op = operaciones[i];
                try
                {
                    var despues = Motor.Aplicar(doc, op);
                    cambios.Add(Relato.De(op, doc));
                    doc = despues;
                }
                catch (OperacionInvalida e) { throw new OperacionInvalida($"Operación {i + 1}: {e.Message}"); }
                if (op switch { Insertar x => x.Bloque.Id, Mover x => x.Id, CambiarPropiedad x => x.Id, CambiarEstilo x => x.Id, _ => null } is { } id) tocados.Add(id);
            }
            resumen = string.IsNullOrWhiteSpace(resumen) ? "Cambios en la página" : resumen.Trim() is { Length: > 300 } largo ? largo[..299] + "…" : resumen.Trim();
            nueva = new(Bloque.NuevoId(), autor, resumen, doc, [.. tocados.Where(t => doc.Raiz.Buscar(t) is not null)], [.. cambios]);
            if (Propuesta is { } anterior) decisiones[anterior.Id] = EstadoPropuesta.Sustituida;
            decisiones[nueva.Id] = EstadoPropuesta.Pendiente;
            Propuesta = nueva;
            VerAntes = false;
            // Si los cambios están en otra página, se enseña esa.
            var zonas = nueva.Tocados.Select(t => doc.ZonaDe(t)!).ToList();
            if (zonas.Count > 0 && zonas.All(z => z.Tipo == Documento.Pagina && z.Id != paginaId)) paginaId = zonas[0].Id;
            RevisarSeleccion();
        }
        Cambio?.Invoke();
        return nueva;
    }

    /// <summary>Aplica la propuesta como un solo paso del historial: Ctrl+Z la quita entera.</summary>
    public void Aceptar(string id) => Decidir(id, EstadoPropuesta.Aceptada);
    public void Descartar(string id) => Decidir(id, EstadoPropuesta.Descartada);

    void Decidir(string id, EstadoPropuesta decision)
    {
        lock (candado)
        {
            // Si justo ha llegado otra, no se decide sobre algo que la persona no ha visto.
            if (Propuesta is not { } p || p.Id != id) throw new OperacionInvalida("Esa propuesta ha cambiado. Mira la nueva antes de decidir.");
            decisiones[id] = decision;
            Propuesta = null;
            VerAntes = false;
            if (decision == EstadoPropuesta.Aceptada) Avanzar(p.Resultado);
            RevisarSeleccion();
        }
        Cambio?.Invoke();
    }

    public void Comparar(bool antes)
    {
        lock (candado)
        {
            if (Propuesta is null || VerAntes == antes) return;
            VerAntes = antes;
            RevisarSeleccion();
        }
        Cambio?.Invoke();
    }

    public EstadoPropuesta? EstadoDe(string propuestaId) { lock (candado) return decisiones.TryGetValue(propuestaId, out var e) ? e : null; }

    void ExigirSinPropuesta()
    {
        if (Propuesta is { } p) throw new OperacionInvalida($"Acepta o descarta primero la propuesta de {p.Autor}.");
    }

    void Avanzar(Documento nuevo)
    {
        atras.AddLast(Documento);
        if (atras.Count > MaxHistorial) atras.RemoveFirst();
        adelante.Clear();
        Fijar(nuevo);
    }

    // Acciones de edición: traducen lo que hace la persona a operaciones.

    /// <summary>Pone un bloque nuevo. Lo que cae directamente en la página va en una sección, y un campo suelto, en un formulario.</summary>
    public void Poner(Bloque nuevo, string padreId, int posicion)
    {
        var ops = new List<Operacion>();
        (padreId, posicion) = Envolver(ops, nuevo.Tipo, padreId, posicion);
        Ejecutar(ops.Append(new Insertar(padreId, nuevo, posicion)));
        Seleccionar(nuevo.Id);
    }

    (string PadreId, int Posicion) Envolver(List<Operacion> ops, string tipo, string padreId, int posicion)
    {
        if (tipo is "Seccion" or Documento.Pagina || Documento.Raiz.Buscar(padreId) is not { } padre) return (padreId, posicion);
        if (Catalogo.EsZona(padre.Tipo))
        {
            var seccion = Plantillas.Nuevo("Seccion");
            ops.Add(new Insertar(padreId, seccion, posicion));
            (padreId, posicion) = (seccion.Id, 0);
        }
        if (Catalogo.EsCampo(tipo) && padre.Tipo != "Fila" && padre.Tipo != "Formulario" && Documento.Ancestros(padre.Id).All(a => a.Tipo != "Formulario"))
        {
            var formulario = Bloque.Crear("Formulario", [("Gap", "1rem")]);
            ops.Add(new Insertar(padreId, formulario, posicion));
            (padreId, posicion) = (formulario.Id, 0);
        }
        return (padreId, posicion);
    }

    /// <summary>Pone un bloque donde tenga más sentido según la selección, para quien no arrastra.</summary>
    public void PonerCerca(Bloque nuevo)
    {
        bool Cabe(Bloque padre) => Catalogo.Acepta(padre.Tipo, nuevo.Tipo)
            && (Catalogo.EsCampo(nuevo.Tipo) ? Alrededor(padre).All(t => t != "Lista") : Catalogo.Impedimento(nuevo.Tipo, Alrededor(padre)) is null);
        for (var b = Seleccionado; b is not null; b = Documento.Raiz.PadreDe(b.Id))
        {
            if (Cabe(b)) { Poner(nuevo, b.Id, b.Hijos.Count); return; }
            if (Documento.Raiz.PadreDe(b.Id) is { } padre && Cabe(padre))
            {
                Poner(nuevo, padre.Id, padre.Hijos.IndexOf(b) + 1);
                return;
            }
        }
        var pagina = Pagina;
        if (nuevo.Tipo != "Seccion" && pagina.Hijos.LastOrDefault() is { } ultima && Cabe(ultima)) Poner(nuevo, ultima.Id, ultima.Hijos.Count);
        else Poner(nuevo, pagina.Id, pagina.Hijos.Count);
    }

    IReadOnlyCollection<string> Alrededor(Bloque b) => [.. Documento.Ancestros(b.Id).Append(b).Select(x => x.Tipo)];

    /// <summary>Lleva un bloque a otro sitio, y lo envuelve si hace falta, igual que al ponerlo.</summary>
    public void Llevar(string id, string padreId, int posicion)
    {
        var ops = new List<Operacion>();
        if (Documento.Raiz.Buscar(id) is { } b) (padreId, posicion) = Envolver(ops, b.Tipo, padreId, posicion);
        Ejecutar(ops.Append(new Mover(id, padreId, posicion)));
        Seleccionar(id);
    }

    public void Desplazar(int pasos)
    {
        if (Seleccion is not { } id || Documento.Raiz.PadreDe(id) is not { } padre) return;
        var actual = padre.Hijos.FindIndex(h => h.Id == id);
        var destino = actual + pasos;
        if (destino >= 0 && destino < padre.Hijos.Count) Ejecutar(new Mover(id, padre.Id, destino));
    }

    public void Duplicar()
    {
        if (Seleccionado is not { } b || Documento.Raiz.PadreDe(b.Id) is not { } padre) return;
        Poner(SinAnclas(b.Clonar()), padre.Id, padre.Hijos.FindIndex(h => h.Id == b.Id) + 1);
    }

    static Bloque SinAnclas(Bloque b) => b with { Props = b.Props.Remove("id"), Hijos = [.. b.Hijos.Select(SinAnclas)] };

    public void EliminarSeleccion()
    {
        if (Seleccion is not { } id || Documento.Raiz.PadreDe(id) is not { } padre) return;
        // Unas columnas vacías no sirven de nada: al quitar la última, se va la fila entera.
        var objetivo = padre is { Tipo: "Fila", Hijos.Count: 1 } ? padre.Id : id;
        var siguiente = Documento.Raiz.PadreDe(objetivo)?.Id;
        Ejecutar(new Eliminar(objetivo));
        Seleccionar(siguiente);
    }

    // Páginas.

    public void NuevaPagina(string titulo)
    {
        var pagina = Documento.NuevaPagina(titulo, RutaLibre("/" + Slug(titulo)));
        Ejecutar(new Insertar(Documento.IdRaiz, pagina));
        VerPagina(pagina.Id);
    }

    public void DuplicarPagina(string id)
    {
        if (Documento.Paginas.FirstOrDefault(p => p.Id == id) is not { } p) return;
        var copia = p.Clonar();
        var titulo = $"{p.Prop("Titulo")} (copia)";
        var ficha = p.Prop("Ruta")!.EndsWith("/{id}", StringComparison.Ordinal);
        copia = copia with { Props = copia.Props.SetItem("Titulo", titulo).SetItem("Ruta", RutaLibre("/" + Slug(titulo), ficha ? "/{id}" : "")) };
        Ejecutar(new Insertar(Documento.IdRaiz, copia, Documento.Raiz.Hijos.FindIndex(h => h.Id == id) + 1));
        VerPagina(copia.Id);
    }

    public string RutaLibre(string ruta, string final = "")
    {
        if (!Catalogo.RutaValida(ruta + final)) ruta = "/pagina";
        var libre = ruta + final;
        for (var i = 2; Documento.PaginaConRuta(libre) is not null; i++) libre = $"{ruta}-{i}{final}";
        return libre;
    }

    /// <summary>«Quiénes somos» → «quienes-somos».</summary>
    public static string Slug(string texto)
    {
        var letras = texto.Normalize(System.Text.NormalizationForm.FormD).ToLowerInvariant()
            .Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ');
        return string.Join('-', string.Concat(letras).Split(' ', StringSplitOptions.RemoveEmptyEntries)) is { Length: > 0 } s ? s[..Math.Min(s.Length, 60)].TrimEnd('-') : "pagina";
    }

    public void SeleccionarPadre() => Seleccionar(Seleccion is { } id ? Visible.Raiz.PadreDe(id)?.Id : null);
}
