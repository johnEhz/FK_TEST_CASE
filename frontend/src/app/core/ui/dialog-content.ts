import { CreditImpact, Invoice, CreditProjection, Negotiation, Role } from '../api/models';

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

/** Contenido de la ventana previa a simular: tabla compacta con scroll, con los datos de la API tal como llegan. */
export function simulationContent(invoices: readonly Invoice[], f: Formatters): HTMLElement {
  const box = el('div', 'pp-dialog');
  box.append(paragraph(`Facturas elegidas: ${invoices.length}.`));
  const wrap = el('div', 'pp-sim-wrap');
  wrap.tabIndex = 0;
  wrap.setAttribute('role', 'region');
  wrap.setAttribute('aria-label', 'Facturas elegidas');
  const table = el('table', 'pp-sim-table');
  const head = el('tr');
  for (const [i, text] of ['Factura', 'Vencimiento', 'Plazo', 'Valor'].entries()) {
    const th = el('th', i >= 2 ? 'num' : undefined, text);
    th.setAttribute('scope', 'col');
    head.append(th);
  }
  const thead = el('thead');
  thead.append(head);
  const body = el('tbody');
  for (const inv of invoices) {
    const row = el('tr');
    const id = el('th', undefined, inv.id);
    id.setAttribute('scope', 'row');
    row.append(id, el('td', undefined, inv.dueDate), el('td', 'num', `${inv.termDays} ${inv.termDays === 1 ? 'día' : 'días'}`), el('td', 'num', f.money(inv.amount)));
    body.append(row);
  }
  table.append(thead, body);
  wrap.append(table);
  box.append(wrap, paragraph('Simular no reserva cupo ni facturas.', 'pp-dialog-note'));
  return box;
}

/** Un bloque (Pagador o Proveedor) con tres filas de etiqueta y valor. Sin tabla: se lee completo en columnas angostas. */
function projectionGroup(label: string, p: CreditProjection, toReserve: string, f: Formatters): HTMLElement {
  const group = el('section', 'pp-impact-group');
  group.append(el('h3', 'pp-impact-title', label));
  const list = el('dl', 'pp-impact-list');
  const rows: [string, string][] = [
    ['Disponible antes', p.availableBefore],
    ['A reservar', toReserve],
    ['Disponible después', p.availableAfter],
  ];
  for (const [text, value] of rows) {
    const row = el('div');
    row.append(el('dt', undefined, text), el('dd', 'num', f.money(value)));
    list.append(row);
  }
  group.append(list);
  return group;
}

/** Lista de solo lectura con el cupo antes y después. Los saldos los calcula el backend (ADR-024). */
export function creditImpactContent(impact: CreditImpact, f: Formatters): HTMLElement {
  const box = el('div', 'pp-impact');
  box.append(projectionGroup('Pagador', impact.payer, impact.toReserve, f));
  if (impact.supplier) box.append(projectionGroup('Proveedor', impact.supplier, impact.toReserve, f));
  if (impact.supplier?.limit) box.append(paragraph(`Límite del proveedor: ${f.money(impact.supplier.limit)}.`, 'pp-dialog-note'));
  if (!impact.sufficient) {
    const warn = paragraph('El cupo disponible no alcanza para esta cotización. Puede confirmar; el sistema revisa el cupo y decide.', 'pp-dialog-warn');
    warn.setAttribute('role', 'alert');
    box.append(warn);
  }
  return box;
}

/** Tasas anuales por factura, agrupadas por valor para ocupar poco espacio. Solo lectura. */
export function ratesContent(items: Negotiation['items'], f: Formatters): HTMLElement {
  const groups = new Map<string, string[]>();
  for (const item of items) groups.set(item.annualRate, [...(groups.get(item.annualRate) ?? []), item.invoiceId]);
  const list = el('ul', 'pp-rates');
  for (const [rate, ids] of groups) list.append(el('li', undefined, `${f.rate(rate)} anual: ${ids.join(', ')}`));
  return list;
}

/** Contenido de la ventana previa a confirmar: totales, tasa y cupo, todo tal como lo entrega el backend. */
export function confirmationContent(q: Negotiation, f: Formatters): HTMLElement {
  const box = el('div', 'pp-dialog');
  box.append(paragraph(`Facturas: ${q.items.length}. Valor: ${f.money(q.totals.amount)}. Recibes: ${f.money(q.totals.net)}.`));
  box.append(el('p', 'pp-dialog-label', 'Tasa aplicada'), ratesContent(q.items, f));
  if (q.creditImpact) {
    box.append(el('p', 'pp-dialog-label', 'Impacto en el cupo'), creditImpactContent(q.creditImpact, f));
  }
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
