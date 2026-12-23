import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { API_BASE_URL } from '../../../core/api/api-config';
import { InvoiceSelectionSummary } from '../../../core/api/models';
import { SelectionSummaryService } from './selection-summary.service';

describe('SelectionSummaryService', () => {
  it('PideLosIdsSeparadosPorComa_SinCuerpoNiIdempotencyKey_YDesenvuelveData', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: 'http://api' }],
    });
    const http = TestBed.inject(HttpTestingController);
    let got: InvoiceSelectionSummary | null = null;
    TestBed.inject(SelectionSummaryService).get(['INV-009', 'INV-012']).subscribe((s) => (got = s));
    const req = http.expectOne((r) => r.url === 'http://api/api/v1/invoices/selection-summary');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ invoiceIds: ['INV-009', 'INV-012'] });
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    req.flush({ data: { count: 2, totalAmount: '100.00' }, meta: { correlationId: 'c' } });
    expect((got as unknown as InvoiceSelectionSummary).totalAmount).toBe('100.00');
    http.verify();
  });
});
