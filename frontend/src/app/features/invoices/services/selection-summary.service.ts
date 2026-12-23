import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL, SELECTION_SUMMARY_PATH } from '../../../core/api/api-config';
import { unwrap } from '../../../core/api/api-envelope';
import { ApiResponse } from '../../../core/api/api-response';
import { InvoiceSelectionRequest, InvoiceSelectionSummary } from '../../../core/api/models';

/**
 * Resumen de las facturas elegidas (POST /api/v1/invoices/selection-summary, ADR-027 y ADR-028).
 * POST de solo lectura: ids en el cuerpo y sin Idempotency-Key. El backend calcula valor total, plazos y cupo.
 */
@Injectable({ providedIn: 'root' })
export class SelectionSummaryService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  get(invoiceIds: readonly string[]): Observable<InvoiceSelectionSummary> {
    const body: InvoiceSelectionRequest = { invoiceIds: [...invoiceIds] };
    return this.http.post<ApiResponse<InvoiceSelectionSummary>>(`${this.base}${SELECTION_SUMMARY_PATH}`, body).pipe(unwrap());
  }
}
