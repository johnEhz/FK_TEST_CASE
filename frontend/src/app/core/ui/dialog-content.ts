import { DisplayError } from '../api/api-error';
import { hasShortfall, limitingProjection } from '../api/credit-shortfall';
import { CreditImpact, CreditProjection, Negotiation, Role, InvoiceSelectionSummary } from '../api/models';

/** Formato de presentación. Solo da formato a textos que entrega el backend; no calcula nada. */
export interface Formatters {
  money(value: string): string;
  rate(value: string): string;
}

const ROLE_LABELS: Record<Role, string> = { SUPPLIER: 'Proveedor', OPERATOR: 'Operador' };

function el<K extends keyof HTMLElementTagNameMap>(tag: K, className?: string, text?: string): HTMLElementTagNameMap[K] {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

/** Texto plano en el DOM (textContent): ningún valor del backend se interpreta como HTML. */
function paragraph(text: string, className?: string): HTMLParagraphElement {
  return el('p', className, text);
}

/** Plazo mínimo y máximo que entrega el backend: "45 d" o "10–45 d". */
export function termRange(min: number, max: number): string {
  return min === max ? `${min} d` : `${min}–${max} d`;
}

export function plural(n: number, one: string, many: string): string {
  return `${n} ${n === 1 ? one : many}`;
}

type BarTone = 'used' | 'sel' | 'free';
interface BarSegment {
  label: string;
  value: string;
  tone: BarTone;
  /** false: solo aparece en la leyenda (cifra de la API que no es un tramo). */
  draw?: boolean;
}

/**
 * Barra de cupo. El ancho de cada tramo es el valor que da la API usado como flex-grow: el navegador reparte el espacio,
 * el cliente no suma ni divide. Un valor negativo se dibuja como tramo vacío; la leyenda muestra el valor tal cual.
 */
function creditBar(title: string, segments: readonly BarSegment[], f: Formatters): HTMLElement {
  const box = el('div', 'pp-bar-box');
  if (title) box.append(el('p', 'pp-bar-title', title));
  const bar = el('div', 'pp-bar');
  bar.setAttribute('role', 'img');
  bar.setAttribute('aria-label', `${title ? title + ': ' : ''}${segments.map((s) => `${s.label} ${f.money(s.value)}`).join(', ')}`);
  for (const s of segments.filter((x) => x.draw !== false)) {
    const seg = el('span', `pp-bar-seg pp-bar-${s.tone}`);
    const grow = Number(s.value);
    seg.style.flexGrow = String(Number.isFinite(grow) && grow > 0 ? grow : 0);
    bar.append(seg);
  }
  const legend = el('ul', 'pp-bar-legend');
  for (const s of segments) {
    const item = el('li');
    item.append(el('span', `pp-dot pp-bar-${s.tone}`), el('span', undefined, `${s.label} `), el('strong', 'num', f.money(s.value)));
    legend.append(item);
  }
  box.append(bar, legend);
  return box;
}

/**
 * Contenido de la ventana previa a simular: cantidad, valor total y cupo del pagador, sin tabla.
 * El valor total y la barra salen del resumen del backend; sin resumen solo se muestra la cantidad.
 */
export function simulationContent(count: number, state: SummaryState, f: Formatters, onRetry: () => void = () => undefined): HTMLElement {
  const box = el('div', 'pp-dialog pp-sim');
  const facts = el('dl', 'pp-sim-facts');
  facts.append(fact('Facturas', String(count)));
  if (state.status === 'ready') {
    const s = state.summary;
    facts.append(fact('Valor total', f.money(s.totalAmount)), fact('Plazo', termRange(s.minTermDays, s.maxTermDays)));
  }
  box.append(facts);
  if (state.status === 'loading') {
    const sk = el('div', 'pp-sim-skeleton');
    sk.setAttribute('aria-hidden', 'true');
    sk.append(el('span', 'pp-sk-line pp-sk-wide'), el('span', 'pp-sk-line pp-sk-bar'), el('span', 'pp-sk-line'));
    const status = el('p', 'visually-hidden', 'Calculando el resumen de la selección…');
    status.setAttribute('role', 'status');
    box.append(sk, status);
  } else if (state.status === 'error') {
    const err = el('div', 'pp-sim-error');
    err.setAttribute('role', 'alert');
    err.append(el('p', undefined, state.error.message));
    if (state.error.correlationId) err.append(el('small', 'pp-toast-id', `Referencia: ${state.error.correlationId}`));
    const retry = el('button', 'pp-retry', 'Reintentar');
    retry.type = 'button';
    retry.addEventListener('click', onRetry);
    err.append(retry);
    box.append(err);
  } else {
    const ci = state.summary.creditImpact;
    if (hasShortfall(ci)) box.append(el('p', 'pp-bar-title', 'Cupo del pagador'), shortfallNotice(ci, f));
    else {
      box.append(
        creditBar('Cupo del pagador', [
          { label: 'Disponible', value: ci.payer.availableBefore, tone: 'free', draw: false },
          { label: 'Estas facturas', value: ci.toReserve, tone: 'sel' },
          { label: 'Libre después', value: ci.payer.availableAfter, tone: 'free' },
        ], f),
      );
    }
  }
  box.append(paragraph('Simular no reserva nada.', 'pp-dialog-note'));
  return box;
}

/** Estado del resumen de la selección actual que espera el modal de simular. */
export type SummaryState =
  | { status: 'loading' }
  | { status: 'ready'; summary: InvoiceSelectionSummary }
  | { status: 'error'; error: Pick<DisplayError, 'message' | 'correlationId'> };

function fact(label: string, value: string): HTMLElement {
  const row = el('div');
  row.append(el('dt', undefined, label), el('dd', 'num', value));
  return row;
}

/**
 * Aviso de cupo insuficiente (ADR-028, diseño A): barra con el disponible en verde y el exceso en rojo, alerta con el faltante
 * y qué hacer. Los valores son los de la API; los anchos son esos valores como flex-grow. Nunca muestra un disponible negativo.
 */
export function shortfallNotice(ci: CreditImpact, f: Formatters): HTMLElement {
  const limit = limitingProjection(ci);
  const box = el('div', 'pp-short');
  box.setAttribute('role', 'alert');
  const bar = el('div', 'pp-bar');
  bar.setAttribute('role', 'img');
  bar.setAttribute('aria-label', `Disponible ${f.money(limit.availableBefore)}, exceso ${f.money(ci.shortfall)}`);
  const parts: [string, string, string][] = [
    ['ok', 'Disponible', limit.availableBefore],
    ['over', 'Exceso', ci.shortfall],
  ];
  const figures: [string, string][] = [
    ['Disponible', limit.availableBefore],
    ['Estas facturas', ci.toReserve],
    ['Libre después', limit.availableAfter],
  ];
  for (const [tone, , value] of parts) {
    const seg = el('span', `pp-bar-seg pp-bar-${tone}`);
    const grow = Number(value);
    seg.style.flexGrow = String(Number.isFinite(grow) && grow > 0 ? grow : 0);
    bar.append(seg);
  }
  const legend = el('ul', 'pp-bar-legend');
  for (const [label, value] of figures) {
    const item = el('li');
    item.append(el('span', undefined, `${label} `), el('strong', 'num', f.money(value)));
    legend.append(item);
  }
  box.append(bar, legend, el('p', 'pp-short-title', `Faltan ${f.money(ci.shortfall)} de cupo`));
  box.append(el('p', 'pp-short-help', `Quite facturas hasta llegar a ${f.money(limit.availableBefore)}.`));
  return box;
}

/** Antes y después del cupo de un cupo (pagador o proveedor). Los saldos los calcula el backend (ADR-024). */
function projectionBars(label: string, p: CreditProjection, toReserve: string, f: Formatters): HTMLElement {
  const group = el('section', 'pp-impact-group');
  group.append(el('h3', 'pp-impact-title', label));
  group.append(creditBar('Antes', [{ label: 'Libre', value: p.availableBefore, tone: 'free' }], f));
  group.append(
    creditBar('Después', [
      { label: 'Estas facturas', value: toReserve, tone: 'sel' },
      { label: 'Libre', value: p.availableAfter, tone: 'free' },
    ], f),
  );
  return group;
}

/** Barras de cupo antes -> después, con los saldos de la API. */
export function creditImpactContent(impact: CreditImpact, f: Formatters): HTMLElement {
  const box = el('div', 'pp-impact');
  box.append(projectionBars('Pagador', impact.payer, impact.toReserve, f));
  if (impact.supplier) box.append(projectionBars('Proveedor', impact.supplier, impact.toReserve, f));
  if (hasShortfall(impact)) box.append(shortfallNotice(impact, f));
  return box;
}

/** Texto del chip: cantidad, tasa y plazo. Solo compara valores de la API; no calcula. */
export function receiptChip(items: Negotiation['items'], f: Formatters): string {
  const rates = [...new Set(items.map((i) => i.annualRate))];
  const terms = items.map((i) => i.termDays);
  const rate = rates.length === 1 ? `${f.rate(rates[0])} anual` : `${rates.length} tasas`;
  return `${plural(items.length, 'factura', 'facturas')} · ${rate} · ${termRange(Math.min(...terms), Math.max(...terms))}`;
}

/** Ventana previa a confirmar, estilo recibo: lo que recibe, desglose y cupo antes -> después. Todo viene del backend. */
export function confirmationContent(q: Negotiation, f: Formatters): HTMLElement {
  const box = el('div', 'pp-dialog pp-receipt');
  box.append(el('p', 'pp-receipt-label', 'Recibes'), el('p', 'pp-receipt-net num', f.money(q.totals.net)), el('p', 'pp-chip', receiptChip(q.items, f)));
  const lines = el('dl', 'pp-receipt-box');
  const rows: [string, string, boolean][] = [
    ['Valor', f.money(q.totals.amount), false],
    ['Descuento', `−${f.money(q.totals.discount)}`, true],
    ['Comisión', `−${f.money(q.totals.commission)}`, true],
  ];
  for (const [label, value, minus] of rows) {
    const row = el('div');
    row.append(el('dt', undefined, label), el('dd', minus ? 'num pp-minus' : 'num', value));
    lines.append(row);
  }
  box.append(lines);
  if (q.creditImpact) box.append(el('p', 'pp-dialog-label', 'Cupo'), creditImpactContent(q.creditImpact, f));
  box.append(paragraph('Al confirmar se reserva el cupo y las facturas. Los valores los calcula el sistema.', 'pp-dialog-note'));
  return box;
}

/** Elección visual del rol: grupo de opciones de radio con el rol activo marcado. */
export function roleChoiceContent(roles: readonly Role[], active: Role): HTMLElement {
  const group = el('fieldset', 'pp-roles');
  group.append(el('legend', 'visually-hidden', 'Rol para esta sesión'));
  for (const role of roles) {
    const label = el('label', 'pp-role');
    const input = el('input');
    input.type = 'radio';
    input.name = 'pp-role';
    input.value = role;
    input.checked = role === active;
    const text = el('span', 'pp-role-text');
    text.append(el('strong', undefined, ROLE_LABELS[role] ?? role));
    text.append(el('span', undefined, role === 'SUPPLIER' ? 'Simula y confirma sus facturas.' : 'Revisa todas las negociaciones.'));
    label.append(input, text);
    group.append(label);
  }
  return group;
}

/** Rol marcado en la ventana de elección. */
export function chosenRole(root: ParentNode | null): Role | null {
  const input = root?.querySelector<HTMLInputElement>('input[name="pp-role"]:checked');
  return input ? (input.value as Role) : null;
}
