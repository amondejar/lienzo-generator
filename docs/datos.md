# datos.json

Dice a Lienzo qué hay en tus servicios, para diseñar listas, fichas y formularios. Lo puede escribir otro programa (lo hará [Stratum](https://github.com/amondejar/msg-generator)) o tú. Hay uno completo en [tienda.json](../src/Lienzo.Nucleo/Ejemplos/tienda.json).

Va junto al diseño: en la pestaña **Datos** del editor se elige, y en una web de tu repositorio está en `diseno/datos.json`.

```json
{
  "version": 1,
  "sesion": "gateway",
  "servicios": [
    {
      "nombre": "Orders",
      "entidades": [
        {
          "nombre": "Order", "etiqueta": "Pedido", "plural": "Pedidos",
          "ruta": "/api/v1/orders",
          "titulo": "number",
          "acciones": ["crear", "cambiar", "borrar"],
          "campos": [
            { "nombre": "number", "etiqueta": "Número", "tipo": "texto", "obligatorio": true, "largoMaximo": 20 },
            { "nombre": "customerId", "etiqueta": "Cliente", "tipo": "id", "referencia": "Orders.Customer" }
          ],
          "operaciones": [
            { "nombre": "Confirm", "etiqueta": "Confirmar", "ruta": "confirm", "si": { "campo": "status", "valores": ["Placed"] } }
          ]
        }
      ]
    }
  ]
}
```

## Entidad

| Dato | Qué es |
|---|---|
| `ruta` | Dónde está su API. Ver abajo qué se espera de ella |
| `titulo` | El campo que nombra a cada elemento. Se enseña en lugar de su identificador |
| `publica` | `true` si se puede leer sin iniciar sesión |
| `acciones` | De `crear`, `cambiar` y `borrar`, las que se ofrecen |
| `orden` | Campos por los que se puede ordenar |
| `filtros` | Campos que filtran la lista (`?customerId=…`): los pedidos de la ficha de un cliente |
| `buscar` | `true` si la lista admite `?search=` |
| `roles` | Quién ve cada acción u operación: `{ "Confirm": ["employee"] }`. `*` es cualquiera que haya entrado. Solo esconde el botón: quien lo comprueba es el servicio |

## Campo

| Dato | Qué es |
|---|---|
| `tipo` | `texto`, `textoLargo`, `entero`, `decimal`, `siNo`, `fecha`, `fechaHora`, `opcion`, `id` u `otro` (listas y objetos: no se enseñan, pero al cambiar un elemento se conservan) |
| `obligatorio`, `soloLectura` | `soloLectura`: lo pone el servicio y no se envía |
| `largoMinimo`, `largoMaximo`, `minimo`, `maximo` | Se comprueban antes de enviar |
| `formato` | `correo`, `web` o `telefono` |
| `opciones` | En una `opcion`: `[{ "valor": "Placed", "nombre": "Por confirmar" }]` |
| `referencia` | En un `id`: a qué señala, `Servicio.Entidad`. En un formulario se elige de una lista |
| `inicial` | Lo que se envía al crear si el formulario no lo pide |
| `deSesion` | Lo mismo, pero sale de quien ha entrado: `email` |
| `ejemplos` | Textos con los que se ve en el editor |

## Qué se espera de la API

| Para | Petición |
|---|---|
| Lista | `GET {ruta}?page=1&pageSize=12&sort=-createdAt&search=…` → `{ "items": [], "page": 1, "pageSize": 12, "total": 0 }` |
| Ficha | `GET {ruta}/{id}` → el elemento, con su `id`; 404 si no existe |
| Crear | `POST {ruta}` → el elemento creado, con su `id` |
| Cambiar | `PUT {ruta}/{id}`, con todos los datos |
| Borrar | `DELETE {ruta}/{id}` |
| Operación | `POST {ruta}/{id}/{ruta de la operación}`, con sus campos |

Si algo no es válido, la respuesta es un [problema de HTTP](https://www.rfc-editor.org/rfc/rfc9457): `errors` (por campo) sale junto a cada campo, y `detail`, encima del formulario.

## Sesión

Con `"sesion": "gateway"`, la web no guarda contraseñas ni tokens: espera que un gateway delante de ella añada el token de quien ha entrado a cada petición, y que atienda `/bff/login` y `/bff/logout`. La web pasa ese token a tus servicios.
