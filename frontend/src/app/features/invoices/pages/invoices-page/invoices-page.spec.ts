import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Subject, of } from 'rxjs';

import { CreditView, InvoiceList, Negotiation } from '../../../../core/api/models';
import { QuoteStore } from '../../../../core/services/quote.store';
import { CreditService } from '../../../credit/services/credit.service';
import { NegotiationsService } from '../../../negotiations/services/negotiations.service';
import { InvoicesService } from '../../services/invoices.service';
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
  let simulate$: Subject<Negotiation>;
  let simulate: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    sessionStorage.clear();
    simulate$ = new Subject<Negotiation>();
    simulate = vi.fn(() => simulate$);
    TestBed.configureTestingModule({
      imports: [InvoicesPage],
      providers: [
        provideRouter([]),
        { provide: InvoicesService, useValue: { list: () => of(invoices) } },
        { provide: CreditService, useValue: { get: () => of(credit) } },
        { provide: NegotiationsService, useValue: { simulate } },
      ],
    });
  });

  it('Limite50_NoPermiteLaFactura51', async () => {
    const many: InvoiceList = {
      valueDate: '2026-03-02',
      items: Array.from({ length: 51 }, (_, i) => ({
        id: `INV-${String(i + 1).padStart(3, '0')}`, amount: '100.00', dueDate: '2026-04-16',
        status: 'AVAILABLE' as const, termDays: 45, eligible: true, ineligibleReasons: [],
      })),
    };
    TestBed.overrideProvider(InvoicesService, { useValue: { list: () => of(many) } });
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const page = fixture.componentInstance;
    many.items.forEach((inv) => page.toggle(inv.id));
    expect(page.selectedCount()).toBe(50);
    expect(page.isSelected('INV-051')).toBe(false);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector<HTMLInputElement>('#sel-INV-051')?.disabled).toBe(true);
    expect(el.textContent).toContain('Alcanzó el máximo de 50');
    page.toggle('INV-001');
    page.toggle('INV-051');
    expect(page.isSelected('INV-051')).toBe(true);
    expect(page.selectedCount()).toBe(50);
  });

  it('Simular_EnviaSoloIdsUnaVezYGuardaLaCotizacion', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const page = fixture.componentInstance;
    page.toggle('INV-001');
    page.simulate();
    page.simulate();
    expect(simulate).toHaveBeenCalledTimes(1);
    expect(simulate.mock.calls[0][0]).toEqual(['INV-001']);
    const quote = { id: 'n-1', createdAt: '2026-03-02T10:00:00-05:00', expiresAt: '2026-03-02T10:15:00-05:00' } as Negotiation;
    simulate$.next(quote);
    simulate$.complete();
    expect(TestBed.inject(QuoteStore).load()?.quote.id).toBe('n-1');
    expect(navigate).toHaveBeenCalledWith(['/quote']);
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
