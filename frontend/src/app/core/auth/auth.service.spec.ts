import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';

import { LoginResponse } from '../api/models';
import { BEARER_OVERRIDE } from '../services/bearer-override';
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
  activeRole: 'SUPPLIER',
  roles: ['SUPPLIER', 'OPERATOR'],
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

  it('Authenticate_NoGuardaSesionNiToken_HastaQueSeLlameStart', () => {
    const auth = TestBed.inject(AuthService);
    let r: LoginResponse | undefined;
    auth.authenticate('mixto@demo.test', 'x').subscribe((v) => (r = v));
    expect(r).toBeDefined();
    expect(auth.session()).toBeNull();
    expect(auth.isAuthenticated()).toBe(false);
    expect(sessionStorage.getItem('pp.session')).toBeNull();
    auth.start(r!, 'mixto@demo.test');
    expect(auth.role()).toBe('SUPPLIER');
    expect(sessionStorage.getItem('pp.session')).not.toBeNull();
  });

  it('SwitchRoleWith_UsaLaCredencialEnMemoria_SinGuardarSesionNiLogin', () => {
    const auth = TestBed.inject(AuthService);
    post.mockClear();
    auth.switchRoleWith('jwt-memoria', 'OPERATOR').subscribe();
    expect(post).toHaveBeenCalledTimes(1);
    const [url, body, options] = post.mock.calls[0] as [string, unknown, { context: { get: (t: unknown) => unknown } }];
    expect(url).toBe('http://localhost:5080/api/v1/auth/switch-role');
    expect(body).toEqual({ role: 'OPERATOR' });
    expect(options.context.get(BEARER_OVERRIDE)).toBe('jwt-memoria');
    expect(auth.session()).toBeNull();
    expect(sessionStorage.getItem('pp.session')).toBeNull();
  });

  it('Login_ConRol_EnviaRolYGuardaRolesYRolActivo', () => {
    const auth = TestBed.inject(AuthService);
    auth.login('mixto@demo.test', 'x', 'OPERATOR').subscribe();
    expect(post).toHaveBeenLastCalledWith('http://localhost:5080/api/v1/auth/login', { email: 'mixto@demo.test', password: 'x', role: 'OPERATOR' });
    expect(auth.session()?.roles).toEqual(['SUPPLIER', 'OPERATOR']);
    expect(auth.role()).toBe('SUPPLIER'); // el rol activo es el que devuelve el backend (activeRole)
  });

  it('SwitchRole_EnviaRolGuardaTokenNuevoYLimpiaEstadoDeLaVistaAnterior', () => {
    const auth = TestBed.inject(AuthService);
    auth.login('mixto@demo.test', 'x').subscribe();
    TestBed.inject(IdempotencyKeyStore).keyFor('confirm:n-1');
    sessionStorage.setItem('pp.quote', '{}');
    post.mockReturnValueOnce(of({ data: { ...response, accessToken: fakeJwt(ISSUED + 1), activeRole: 'OPERATOR' }, meta: { correlationId: 'c2' } }));

    auth.switchRole('OPERATOR').subscribe();

    expect(post).toHaveBeenLastCalledWith('http://localhost:5080/api/v1/auth/switch-role', { role: 'OPERATOR' });
    expect(auth.role()).toBe('OPERATOR');
    expect(auth.session()?.email).toBe('mixto@demo.test');
    expect(auth.token()).not.toBe(response.accessToken);
    expect(sessionStorage.getItem('pp.idem.confirm:n-1')).toBeNull();
    expect(sessionStorage.getItem('pp.quote')).toBeNull();
  });

  it('SesionGuardadaSinRoles_SeLeeComoUnSoloRol', () => {
    sessionStorage.setItem('pp.session', JSON.stringify({ accessToken: 't', expiresAt: 'x', deadlineMs: Date.now() + 1000, role: 'OPERATOR', userId: 'u', supplierId: null, email: 'o@demo.test' }));
    expect(TestBed.inject(AuthService).session()?.roles).toEqual(['OPERATOR']);
  });

  it('sessionDeadline_UsaLaDuracionDelBackendNoSuReloj', () => {
    expect(sessionDeadline(response, 1_000)).toBe(1_000 + 3_600_000);
  });

  it('Logout_LimpiaSesionClavesYCotizacion', () => {
    const auth = TestBed.inject(AuthService);
    auth.login('proveedor1@demo.test', 'x').subscribe();
    TestBed.inject(IdempotencyKeyStore).keyFor('confirm:n-1');
    sessionStorage.setItem('pp.quote', '{}');
    sessionStorage.setItem('pp.email', 'proveedor1@demo.test');
    localStorage.setItem('pp.theme', 'dark');
    sessionStorage.setItem('otra.cosa', 'se queda');
    expect(sessionStorage.getItem('pp.session')).not.toBeNull();

    auth.logout();

    expect(sessionStorage.getItem('pp.session')).toBeNull();
    expect(sessionStorage.getItem('pp.idem.confirm:n-1')).toBeNull();
    expect(sessionStorage.getItem('pp.quote')).toBeNull();
    expect(sessionStorage.getItem('pp.email')).toBeNull();
    expect(localStorage.getItem('pp.theme')).toBe('dark'); // el tema no es dato de sesión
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
