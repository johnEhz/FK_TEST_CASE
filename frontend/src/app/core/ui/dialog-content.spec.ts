import { describe, expect, it } from 'vitest';

import { CreditImpact, Invoice } from '../api/models';
import { Formatters, chosenRole, creditImpactContent, ratesContent, roleChoiceContent, simulationContent } from './dialog-content';

const f: Formatters = { money: (v) => `$${v}`, rate: (v) => `r${v}` };

const impact: CreditImpact = {
  asOf: '2026-03-02T10:00:00-05:00',
  toReserve: '10000.00',
  payer: { availableBefore: '50000.00', availableAfter: '40000.00' },
  supplier: { limit: '20000.00', availableBefore: '20000.00', availableAfter: '10000.00' },
  sufficient: true,
};

describe('dialog-content', () => {
  const invoice = (id: string, amount: string, termDays = 45): Invoice => ({
    id, amount, dueDate: '2027-02-05', status: 'AVAILABLE', displayStatus: 'ELIGIBLE', termDays, eligible: true, ineligibleReasons: [],
  });

  it('simulation_TablaCompactaConColumnasFacturaVencimientoPlazoValor', () => {
    const box = simulationContent([invoice('INV-001', '10000.00'), invoice('INV-002', '200.00', 1)], f);
    const heads = Array.from(box.querySelectorAll('thead th')).map((th) => th.textContent);
    expect(heads).toEqual(['Factura', 'Vencimiento', 'Plazo', 'Valor']);
    const rows = Array.from(box.querySelectorAll('tbody tr')).map((r) => r.textContent);
    expect(rows[0]).toBe('INV-0012027-02-0545 días$10000.00');
    expect(rows[1]).toContain('1 día$200.00');
    expect(box.querySelector('.pp-sim-wrap')!.getAttribute('tabindex')).toBe('0');
    expect(box.textContent).toContain('Facturas elegidas: 2.');
  });

  it('creditImpact_UsaListaDeEtiquetaYValor_SinTabla', () => {
    const box = creditImpactContent(impact, f);
    expect(box.querySelector('table')).toBeNull();
    const labels = Array.from(box.querySelectorAll('dt')).map((d) => d.textContent);
    expect(labels.slice(0, 3)).toEqual(['Disponible antes', 'A reservar', 'Disponible después']);
  });
  it('creditImpact_MuestraAntesAReservarYDespuesDelPagadorYDelProveedor', () => {
    const t = creditImpactContent(impact, f).textContent!;
    for (const v of ['$50000.00', '$10000.00', '$40000.00', '$20000.00']) expect(t).toContain(v);
    expect(t).toContain('Pagador');
    expect(t).toContain('Proveedor');
    expect(t).not.toContain('no alcanza');
  });

  it('creditImpact_SinLimiteDelProveedor_OmiteSuFila', () => {
    const t = creditImpactContent({ ...impact, supplier: null }, f).textContent!;
    expect(t).not.toContain('Proveedor');
  });

  it('creditImpact_Insuficiente_AvisaYMuestraElNegativoTalCual', () => {
    const box = creditImpactContent({ ...impact, sufficient: false, payer: { availableBefore: '5000.00', availableAfter: '-5000.00' } }, f);
    expect(box.textContent).toContain('$-5000.00');
    expect(box.querySelector('[role="alert"]')!.textContent).toContain('no alcanza');
  });

  it('contenido_NoInterpretaHtmlDelBackend', () => {
    const box = ratesContent([{ invoiceId: '<img src=x onerror=alert(1)>', annualRate: '0.09' } as never], f);
    expect(box.querySelector('img')).toBeNull();
    expect(box.textContent).toContain('<img');
  });

  it('rates_AgrupaPorTasa', () => {
    const box = ratesContent(
      [
        { invoiceId: 'INV-001', annualRate: '0.09' },
        { invoiceId: 'INV-002', annualRate: '0.1050' },
        { invoiceId: 'INV-003', annualRate: '0.09' },
      ] as never,
      f,
    );
    expect(box.querySelectorAll('li').length).toBe(2);
    expect(box.querySelector('li')!.textContent).toBe('r0.09 anual: INV-001, INV-003');
  });

  it('roleChoice_MarcaElRolActivoYLoLee', () => {
    const group = roleChoiceContent(['SUPPLIER', 'OPERATOR'], 'SUPPLIER');
    expect(chosenRole(group)).toBe('SUPPLIER');
    group.querySelector<HTMLInputElement>('input[value="OPERATOR"]')!.checked = true;
    expect(chosenRole(group)).toBe('OPERATOR');
    expect(group.querySelectorAll('input[type="radio"]').length).toBe(2);
  });
});
