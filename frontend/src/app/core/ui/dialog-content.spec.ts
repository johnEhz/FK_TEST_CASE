import { describe, expect, it } from 'vitest';

import { CreditImpact, Invoice, InvoiceSelectionSummary, Negotiation } from '../api/models';
import { Formatters, chosenRole, confirmationContent, creditImpactContent, receiptChip, roleChoiceContent, simulationContent } from './dialog-content';

const f: Formatters = { money: (v) => `$${v}`, rate: (v) => `r${v}` };

const impact: CreditImpact = {
  asOf: '2026-03-02T10:00:00-05:00',
  toReserve: '10000.00',
  payer: { availableBefore: '50000.00', availableAfter: '40000.00' },
  supplier: { limit: '20000.00', availableBefore: '20000.00', availableAfter: '10000.00' },
  sufficient: true,
};

const summary: InvoiceSelectionSummary = {
  count: 2, totalAmount: '10000.00', minTermDays: 10, maxTermDays: 45, items: [], creditImpact: impact,
};

const quote = {
  items: [
    { invoiceId: 'INV-001', annualRate: '0.1050', termDays: 45 },
    { invoiceId: 'INV-002', annualRate: '0.09', termDays: 10 },
  ],
  totals: { amount: '10000.00', discount: '131.25', commission: '50.00', net: '9818.75' },
  creditImpact: impact,
} as unknown as Negotiation;

const flex = (box: HTMLElement) => Array.from(box.querySelectorAll<HTMLElement>('.pp-bar-seg')).map((s) => s.style.flexGrow);

describe('dialog-content', () => {
  const invoice = (id: string, amount: string): Invoice => ({
    id, amount, dueDate: '2027-02-05', status: 'AVAILABLE', displayStatus: 'ELIGIBLE', termDays: 45, eligible: true, ineligibleReasons: [],
  });

  it('simulation_ConResumen_MuestraCantidadValorTotalPlazoYBarra_SinTabla', () => {
    const box = simulationContent([invoice('INV-001', '1.00'), invoice('INV-002', '2.00')], summary, f);
    expect(box.querySelector('table')).toBeNull();
    const t = box.textContent!;
    expect(t).toContain('Facturas2');
    expect(t).toContain('Valor total$10000.00');
    expect(t).toContain('10–45 d');
    expect(t).toContain('Estas facturas');
    expect(t).toContain('Simular no reserva nada.');
    expect(flex(box)).toEqual(['10000', '40000']);
  });

  it('simulation_SinResumen_SoloLaCantidad', () => {
    const box = simulationContent([invoice('INV-001', '1.00')], null, f);
    expect(box.textContent).toContain('Facturas1');
    expect(box.textContent).not.toContain('Valor total');
    expect(box.querySelector('.pp-bar')).toBeNull();
  });

  it('creditImpact_BarrasAntesYDespues_ConLosSaldosDeLaApi', () => {
    const box = creditImpactContent(impact, f);
    expect(box.querySelector('table')).toBeNull();
    const t = box.textContent!;
    for (const v of ['$50000.00', '$10000.00', '$40000.00', '$20000.00']) expect(t).toContain(v);
    expect(t).toContain('Pagador');
    expect(t).toContain('Proveedor');
    expect(t).toContain('Antes');
    expect(t).toContain('Después');
    expect(t).not.toContain('no alcanza');
    expect(box.querySelectorAll('.pp-bar[role="img"]').length).toBe(4);
  });

  it('creditImpact_SinLimiteDelProveedor_OmiteSuFila', () => {
    expect(creditImpactContent({ ...impact, supplier: null }, f).textContent).not.toContain('Proveedor');
  });

  it('creditImpact_Insuficiente_AvisaYElNegativoNoDibujaTramo', () => {
    const box = creditImpactContent({ ...impact, sufficient: false, payer: { availableBefore: '5000.00', availableAfter: '-5000.00' }, supplier: null }, f);
    expect(box.textContent).toContain('$-5000.00');
    expect(box.querySelector('[role="alert"]')!.textContent).toContain('no alcanza');
    expect(flex(box)).toEqual(['5000', '10000', '0']);
  });

  it('confirmacion_Recibo_RecibesChipYDesgloseDelBackend', () => {
    const box = confirmationContent(quote, f);
    expect(box.querySelector('.pp-receipt-net')!.textContent).toBe('$9818.75');
    expect(box.querySelector('.pp-chip')!.textContent).toBe('2 facturas · 2 tasas · 10–45 d');
    const rows = Array.from(box.querySelectorAll('.pp-receipt-box > div')).map((r) => r.textContent);
    expect(rows).toEqual(['Valor$10000.00', 'Descuento−$131.25', 'Comisión−$50.00']);
    expect(box.textContent).toContain('Cupo');
  });

  it('receiptChip_UnaTasaYUnPlazo_LosMuestraTalCual', () => {
    expect(receiptChip([{ annualRate: '0.09', termDays: 30 }] as never, f)).toBe('1 factura · r0.09 anual · 30 d');
  });

  it('contenido_NoInterpretaHtmlDelBackend', () => {
    const box = simulationContent([invoice('<img src=x onerror=alert(1)>', '1.00')], { ...summary, totalAmount: '<b>x</b>' }, f);
    expect(box.querySelector('b')).toBeNull();
    expect(box.querySelector('img')).toBeNull();
  });

  it('roleChoice_MarcaElRolActivoYLoLee', () => {
    const group = roleChoiceContent(['SUPPLIER', 'OPERATOR'], 'SUPPLIER');
    expect(chosenRole(group)).toBe('SUPPLIER');
    group.querySelector<HTMLInputElement>('input[value="OPERATOR"]')!.checked = true;
    expect(chosenRole(group)).toBe('OPERATOR');
    expect(group.querySelectorAll('input[type="radio"]').length).toBe(2);
  });
});
