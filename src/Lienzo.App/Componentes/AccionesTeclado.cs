using Lienzo.Nucleo;

namespace Lienzo.App.Componentes;

/// <summary>Atajos y paleta, iguales tanto si el foco está en el editor como en el lienzo.</summary>
public static class AccionesTeclado
{
    public static void Hacer(Sesion s, string accion)
    {
        switch (accion)
        {
            case "deshacer": s.Deshacer(); break;
            case "rehacer": s.Rehacer(); break;
            case "eliminar": s.EliminarSeleccion(); break;
            case "duplicar": s.Duplicar(); break;
            case "subir": s.Desplazar(-1); break;
            case "bajar": s.Desplazar(1); break;
            case "padre": s.SeleccionarPadre(); break;
        }
    }

    /// <param name="clave">«bloque:Boton» o «seccion:portada».</param>
    public static Bloque CrearDesdePaleta(string clave) => clave.Split(':', 2) switch
    {
        ["bloque", var tipo] => Plantillas.Nuevo(tipo),
        ["seccion", var s] when Plantillas.Secciones.FirstOrDefault(p => p.Clave == s) is { } p => p.Crear(),
        _ => throw new OperacionInvalida("No reconozco ese bloque."),
    };
}
