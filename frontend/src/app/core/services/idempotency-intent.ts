import { HttpContextToken } from '@angular/common/http';

/**
 * Nombre del intento lógico de una escritura (por ejemplo `confirm:<negotiationId>`).
 * Con intento, la clave se conserva entre reintentos y recargas; sin él, cada escritura lleva una clave nueva.
 */
export const IDEMPOTENCY_INTENT = new HttpContextToken<string | null>(() => null);
