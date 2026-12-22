import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';

import { API_BASE_URL } from '../../../../core/api/api-config';
import { NegotiationPage, Role } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { apiInterceptor } from '../../../../core/interceptors/api-interceptor';
import { NegotiationsPage } from './negotiations-page';

const BASE = 'http://api.test';
const LIST = `${BASE}/api/v1/negotiations`;

const page: NegotiationPage = {
  items: [
    { id: 'n-1', status: 'DISBURSEMENT_FAILED', supplierId: 'S-002', valueDate: '2026-03-02', createdAt: '2026-03-02T10:00:00-05:00', expiresAt: '2026-03-02T10:15:00-05:00', invoiceCount: 2, totals: { amount: '2700.50', discount: '19.25', commission: '14.50', net: '2666.75' }, paymentUnconfirmed: true },
  ],
  page: 1, pageSize: 20, totalItems: 1, totalPages: 1,
};

/** Sobre PagedResponse (ADR-020): lista en data, paginación en meta. */
const envPage = (p: NegotiationPage) => ({
  data: p.items,
  meta: { correlationId: 'corr-ok', page: p.page, pageSize: p.pageSize, totalItems: p.totalItems, totalPages: p.totalPages },
});

describe('NegotiationsPage', () => {
  let ctrl: HttpTestingController;

  function setup(role: Role): ComponentFixture<NegotiationsPage> {
    TestBed.configureTestingModule({
      imports: [NegotiationsPage],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: BASE },
        { provide: AuthService, useValue: { token: () => 'jwt', logout: () => undefined, role: () => role } },
      ],
    });
    ctrl = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(NegotiationsPage);
    f.detectChanges();
    return f;
  }
  const text = (f: ComponentFixture<NegotiationsPage>) => (f.nativeElement as HTMLElement).textContent ?? '';

  it('Operador_VeProveedorYMarcaLasFallidas', () => {
    const f = setup('OPERATOR');
    const req = ctrl.expectOne((r) => r.url === LIST);
    expect(req.request.params.get('page')).toBe('1');
    req.flush(envPage(page));
    f.detectChanges();
    expect(text(f)).toContain('Todas las negociaciones');
    expect(text(f)).toContain('S-002');
    expect(text(f)).toContain('Desembolso fallido');
    expect(text(f)).toContain('Requiere atención');
    expect(text(f)).toContain('$2,666.75');
  });

  it('Proveedor_NoVeColumnaProveedorNiAvisoDeOperador', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne((r) => r.url === LIST).flush(envPage(page));
    f.detectChanges();
    expect(text(f)).toContain('Mis negociaciones');
    expect(text(f)).not.toContain('S-002');
    expect(text(f)).not.toContain('Requiere atención');
  });

  it('Vacio_MuestraMensaje', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne((r) => r.url === LIST).flush(envPage({ ...page, items: [], totalItems: 0, totalPages: 0 }));
    f.detectChanges();
    expect(text(f)).toContain('No hay negociaciones');
  });

  it('Error_MuestraMensajeYCorrelacion', () => {
    const f = setup('SUPPLIER');
    ctrl.expectOne((r) => r.url === LIST).flush({ code: 'INTERNAL_ERROR', message: 'Falla interna.', correlationId: 'corr-5' }, { status: 500, statusText: 'Server Error' });
    f.detectChanges();
    expect(text(f)).toContain('Falla interna.');
    expect(text(f)).toContain('corr-5');
  });

  it('FiltroPorEstado_PideLaPaginaUnoConEseEstado', () => {
    const f = setup('OPERATOR');
    ctrl.expectOne((r) => r.url === LIST).flush(envPage(page));
    f.componentInstance.setStatus('DISBURSEMENT_FAILED');
    const req = ctrl.expectOne((r) => r.url === LIST);
    expect(req.request.params.get('status')).toBe('DISBURSEMENT_FAILED');
    expect(req.request.params.get('page')).toBe('1');
  });

  describe('Estado en la URL', () => {
    const navigate = vi.fn(() => Promise.resolve(true));

    function setupWithQuery(query: Record<string, string>): ComponentFixture<NegotiationsPage> {
      navigate.mockClear();
      TestBed.configureTestingModule({
        imports: [NegotiationsPage],
        providers: [
          provideRouter([]),
          provideHttpClient(withInterceptors([apiInterceptor])),
          provideHttpClientTesting(),
          { provide: API_BASE_URL, useValue: BASE },
          { provide: AuthService, useValue: { token: () => 'jwt', logout: () => undefined, role: () => 'SUPPLIER' } },
        ],
      });
      vi.spyOn(TestBed.inject(Router), 'navigate').mockImplementation(navigate);
      // La URL de la prueba: se fija el mapa de query params de la ruta raiz.
      Object.defineProperty(TestBed.inject(ActivatedRoute).snapshot, 'queryParamMap', { value: convertToParamMap(query) });
      ctrl = TestBed.inject(HttpTestingController);
      const f = TestBed.createComponent(NegotiationsPage);
      f.detectChanges();
      return f;
    }

    it('Recarga_LeeEstadoPaginaYTamanoDeLaUrl', () => {
      setupWithQuery({ status: 'CONFIRMED', page: '3', pageSize: '10' });
      const req = ctrl.expectOne((r) => r.url === LIST);
      expect(req.request.params.get('status')).toBe('CONFIRMED');
      expect(req.request.params.get('page')).toBe('3');
      expect(req.request.params.get('pageSize')).toBe('10');
      req.flush(envPage({ ...page, page: 3, pageSize: 10 }));
    });

    it('UrlInvalida_UsaValoresPorDefecto', () => {
      setupWithQuery({ status: 'NOPE', page: '-2', pageSize: '999' });
      const req = ctrl.expectOne((r) => r.url === LIST);
      expect(req.request.params.has('status')).toBe(false);
      expect(req.request.params.get('page')).toBe('1');
      expect(req.request.params.get('pageSize')).toBe('20');
      req.flush(envPage(page));
    });

    it('CambiarFiltro_VuelveAPaginaUnoYActualizaLaUrl', () => {
      const f = setupWithQuery({ page: '3' });
      ctrl.expectOne((r) => r.url === LIST).flush(envPage({ ...page, page: 3, totalItems: 60, totalPages: 3 }));
      f.componentInstance.setStatus('CLOSED');
      const req = ctrl.expectOne((r) => r.url === LIST);
      expect(req.request.params.get('page')).toBe('1');
      expect(navigate).toHaveBeenLastCalledWith([], expect.objectContaining({ queryParams: { status: 'CLOSED', eligible: null, page: null, pageSize: null }, replaceUrl: true }));
      req.flush(envPage(page));
    });

    it('CambiarTamano_VuelveAPaginaUnoYPideEseTamano', () => {
      const f = setupWithQuery({ page: '2' });
      ctrl.expectOne((r) => r.url === LIST).flush(envPage({ ...page, page: 2, totalItems: 60, totalPages: 3 }));
      f.componentInstance.setPageSize(50);
      const req = ctrl.expectOne((r) => r.url === LIST);
      expect(req.request.params.get('pageSize')).toBe('50');
      expect(req.request.params.get('page')).toBe('1');
      req.flush(envPage({ ...page, pageSize: 50 }));
    });

    it('VacioConFiltro_MuestraMensajeDelFiltro', () => {
      const f = setupWithQuery({ status: 'EXPIRED' });
      ctrl.expectOne((r) => r.url === LIST).flush(envPage({ ...page, items: [], totalItems: 0, totalPages: 0 }));
      f.detectChanges();
      expect(text(f)).toContain('No hay negociaciones con ese estado.');
    });
  });
});