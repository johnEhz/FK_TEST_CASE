import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { Subject, of, throwError } from 'rxjs';

import { CreditView, InvoiceList, InvoiceSelectionSummary, Negotiation } from '../../../../core/api/models';
import { DialogService } from '../../../../core/ui/dialog.service';
import { QuoteStore } from '../../../../core/services/quote.store';
import { CreditService } from '../../../credit/services/credit.service';
import { NegotiationsService } from '../../../negotiations/services/negotiations.service';
import { SelectionSummaryService } from '../../services/selection-summary.service';
import { InvoicesService } from '../../services/invoices.service';
import { InvoicesPage } from './invoices-page';

const invoices: InvoiceList = {
  valueDate: '2026-03-02',
  page: 1, pageSize: 20, totalItems: 2, totalPages: 1,
  items: [
    { id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', displayStatus: 'ELIGIBLE', termDays: 45, eligible: true, ineligibleReasons: [] },
    {
      id: 'INV-005', amount: '500.00', dueDate: '2026-03-07', status: 'AVAILABLE', displayStatus: 'NOT_ELIGIBLE', termDays: 5, eligible: false,
      ineligibleReasons: [{ code: 'TERM_TOO_SHORT', message: 'El plazo es menor a 10 días.' }],
    },
  ],
};
const credit: CreditView = {
  view: 'SUPPLIER', payerLimit: '50000.00', payerAvailable: '50000.00',
  supplier: { supplierId: 'S-001', reserved: '0.00', used: '0.00', limit: null, available: null },
};

const summary: InvoiceSelectionSummary = {
  count: 1, totalAmount: '10000.00', minTermDays: 45, maxTermDays: 45, items: [],
  creditImpact: { asOf: '2026-03-02T10:00:00-05:00', toReserve: '10000.00', payer: { availableBefore: '50000.00', availableAfter: '40000.00', shortfall: '0.00' }, supplier: null, sufficient: true, shortfall: '0.00' },
};

describe('InvoicesPage', () => {
  let simulate$: Subject<Negotiation>;
  let simulate: ReturnType<typeof vi.fn>;
  let list: ReturnType<typeof vi.fn>;
  let confirmSimulation: ReturnType<typeof vi.fn>;
  const dialogError = vi.fn();
  let getSummary: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    sessionStorage.clear();
    getSummary = vi.fn(() => of(summary));
    simulate$ = new Subject<Negotiation>();
    simulate = vi.fn(() => simulate$);
    list = vi.fn((..._args: unknown[]) => of(invoices));
    confirmSimulation = vi.fn(async (_n: number, _s: unknown, _r: unknown, run: () => Promise<void>) => { await run(); return true; });
    TestBed.configureTestingModule({
      imports: [InvoicesPage],
      providers: [
        provideRouter([]),
        { provide: InvoicesService, useValue: { list } },
        { provide: CreditService, useValue: { get: () => of(credit) } },
        { provide: NegotiationsService, useValue: { simulate } },
        { provide: DialogService, useValue: { confirmSimulation, error: dialogError } },
        { provide: SelectionSummaryService, useValue: { get: getSummary } },
      ],
    });
  });

  it('Limite50_NoPermiteLaFactura51', async () => {
    const many: InvoiceList = {
      valueDate: '2026-03-02',
      page: 1, pageSize: 100, totalItems: 51, totalPages: 1,
      items: Array.from({ length: 51 }, (_, i) => ({
        id: `INV-${String(i + 1).padStart(3, '0')}`, amount: '100.00', dueDate: '2026-04-16',
        status: 'AVAILABLE' as const, displayStatus: 'ELIGIBLE' as const, termDays: 45, eligible: true, ineligibleReasons: [],
      })),
    };
    list.mockReturnValue(of(many));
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

  it('SeleccionarTodas_MarcaSoloLasElegiblesYDesmarcaLasDeLaPagina', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.selectVisible(true);
    expect([...page.selected()]).toEqual(['INV-001']);
    page.selectVisible(false);
    expect(page.selectedCount()).toBe(0);
  });

  it('PanelLateral_ApareceConUnaOMasElegidasYDesapareceAlQuitarlas', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('app-selection-panel .go')).toBeNull();
    expect(el.querySelector('app-credit-strip button')).toBeNull();
    fixture.componentInstance.toggle('INV-001');
    fixture.detectChanges();
    const fab = el.querySelector<HTMLButtonElement>('app-selection-panel .go')!;
    expect(fab.textContent).toContain('Simular (1)');
    expect(el.querySelector('app-selection-panel .total')!.textContent).toContain('$10,000.00');
    fixture.componentInstance.clearSelection();
    fixture.detectChanges();
    expect(el.querySelector('app-selection-panel .go')).toBeNull();
  });

  it('Panel_ListaLasElegidasConDatosDeLaApi_YQuitarUnaLaSacaDeLaSeleccion', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    fixture.componentInstance.toggle('INV-001');
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('app-selection-panel')!.textContent).toContain('INV-001');
    expect(el.querySelector('app-selection-panel')!.textContent).toContain('$10,000.00');
    el.querySelector<HTMLButtonElement>('app-selection-panel .x')!.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.isSelected('INV-001')).toBe(false);
    expect(fixture.componentInstance.selectedCount()).toBe(0);
    expect(el.querySelector('app-selection-panel .row')).toBeNull();
  });

  it('Seleccion_SeMantieneAlCambiarDePaginaYDeFiltro_YElPanelLaSigueMostrando', async () => {
    const other: InvoiceList = {
      ...invoices, page: 2, totalPages: 2,
      items: [{ ...invoices.items[0], id: 'INV-020', amount: '300.00' }],
    };
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.toggle('INV-001');
    list.mockReturnValue(of(other));
    page.go(2);
    page.toggle('INV-020');
    expect(page.picked().map((i) => i.id)).toEqual(['INV-001', 'INV-020']);
    page.setStatus('ELIGIBLE');
    expect(page.selectedCount()).toBe(2);
    expect(page.picked()[0].amount).toBe('10000.00');
  });

  it('Simular_EnviaSoloIdsUnaVezYGuardaLaCotizacion', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const page = fixture.componentInstance;
    page.toggle('INV-001');
    fixture.detectChanges();
    const first = page.simulate();
    const second = page.simulate();
    simulate$.next({ id: 'n-1', createdAt: '2026-03-02T10:00:00-05:00', expiresAt: '2026-03-02T10:15:00-05:00' } as Negotiation);
    simulate$.complete();
    await Promise.all([first, second]);
    expect(confirmSimulation).toHaveBeenCalledTimes(1);
    expect(confirmSimulation.mock.calls[0][0]).toBe(1);
    expect(simulate).toHaveBeenCalledTimes(1);
    expect(simulate.mock.calls[0][0]).toEqual(['INV-001']);
    expect(TestBed.inject(QuoteStore).load()?.quote.id).toBe('n-1');    expect(navigate).toHaveBeenCalledWith(['/provider/quote']);
  });

  it('Simular_SiCancelaLaVentana_NoLlamaALaApi', async () => {
    confirmSimulation.mockImplementation(() => Promise.resolve(false));
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    fixture.componentInstance.toggle('INV-001');
    await fixture.componentInstance.simulate();
    expect(simulate).not.toHaveBeenCalled();
    expect(fixture.componentInstance.simulating()).toBe(false);
  });

  it('CambiarSeleccion_CancelaLaPeticionVieja_YLaRespuestaViejaNoPisaALaActual', async () => {
    const first$ = new Subject<InvoiceSelectionSummary>();
    const second$ = new Subject<InvoiceSelectionSummary>();
    getSummary.mockReturnValueOnce(first$).mockReturnValueOnce(second$);
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.toggle('INV-001');
    await fixture.whenStable();
    expect(page.summaryLoading()).toBe(true);
    expect(first$.observed).toBe(true);
    page.toggle('INV-001');
    page.toggle('INV-001');
    await fixture.whenStable();
    expect(first$.observed).toBe(false);
    first$.next({ ...summary, totalAmount: '1.00' });
    expect(page.summary()).toBeNull();
    second$.next(summary);
    expect(page.summary()?.totalAmount).toBe('10000.00');
  });

  it('SimularEspera_ElResumenDeLaSeleccionActual_ElBotonEstaDeshabilitado', async () => {
    getSummary.mockReturnValue(new Subject<InvoiceSelectionSummary>());
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    fixture.componentInstance.toggle('INV-001');
    await fixture.whenStable();
    fixture.detectChanges();
    const go = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('app-selection-panel .go')!;
    expect(go.disabled).toBe(true);
  });

  it('ResumenConError_GuardaElEstadoDeErrorConCorrelationId', async () => {
    getSummary.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500, error: { error: { code: 'INTERNAL_ERROR', message: 'Falla', correlationId: 'c-1' } } })));
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    fixture.componentInstance.toggle('INV-001');
    await fixture.whenStable();
    expect(fixture.componentInstance.summaryState()?.status).toBe('error');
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

  it('Carga_SinParametrosEnUrl_PidePrimeraPaginaDe20', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    expect(list).toHaveBeenCalledWith({ status: null, page: 1, pageSize: 20 });
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Página 1 de 1 · 2 facturas');
  });

  it('Filtro_CambiarEstado_VuelveAPaginaUno', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.go(3);
    expect(list).toHaveBeenLastCalledWith({ status: null, page: 3, pageSize: 20 });
    page.setStatus('ELIGIBLE');
    expect(list).toHaveBeenLastCalledWith({ status: 'ELIGIBLE', page: 1, pageSize: 20 });
    page.go(2);
    page.setPageSize(50);
    expect(list).toHaveBeenLastCalledWith({ status: 'ELIGIBLE', page: 1, pageSize: 50 });
  });

  it('Url_ConFiltros_SeLeeAlCargarYSeEscribeAlCambiar', async () => {
    const route = TestBed.inject(ActivatedRoute);
    Object.defineProperty(route.snapshot, 'queryParamMap', { value: convertToParamMap({ status: 'RESERVED', eligible: 'true', page: '2', pageSize: '10' }) });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    expect(list).toHaveBeenCalledWith({ status: 'RESERVED', page: 2, pageSize: 10 });
    fixture.componentInstance.go(3);
    expect(navigate).toHaveBeenLastCalledWith([], expect.objectContaining({
      queryParams: { status: 'RESERVED', eligible: null, page: 3, pageSize: 10 }, replaceUrl: true,
    }));
  });

  it('VacioConFiltro_MuestraMensajeSegunElFiltro', async () => {
    list.mockReturnValue(of({ ...invoices, items: [], totalItems: 0, totalPages: 0 }));
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No tiene facturas.');
    fixture.componentInstance.setStatus('BLOCKED');
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No hay facturas con ese estado.');
  });

  it('Seleccion_CambiarDePagina_ConservaLoElegido', async () => {
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    const page = fixture.componentInstance;
    page.toggle('INV-001');
    list.mockReturnValue(of({ ...invoices, page: 2, items: [{ ...invoices.items[0], id: 'INV-050' }] }));
    page.go(2);
    expect(page.isSelected('INV-001')).toBe(true);
  });
});