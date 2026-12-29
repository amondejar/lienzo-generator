namespace Lienzo.Nucleo;

/// <summary>Un proyecto abierto: documento, selección e historial. El editor y el lienzo comparten la misma instancia.</summary>
public sealed class Sesion(string id, Documento documento)
{
    const int MaxHistorial = 200;
    readonly Lock candado = new();
    readonly LinkedList<Documento> atras = [];
    readonly Stack<Documento> adelante = [];

    public string Id { get; } = id;
    public Documento Documento { get; private set; } = documento;
    public string? Seleccion { get; private set; }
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

    public void Deshacer()
    {
        lock (candado)
        {
            ExigirSinPropuesta();
            if (atras.Last is not { } ultimo) return;
            atras.RemoveLast();
            adelante.Push(Documento);
            Fijar(ultimo.Value);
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
            Fijar(siguiente);
        }
        Cambio?.Invoke();
    }

    public void Seleccionar(string? id)
    {
        if (id == Documento.IdRaiz || (id is not null && Visible.Raiz.Buscar(id) is null)) id = null;
        if (Seleccion == id) return;
        Seleccion = id;
        Cambio?.Invoke();
    }

    void Fijar(Documento doc)
    {
        Documento = doc;
        RevisarSeleccion();
    }

    void RevisarSeleccion() { if (Seleccionado is null) Seleccion = null; }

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

    /// <summary>Pone un bloque nuevo. Si cae directamente en la página, lo envuelve en una sección.</summary>
    public void Poner(Bloque nuevo, string padreId, int posicion)
    {
        if (padreId == Documento.IdRaiz && nuevo.Tipo != "Seccion")
        {
            var seccion = Plantillas.Nuevo("Seccion");
            Ejecutar(new Insertar(padreId, seccion, posicion), new Insertar(seccion.Id, nuevo));
        }
        else Ejecutar(new Insertar(padreId, nuevo, posicion));
        Seleccionar(nuevo.Id);
    }

    /// <summary>Pone un bloque donde tenga más sentido según la selección, para quien no arrastra.</summary>
    public void PonerCerca(Bloque nuevo)
    {
        for (var b = Seleccionado; b is not null; b = Documento.Raiz.PadreDe(b.Id))
        {
            if (Catalogo.Acepta(b.Tipo, nuevo.Tipo)) { Poner(nuevo, b.Id, b.Hijos.Count); return; }
            if (Documento.Raiz.PadreDe(b.Id) is { } padre && Catalogo.Acepta(padre.Tipo, nuevo.Tipo))
            {
                Poner(nuevo, padre.Id, padre.Hijos.IndexOf(b) + 1);
                return;
            }
        }
        if (nuevo.Tipo != "Seccion" && Documento.Raiz.Hijos.LastOrDefault() is { } ultima) Poner(nuevo, ultima.Id, ultima.Hijos.Count);
        else Poner(nuevo, Documento.IdRaiz, Documento.Raiz.Hijos.Count);
    }

    /// <summary>Lleva un bloque a otro sitio. Si va directo a la página, lo envuelve en una sección.</summary>
    public void Llevar(string id, string padreId, int posicion)
    {
        if (padreId == Documento.IdRaiz && Documento.Raiz.Buscar(id) is { } b && b.Tipo != "Seccion")
        {
            var seccion = Plantillas.Nuevo("Seccion");
            Ejecutar(new Insertar(padreId, seccion, posicion), new Mover(id, seccion.Id, 0));
        }
        else Ejecutar(new Mover(id, padreId, posicion));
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

    public void SeleccionarPadre() => Seleccionar(Seleccion is { } id ? Visible.Raiz.PadreDe(id)?.Id : null);
}
