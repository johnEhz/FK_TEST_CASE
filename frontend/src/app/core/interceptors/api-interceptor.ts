import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';

import { API_BASE_URL, LOGIN_PATH } from '../api/api-config';
import { AuthService } from '../auth/auth.service';
import { IDEMPOTENCY_INTENT, IdempotencyKeyStore } from '../services/idempotency-key.store';

export { IDEMPOTENCY_INTENT };

const WRITE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

/** Error de programación: una escritura de negocio sin intento lógico (RN-18, RF-F4). */
export class MissingIdempotencyIntentError extends Error {
  constructor(method: string, url: string) {
    super(`La escritura ${method} ${url} no declara IDEMPOTENCY_INTENT.`);
    this.name = 'MissingIdempotencyIntentError';
  }
}

function originOf(url: string): string | null {
  try {
    return new URL(url, globalThis.location?.href).origin;
  } catch {
    return null;
  }
}

/** Agrega Authorization, Idempotency-Key (solo escrituras) y X-Correlation-Id a las llamadas a la API. */
export const apiInterceptor: HttpInterceptorFn = (req, next) => {
  const base = inject(API_BASE_URL);
  // Se compara el origen completo: un prefijo de texto dejaría pasar `http://localhost:5080.otro.test`.
  if (originOf(req.url) !== originOf(base)) return next(req);

  const auth = inject(AuthService);
  const keys = inject(IdempotencyKeyStore);
  const isLogin = new URL(req.url, base).pathname === LOGIN_PATH;
  const headers: Record<string, string> = {};

  if (!req.headers.has('X-Correlation-Id')) headers['X-Correlation-Id'] = crypto.randomUUID();

  const token = auth.token();
  if (token && !isLogin) headers['Authorization'] = `Bearer ${token}`;

  // El ingreso no lleva clave (SUP-11). Toda otra escritura debe declarar su intento lógico:
  // nunca se inventa una clave nueva, porque un reintento con otra clave sería otra solicitud.
  if (WRITE_METHODS.has(req.method) && !isLogin && !req.headers.has('Idempotency-Key')) {
    const intent = req.context.get(IDEMPOTENCY_INTENT);
    if (!intent) return throwError(() => new MissingIdempotencyIntentError(req.method, req.url));
    headers['Idempotency-Key'] = keys.keyFor(intent);
  }

  return next(req.clone({ setHeaders: headers })).pipe(
    catchError((err: unknown) => {
      // Token vencido o inválido: se cierra la sesión local para volver a ingresar.
      if (err instanceof HttpErrorResponse && err.status === 401 && !isLogin && token) auth.logout();
      return throwError(() => err);
    }),
  );
};
