import { HttpErrorResponse } from '@angular/common/http';

import { ApiErrorBody } from './models';

/** Error listo para mostrar: mensaje del backend y su correlationId. */
export interface DisplayError {
  code: string;
  message: string;
  correlationId: string | null;
  body: ApiErrorBody | null;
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
