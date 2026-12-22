import { LoginResponse } from '../api/models';

/**
 * Instante local en que vence la sesión. `expiresAt` y el `iat` del token vienen del reloj de negocio,
 * que es fijable y puede no coincidir con el del navegador; por eso se toma la duración
 * (`expiresAt - iat`) y se cuenta desde que llegó la respuesta. El token se lee solo para esto:
 * la validez real la decide el backend. Sin `iat` legible se usa `expiresAt` tal cual.
 */
export function sessionDeadline(r: Pick<LoginResponse, 'accessToken' | 'expiresAt'>, receivedAtMs: number): number {
  const expiresMs = Date.parse(r.expiresAt);
  const iat = readIssuedAt(r.accessToken);
  if (iat === null || Number.isNaN(expiresMs)) return Number.isNaN(expiresMs) ? receivedAtMs : expiresMs;
  return receivedAtMs + Math.max(0, expiresMs - iat * 1000);
}

function readIssuedAt(token: string): number | null {
  try {
    const part = token.split('.')[1];
    if (!part) return null;
    const json = atob(part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '='));
    const iat = (JSON.parse(json) as { iat?: unknown }).iat;
    return typeof iat === 'number' ? iat : null;
  } catch {
    return null;
  }
}
