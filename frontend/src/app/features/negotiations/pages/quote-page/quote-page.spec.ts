import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { API_BASE_URL } from '../../../../core/api/api-config';
import { Negotiation } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { apiInterceptor } from '../../../../core/interceptors/api-interceptor';
import { DialogService } from '../../../../core/ui/dialog.service';
import { QuoteStore } from '../../../../core/services/quote.store';
import { QuotePage } from './quote-page';

const BASE = 'http://api.test';
const ID = '3f9c2b7a-5d0e-4c11-9a52-1b7e6f0d8a44';
const CONFIRM_URL = `${BASE}/api/v1/negotiations/${ID}/confirm`;

// Ejemplo del contrato (docs/api/README.md, ES-01).
const quote: Negotiation = {
  id: ID,
  status: 'QUOTED',
  supplierId: 'S-001',
  valueDate: '2026-03-02',
  createdAt: '2026-03-02T10:00:00-05:00',
  expiresAt: '2026-03-02T10:15:00-05:00',
  confirmedAt: null,
  items: [
    { invoiceId: 'INV-001', amount: '10000.00', termDays: 45, annualRate: '0.1050', discount: '131.25', commission: '50.00', net: '9818.75' },
    { invoiceId: 'INV-002', amount: '2500.50', termDays: 30, annualRate: '0.0900', discount: '18.75', commission: '12.50', net: '2469.25' },
    { invoiceId: 'INV-004', amount: '200.00', termDays: 10, annualRate: '0.0900', discount: '0.50', commission: '2.00', net: '197.50' },
  ],
  totals: { amount: '12700.50', discount: '150.50', commission: '64.50', net: '12485.50' },
  paymentReference: null,
  disbursementCycle: 0,
  paymentUnconfirmed: false, creditImpact: null,
};

const env = <T>(data: T) => ({ data, meta: { correlationId: 'corr-ok' } });

describe('QuotePage', () => {
  let ctrl: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [QuotePage],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: BASE },
        { provide: DialogService, useValue: { confirmNegotiation: () => Promise.resolve(true), success: vi.fn(), error: vi.fn() } },
        { provide: AuthService, useValue: { token: () => 'jwt', logout: () => undefined } },
      ],
    });
    ctrl = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  function create(): ComponentFixture<QuotePage> {
    const fixture = TestBed.createComponent(QuotePage);
    fixture.detectChanges();
    ctrl.match(`${BASE}/api/v1/credit`).forEach((r) => r.flush(env({ view: 'SUPPLIER', payerLimit: '50000.00', payerAvailable: '50000.00', supplier: { supplierId: 'S-001', reserved: '0.00', used: '0.00' } })));
    return fixture;
  }

  function text(f: ComponentFixture<QuotePage>): string {
    return (f.nativeElement as HTMLElement).textContent ?? '';
  }

  it('Desglose_MuestraValoresDelBackendSinRecalcular', async () => {
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f = create();
    const t = text(f);
    expect(t).toContain('$9,818.75');
    expect(t).toContain('$12,485.50');
    expect(t).toContain('10.50%');
    ctrl.verify();
  });

  it('DobleClic_EnviaUnaSolaConfirmacion', async () => {
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f = create();
    await Promise.all([f.componentInstance.confirm(), f.componentInstance.confirm()]);
    f.detectChanges();
    const btn = (f.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.actions button');
    expect(btn?.disabled).toBe(true);
    const reqs = ctrl.match(CONFIRM_URL);
    expect(reqs.length).toBe(1);
    expect(reqs[0].request.body).toBeNull();
    reqs[0].flush(env({ ...quote, status: 'CONFIRMED', paymentReference: 'PAY-x', disbursementCycle: 1 }));
  });

  it('ReintentoTrasFallaDeRedYRecarga_ReusaLaMismaClave', async () => {
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f1 = create();
    await f1.componentInstance.confirm();
    const first: TestRequest = ctrl.expectOne(CONFIRM_URL);
    const key = first.request.headers.get('Idempotency-Key');
    expect(key).toBeTruthy();
    first.error(new ProgressEvent('error'), { status: 0, statusText: 'Network error' });
    f1.detectChanges();
    expect(text(f1)).toContain('No se pudo contactar al servidor');

    // Reintento en la misma vista.
    await f1.componentInstance.confirm();
    const second = ctrl.expectOne(CONFIRM_URL);
    expect(second.request.headers.get('Idempotency-Key')).toBe(key);
    second.error(new ProgressEvent('error'), { status: 0, statusText: 'Network error' });
    f1.destroy();

    // Recarga: una vista nueva lee la cotización y la clave de sessionStorage.
    const f2 = create();
    await f2.componentInstance.confirm();
    const third = ctrl.expectOne(CONFIRM_URL);
    expect(third.request.headers.get('Idempotency-Key')).toBe(key);
    third.flush(env({ ...quote, status: 'CONFIRMED' }));
    f2.detectChanges();
    expect(text(f2)).toContain('Negociación confirmada');
  });

  it('RechazoDeCupo_ElSiguienteClicUsaClaveNuevaYMuestraElMensaje', async () => {
    const dialogs = TestBed.inject(DialogService);
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f = create();
    await f.componentInstance.confirm();
    const first = ctrl.expectOne(CONFIRM_URL);
    const key = first.request.headers.get('Idempotency-Key');
    first.flush(
      { code: 'INSUFFICIENT_CREDIT', message: 'Cupo insuficiente.', correlationId: 'corr-c' },
      { status: 409, statusText: 'Conflict' },
    );
    ctrl.match(`${BASE}/api/v1/credit`).forEach((r) => r.flush(env({ view: 'SUPPLIER', payerLimit: '1', payerAvailable: '1', supplier: { supplierId: 'S-001', reserved: '0', used: '0' } })));
    expect(dialogs.error).toHaveBeenCalled();

    await f.componentInstance.confirm();
    const second = ctrl.expectOne(CONFIRM_URL);
    expect(second.request.headers.get('Idempotency-Key')).toBeTruthy();
    expect(second.request.headers.get('Idempotency-Key')).not.toBe(key);
    second.flush(env({ ...quote, status: 'CONFIRMED' }));
  });

  it('Error5xx_ElReintentoConservaLaMismaClave', async () => {
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f = create();
    await f.componentInstance.confirm();
    const first = ctrl.expectOne(CONFIRM_URL);
    const key = first.request.headers.get('Idempotency-Key');
    first.flush({ code: 'INTERNAL_ERROR', message: 'Error interno.', correlationId: 'corr-5' }, { status: 503, statusText: 'Unavailable' });
    ctrl.match(`${BASE}/api/v1/credit`).forEach((r) => r.flush(env({ view: 'SUPPLIER', payerLimit: '1', payerAvailable: '1', supplier: { supplierId: 'S-001', reserved: '0', used: '0' } })));

    await f.componentInstance.confirm();
    const second = ctrl.expectOne(CONFIRM_URL);
    expect(second.request.headers.get('Idempotency-Key')).toBe(key);
    second.flush(env({ ...quote, status: 'CONFIRMED' }));
  });

  it('CuentaRegresiva_DisminuyeYAlVencerPideSimularDeNuevo', async () => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-12-21T20:00:00-05:00')); // reloj del navegador distinto del de negocio
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f = create();
    expect(text(f)).toContain('15:00');

    vi.advanceTimersByTime(61_000);
    f.detectChanges();
    expect(text(f)).toContain('13:59');

    vi.advanceTimersByTime(14 * 60_000);
    f.detectChanges();
    expect(f.componentInstance.expired()).toBe(true);
    expect(text(f)).toContain('Cotización vencida');
    expect(text(f)).toContain('Simular de nuevo');
    await f.componentInstance.confirm();
    ctrl.expectNone(CONFIRM_URL);
    f.destroy();
  });

  it('QuoteExpiredDelBackend_MuestraMensajeYCorrelacionYPideSimular', async () => {
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f = create();
    await f.componentInstance.confirm();
    ctrl.expectOne(CONFIRM_URL).flush(
      { code: 'QUOTE_EXPIRED', message: 'La cotización venció.', correlationId: 'corr-123' },
      { status: 409, statusText: 'Conflict' },
    );
    ctrl.match(`${BASE}/api/v1/credit`).forEach((r) => r.flush(env({ view: 'SUPPLIER', payerLimit: '1', payerAvailable: '1', supplier: { supplierId: 'S-001', reserved: '0', used: '0' } })));
    f.detectChanges();
    const live = (f.nativeElement as HTMLElement).querySelector('[aria-live="polite"]');
    expect(live?.textContent).toContain('La cotización venció.');
    expect(live?.textContent).toContain('corr-123');
    expect(text(f)).toContain('Simular de nuevo');
  });

  it('NoElegibleAlConfirmar_MuestraMotivoPorFactura', async () => {
    TestBed.inject(QuoteStore).save(quote, Date.now());
    const f = create();
    await f.componentInstance.confirm();
    ctrl.expectOne(CONFIRM_URL).flush(
      {
        code: 'INVOICES_NOT_ELIGIBLE',
        message: 'Una o más facturas no son elegibles.',
        correlationId: 'corr-9',
        invoices: [{ invoiceId: 'INV-002', code: 'IN_ACTIVE_NEGOTIATION', message: 'La factura está en otra negociación.' }],
      },
      { status: 422, statusText: 'Unprocessable Entity' },
    );
    ctrl.match(`${BASE}/api/v1/credit`).forEach((r) => r.flush(env({ view: 'SUPPLIER', payerLimit: '1', payerAvailable: '1', supplier: { supplierId: 'S-001', reserved: '0', used: '0' } })));
    f.detectChanges();
    expect(text(f)).toContain('INV-002');
    expect(text(f)).toContain('La factura está en otra negociación.');
  });
});
