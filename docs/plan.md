# Pedir las páginas con un plan

Otro programa puede decir qué páginas necesita una web y Lienzo las hace todas de una vez, enlazadas entre ellas y en el menú. Es lo que usa [Stratum](https://github.com/amondejar/msg-generator): saca el plan de los permisos de sus servicios.

```
lienzo --web src/Tienda.Web --crear plan.json
```

La web es la de una carpeta ([cómo](../README.md#en-tu-repositorio)), con sus [datos.json](datos.md). Si la tienes abierta en el editor, las páginas aparecen ahí, y se quitan de una vez con Deshacer.

```json
{
  "version": 1,
  "inicio": { "titulo": "Reserva tu pista", "texto": "Elige pista y hora, y juega.", "boton": "Reservas.Reserva" },
  "grupos": [
    { "datos": "Clubes.Pista", "titulo": "Pistas" },
    {
      "datos": "Reservas.Reserva",
      "titulo": "Mis reservas",
      "detalle": "Reserva",
      "crear": "Reservar",
      "tarjeta": ["pistaId", "empieza", "estado"],
      "operaciones": ["Cancelar"],
      "antes": "Jugadores.Jugador"
    }
  ]
}
```

**`inicio`** rellena la portada: su título, su texto y un botón que lleva a uno de los grupos. Solo sustituye los textos de ejemplo; lo que ya has escrito se queda.

Cada **grupo** son las páginas de una entidad:

| Campo | Para qué |
| --- | --- |
| `datos` | «Servicio.Entidad», como en `datos.json`. Obligatorio. |
| `titulo` | El de la lista y el de su enlace en el menú. De él sale la dirección. Obligatorio. |
| `detalle` | El título de la página de un elemento. Sin él, el dato que lo nombra. |
| `crear` | El título de la página para crear uno. Sin él, no se hace. |
| `cambiar` | El título del formulario para cambiarlo, en la página del elemento. Sin él, no se pone. |
| `vacio` | Lo que se lee cuando la lista no tiene nada. |
| `tarjeta` | Los datos de cada elemento de la lista; el primero, como título. |
| `ocultos` | Datos que no se enseñan ni se piden. Lo obligatorio se pide al crear aunque esté aquí. |
| `operaciones` | Las que se ofrecen en la página de un elemento. Sin decirlo, todas las que no piden datos. |
| `menu` | `false` para no enlazarlo en la cabecera. |
| `columnas` | Las de la lista, de 1 a 4. De serie, 3. |
| `antes`, `avisoAntes` | Otra entidad que hace falta haber rellenado antes de crear uno, y cómo decirlo. |

Una entidad que ya tiene su lista se salta: puedes repetir el plan.

## Cómo está cada página

```
lienzo --web src/Tienda.Web --paginas
```

Escribe en JSON las páginas de la web con su `id`, `nombre`, `titulo`, `ruta`, si es solo para quien ha entrado (`soloSesion`), si se llega a ella desde la cabecera o el pie (`enMenu`), de qué son sus listas y formularios (`datos`) y lo que queda por hacer (`avisos`): textos de ejemplo, un campo obligatorio que nadie pide, una página a la que no lleva ningún enlace…

Con `--pagina <id>` se abre el editor en una de ellas. Si Lienzo ya está abierto, su dirección es `/editar/<proyecto>?pagina=<id>`.
