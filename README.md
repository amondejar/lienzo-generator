# Lienzo

Editor visual de páginas web hecho con Blazor y .NET 10. Diseñas arrastrando bloques, y cada bloque es un componente real de [Radzen Blazor](https://github.com/radzenhq/radzen-blazor). El resultado es un proyecto Blazor normal, que funciona sin Lienzo: varias páginas, formularios que se envían y datos de tus servicios, sin una conexión abierta con cada visita.

*A visual web page editor for Blazor. Drag blocks, ask Claude or Copilot for changes that you accept or discard, and export an ordinary Blazor project. The interface is in Spanish for now.*

![El editor con una propuesta de la IA: los bloques que cambian, señalados, y los botones para comparar, aceptar o descartar](docs/img/editor.png)

## Instalar

Necesitas el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet tool install -g Lienzo.Cli
lienzo
```

Se abre en `http://localhost:5080` y guarda tus webs en `Documentos/Lienzo`. Para actualizar, cierra Lienzo y ejecuta `dotnet tool update -g Lienzo.Cli`.

| Opción | Para qué |
|---|---|
| `--carpeta <ruta>` | Guardar las webs en otro sitio, por ejemplo en tu repositorio |
| `--web <ruta>` | Diseñar la web de una carpeta de tu repositorio ([más abajo](#en-tu-repositorio)) |
| `--web <ruta> --generar` | Escribir su código y terminar, sin abrir nada |
| `--web <ruta> --crear <plan.json>` | Hacer de una vez las páginas que pide un [plan](docs/plan.md), enlazadas en el menú, y terminar |
| `--web <ruta> --paginas` | Decir en JSON qué páginas hay y qué le falta a cada una |
| `--web <ruta> --pagina <id>` | Abrir el editor en esa página (su id o su dirección) |
| `--puerto <número>` | Usar otro puerto |
| `--sin-navegador` | No abrir el navegador |

Lo que mandas a la papelera va a la carpeta `papelera`, junto a tus webs. Para recuperarlo, devuelve la carpeta a su sitio y quita del nombre el guion y la fecha.

Los proyectos de la 0.1 se abren igual. Cuando guardes un cambio pasan al formato nuevo, que la 0.1 ya no sabe abrir.

## Páginas

En la pestaña **Páginas** se añaden, se ordenan y se duplican. La cabecera y el pie son de todas: lo que cambias en una se ve en las demás. Para pasar allí una sección que ya tienes, selecciónala y pulsa **Como cabecera** o **Como pie**.

## Datos de tus servicios

Con un archivo [datos.json](docs/datos.md), la pestaña **Datos** ofrece listas, fichas y formularios de lo que haya en tus servicios. **Crear sus páginas** hace de una vez la lista, la ficha y el formulario de alta. Para probarlo, empieza con la plantilla **Tienda con pedidos**.

- Un texto puede llevar datos: `Pedido {number}`. Se añaden con un clic, debajo del texto.
- La página de un elemento tiene una dirección que termina en `{id}`: `/pedidos/{id}`.
- El editor enseña datos inventados. Los de verdad se ven al arrancar la web, que busca cada servicio en su configuración: `Services:Orders`.
- Los formularios se comprueban antes de enviarlos, y los errores del servicio salen junto a su campo. «12,50» son doce y medio en cualquier idioma, y si algo es dudoso, se pregunta.

## En tu repositorio

```
lienzo --web src/Tienda.Web
```

Lienzo guarda el diseño en `diseno` y escribe la web al lado cada vez que guardas. Con `dotnet watch` la ves cambiar.

| De Lienzo, se vuelve a escribir | Tuyo, no lo toca nunca |
|---|---|
| `Lienzo/`, `wwwroot/lienzo/` y las imágenes de `wwwroot/imagenes/` que usas en el diseño | El `.csproj`, `Program.cs`, `appsettings.json`, `_Imports.razor` y todo lo demás |

Un formulario sin servicio, como el de contacto, dice que no está conectado hasta que escribes una clase con `IRecibeFormularios` y la registras en `Program.cs`.

## IA

La primera vez se abre un asistente de configuración. Después está en **Ajustes de IA**, en la portada y en el engranaje del panel.

| Conexión | Dónde escribes | Qué necesitas |
|---|---|---|
| Copilot | Pestaña IA del editor | Cuenta de GitHub con Copilot y la [Copilot CLI](https://github.com/github/copilot-cli) instalada |
| Claude con tu suscripción (MCP) | Claude para escritorio o Claude Code | Tu plan de Claude |
| Claude por API | Pestaña IA del editor | Clave de platform.claude.com, se paga por uso |

La IA nunca aplica cambios. Envía una propuesta, la ves en el lienzo con lo que cambia señalado, comparas antes y después, y la aceptas o la descartas. Aceptarla es un solo paso: Ctrl + Z la quita entera. Mientras hay una propuesta sin responder, la página no se edita. Las propuestas pendientes se pierden al cerrar Lienzo.

**Lienzo tiene que estar abierto** para que Claude lo vea por MCP. Para conectarlo a mano a Claude Code:

```
claude mcp add --transport http --scope user lienzo http://localhost:5080/mcp
```

### Privacidad y seguridad

- Al pedir algo, el contenido de la página se envía a la IA que hayas elegido.
- Copilot arranca sin acceso a archivos, terminal ni web: solo puede proponer cambios.
- El servidor MCP solo responde a este equipo y rechaza peticiones de páginas web. Lee y propone; no aplica ni borra.
- La clave de Claude se guarda cifrada en `%LOCALAPPDATA%\Lienzo`, fuera de tus webs. En Windows la protege tu usuario; en Mac y Linux, los permisos del archivo.
- La sesión de GitHub de Copilot puede guardarse sin cifrar en esa misma carpeta. Lienzo te pregunta antes.
- Al conectar Claude para escritorio, Lienzo guarda al lado una copia de su configuración.
- Lienzo está pensado para tu propio equipo. No tiene usuarios ni contraseñas: no lo publiques en internet.

## Atajos

| Tecla | Acción |
|---|---|
| Doble clic o Intro | Escribir sobre el texto |
| Mayús + Intro | Salto de línea al escribir |
| Ctrl + Z, Ctrl + Y | Deshacer, rehacer |
| Ctrl + D | Duplicar |
| Alt + flecha arriba o abajo | Mover antes o después |
| Esc | Seleccionar lo que lo contiene |
| Supr | Eliminar |

## Límites actuales

- El código se ve y se copia, pero no se edita dentro de Lienzo.
- Las listas no filtran más que por texto o por la ficha en la que están.
- Los campos que son listas u objetos no se enseñan.
- La interfaz y los avisos de las webs están en español.

Lo que viene después está en [docs/ideas.md](docs/ideas.md).

## Desarrollar Lienzo

```
dotnet run --project src/Lienzo.App
dotnet run --project pruebas/Lienzo.Pruebas
```

También puedes abrir `Lienzo.slnx` en Visual Studio 2026 y pulsar F5. Al desarrollar, las webs se guardan en `src/Lienzo.App/proyectos`.

- `src/Lienzo.Nucleo`: el motor, sin interfaz. `Catalogo` define los bloques, qué se puede cambiar en cada uno y dónde pueden ir; `Operaciones` es la única forma de modificar una web; `EscritorRazor` escribe cada página y `ExportadorProyecto`, el proyecto entero. `Datos` lee datos.json. `Propuestas` y `GuiaIa` leen lo que escribe la IA y le explican qué bloques existen.
- `src/Lienzo.App`: el editor y el comando `lienzo`. `Componentes/Piezas` son los componentes que usan por igual el lienzo y las webs: se compilan aquí y se copian tal cual en cada una. `PintorBloques` dibuja la página con Radzen y con ellos, y `lienzo.js` resuelve la selección y el arrastre. La carpeta `Ia` tiene los ajustes, el asistente y los proveedores.
- `src/Lienzo.Mcp`: las herramientas que ve Claude por MCP. `src/Lienzo.Puente` las acerca a Claude para escritorio, que habla por entrada y salida estándar.

El lienzo es un `iframe` con el ancho real de la pantalla elegida: los cortes entre móvil y ordenador son los de verdad, y el tema de la página no se mezcla con el del editor.

**Añadir un bloque:** una entrada en `Catalogo.Todos`, su contenido inicial en `Plantillas.Nuevo` y el nombre del componente en `GeneradorRazor` y `PintorBloques`. Si Radzen necesita una conexión permanente para eso, haz una pieza. Las pruebas avisan si alguna propiedad no existe en Radzen.

**Añadir una IA al panel:** implementa `IProveedorIa` y regístrala en `Program.cs`.

Para probar el paquete como lo recibirá quien lo instale:

```
dotnet pack Lienzo.slnx -c Release -o artifacts
dotnet run --project pruebas/Lienzo.Pruebas -- paquete artifacts
```

Cómo publicar una versión: [docs/publicar.md](docs/publicar.md).

## Licencia

[MIT](LICENSE). Los componentes que incluye el paquete, en [AVISOS-DE-TERCEROS.md](AVISOS-DE-TERCEROS.md).
