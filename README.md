# Lienzo

Editor visual de páginas web hecho con Blazor y .NET 10. Diseñas arrastrando bloques, y cada bloque es un componente real de [Radzen Blazor](https://github.com/radzenhq/radzen-blazor). El resultado es un proyecto Blazor normal, que funciona sin Lienzo.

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
| `--puerto <número>` | Usar otro puerto |
| `--sin-navegador` | No abrir el navegador |

Lo que mandas a la papelera va a la carpeta `papelera`, junto a tus webs. Para recuperarlo, devuelve la carpeta a su sitio y quita del nombre el guion y la fecha.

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

- Cada proyecto tiene una sola página.
- El código se ve y se copia, pero no se edita dentro de Lienzo.
- Los formularios recogen los datos, pero no los envían: el código exportado deja un método `Enviar()` para completar.

Lo que viene después está en [docs/ideas.md](docs/ideas.md).

## Desarrollar Lienzo

```
dotnet run --project src/Lienzo.App
dotnet run --project pruebas/Lienzo.Pruebas
```

También puedes abrir `Lienzo.slnx` en Visual Studio 2026 y pulsar F5. Al desarrollar, las webs se guardan en `src/Lienzo.App/proyectos`.

- `src/Lienzo.Nucleo`: el motor, sin interfaz. `Catalogo` define los bloques y qué se puede cambiar en cada uno; `Operaciones` es la única forma de modificar una página; `GeneradorRazor` escribe el código. `Propuestas` y `GuiaIa` leen lo que escribe la IA y le explican qué bloques existen.
- `src/Lienzo.App`: el editor y el comando `lienzo`. `PintorBloques` dibuja la página con Radzen y `lienzo.js` resuelve la selección y el arrastre. La carpeta `Ia` tiene los ajustes, el asistente y los proveedores.
- `src/Lienzo.Mcp`: las herramientas que ve Claude por MCP. `src/Lienzo.Puente` las acerca a Claude para escritorio, que habla por entrada y salida estándar.

El lienzo es un `iframe` con el ancho real de la pantalla elegida: los cortes entre móvil y ordenador son los de verdad, y el tema de la página no se mezcla con el del editor.

**Añadir un bloque:** una entrada en `Catalogo.Todos`, su contenido inicial en `Plantillas.Nuevo` y el nombre del componente en `GeneradorRazor` y `PintorBloques`. Las pruebas avisan si alguna propiedad no existe en Radzen.

**Añadir una IA al panel:** implementa `IProveedorIa` y regístrala en `Program.cs`.

Para probar el paquete como lo recibirá quien lo instale:

```
dotnet pack Lienzo.slnx -c Release -o artifacts
dotnet run --project pruebas/Lienzo.Pruebas -- paquete artifacts
```

Cómo publicar una versión: [docs/publicar.md](docs/publicar.md).

## Licencia

[MIT](LICENSE). Los componentes que incluye el paquete, en [AVISOS-DE-TERCEROS.md](AVISOS-DE-TERCEROS.md).
