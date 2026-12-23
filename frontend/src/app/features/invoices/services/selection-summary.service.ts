import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../core/api/api-config';
import { unwrap } from '../../../core/api/api-envelope';
import { ApiResponse } from '../../../core/api/api-response';
import { InvoiceSelectionSummary } from '../../../core/api/models';

/**
 * Resumen de las facturas elegidas (GET /api/v1/invoices/selection-summary?ids=..., ADR-027).
 * Solo lectura, sin Idempotency-Key. El backend calcula valor total, plazos y cupo; el cliente envía solo ids.
 */
@Injectable({ providedIn: 'root' })
export class SelectionSummaryService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  get(invoiceIds: readonly string[]): Observable<InvoiceSelectionSummary> {
    const params = new HttpParams().set('ids', invoiceIds.join(','));
    return this.http
      .get<ApiResponse<InvoiceSelectionSummary>>(`${this.base}/api/v1/invoices/selection-summary`, { params })
      .pipe(unwrap());
  }
}
