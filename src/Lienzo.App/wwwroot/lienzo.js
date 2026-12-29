// Selección, arrastre y escritura sobre la página. Todo ocurre en el navegador;
// al servidor solo viaja el resultado (qué se soltó, dónde, qué texto quedó).
let net, tipos, colores, seleccion = null, sobre = null, arrastre = null, destino = null, editando = null;
let capa, caja, cajaSobre, barra, linea, zona, mensaje;

const pagina = () => document.getElementById('pagina');
const el = id => id && document.querySelector(`[data-bid="${CSS.escape(id)}"]`);
const bloqueDe = nodo => nodo instanceof Element ? nodo.closest('[data-bid]') : nodo?.parentElement?.closest('[data-bid]') ?? null;
// La página, la cabecera y el pie: reciben bloques, pero no se seleccionan ni se mueven.
const esRaiz = e => tipos[e.dataset.tipo].zona;
const padreDe = e => e.parentElement?.closest('[data-bid]') ?? null;
const hijosDe = e => [...e.querySelectorAll('[data-bid]')].filter(h => padreDe(h) === e);

function crear(clase, etiqueta = 'div') {
  const n = document.createElement(etiqueta);
  n.className = clase;
  n.hidden = true;
  capa.append(n);
  return n;
}

export function iniciar(referencia, catalogo, coloresTema) {
  net = referencia; tipos = catalogo; colores = coloresTema;
  capa = document.createElement('div');
  capa.id = 'lz-capa';
  document.body.append(capa);
  zona = crear('lz-destino'); cajaSobre = crear('lz-sobre'); caja = crear('lz-caja'); linea = crear('lz-linea');
  barra = crear('lz-barra'); mensaje = crear('lz-mensaje');
  mensaje.setAttribute('role', 'status');
  barra.innerHTML = '<span draggable="true"></span>' + [['padre', 'arrow_upward_alt', 'Seleccionar lo que lo contiene'], ['subir', 'keyboard_arrow_up', 'Mover antes'],
    ['bajar', 'keyboard_arrow_down', 'Mover después'], ['duplicar', 'content_copy', 'Duplicar'], ['eliminar', 'delete', 'Eliminar']]
    .map(([a, i, t]) => `<button type="button" data-accion="${a}" title="${t}" aria-label="${t}">${i}</button>`).join('');

  // En window y en captura: así llegamos antes que Blazor y los componentes no reaccionan mientras se diseña.
  const oir = (tipo, f) => window.addEventListener(tipo, f, true);
  oir('click', alPulsar); oir('dblclick', alEditar); oir('submit', e => { e.preventDefault(); e.stopImmediatePropagation(); });
  oir('pointermove', e => { const b = bloqueDe(e.target); const id = b && !esRaiz(b) && !capa.contains(e.target) ? b.dataset.bid : null; if (id !== sobre) { sobre = id; colocar(); } });
  document.documentElement.addEventListener('pointerleave', () => { sobre = null; colocar(); });
  oir('keydown', alTeclear);
  oir('dragstart', alArrastrar); oir('dragover', alPasar); oir('drop', alSoltar);
  oir('dragend', limpiar); oir('dragleave', e => { if (!e.relatedTarget) quitarDestino(); });
  new ResizeObserver(colocar).observe(document.body);
  new MutationObserver(colocar).observe(pagina(), { subtree: true, childList: true, attributes: true, characterData: true });
  addEventListener('resize', colocar);
  document.fonts?.addEventListener('loadingdone', colocar);
  document.addEventListener('load', colocar, true);
  enviarColores();
}

let propuestaVista = null;
export function actualizar(id, tema, propuesta) {
  const cambio = id !== seleccion;
  seleccion = id;
  const enlace = document.getElementById('tema'), href = `_content/Radzen.Blazor/css/${tema}-base.css`;
  if (enlace.getAttribute('href') !== href) {
    // El tema nuevo se carga antes de quitar el anterior, para que la página no parpadee.
    const nuevo = enlace.cloneNode();
    nuevo.href = href;
    nuevo.setAttribute('href', href);
    enlace.id = '';
    enlace.after(nuevo);
    nuevo.onload = () => { enlace.remove(); enviarColores(); colocar(); };
  }
  // Al llegar una propuesta se enseña dónde cambia la página.
  if (propuesta && propuesta !== propuestaVista) {
    propuestaVista = propuesta;
    const primero = document.querySelector('[data-propuesto]'), r = primero?.getBoundingClientRect();
    if (r && (r.bottom < 40 || r.top > innerHeight - 80)) primero.scrollIntoView({ block: r.height > innerHeight ? 'start' : 'center' });
  }
  colocar();
  if (cambio && id && !editando) { const r = el(id)?.getBoundingClientRect(); if (r && (r.bottom < 40 || r.top > innerHeight - 40)) el(id).scrollIntoView({ block: 'center' }); }
}

// Las muestras de color del editor tienen que verse como en esta página, no como en el tema del editor.
function enviarColores() {
  const css = getComputedStyle(document.documentElement);
  for (const c of colores) {
    const nombre = c.slice(4, -1);
    parent.document.documentElement.style.setProperty('--pag' + nombre.slice(1), css.getPropertyValue(nombre));
  }
}

let pendiente = 0;
function colocar() { pendiente ||= requestAnimationFrame(() => { pendiente = 0; dibujar(); }); }

function poner(n, r, visible = true) {
  n.hidden = !visible;
  if (visible) Object.assign(n.style, { left: r.left + scrollX + 'px', top: r.top + scrollY + 'px', width: r.width + 'px', height: r.height + 'px' });
}

function dibujar() {
  const s = !editando && el(seleccion), o = !arrastre && sobre !== seleccion && !editando && el(sobre);
  if (o) poner(cajaSobre, o.getBoundingClientRect()); else cajaSobre.hidden = true;
  if (!s || arrastre) { caja.hidden = barra.hidden = true; return; }
  const r = s.getBoundingClientRect();
  poner(caja, r);
  barra.hidden = false;
  barra.firstChild.textContent = tipos[s.dataset.tipo].nombre;
  const arriba = r.top + scrollY >= 30;
  barra.style.top = (arriba ? r.top + scrollY - 28 : r.top + scrollY + 2) + 'px';
  barra.style.left = Math.max(0, Math.min(r.left + scrollX - (arriba ? 0 : -2), document.documentElement.clientWidth - barra.offsetWidth)) + 'px';
}

let reloj;
function avisar(texto) {
  if (!texto) return;
  mensaje.textContent = texto;
  mensaje.hidden = false;
  clearTimeout(reloj);
  reloj = setTimeout(() => mensaje.hidden = true, 4500);
}
const pedir = async (metodo, ...args) => avisar(await net.invokeMethodAsync(metodo, ...args));

function alPulsar(e) {
  if (editando?.contains(e.target)) return;
  e.preventDefault(); e.stopImmediatePropagation();
  const accion = e.target.closest?.('[data-accion]')?.dataset.accion;
  if (accion) { pedir('Tecla', accion); return; }
  if (capa.contains(e.target)) return;
  const b = bloqueDe(e.target);
  net.invokeMethodAsync('Seleccionar', b && !esRaiz(b) ? b.dataset.bid : null);
}

async function alEditar(e) {
  if (editando?.contains(e.target)) return;
  e.preventDefault(); e.stopImmediatePropagation();
  const b = bloqueDe(e.target);
  if (b && tipos[b.dataset.tipo].texto) escribir(b);
}

// La escritura va en una copia superpuesta: si tocáramos el texto real, Blazor perdería la pista de sus nodos.
async function escribir(b) {
  const id = b.dataset.bid, original = await net.invokeMethodAsync('TextoDe', id);
  if (original === null || editando) return;
  const visible = b.dataset.tipo === 'Boton' ? b.querySelector('.rz-button-text') ?? b
    : b.dataset.tipo === 'Aviso' ? b.querySelector('.rz-alert-content') ?? b
    : b.dataset.tipo === 'Enlace' ? b.querySelector('.rz-link-text') ?? b
    : b.dataset.tipo === 'Operacion' ? b.querySelector('.rz-button-text') ?? b
    : b.dataset.tipo === 'Sesion' ? b.querySelector('a') ?? b
    : b.querySelector(':scope > .rz-form-field .rz-form-field-label, :scope > .pz-casilla .rz-label') ?? b;
  const css = getComputedStyle(visible), n = crear('lz-texto'), altoPrevio = visible.style.minHeight;
  const libre = visible === b ? (() => { const p = getComputedStyle(b.parentElement); return b.parentElement.clientWidth - parseFloat(p.paddingLeft) - parseFloat(p.paddingRight); })() : 600;
  for (const p of ['font', 'letterSpacing', 'color', 'textAlign', 'textTransform', 'textWrap', 'padding']) n.style[p] = css[p];
  n.contentEditable = 'plaintext-only';
  n.style.whiteSpace = 'pre-wrap';
  n.textContent = original;
  n.setAttribute('role', 'textbox');
  n.setAttribute('aria-label', 'Texto del bloque');
  n.hidden = false;
  visible.style.visibility = 'hidden';
  // La copia crece con el texto y empuja lo de abajo, igual que hará el bloque al terminar.
  const encajar = () => {
    n.style.maxWidth = css.maxWidth === 'none' || css.maxWidth === '100%' ? libre + 'px' : `min(${libre}px, ${css.maxWidth})`;
    n.style.width = 'max-content';
    if (visible === b) visible.style.minHeight = n.offsetHeight + 'px';
    const r = visible.getBoundingClientRect(), sobra = r.width - n.offsetWidth;
    const x = css.textAlign === 'center' ? r.left + sobra / 2 : /right|end/.test(css.textAlign) ? r.left + sobra : r.left;
    Object.assign(n.style, { left: x + scrollX + 'px', top: r.top + scrollY + 'px' });
  };
  editando = n;
  encajar();
  n.addEventListener('input', encajar);
  colocar();
  n.focus();
  getSelection().selectAllChildren(n);
  let hecho = false;
  const cerrar = async guardar => {
    if (hecho) return;
    hecho = true;
    const texto = n.innerText;
    if (guardar && texto !== original) await pedir('EscribirTexto', id, texto);
    visible.style.visibility = '';
    visible.style.minHeight = altoPrevio;
    editando = null;
    n.remove();
    colocar();
  };
  n.addEventListener('blur', () => cerrar(true));
  n.addEventListener('keydown', e => {
    e.stopPropagation();
    if (e.key === 'Escape') cerrar(false);
    if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); cerrar(true); }
  });
}

function alTeclear(e) {
  if (editando) return;
  if (e.key === 'Enter' && el(seleccion) && !capa.contains(document.activeElement)) { e.preventDefault(); const b = el(seleccion); if (tipos[b.dataset.tipo].texto) escribir(b); return; }
  const accion = parent.lienzoAtajo?.(e);
  if (!accion) return;
  e.preventDefault(); e.stopImmediatePropagation();
  pedir('Tecla', accion);
}

// Arrastre. Lo que viene de la paleta lo deja el editor en parent.lienzoArrastre.
function alArrastrar(e) {
  if (editando) { e.preventDefault(); return; }
  const b = barra.contains(e.target) ? el(seleccion) : bloqueDe(e.target);
  if (!b || esRaiz(b)) { e.preventDefault(); return; }
  arrastre = { id: b.dataset.bid, tipo: b.dataset.tipo, nodo: b };
  e.dataTransfer.setData('text/plain', tipos[b.dataset.tipo].nombre);
  e.dataTransfer.effectAllowed = 'move';
  setTimeout(colocar);
}

function buscarDestino(x, y, objetivo, que) {
  const reglas = tipos[que.tipo];
  const acepta = c => {
    if (!tipos[c.dataset.tipo].acepta.includes(que.tipo) || que.nodo?.contains(c)) return false;
    const alrededor = [];
    for (let p = c; p; p = padreDe(p)) alrededor.push(p.dataset.tipo);
    return !reglas.nuncaEn.some(t => alrededor.includes(t)) && (!reglas.necesita.length || reglas.necesita.some(t => alrededor.includes(t)));
  };
  let c = bloqueDe(objetivo) ?? pagina().querySelector('[data-tipo="Pagina"]');
  // Cerca del borde de un contenedor se entiende «al lado de», no «dentro de».
  while (c && !esRaiz(c)) {
    const r = c.getBoundingClientRect(), p = padreDe(c);
    const borde = Math.min(10, r.height / 4);
    const pegado = y - r.top < borde || r.bottom - y < borde;
    if (acepta(c) && !(pegado && p && !esRaiz(p) && acepta(p))) break;
    c = p;
  }
  if (!c || !acepta(c)) return null;
  const hijos = hijosDe(c).filter(h => h !== que.nodo), rects = hijos.map(h => h.getBoundingClientRect());
  if (!hijos.length) return { padre: c, posicion: 0 };
  const enFila = rects.length > 1 ? rects[1].left >= rects[0].right - 2 : tipos[c.dataset.tipo].enFila;
  let i = 0;
  if (enFila) {
    // Primero la línea del puntero y, dentro de ella, la mitad de cada elemento.
    while (i < rects.length && (y > rects[i].bottom || (y >= rects[i].top && x > rects[i].left + rects[i].width / 2))) i++;
  } else while (i < rects.length && y > rects[i].top + rects[i].height / 2) i++;
  const ref = rects[Math.min(i, rects.length - 1)], final = i === rects.length;
  const marca = enFila
    ? { left: (final ? ref.right + 4 : ref.left - 6), top: ref.top, width: 4, height: ref.height }
    : { left: ref.left, top: (final ? ref.bottom + 2 : ref.top - 4), width: ref.width, height: 4 };
  return { padre: c, posicion: i, marca };
}

function alPasar(e) {
  const que = arrastre ?? parent.lienzoArrastre;
  if (!que) return;
  e.stopImmediatePropagation();
  destino = buscarDestino(e.clientX, e.clientY, document.elementFromPoint(e.clientX, e.clientY), que);
  if (!destino) { quitarDestino(); return; }
  e.preventDefault();
  e.dataTransfer.dropEffect = arrastre ? 'move' : 'copy';
  poner(zona, destino.padre.getBoundingClientRect());
  if (destino.marca) poner(linea, destino.marca); else linea.hidden = true;
}

function alSoltar(e) {
  const que = arrastre ?? parent.lienzoArrastre;
  if (!que || !destino) return;
  e.preventDefault(); e.stopImmediatePropagation();
  const { padre, posicion } = destino;
  if (que.id) pedir('Llevar', que.id, padre.dataset.bid, posicion);
  else pedir('PonerNuevo', que.clave, padre.dataset.bid, posicion);
  limpiar();
}

function quitarDestino() { destino = null; zona.hidden = linea.hidden = true; }
function limpiar() { arrastre = null; parent.lienzoArrastre = null; quitarDestino(); colocar(); }
