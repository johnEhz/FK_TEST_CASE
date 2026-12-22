import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { App } from './app';

describe('App', () => {
  beforeEach(() => sessionStorage.clear());

  async function create() {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient()],
    }).compileComponents();
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('SinSesion_NoMuestraMenuNiBotonDeCierre', async () => {
    const el = await create();
    expect(el.querySelector('nav')).toBeNull();
    expect(el.textContent).not.toContain('Cerrar sesión');
  });

  it('ConSesionProveedor_MuestraMarcaMenuYCierre', async () => {
    sessionStorage.setItem('pp.session', JSON.stringify({
      accessToken: 't', expiresAt: '2099-01-01T00:00:00Z', deadlineMs: Date.now() + 3_600_000,
      role: 'SUPPLIER', userId: 'u', supplierId: 's', email: 'p@demo.test',
    }));
    const el = await create();
    expect(el.querySelector('.brand')?.textContent).toContain('Pronto pago');
    expect(el.querySelector('.side-nav')?.textContent).toContain('Facturas');
    expect(el.querySelector('.side-nav')?.textContent).not.toContain('Cupo');
    expect(el.textContent).toContain('Cerrar sesión');
  });
});