import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';

import { API_BASE_URL, DEMO_USERS_PATH, LOGIN_PATH, SELECTION_SUMMARY_PATH, SWITCH_ROLE_PATH } from '../api/api-config';
import { AuthService } from '../auth/auth.service';
import { BEARER_OVERRIDE } from '../services/bearer-override';
import { IDEMPOTENCY_INTENT } from '../services/idempotency-intent';
import { IdempotencyKeyStore } from '../services/idempotency-key.store';
import { MissingIdempotencyIntentError } from './missing-idempotency-intent-error';

const WRITE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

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
  // Rutas publicas (sin JWT ni Idempotency-Key): ingreso y lista de cuentas de demostracion (ADR-021).
  // switch-role NO es publica: lleva Authorization, pero tampoco Idempotency-Key.
  const path = new URL(req.url, base).pathname;
  const isLogin = path === LOGIN_PATH || path === DEMO_USERS_PATH;
  // selection-summary es un POST de solo lectura: no escribe y no lleva clave (ADR-028).
  const noKey = isLogin || path === SWITCH_ROLE_PATH || path === SELECTION_SUMMARY_PATH;
  const headers: Record<string, string> = {};

  if (!req.headers.has('X-Correlation-Id')) headers['X-Correlation-Id'] = crypto.randomUUID();

  const override = req.context.get(BEARER_OVERRIDE);
  const token = override ?? auth.token();
  // Sin sesión (p. ej. al cerrar sesión) no se envía nada sin token: evita un 401 inútil (R-06).
  if (!token && !isLogin) {
    return throwError(() => new HttpErrorResponse({ status: 401, url: req.url, statusText: 'Sin sesión' }));
  }
  if (token && !isLogin) headers['Authorization'] = `Bearer ${token}`;

  // El ingreso no lleva clave (SUP-11). Toda otra escritura debe declarar su intento lógico:
  // nunca se inventa una clave nueva, porque un reintento con otra clave sería otra solicitud.
  if (WRITE_METHODS.has(req.method) && !noKey && !req.headers.has('Idempotency-Key')) {
    const intent = req.context.get(IDEMPOTENCY_INTENT);
    if (!intent) return throwError(() => new MissingIdempotencyIntentError(req.method, req.url));
    headers['Idempotency-Key'] = keys.keyFor(intent);
  }

  return next(req.clone({ setHeaders: headers })).pipe(
    catchError((err: unknown) => {
      // Token vencido o inválido: se cierra la sesión local para volver a ingresar.
      if (err instanceof HttpErrorResponse && err.status === 401 && !isLogin && token && !override) auth.logout();
      return throwError(() => err);
    }),
  );
};
