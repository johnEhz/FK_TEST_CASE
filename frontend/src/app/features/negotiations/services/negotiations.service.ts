import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../core/api/api-config';
import { Negotiation, NegotiationDetail, NegotiationPage, NegotiationStatus } from '../../../core/api/models';
import { IDEMPOTENCY_INTENT } from '../../../core/services/idempotency-key.store';

type NegotiationAction = 'confirm' | 'cancel' | 'retry' | 'close';

/**
 * Negociaciones (rutas de docs/api/openapi.yaml). El cliente envía identificadores, nunca montos.
 * `intent` nombra el intento lógico: con el mismo nombre, el reintento lleva la misma Idempotency-Key.
 */
@Injectable({ providedIn: 'root' })
export class NegotiationsService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  simulate(invoiceIds: string[], intent: string): Observable<Negotiation> {
    return this.http.post<Negotiation>(
      `${this.base}/api/v1/negotiations/simulate`,
      { invoiceIds },
      { context: new HttpContext().set(IDEMPOTENCY_INTENT, intent) },
    );
  }

  list(page: number, pageSize: number, status?: NegotiationStatus | null): Observable<NegotiationPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (status) params = params.set('status', status);
    return this.http.get<NegotiationPage>(`${this.base}/api/v1/negotiations`, { params });
  }

  get(negotiationId: string): Observable<NegotiationDetail> {
    return this.http.get<NegotiationDetail>(`${this.base}/api/v1/negotiations/${encodeURIComponent(negotiationId)}`);
  }

  /** Proveedor, sin cuerpo. */
  confirm(negotiationId: string, intent: string): Observable<Negotiation> {
    return this.action(negotiationId, 'confirm', intent);
  }

  /** Proveedor, desde CONFIRMED. Sin cuerpo. */
  cancel(negotiationId: string, intent: string): Observable<Negotiation> {
    return this.action(negotiationId, 'cancel', intent);
  }

  /** Operador, desde DISBURSEMENT_FAILED. Sin cuerpo. */
  retry(negotiationId: string, intent: string): Observable<Negotiation> {
    return this.action(negotiationId, 'retry', intent);
  }

  /** Operador, desde DISBURSEMENT_FAILED. Sin cuerpo. */
  close(negotiationId: string, intent: string): Observable<Negotiation> {
    return this.action(negotiationId, 'close', intent);
  }

  private action(negotiationId: string, name: NegotiationAction, intent: string): Observable<Negotiation> {
    return this.http.post<Negotiation>(
      `${this.base}/api/v1/negotiations/${encodeURIComponent(negotiationId)}/${name}`,
      null,
      { context: new HttpContext().set(IDEMPOTENCY_INTENT, intent) },
    );
  }
}
