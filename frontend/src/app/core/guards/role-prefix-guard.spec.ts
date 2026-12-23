import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';

import { Role } from '../api/models';
import { AuthService } from '../auth/auth.service';
import { homeForRole } from '../auth/role-routes';
import { rolePrefixGuard } from './role-prefix-guard';

describe('rolePrefixGuard', () => {
  let role: Role | null;

  beforeEach(() => {
    role = null;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { role: () => role, isAuthenticated: () => role !== null, homeFor: homeForRole } },
      ],
    });
  });

  function run(expected: Role): string {
    const route = { data: { role: expected } } as unknown as ActivatedRouteSnapshot;
    const r = TestBed.runInInjectionContext(() => rolePrefixGuard(route, {} as RouterStateSnapshot)) as boolean | UrlTree;
    return r instanceof UrlTree ? TestBed.inject(Router).serializeUrl(r) : String(r);
  }

  it('SinSesion_VaAlLogin', () => {
    expect(run('SUPPLIER')).toBe('/login');
    expect(run('OPERATOR')).toBe('/login');
  });

  it('ProveedorEnProvider_Permite', () => {
    role = 'SUPPLIER';
    expect(run('SUPPLIER')).toBe('true');
  });

  it('ProveedorEnOperation_VaAlInicioDelProveedor', () => {
    role = 'SUPPLIER';
    expect(run('OPERATOR')).toBe('/provider/invoices');
  });

  it('OperadorEnProvider_VaAlInicioDelOperador', () => {
    role = 'OPERATOR';
    expect(run('SUPPLIER')).toBe('/operation/negotiations');
  });
});