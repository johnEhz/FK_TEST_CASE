import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../core/api/api-config';
import { toInvoiceList } from '../../../core/api/api-envelope';
import { ApiResponse } from '../../../core/api/api-response';
import { InvoiceListMeta } from '../../../core/api/invoice-list-meta';
import { Invoice, InvoiceList } from '../../../core/api/models';

/** Facturas del proveedor (GET /api/v1/invoices). */
@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  list(): Observable<InvoiceList> {
    return this.http.get<ApiResponse<Invoice[], InvoiceListMeta>>(`${this.base}/api/v1/invoices`).pipe(toInvoiceList());
  }
}
