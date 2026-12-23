import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';

import { Role } from '../api/models';
import { authGuard } from './auth-guard';
import { homeForRole } from '../auth/role-routes';
import { guestGuard } from './guest-guard';
import { AuthService } from '../auth/auth.service';

describe('authGuard y guestGuard', () => {
  let role: Role | null;

  beforeEach(() => {
    role = null;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            role: () => role,
            isAuthenticated: () => role !== null,
            homeFor: homeForRole,
          },
        },
      ],
    });
  });

  function runAuth(roles?: Role[]): boolean | UrlTree {
    const route = { data: roles ? { roles } : {} } as unknown as ActivatedRouteSnapshot;
    return TestBed.runInInjectionContext(() => authGuard(route, {} as RouterStateSnapshot)) as boolean | UrlTree;
  }

  function url(result: boolean | UrlTree): string {
    return result instanceof UrlTree ? TestBed.inject(Router).serializeUrl(result) : String(result);
  }

  it('SinSesion_RedirigeALogin', () => {
    expect(url(runAuth(['SUPPLIER']))).toBe('/login');
  });

  it('RolPermitido_Permite', () => {
    role = 'SUPPLIER';
    expect(runAuth(['SUPPLIER'])).toBe(true);
  });

  it('RolNoPermitido_RedirigeASuInicio', () => {
    role = 'OPERATOR';
    expect(url(runAuth(['SUPPLIER']))).toBe('/operation/negotiations');
  });

  it('GuestConSesion_RedirigeASuInicio', () => {
    role = 'SUPPLIER';
    const r = TestBed.runInInjectionContext(() =>
      guestGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    ) as boolean | UrlTree;
    expect(url(r)).toBe('/provider/invoices');
  });

  it('GuestSinSesion_Permite', () => {
    const r = TestBed.runInInjectionContext(() =>
      guestGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );
    expect(r).toBe(true);
  });
});
