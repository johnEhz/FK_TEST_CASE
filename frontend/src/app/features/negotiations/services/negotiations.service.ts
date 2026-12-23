import { HttpClient, HttpContext, HttpParams, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

import { filenameFrom } from '../../../core/files/content-disposition';
import { PdfFile } from '../../../core/files/pdf-file';

import { API_BASE_URL } from '../../../core/api/api-config';
import { toNegotiationPage, unwrap } from '../../../core/api/api-envelope';
import { ApiResponse } from '../../../core/api/api-response';
import { PagedResponse } from '../../../core/api/paged-response';
import { Negotiation, NegotiationDetail, NegotiationPage, NegotiationStatus, NegotiationSummary } from '../../../core/api/models';
import { IDEMPOTENCY_INTENT } from '../../../core/services/idempotency-intent';

type NegotiationAction = 'confirm' | 'cancel' | 'retry' | 'close';

function toPdfFile(res: HttpResponse<Blob>, fallback: string): PdfFile {
  return { blob: res.body ?? new Blob([], { type: 'application/pdf' }), filename: filenameFrom(res.headers.get('Content-Disposition')) ?? fallback };
}

/** Solo para el nombre de respaldo del archivo; no es una fecha de negocio. */
function localDate(): string {
  const d = new Date();
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
}

/**
 * Negociaciones (rutas de docs/api/openapi.yaml). El cliente envía identificadores, nunca montos.
 * `intent` nombra el intento lógico: con el mismo nombre, el reintento lleva la misma Idempotency-Key.
 */
@Injectable({ providedIn: 'root' })
export class NegotiationsService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  simulate(invoiceIds: string[], intent: string): Observable<Negotiation> {
    return this.http
      .post<ApiResponse<Negotiation>>(
        `${this.base}/api/v1/negotiations/simulate`,
        { invoiceIds },
        { context: new HttpContext().set(IDEMPOTENCY_INTENT, intent) },
      )
      .pipe(unwrap());
  }

  list(page: number, pageSize: number, status?: NegotiationStatus | null): Observable<NegotiationPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (status) params = params.set('status', status);
    return this.http
      .get<PagedResponse<NegotiationSummary>>(`${this.base}/api/v1/negotiations`, { params })
      .pipe(toNegotiationPage());
  }

  get(negotiationId: string): Observable<NegotiationDetail> {
    return this.http
      .get<ApiResponse<NegotiationDetail>>(`${this.base}/api/v1/negotiations/${encodeURIComponent(negotiationId)}`)
      .pipe(unwrap());
  }

  /** PDF de una negociación (ADR-025). Lectura: sin Idempotency-Key. */
  downloadPdf(negotiationId: string): Observable<PdfFile> {
    return this.http
      .get(`${this.base}/api/v1/negotiations/${encodeURIComponent(negotiationId)}/pdf`, { responseType: 'blob', observe: 'response' })
      .pipe(map((res) => toPdfFile(res, `negociacion-${negotiationId}.pdf`)));
  }

  /** PDF del listado, con el mismo filtro de estado de la lista. No envía page ni pageSize (ADR-025). */
  downloadListPdf(status?: NegotiationStatus | null): Observable<PdfFile> {
    let params = new HttpParams();
    if (status) params = params.set('status', status);
    const fallback = `negociaciones-${status ? status.toLowerCase() : 'todas'}-${localDate()}.pdf`;
    return this.http
      .get(`${this.base}/api/v1/negotiations/pdf`, { params, responseType: 'blob', observe: 'response' })
      .pipe(map((res) => toPdfFile(res, fallback)));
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
    return this.http
      .post<ApiResponse<Negotiation>>(
        `${this.base}/api/v1/negotiations/${encodeURIComponent(negotiationId)}/${name}`,
        null,
        { context: new HttpContext().set(IDEMPOTENCY_INTENT, intent) },
      )
      .pipe(unwrap());
  }
}
