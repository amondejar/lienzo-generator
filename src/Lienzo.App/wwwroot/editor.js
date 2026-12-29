// Atajos comunes al editor y al lienzo. El lienzo los pide con parent.lienzoAtajo.
window.lienzoAtajo = e => {
  const ctrl = e.ctrlKey || e.metaKey, k = e.key.toLowerCase();
  if (ctrl && k === 'z') return e.shiftKey ? 'rehacer' : 'deshacer';
  if (ctrl && k === 'y') return 'rehacer';
  if (ctrl && k === 'd') return 'duplicar';
  if (ctrl) return null;
  if (e.key === 'Delete' || e.key === 'Backspace') return 'eliminar';
  if (e.key === 'Escape') return 'padre';
  if (e.altKey && e.key === 'ArrowUp') return 'subir';
  if (e.altKey && e.key === 'ArrowDown') return 'bajar';
  return null;
};

export function iniciar(net) {
  const limpiar = new AbortController(), signal = limpiar.signal;
  document.addEventListener('keydown', e => {
    if (e.target.closest?.('input, textarea, select, [contenteditable], .rz-dropdown, .rz-dropdown-panel, .rz-popup, .rz-dialog, .rz-colorpicker')) return;
    const accion = window.lienzoAtajo(e);
    if (!accion) return;
    e.preventDefault();
    net.invokeMethodAsync('Tecla', accion);
  }, { signal });
  document.addEventListener('dragstart', e => {
    const p = e.target.closest?.('[data-paleta]');
    if (!p) return;
    window.lienzoArrastre = { clave: p.dataset.paleta, tipo: p.dataset.tipo };
    e.dataTransfer.setData('text/plain', p.textContent.trim());
    e.dataTransfer.effectAllowed = 'copy';
  }, { signal });
  document.addEventListener('dragend', () => { window.lienzoArrastre = null; }, { signal });

  const mesa = document.getElementById('mesa'), obs = new ResizeObserver(ajustar);
  obs.observe(mesa);
  return { ajustar, copiar: t => navigator.clipboard.writeText(t), verLinea, soltar() { limpiar.abort(); obs.disconnect(); } };
}

// La página se diseña a su ancho real y se reduce para que quepa; así se ven los cortes entre móvil y escritorio.
function ajustar() {
  const mesa = document.getElementById('mesa'), papel = document.getElementById('papel'), marco = papel?.querySelector('iframe'), regla = document.getElementById('regla');
  if (!marco) return;
  const pedido = +papel.dataset.ancho, libre = mesa.clientWidth - 48, alto = mesa.clientHeight - 28 - 24;
  if (libre <= 0 || alto <= 0) return;
  const ancho = pedido || Math.max(1200, libre), escala = Math.min(1, libre / ancho);
  Object.assign(marco.style, { width: ancho + 'px', height: alto / escala + 'px', transform: `scale(${escala})` });
  Object.assign(papel.style, { width: ancho * escala + 'px', height: alto + 'px' });
  regla.style.width = ancho * escala + 'px';
  const paso = 100 * escala, cada = paso < 34 ? 200 : 100;
  let marcas = '';
  for (let x = 0; x < ancho - cada / 2; x += cada) marcas += `<span style="left:${x * escala}px">${x}</span>`;
  regla.innerHTML = marcas + `<span class="fin" style="left:${ancho * escala}px">${ancho}</span>`;
}

function verLinea() { document.querySelector('.codigo .marcada')?.scrollIntoView({ block: 'nearest' }); }

// Panel de IA: Intro envía y Mayús+Intro cambia de línea.
export function enviarConIntro(caja) {
  caja?.addEventListener('keydown', e => {
    if (e.key !== 'Enter' || e.shiftKey || e.isComposing) return;
    e.preventDefault();
    caja.form.requestSubmit();
  });
}
export function bajar(lista) { if (lista) lista.scrollTop = lista.scrollHeight; }
