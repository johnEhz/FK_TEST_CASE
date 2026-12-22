import { Injectable } from '@angular/core';

import { Negotiation } from '../api/models';
import { StoredQuote } from './stored-quote';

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
