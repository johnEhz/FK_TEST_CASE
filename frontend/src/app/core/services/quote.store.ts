import { Injectable } from '@angular/core';

import { Negotiation } from '../api/models';

/** Cotización vigente del flujo, guardada en sessionStorage para sobrevivir a una recarga (RF-F4). */
export interface StoredQuote {
  quote: Negotiation;
  /**
   * Instante local (ms) en que vence la cotización. Se toma la vigencia que fija el backend
   * (`expiresAt - createdAt`, ambos del reloj de negocio) y se cuenta desde que llegó la respuesta.
   * Así la cuenta regresiva no depende de que el reloj del navegador coincida con el reloj de
   * negocio, que es fijable por configuración. El backend sigue siendo quien decide el vencimiento.
   */
  deadlineMs: number;
}

const KEY = 'pp.quote';

@Injectable({ providedIn: 'root' })
export class QuoteStore {
  save(quote: Negotiation, receivedAtMs: number): StoredQuote {
    const validityMs = Math.max(0, Date.parse(quote.expiresAt) - Date.parse(quote.createdAt));
    const stored: StoredQuote = { quote, deadlineMs: receivedAtMs + validityMs };
    sessionStorage.setItem(KEY, JSON.stringify(stored));
    return stored;
  }

  /** Reemplaza la negociación guardada (por ejemplo tras confirmar) sin tocar el vencimiento. */
  update(quote: Negotiation): void {
    const current = this.load();
    if (current) sessionStorage.setItem(KEY, JSON.stringify({ ...current, quote }));
  }

  load(): StoredQuote | null {
    try {
      const raw = sessionStorage.getItem(KEY);
      return raw ? (JSON.parse(raw) as StoredQuote) : null;
    } catch {
      return null;
    }
  }

  clear(): void {
    sessionStorage.removeItem(KEY);
  }
}
