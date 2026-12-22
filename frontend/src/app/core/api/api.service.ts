import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { IDEMPOTENCY_INTENT } from '../http/idempotency-key.store';
import { API_BASE_URL, LOGIN_PATH } from './api-config';
import { CreditView, InvoiceList, LoginRequest, LoginResponse, Negotiation } from './models';

/** Cliente de la API. Solo rutas del contrato; el cliente envía identificadores, nunca montos. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  login(body: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${this.base}${LOGIN_PATH}`, body);
  }

  listInvoices(): Observable<InvoiceList> {
    return this.http.get<InvoiceList>(`${this.base}/api/v1/invoices`);
  }

  getCredit(): Observable<CreditView> {
    return this.http.get<CreditView>(`${this.base}/api/v1/credit`);
  }

  /** `intent` nombra el intento lógico: con el mismo nombre, el reintento lleva la misma Idempotency-Key. */
  simulate(invoiceIds: string[], intent: string): Observable<Negotiation> {
    return this.http.post<Negotiation>(
      `${this.base}/api/v1/negotiations/simulate`,
      { invoiceIds },
      { context: new HttpContext().set(IDEMPOTENCY_INTENT, intent) },
    );
  }

  /** Sin cuerpo (contrato). */
  confirm(negotiationId: string, intent: string): Observable<Negotiation> {
    return this.http.post<Negotiation>(
      `${this.base}/api/v1/negotiations/${encodeURIComponent(negotiationId)}/confirm`,
      null,
      { context: new HttpContext().set(IDEMPOTENCY_INTENT, intent) },
    );
  }
}
