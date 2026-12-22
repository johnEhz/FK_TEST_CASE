import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';

import { API_BASE_URL, LOGIN_PATH } from '../api/api-config';
import { AuthService } from '../auth/auth.service';
import { IdempotencyKeyStore } from './idempotency-key.store';

/**
 * Nombre del intento lógico de una escritura (por ejemplo `confirm:<negotiationId>`).
 * Con intento, la clave se conserva entre reintentos y recargas; sin él, cada escritura lleva una clave nueva.
 */
export const IDEMPOTENCY_INTENT = new HttpContextToken<string | null>(() => null);

const WRITE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

/** Agrega Authorization, Idempotency-Key (solo escrituras) y X-Correlation-Id a las llamadas a la API. */
export const apiInterceptor: HttpInterceptorFn = (req, next) => {
  const base = inject(API_BASE_URL);
  if (!req.url.startsWith(base)) return next(req);

  const auth = inject(AuthService);
  const keys = inject(IdempotencyKeyStore);
  const isLogin = req.url === base + LOGIN_PATH;
  const headers: Record<string, string> = {};

  if (!req.headers.has('X-Correlation-Id')) headers['X-Correlation-Id'] = crypto.randomUUID();

  const token = auth.token();
  if (token && !isLogin) headers['Authorization'] = `Bearer ${token}`;

  // El ingreso no lleva clave (SUP-11).
  if (WRITE_METHODS.has(req.method) && !isLogin && !req.headers.has('Idempotency-Key')) {
    const intent = req.context.get(IDEMPOTENCY_INTENT);
    headers['Idempotency-Key'] = intent ? keys.keyFor(intent) : crypto.randomUUID();
  }

  return next(req.clone({ setHeaders: headers })).pipe(
    catchError((err: unknown) => {
      // Token vencido o inválido: se cierra la sesión local para volver a ingresar.
      if (err instanceof HttpErrorResponse && err.status === 401 && !isLogin && token) auth.logout();
      return throwError(() => err);
    }),
  );
};
