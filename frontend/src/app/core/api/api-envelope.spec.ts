import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { InvoicesService } from '../../features/invoices/services/invoices.service';
import { NegotiationsService } from '../../features/negotiations/services/negotiations.service';
import { API_BASE_URL } from './api-config';

const BASE = 'http://api.test';

describe('Sobre de respuesta (ADR-020)', () => {
  let ctrl: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: BASE }],
    });
    ctrl = TestBed.inject(HttpTestingController);
  });

  afterEach(() => ctrl.verify());

  it('Facturas_TomaValueDateDeMetaYLaListaDeData', () => {
    let result: unknown;
    TestBed.inject(InvoicesService).list().subscribe((r) => (result = r));
    ctrl.expectOne(`${BASE}/api/v1/invoices`).flush({
      data: [{ id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', eligible: true, ineligibleReasons: [] }],
      meta: { correlationId: 'c-1', valueDate: '2026-03-02' },
    });
    expect(result).toMatchObject({ valueDate: '2026-03-02', items: [{ id: 'INV-001' }] });
  });

  it('Negociaciones_TomaLaPaginacionDeMeta', () => {
    let result: unknown;
    TestBed.inject(NegotiationsService).list(2, 10).subscribe((r) => (result = r));
    ctrl.expectOne((r) => r.url === `${BASE}/api/v1/negotiations`).flush({
      data: [{ id: 'n-1' }],
      meta: { correlationId: 'c-2', page: 2, pageSize: 10, totalItems: 11, totalPages: 2 },
    });
    expect(result).toEqual({ items: [{ id: 'n-1' }], page: 2, pageSize: 10, totalItems: 11, totalPages: 2 });
  });

  it('Detalle_DevuelveSoloData', () => {
    let result: unknown;
    TestBed.inject(NegotiationsService).get('n-1').subscribe((r) => (result = r));
    ctrl.expectOne(`${BASE}/api/v1/negotiations/n-1`).flush({ data: { id: 'n-1', status: 'QUOTED' }, meta: { correlationId: 'c-3' } });
    expect(result).toEqual({ id: 'n-1', status: 'QUOTED' });
  });
});
