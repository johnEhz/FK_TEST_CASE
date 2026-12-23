import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { API_BASE_URL } from '../api/api-config';
import { AuthService } from '../auth/auth.service';
import { BEARER_OVERRIDE } from '../services/bearer-override';
import { IDEMPOTENCY_INTENT } from '../services/idempotency-intent';
import { apiInterceptor } from './api-interceptor';
import { MissingIdempotencyIntentError } from './missing-idempotency-intent-error';

const BASE = 'http://api.test';

describe('apiInterceptor', () => {
  let http: HttpClient;
  let ctrl: HttpTestingController;
  let token: string | null;
  let logout: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    sessionStorage.clear();
    token = 'jwt-abc';
    logout = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: BASE },
        { provide: AuthService, useValue: { token: () => token, logout } },
      ],
    });
    http = TestBed.inject(HttpClient);
    ctrl = TestBed.inject(HttpTestingController);
  });

  afterEach(() => ctrl.verify());

  it('Get_ConSesion_AgregaAuthorizationYCorrelacionSinClave', () => {
    http.get(`${BASE}/api/v1/invoices`).subscribe();
    const req = ctrl.expectOne(`${BASE}/api/v1/invoices`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-abc');
    expect(req.request.headers.get('X-Correlation-Id')).toBeTruthy();
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    req.flush({});
  });

  it('Get_SinSesion_NoEnviaLaPeticion', () => {
    token = null;
    let status = 0;
    http.get(`${BASE}/api/v1/negotiations`).subscribe({ error: (e) => (status = e.status) });
    ctrl.expectNone(`${BASE}/api/v1/negotiations`);
    expect(status).toBe(401);
    expect(logout).not.toHaveBeenCalled();
  });

  it('Post_SinIntento_FallaSinEnviarNiInventarClave', () => {
    let error: unknown;
    http.post(`${BASE}/api/v1/negotiations/simulate`, {}).subscribe({ error: (e) => (error = e) });
    ctrl.expectNone(`${BASE}/api/v1/negotiations/simulate`);
    expect(error).toBeInstanceOf(MissingIdempotencyIntentError);
  });

  it('Post_IntentosDistintos_LlevanClavesDistintas', () => {
    const url = `${BASE}/api/v1/negotiations/simulate`;
    http.post(url, {}, { context: new HttpContext().set(IDEMPOTENCY_INTENT, 'simulate:A') }).subscribe();
    http.post(url, {}, { context: new HttpContext().set(IDEMPOTENCY_INTENT, 'simulate:B') }).subscribe();
    const [a, b] = ctrl.match(url);
    expect(a.request.headers.get('Idempotency-Key')).toBeTruthy();
    expect(a.request.headers.get('Idempotency-Key')).not.toBe(b.request.headers.get('Idempotency-Key'));
    a.flush({});
    b.flush({});
  });

  it('OrigenParecido_NoRecibeToken', () => {
    http.get('http://api.test.evil.example/api/v1/invoices').subscribe();
    const req = ctrl.expectOne('http://api.test.evil.example/api/v1/invoices');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush({});
  });

  it('Post_MismoIntento_ConservaLaMismaClaveEnReintentos', () => {
    const context = new HttpContext().set(IDEMPOTENCY_INTENT, 'confirm:neg-1');
    const url = `${BASE}/api/v1/negotiations/neg-1/confirm`;
    http.post(url, null, { context }).subscribe({ error: () => undefined });
    const first = ctrl.expectOne(url);
    const key = first.request.headers.get('Idempotency-Key');
    first.flush(null, { status: 0, statusText: 'Network error' });

    http.post(url, null, { context }).subscribe();
    const second = ctrl.expectOne(url);
    expect(second.request.headers.get('Idempotency-Key')).toBe(key);
    second.flush({});
  });

  it('Login_NoLlevaAuthorizationNiClave', () => {
    http.post(`${BASE}/api/v1/auth/login`, { email: 'x', password: 'y' }).subscribe();
    const req = ctrl.expectOne(`${BASE}/api/v1/auth/login`);
    expect(req.request.headers.has('Authorization')).toBe(false);
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    expect(req.request.headers.get('X-Correlation-Id')).toBeTruthy();
    req.flush({});
  });

  it('DemoUsers_SinSesion_PasaSinTokenNiClave', () => {
    token = null;
    http.get(`${BASE}/api/v1/auth/demo-users`).subscribe();
    const req = ctrl.expectOne(`${BASE}/api/v1/auth/demo-users`);
    expect(req.request.headers.has('Authorization')).toBe(false);
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    req.flush({});
  });

  it('SwitchRole_LlevaTokenSinClaveYSinSesionNoSale', () => {
    http.post(`${BASE}/api/v1/auth/switch-role`, { role: 'OPERATOR' }).subscribe();
    const req = ctrl.expectOne(`${BASE}/api/v1/auth/switch-role`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-abc');
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    req.flush({});
    token = null;
    http.post(`${BASE}/api/v1/auth/switch-role`, { role: 'OPERATOR' }).subscribe({ error: () => undefined });
    ctrl.expectNone(`${BASE}/api/v1/auth/switch-role`);
  });

  it('SelectionSummary_PostDeSoloLectura_LlevaTokenYNoAgregaIdempotencyKey', () => {
    http.post(`${BASE}/api/v1/invoices/selection-summary`, { invoiceIds: ['INV-001'] }).subscribe();
    const req = ctrl.expectOne(`${BASE}/api/v1/invoices/selection-summary`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-abc');
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    req.flush({});
  });
  it('SwitchRole_ConCredencialEnMemoria_SinSesion_LlevaEsaCredencialSinClave_YUn401NoCierraSesion', () => {
    token = null;
    http.post(`${BASE}/api/v1/auth/switch-role`, { role: 'OPERATOR' }, { context: new HttpContext().set(BEARER_OVERRIDE, 'jwt-memoria') }).subscribe({ error: () => undefined });
    const req = ctrl.expectOne(`${BASE}/api/v1/auth/switch-role`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-memoria');
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    req.flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(logout).not.toHaveBeenCalled();
  });

  it('UrlAjena_NoAgregaCabeceras', () => {
    http.get('https://otro.test/recurso').subscribe();
    const req = ctrl.expectOne('https://otro.test/recurso');
    expect(req.request.headers.has('Authorization')).toBe(false);
    expect(req.request.headers.has('X-Correlation-Id')).toBe(false);
    req.flush({});
  });

  it('Respuesta401_ConToken_CierraSesion', () => {
    http.get(`${BASE}/api/v1/credit`).subscribe({ error: () => undefined });
    ctrl.expectOne(`${BASE}/api/v1/credit`).flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(logout).toHaveBeenCalledTimes(1);
  });

});
