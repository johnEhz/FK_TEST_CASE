import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../core/api/api-config';
import { toInvoiceList } from '../../../core/api/api-envelope';
import { ApiResponse } from '../../../core/api/api-response';
import { InvoiceListMeta } from '../../../core/api/invoice-list-meta';
import { Invoice, InvoiceList, InvoiceStatus } from '../../../core/api/models';

/** Filtros y página de GET /invoices (ADR-022). Todo es opcional; el backend aplica los valores por defecto. */
export interface InvoiceQuery {
  status?: InvoiceStatus | null;
  /** `true` solo elegibles; omitido, todas. */
  eligible?: boolean | null;
  page?: number;
  pageSize?: number;
}

/** Facturas del proveedor (GET /api/v1/invoices), paginadas. */
@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  list(q: InvoiceQuery = {}): Observable<InvoiceList> {
    let params = new HttpParams();
    if (q.status) params = params.set('status', q.status);
    if (q.eligible !== null && q.eligible !== undefined) params = params.set('eligible', q.eligible);
    if (q.page) params = params.set('page', q.page);
    if (q.pageSize) params = params.set('pageSize', q.pageSize);
    return this.http
      .get<ApiResponse<Invoice[], InvoiceListMeta>>(`${this.base}/api/v1/invoices`, { params })
      .pipe(toInvoiceList());
  }
}
