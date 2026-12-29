# Lo que viene después

El orden puede cambiar. Lo hecho se quita de aquí.

## 1. Prueba de integración con Stratum

Una página «Mis pedidos» contra un servicio de [Stratum](https://github.com/amondejar/msg-generator), pasando por su gateway y con la sesión iniciada. Va antes que las mejoras visuales porque puede cambiar cómo se exporta la web. Hay que decidir:

- **Cómo se dibuja la página.** Hoy se exporta Blazor interactivo en el servidor. Para una web pública convienen páginas ya generadas, con interacción solo donde haga falta.
- **Cómo llega la sesión.** En modo BFF, el gateway guarda los tokens y la web no los ve.
- **Cómo se incrusta el editor** en Stratum Studio: un paquete `Lienzo.Editor` con los componentes.

Reglas: Stratum depende de Lienzo, nunca al revés. Lienzo conoce los servicios por OpenAPI, así que sirve para cualquier API. Lo generado va separado de lo que escribe la persona.

## 2. Marca, revisión e historial

- Logotipo, colores y tipografías del proyecto en un solo sitio, que la IA respeta.
- Revisión: textos sin completar, datos de ejemplo, contraste, orden de los títulos, tamaño de los botones en móvil. Con «Corregir con IA».
- Historial de versiones: guardar, comparar y restaurar.
- Que Claude vea una captura de la página, no solo su estructura.

## 3. Webs completas

- Varias páginas con cabecera y pie compartidos.
- Bloques de datos conectados a una API: listados, fichas y formularios con sus validaciones.
- Secciones nuevas: opiniones, precios, preguntas frecuentes, galería, equipo y vídeo.
- Ajustes distintos para móvil.

## 4. Salir a internet

- Publicar desde el editor.
- Icono, imagen al compartir y mapa del sitio.
- Plantillas para las páginas legales, que debe revisar un profesional.

## Más adelante

- Código en los dos sentidos: editar el `.razor` a mano y verlo en el lienzo.
- La interfaz en inglés.
