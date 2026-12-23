import { HttpErrorResponse } from '@angular/common/http';

import { ApiErrorBody } from './models';

/** Error listo para mostrar: mensaje del backend y su correlationId. */
export interface DisplayError {
  code: string;
  message: string;
  correlationId: string | null;
  body: ApiErrorBody | null;
  /** Segundos de la cabecera Retry-After (429, 409 REQUEST_IN_PROGRESS), si vino. */
  retryAfterSeconds?: number | null;
}

function retryAfter(headers: HttpErrorResponse['headers'] | undefined): number | null {
  const raw = headers?.get('Retry-After');
  const n = raw === null || raw === undefined || raw.trim() === '' ? NaN : Number(raw);
  return Number.isFinite(n) && n >= 0 ? Math.ceil(n) : null;
}

function isApiErrorBody(value: unknown): value is ApiErrorBody {
  return (
    typeof value === 'object' &&
    value !== null &&
    typeof (value as ApiErrorBody).code === 'string' &&
    typeof (value as ApiErrorBody).message === 'string'
  );
}

export function toDisplayError(err: unknown): DisplayError {
  if (err instanceof HttpErrorResponse) {
    const headerId = err.headers?.get('X-Correlation-Id') ?? null;
    if (isApiErrorBody(err.error)) {
      return {
        code: err.error.code,
        message: err.error.message,
        correlationId: err.error.correlationId ?? headerId,
        body: err.error,
        retryAfterSeconds: retryAfter(err.headers),
      };
    }
    if (err.status === 0) {
      return {
        code: 'NETWORK_ERROR',
        message: 'No se pudo contactar al servidor. Revise su conexión e intente de nuevo.',
        correlationId: headerId,
        body: null,
      };
    }
    return {
      code: 'HTTP_' + err.status,
      message: 'Ocurrió un error inesperado.',
      correlationId: headerId,
      body: null,
    };
  }
  return { code: 'UNKNOWN', message: 'Ocurrió un error inesperado.', correlationId: null, body: null };
}

/**
 * Rechazo definitivo del backend (4xx de negocio). Cierra el intento: la siguiente acción lleva clave nueva.
 * No lo son el error de red, el 5xx, el 429 ni el 409 REQUEST_IN_PROGRESS: esos reintentan con la misma clave.
 */
export function isDefinitiveRejection(err: unknown): boolean {
  if (!(err instanceof HttpErrorResponse)) return false;
  if (err.status < 400 || err.status >= 500 || err.status === 429) return false;
  const code = isApiErrorBody(err.error) ? err.error.code : '';
  return code !== 'REQUEST_IN_PROGRESS';
}
