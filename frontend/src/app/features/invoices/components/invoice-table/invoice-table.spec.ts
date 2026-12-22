import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Invoice } from '../../../../core/api/models';
import { InvoiceTable } from './invoice-table';

const invoices: Invoice[] = [
  { id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', displayStatus: 'ELIGIBLE', termDays: 45, eligible: true, ineligibleReasons: [] },
  {
    id: 'INV-005', amount: '500.00', dueDate: '2026-03-07', status: 'AVAILABLE', displayStatus: 'NOT_ELIGIBLE', termDays: 5, eligible: false,
    ineligibleReasons: [{ code: 'TERM_TOO_SHORT', message: 'El plazo es menor a 10 días.' }],
  },
];

describe('InvoiceTable', () => {
  let fixture: ComponentFixture<InvoiceTable>;
  const el = () => fixture.nativeElement as HTMLElement;
  const box = (id: string) => el().querySelector<HTMLInputElement>('#sel-' + id)!;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [InvoiceTable] }).compileComponents();
    fixture = TestBed.createComponent(InvoiceTable);
    fixture.componentRef.setInput('invoices', invoices);
    fixture.componentRef.setInput('selected', new Set(['INV-001']));
    fixture.detectChanges();
  });

  it('render_FacturaNoElegible_DeshabilitaCasillaYMuestraMotivo', () => {
    expect(box('INV-005').disabled).toBe(true);
    expect(box('INV-005').getAttribute('aria-describedby')).toBe('why-INV-005');
    expect(el().querySelector('#why-INV-005')).not.toBeNull();
    expect(box('INV-001').checked).toBe(true);
  });

  it('change_CasillaElegible_EmiteElId', () => {
    const ids: string[] = [];
    fixture.componentInstance.toggled.subscribe((id) => ids.push(id));
    box('INV-001').dispatchEvent(new Event('change'));
    expect(ids).toEqual(['INV-001']);
  });

  it('render_LimiteAlcanzado_DeshabilitaLasNoSeleccionadas', () => {
    fixture.componentRef.setInput('invoices', [{ ...invoices[0], id: 'INV-002' }, invoices[0]]);
    fixture.componentRef.setInput('limitReached', true);
    fixture.detectChanges();
    expect(box('INV-002').disabled).toBe(true);
    expect(box('INV-001').disabled).toBe(false);
  });

  it('render_Negociada_NoSeVeVencidaNiOfreceMotivoNiRepiteElEstado', () => {
    fixture.componentRef.setInput('invoices', [
      { id: 'INV-007', amount: '900.00', dueDate: '2026-02-01', status: 'NEGOTIATED', displayStatus: 'NEGOTIATED', termDays: -29, eligible: false,
        ineligibleReasons: [{ code: 'INVOICE_PAST_DUE', message: 'La factura ya venció.' }] },
    ]);
    fixture.detectChanges();
    expect(el().querySelector('.pill')!.textContent?.trim()).toBe('Negociada');
    expect(el().textContent).not.toContain('Vencida');
    expect(el().querySelector('[role="tooltip"]')).toBeNull();
    expect(el().querySelector('.inv-id .small')).toBeNull();
    expect(box('INV-007').disabled).toBe(true);
  });

  it('label_Casilla_TieneEtiquetaAsociada', () => {
    expect(el().querySelector('label[for="sel-INV-001"]')?.textContent).toContain('Seleccionar INV-001');
  });

  it('render_Insignia_ElegibleVerdeYNoElegibleAmbar', () => {
    const pills = Array.from(el().querySelectorAll<HTMLElement>('.pill'));
    expect(pills.map((p) => p.textContent?.trim())).toEqual(['Elegible', 'No elegible']);
    expect(pills[0].dataset['tone']).toBe('ok');
    expect(pills[1].dataset['tone']).toBe('warn');
  });

  it('render_Vencida_MuestraInsigniaVencidaYPlazoSinSignoMenos', () => {
    fixture.componentRef.setInput('invoices', [
      { id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', displayStatus: 'PAST_DUE', termDays: -250, eligible: false,
        ineligibleReasons: [{ code: 'INVOICE_PAST_DUE', message: 'La factura ya venció.' }] },
    ]);
    fixture.detectChanges();
    expect(el().querySelector('.pill')!.textContent).toContain('Vencida');
    expect(el().textContent).toContain('Venció hace 250 días');
    expect(el().textContent).not.toContain('-250');
    expect(el().querySelector('[role="tooltip"]')!.textContent).toContain('La factura ya venció.');
  });

  it('render_Motivos_VanEnTooltipNoDebajoDeLaFila', () => {
    expect(el().querySelectorAll('app-tooltip').length).toBe(1);
    expect(el().querySelector('app-tooltip [role="tooltip"]')!.textContent).toContain('El plazo es menor a 10 días.');
    expect(el().querySelector('.inv-why')).toBeNull();
  });

  it('render_Elegible_NoTieneTooltipNiMotivos', () => {
    const first = el().querySelector('.inv-row')!;
    expect(first.querySelector('app-tooltip')).toBeNull();
  });
});