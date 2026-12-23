import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { Role } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { homeForRole } from '../../../../core/auth/role-routes';
import { NotFound } from './not-found';

describe('NotFound', () => {
  function render(role: Role | null) {
    TestBed.configureTestingModule({
      imports: [NotFound],
      providers: [provideRouter([]), { provide: AuthService, useValue: { role: () => role, homeFor: homeForRole } }],
    });
    const fixture = TestBed.createComponent(NotFound);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('SinSesion_MuestraElMensajeYVuelveAlIngreso', () => {
    const el = render(null);
    expect(el.querySelector('h1')?.textContent).toContain('Página no encontrada');
    const a = el.querySelector('a')!;
    expect(a.getAttribute('href')).toBe('/login');
    expect(a.textContent).toContain('Ir al ingreso');
  });

  it('Proveedor_VuelveAlInicioDelProveedor', () => {
    expect(render('SUPPLIER').querySelector('a')!.getAttribute('href')).toBe('/provider/invoices');
  });

  it('Operador_VuelveAlInicioDelOperador', () => {
    expect(render('OPERATOR').querySelector('a')!.getAttribute('href')).toBe('/operation/negotiations');
  });
});