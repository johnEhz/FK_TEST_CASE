import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';

import { LoginResponse } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { EMAIL_KEY } from '../../../../core/auth/remembered-email.store';
import { DialogService } from '../../../../core/ui/dialog.service';
import { BAD_CREDENTIALS, Login } from './login';

const one: LoginResponse = { accessToken: 't', tokenType: 'Bearer', expiresAt: 'x', activeRole: 'SUPPLIER', roles: ['SUPPLIER'], userId: 'u', supplierId: 'S-001' };
const many: LoginResponse = { ...one, roles: ['SUPPLIER', 'OPERATOR'] };

describe('Login', () => {
  const login = vi.fn();
const start = vi.fn();
  const switchRoleWith = vi.fn();
  const chooseRole = vi.fn();
  const error = vi.fn();
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    sessionStorage.clear();
    login.mockReset();
    start.mockReset();
    switchRoleWith.mockReset();
    chooseRole.mockReset();
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { authenticate: login, start, switchRoleWith, homeFor: (r: string) => (r === 'SUPPLIER' ? '/provider/invoices' : '/operation/negotiations') } },
        { provide: DialogService, useValue: { chooseRole, error } },
      ],
    });
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  const creds = (remember: boolean) => ({ email: 'a@demo.test', password: 'x', remember });
  const flush = () => new Promise((r) => setTimeout(r));

  it('UnRol_EntraDirectoSinVentana', async () => {
    login.mockReturnValue(of(one));
    TestBed.createComponent(Login).componentInstance.submit(creds(false));
    await flush();
    expect(login).toHaveBeenCalledWith('a@demo.test', 'x');
    expect(chooseRole).not.toHaveBeenCalled();
    expect(start).toHaveBeenCalledWith(one, 'a@demo.test');
    expect(navigate).toHaveBeenCalledWith('/provider/invoices');
  });

  it('VariosRoles_ElegirElActivo_GuardaLaSesionDelPrimerIngreso', async () => {
    login.mockReturnValue(of(many));
    chooseRole.mockResolvedValue('SUPPLIER');
    TestBed.createComponent(Login).componentInstance.submit(creds(false));
    await flush();
    expect(chooseRole).toHaveBeenCalledWith(['SUPPLIER', 'OPERATOR'], 'SUPPLIER');
    expect(login).toHaveBeenCalledTimes(1);
    expect(start).toHaveBeenCalledWith(many, 'a@demo.test');
    expect(navigate).toHaveBeenCalledWith('/provider/invoices');
  });

  it('VariosRoles_ElegirOtro_IngresaConEseRolYVaAlInicioDelRol', async () => {
    const operator = { ...many, activeRole: 'OPERATOR' as const };
    login.mockReturnValue(of(many));
    switchRoleWith.mockReturnValue(of(operator));
    chooseRole.mockResolvedValue('OPERATOR');
    TestBed.createComponent(Login).componentInstance.submit(creds(false));
    await flush();
    expect(login).toHaveBeenCalledTimes(1);
    expect(switchRoleWith).toHaveBeenCalledWith(many.accessToken, 'OPERATOR');
    expect(start).toHaveBeenCalledTimes(1);
    expect(start).toHaveBeenCalledWith(operator, 'a@demo.test');
    expect(navigate).toHaveBeenCalledWith('/operation/negotiations');
  });

  it('VariosRoles_CancelarCerrarOEscape_NoGuardaSesionNiNavega', async () => {
    login.mockReturnValue(of(many));
    chooseRole.mockResolvedValue(null);
    const page = TestBed.createComponent(Login).componentInstance;
    page.submit(creds(false));
    await flush();
    expect(start).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect(page.loading()).toBe(false);
    expect(page.error()?.message).toBe('Elija un rol para continuar.');
  });

  it('VariosRoles_FallaElIngresoConElRolElegido_NoGuardaSesionNiNavega', async () => {
    login.mockReturnValue(of(many));
    switchRoleWith.mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 403, error: { code: 'ROLE_NOT_ASSIGNED', message: 'No tiene ese rol.', correlationId: 'c-9' } })),
    );
    chooseRole.mockResolvedValue('OPERATOR');
    const page = TestBed.createComponent(Login).componentInstance;
    page.submit(creds(false));
    await flush();
    expect(start).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect(page.error()?.code).toBe('ROLE_NOT_ASSIGNED');
  });
  it('Recordar_Marcada_GuardaSoloElCorreoEnPpEmail', async () => {
    login.mockReturnValue(of(one));
    TestBed.createComponent(Login).componentInstance.submit(creds(true));
    await flush();
    expect(sessionStorage.getItem(EMAIL_KEY)).toBe('a@demo.test');
    expect(JSON.stringify({ ...sessionStorage })).not.toContain('"x"');
  });

  it('Recordar_Desmarcada_BorraElCorreoGuardado', async () => {
    sessionStorage.setItem(EMAIL_KEY, 'a@demo.test');
    login.mockReturnValue(of(one));
    TestBed.createComponent(Login).componentInstance.submit(creds(false));
    await flush();
    expect(sessionStorage.getItem(EMAIL_KEY)).toBeNull();
  });

  it('Desmarcar_BorraElCorreoAlInstante', () => {
    sessionStorage.setItem(EMAIL_KEY, 'a@demo.test');
    const page = TestBed.createComponent(Login).componentInstance;
    page.onRemember(true);
    expect(sessionStorage.getItem(EMAIL_KEY)).toBe('a@demo.test');
    page.onRemember(false);
    expect(sessionStorage.getItem(EMAIL_KEY)).toBeNull();
  });

  it('Error401_MuestraSiempreElMismoMensaje', () => {
    login.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 401, error: { code: 'UNAUTHENTICATED', message: 'otro texto', correlationId: 'c-1' } })));
    const page = TestBed.createComponent(Login).componentInstance;
    page.submit(creds(false));
    expect(page.error()?.message).toBe(BAD_CREDENTIALS);
    expect(page.error()?.correlationId).toBe('c-1');
    expect(page.loading()).toBe(false);
  });

  it('Error429_MuestraEsperaConRetryAfterYBloqueaReintento', () => {
    vi.useFakeTimers();
    try {
      login.mockReturnValue(
        throwError(() => new HttpErrorResponse({
          status: 429, headers: new HttpHeaders({ 'Retry-After': '30' }),
          error: { code: 'TOO_MANY_ATTEMPTS', message: 'x', correlationId: 'c-2' },
        })),
      );
      const page = TestBed.createComponent(Login).componentInstance;
      page.submit(creds(false));
      expect(page.error()?.message).toContain('Demasiados intentos, espera un momento.');
      expect(page.error()?.message).toContain('30 s');
      expect(page.waitSeconds()).toBe(30);
      page.submit(creds(false));
      expect(login).toHaveBeenCalledTimes(1);
      vi.advanceTimersByTime(30_000);
      expect(page.waitSeconds()).toBe(0);
    } finally {
      vi.useRealTimers();
    }
  });
});
