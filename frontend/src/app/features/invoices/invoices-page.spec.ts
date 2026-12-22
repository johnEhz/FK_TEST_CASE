import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { CreditView, InvoiceList } from '../../core/api/models';
import { InvoicesPage } from './invoices-page';

const invoices: InvoiceList = {
  valueDate: '2026-03-02',
  items: [
    { id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', termDays: 45, eligible: true, ineligibleReasons: [] },
    {
      id: 'INV-005', amount: '500.00', dueDate: '2026-03-07', status: 'AVAILABLE', termDays: 5, eligible: false,
      ineligibleReasons: [{ code: 'TERM_TOO_SHORT', message: 'El plazo es menor a 10 días.' }],
    },
  ],
};
const credit: CreditView = {
  view: 'SUPPLIER', payerLimit: '50000.00', payerAvailable: '50000.00',
  supplier: { supplierId: 'S-001', reserved: '0.00', used: '0.00', limit: null, available: null },
};

describe('InvoicesPage', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [InvoicesPage],
      providers: [{ provide: ApiService, useValue: { listInvoices: () => of(invoices), getCredit: () => of(credit) } }],
    });
  });

  it('NoElegible_MuestraMotivoDelBackendYNoSeSelecciona', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const box = el.querySelector<HTMLInputElement>('#sel-INV-005');
    expect(box?.disabled).toBe(true);
    expect(el.textContent).toContain('El plazo es menor a 10 días.');
    fixture.componentInstance.toggle('INV-005');
    expect(fixture.componentInstance.selectedCount()).toBe(0);
  });

  it('Elegible_SeSeleccionaYCupoSeMuestraEnUsd', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    fixture.componentInstance.toggle('INV-001');
    expect(fixture.componentInstance.isSelected('INV-001')).toBe(true);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('$50,000.00');
  });
});
