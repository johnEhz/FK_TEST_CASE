import { HttpContextToken } from '@angular/common/http';
import { Injectable } from '@angular/core';

/**
 * Nombre del intento lógico de una escritura (por ejemplo `confirm:<negotiationId>`).
 * Con intento, la clave se conserva entre reintentos y recargas; sin él, cada escritura lleva una clave nueva.
 */
export const IDEMPOTENCY_INTENT = new HttpContextToken<string | null>(() => null);

const PREFIX = 'pp.idem.';

/**
 * Una clave por intento lógico del usuario (RN-18, RF-F4). Se guarda en sessionStorage para que
 * el doble clic, la recarga y el reintento tras falla de red reutilicen la misma clave.
 * Solo `clear(intent)` (intento terminado) o el cierre de sesión la renuevan.
 */
@Injectable({ providedIn: 'root' })
export class IdempotencyKeyStore {
  keyFor(intent: string): string {
    const storageKey = PREFIX + intent;
    const existing = sessionStorage.getItem(storageKey);
    if (existing) return existing;
    const key = crypto.randomUUID();
    sessionStorage.setItem(storageKey, key);
    return key;
  }

  clear(intent: string): void {
    sessionStorage.removeItem(PREFIX + intent);
  }

  clearAll(): void {
    for (let i = sessionStorage.length - 1; i >= 0; i--) {
      const k = sessionStorage.key(i);
      if (k?.startsWith(PREFIX)) sessionStorage.removeItem(k);
    }
  }
}
