import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { routes } from './app.routes';
import { Role } from './core/api/models';
import { AuthService } from './core/auth/auth.service';
import { homeForRole } from './core/auth/role-routes';

describe('rutas por rol', () => {
  let role: Role | null;

  beforeEach(() => {
    role = null;
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        { provide: AuthService, useValue: { role: () => role, isAuthenticated: () => role !== null, homeFor: homeForRole } },
      ],
    });
  });

  async function go(url: string): Promise<string> {
    const router = TestBed.inject(Router);
    await router.navigateByUrl(url);
    return router.url;
  }

  it('Proveedor_NoEntraAOperation', async () => {
    role = 'SUPPLIER';
    expect(await go('/operation/credit')).toBe('/provider/invoices');
    expect(await go('/operation/negotiations/abc')).toBe('/provider/invoices');
  });

  it('Operador_NoEntraAProvider', async () => {
    role = 'OPERATOR';
    expect(await go('/provider/invoices')).toBe('/operation/negotiations');
    expect(await go('/provider/quote')).toBe('/operation/negotiations');
  });

  it('SinSesion_RutaProtegidaVaAlLogin', async () => {
    expect(await go('/provider/invoices')).toBe('/login');
    expect(await go('/operation/credit')).toBe('/login');
  });

  it('RutasAntiguasSinPrefijo_SonDeLaPagina404', async () => {
    role = 'SUPPLIER';
    expect(await go('/invoices')).toBe('/invoices');
    expect(await go('/no-existe')).toBe('/no-existe');
  });

  it('Provider_SinSubruta_VaALasFacturas', async () => {
    role = 'SUPPLIER';
    expect(await go('/provider')).toBe('/provider/invoices');
  });
});