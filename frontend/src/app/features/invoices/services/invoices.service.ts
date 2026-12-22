import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../core/api/api-config';
import { InvoiceList } from '../../../core/api/models';

/** Facturas del proveedor (GET /api/v1/invoices). */
@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  list(): Observable<InvoiceList> {
    return this.http.get<InvoiceList>(`${this.base}/api/v1/invoices`);
  }
}
