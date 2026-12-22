import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';

import { LoginResponse } from '../api/models';
import { IdempotencyKeyStore } from '../services/idempotency-key.store';
import { AuthService } from './auth.service';
import { sessionDeadline } from './session-deadline';

/** JWT sin firma válida: solo importa el `iat` del payload (reloj de negocio). */
function fakeJwt(iatSeconds: number): string {
  const b64 = (o: object) => btoa(JSON.stringify(o)).replace(/=+$/, '');
  return `${b64({ alg: 'HS256' })}.${b64({ iat: iatSeconds, exp: iatSeconds + 3600 })}.firma`;
}

const ISSUED = Date.parse('2026-03-02T10:00:00-05:00') / 1000;
const response: LoginResponse = {
  accessToken: fakeJwt(ISSUED),
  tokenType: 'Bearer',
  expiresAt: '2026-03-02T11:00:00-05:00',
  role: 'SUPPLIER',
  userId: 'U-001',
  supplierId: 'S-001',
};

describe('AuthService', () => {
  const post = vi.fn((..._args: unknown[]) => of({ data: response, meta: { correlationId: 'corr-ok' } }));
  beforeEach(() => {
    sessionStorage.clear();
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-12-21T20:00:00-05:00')); // navegador lejos del reloj de negocio
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: HttpClient, useValue: { post } }],
    });
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => vi.useRealTimers());

  it('Login_EnviaCredencialesALaRutaDelContrato', () => {
    TestBed.inject(AuthService).login('proveedor1@demo.test', 'x').subscribe();
    expect(post).toHaveBeenCalledWith('http://localhost:5080/api/v1/auth/login', { email: 'proveedor1@demo.test', password: 'x' });
  });

  it('sessionDeadline_UsaLaDuracionDelBackendNoSuReloj', () => {
    expect(sessionDeadline(response, 1_000)).toBe(1_000 + 3_600_000);
  });

  it('Logout_LimpiaSesionClavesYCotizacion', () => {
    const auth = TestBed.inject(AuthService);
    auth.login('proveedor1@demo.test', 'x').subscribe();
    TestBed.inject(IdempotencyKeyStore).keyFor('confirm:n-1');
    sessionStorage.setItem('pp.quote', '{}');
    sessionStorage.setItem('otra.cosa', 'se queda');
    expect(sessionStorage.getItem('pp.session')).not.toBeNull();

    auth.logout();

    expect(sessionStorage.getItem('pp.session')).toBeNull();
    expect(sessionStorage.getItem('pp.idem.confirm:n-1')).toBeNull();
    expect(sessionStorage.getItem('pp.quote')).toBeNull();
    expect(sessionStorage.getItem('otra.cosa')).toBe('se queda');
    expect(auth.isAuthenticated()).toBe(false);
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/login']);
  });

  it('AlVencer_CierraSesionYVuelveAlIngreso', () => {
    const auth = TestBed.inject(AuthService);
    auth.login('proveedor1@demo.test', 'x').subscribe();
    expect(auth.isAuthenticated()).toBe(true);
    expect(auth.token()).toBe(response.accessToken);

    vi.advanceTimersByTime(3_600_000);

    expect(auth.isAuthenticated()).toBe(false);
    expect(auth.token()).toBeNull();
    expect(sessionStorage.getItem('pp.session')).toBeNull();
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/login']);
  });

  it('SesionGuardadaVencida_NoSeRestaura', () => {
    sessionStorage.setItem('pp.session', JSON.stringify({ ...response, deadlineMs: Date.now() - 1, email: 'x' }));
    const auth = TestBed.inject(AuthService);
    expect(auth.isAuthenticated()).toBe(false);
    expect(sessionStorage.getItem('pp.session')).toBeNull();
  });
});
