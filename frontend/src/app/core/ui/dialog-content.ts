import { CreditImpact, CreditProjection, Negotiation, Role } from '../api/models';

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

/** Contenido de la ventana previa a simular. La tasa y el impacto en el cupo aparecen después, en la cotización. */
export function simulationContent(ids: readonly string[]): HTMLElement {
  const box = el('div', 'pp-dialog');
  box.append(paragraph(`Facturas elegidas: ${ids.length}.`));
  box.append(paragraph(ids.join(', '), 'pp-dialog-ids'));
  box.append(paragraph('El sistema calcula la tasa y el impacto en el cupo. Simular no reserva cupo ni facturas.', 'pp-dialog-note'));
  return box;
}

const IMPACT_COLUMNS = ['Disponible antes', 'A reservar', 'Disponible después'];

function projectionRow(label: string, p: CreditProjection, toReserve: string, f: Formatters): HTMLTableRowElement {
  const row = el('tr');
  row.append(el('th', undefined, label));
  row.lastElementChild?.setAttribute('scope', 'row');
  const values = [p.availableBefore, toReserve, p.availableAfter];
  for (const [i, value] of values.entries()) {
    const cell = el('td', 'num', f.money(value));
    // Etiqueta de columna para la vista apilada en pantallas angostas (DEF-UX-02).
    cell.setAttribute('data-label', IMPACT_COLUMNS[i]);
    row.append(cell);
  }
  return row;
}

/** Tabla de solo lectura con el cupo antes y después. Los saldos los calcula el backend (ADR-024). */
export function creditImpactContent(impact: CreditImpact, f: Formatters): HTMLElement {
  const box = el('div', 'pp-impact');
  const table = el('table', 'pp-impact-table');
  table.append(el('caption', 'visually-hidden', 'Impacto en el cupo'));
  const head = el('tr');
  for (const [i, text] of ['', 'Disponible antes', 'A reservar', 'Disponible después'].entries()) {
    const th = el('th', i === 0 ? 'visually-hidden' : 'num', i === 0 ? 'Cupo' : text);
    th.setAttribute('scope', 'col');
    head.append(th);
  }
  const thead = el('thead');
  thead.append(head);
  const body = el('tbody');
  body.append(projectionRow('Pagador', impact.payer, impact.toReserve, f));
  if (impact.supplier) body.append(projectionRow('Proveedor', impact.supplier, impact.toReserve, f));
  table.append(thead, body);
  box.append(table);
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
