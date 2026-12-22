import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { API_BASE_URL } from '../../../../core/api/api-config';
import { NegotiationDetail, NegotiationStatus, Role } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { apiInterceptor } from '../../../../core/interceptors/api-interceptor';
import { NegotiationDetailPage } from './negotiation-detail-page';
import { POLL_INTERVAL_MS } from './poll-interval';

const BASE = 'http://api.test';
const ID = '3f9c2b7a-5d0e-4c11-9a52-1b7e6f0d8a44';
const URL = `${BASE}/api/v1/negotiations/${ID}`;
const env = <T>(data: T) => ({ data, meta: { correlationId: 'corr-ok' } });

function detail(status: NegotiationStatus, extra: Partial<NegotiationDetail> = {}): NegotiationDetail {
  return {
    id: ID,
    status,
    supplierId: 'S-001',
    valueDate: '2026-03-02',
    createdAt: '2026-03-02T10:00:00-05:00',
    expiresAt: '2026-03-02T10:15:00-05:00',
    confirmedAt: '2026-03-02T10:01:00-05:00',
    items: [
      { invoiceId: 'INV-004', amount: '200.00', termDays: 10, annualRate: '0.0900', discount: '0.50', commission: '2.00', net: '197.50' },
    ],
    totals: { amount: '200.00', discount: '0.50', commission: '2.00', net: '197.50' },
    paymentReference: 'PAY-x',
    disbursementCycle: 1,
    paymentUnconfirmed: false, creditImpact: null,
    timeline: [
      { sequence: 1, occurredAt: '2026-03-02T10:01:00-05:00', type: 'STATE_CHANGE', fromStatus: 'QUOTED', toStatus: 'CONFIRMED', actor: 'SUPPLIER:u1', correlationId: 'c1', note: 'Confirmada' },
    ],
    ...extra,
  };
}

describe('NegotiationDetailPage', () => {
  let ctrl: HttpTestingController;

  function setup(role: Role): ComponentFixture<NegotiationDetailPage> {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [NegotiationDetailPage],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: BASE },
        { provide: AuthService, useValue: { token: () => 'jwt', logout: () => undefined, role: () => role } },
      ],
    });
    ctrl = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(NegotiationDetailPage);
    fixture.componentRef.setInput('id', ID);
    fixture.detectChanges();
    return fixture;
  }

  const text = (f: ComponentFixture<NegotiationDetailPage>) => (f.nativeElement as HTMLElement).textContent ?? '';
  const buttons = (f: ComponentFixture<NegotiationDetailPage>) =>
    Array.from((f.nativeElement as HTMLElement).querySelectorAll('button')).map((b) => b.textContent?.trim());

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('Sondeo_ActualizaElEstadoYSeDetieneEnEstadoFinal', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne(URL).flush(env(detail('DISBURSING')));
    f.detectChanges();
    expect(text(f)).toContain('Desembolsando');
    expect(text(f)).toContain('Cambio de estado');
    expect(text(f)).toContain('se actualiza sola');

    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    ctrl.expectOne(URL).flush(env(detail('DISBURSED')));
    f.detectChanges();
    expect(text(f)).toContain('Desembolsada');

    vi.advanceTimersByTime(POLL_INTERVAL_MS * 5);
    ctrl.expectNone(URL);
    expect(text(f)).not.toContain('se actualiza sola');
    ctrl.verify();
  });

  it('SalirDeLaVista_DetieneElSondeo', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne(URL).flush(env(detail('CONFIRMED')));
    f.destroy();
    vi.advanceTimersByTime(POLL_INTERVAL_MS * 3);
    ctrl.expectNone(URL);
    ctrl.verify();
  });

  it('ErrorDeCarga_MuestraMensajeYCorrelacionYDetieneElSondeo', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne(URL).flush({ code: 'NOT_FOUND', message: 'No existe.', correlationId: 'corr-7' }, { status: 404, statusText: 'Not Found' });
    f.detectChanges();
    expect(text(f)).toContain('No existe.');
    expect(text(f)).toContain('corr-7');
    vi.advanceTimersByTime(POLL_INTERVAL_MS * 2);
    ctrl.expectNone(URL);
  });

  it('Cancelar_ConDobleClic_EnviaUnaSolicitudYReusaLaClaveEnElReintento', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne(URL).flush(env(detail('CONFIRMED')));
    f.detectChanges();
    expect(buttons(f)).toContain('Cancelar negociación');
    expect(buttons(f)).not.toContain('Reintentar desembolso');

    const page = f.componentInstance;
    page.ask('cancel');
    page.run();
    page.run();
    f.detectChanges();
    const reqs = ctrl.match(`${URL}/cancel`);
    expect(reqs.length).toBe(1);
    expect(reqs[0].request.body).toBeNull();
    const key = reqs[0].request.headers.get('Idempotency-Key');
    expect(key).toBeTruthy();
    reqs[0].error(new ProgressEvent('error'), { status: 0, statusText: 'Network error' });
    f.detectChanges();
    expect(text(f)).toContain('No se pudo contactar al servidor');

    page.run();
    const second = ctrl.expectOne(`${URL}/cancel`);
    expect(second.request.headers.get('Idempotency-Key')).toBe(key);
    second.flush(env(detail('CANCELLED')));
    ctrl.expectOne(URL).flush(env(detail('CANCELLED')));
    f.detectChanges();
    expect(text(f)).toContain('Negociación cancelada.');
    expect(text(f)).toContain('Cancelada');
  });

  it('Operador_VeReintentarYCerrarSoloEnDisbursementFailedConConfirmacion', () => {
    const f = setup('OPERATOR');
    ctrl.expectOne(URL).flush(env(detail('DISBURSEMENT_FAILED', { paymentUnconfirmed: true })));
    f.detectChanges();
    expect(buttons(f)).toContain('Reintentar desembolso');
    expect(buttons(f)).toContain('Cerrar negociación');
    expect(buttons(f)).not.toContain('Cancelar negociación');
    expect(text(f)).toContain('Pago sin confirmar');

    f.componentInstance.ask('retry');
    f.detectChanges();
    ctrl.expectNone(`${URL}/retry`); // nada se envía hasta confirmar
    expect(text(f)).toContain('¿Reintentar el desembolso?');
    f.componentInstance.run();
    const req = ctrl.expectOne(`${URL}/retry`);
    expect(req.request.headers.get('Idempotency-Key')).toBeTruthy();
    req.flush(env(detail('DISBURSING', { disbursementCycle: 2 })));
    ctrl.expectOne(URL).flush(env(detail('DISBURSING', { disbursementCycle: 2 })));
  });

  it('Proveedor_NoVeAccionesDeOperador', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne(URL).flush(env(detail('DISBURSEMENT_FAILED')));
    f.detectChanges();
    expect(buttons(f)).not.toContain('Reintentar desembolso');
    expect(buttons(f)).not.toContain('Cerrar negociación');
  });

  it('ErrorDeCierre_MuestraMotivoDelBackendYRefrescaElDetalle', () => {
    const f = setup('OPERATOR');
    ctrl.expectOne(URL).flush(env(detail('DISBURSEMENT_FAILED')));
    f.componentInstance.ask('close');
    f.componentInstance.run();
    ctrl.expectOne(`${URL}/close`).flush(
      { code: 'TRANSITION_NOT_ALLOWED', message: 'El pago ya se aplicó.', correlationId: 'corr-8', context: { reason: 'PAYMENT_APPLIED' } },
      { status: 409, statusText: 'Conflict' },
    );
    ctrl.expectOne(URL).flush(env(detail('DISBURSEMENT_FAILED')));
    f.detectChanges();
    expect(text(f)).toContain('El pago ya se aplicó.');
    expect(text(f)).toContain('corr-8');
  });
});
