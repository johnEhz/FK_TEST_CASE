import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Invoice } from '../../../../core/api/models';
import { InvoiceTable } from './invoice-table';

const invoices: Invoice[] = [
  { id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', termDays: 45, eligible: true, ineligibleReasons: [] },
  {
    id: 'INV-005', amount: '500.00', dueDate: '2026-03-07', status: 'AVAILABLE', termDays: 5, eligible: false,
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

  it('label_Casilla_TieneEtiquetaAsociada', () => {
    expect(el().querySelector('label[for="sel-INV-001"]')?.textContent).toContain('Seleccionar INV-001');
  });
});