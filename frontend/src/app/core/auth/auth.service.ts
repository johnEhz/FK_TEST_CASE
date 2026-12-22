import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';

import { API_BASE_URL, LOGIN_PATH } from '../api/api-config';
import { LoginResponse, Role } from '../api/models';
import { IdempotencyKeyStore } from '../services/idempotency-key.store';
import { QuoteStore } from '../services/quote.store';

export interface Session {
  accessToken: string;
  expiresAt: string;
  /** Instante local (ms) en que vence la sesión; ver `sessionDeadline`. */
  deadlineMs: number;
  role: Role;
  userId: string;
  supplierId: string | null;
  email: string;
}

const STORAGE_KEY = 'pp.session';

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

/** Sesión en sessionStorage (no localStorage). El rol viene de la respuesta del backend. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);
  private readonly router = inject(Router);
  private readonly keys = inject(IdempotencyKeyStore);
  private readonly quotes = inject(QuoteStore);
  private readonly state = signal<Session | null>(null);
  private expiryTimer: ReturnType<typeof setTimeout> | null = null;

  readonly session = this.state.asReadonly();
  readonly role = computed(() => this.state()?.role ?? null);

  constructor() {
    const stored = readStored();
    if (stored && stored.deadlineMs > Date.now()) this.set(stored);
    else sessionStorage.removeItem(STORAGE_KEY);
  }

  /** Hay sesión y no venció. Si venció, se limpia todo. */
  isAuthenticated(): boolean {
    const s = this.state();
    if (!s) return false;
    if (s.deadlineMs <= Date.now()) {
      this.clear();
      return false;
    }
    return true;
  }

  token(): string | null {
    return this.isAuthenticated() ? (this.state()?.accessToken ?? null) : null;
  }

  login(email: string, password: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${this.base}${LOGIN_PATH}`, { email, password }).pipe(
      tap((r) =>
        this.set({
          accessToken: r.accessToken,
          expiresAt: r.expiresAt,
          deadlineMs: sessionDeadline(r, Date.now()),
          role: r.role,
          userId: r.userId,
          supplierId: r.supplierId ?? null,
          email,
        }),
      ),
    );
  }

  /** Limpia todo el estado del cliente (RF-F1) y vuelve al ingreso. */
  logout(): void {
    this.clear();
    void this.router.navigate(['/login']);
  }

  homeFor(role: Role | null): string {
    return role === 'SUPPLIER' ? '/invoices' : role === 'OPERATOR' ? '/credit' : '/login';
  }

  private clear(): void {
    this.set(null);
    this.keys.clearAll();
    this.quotes.clear();
  }

  private set(session: Session | null): void {
    if (this.expiryTimer) clearTimeout(this.expiryTimer);
    this.expiryTimer = null;
    this.state.set(session);
    if (session) {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
      // Al vencer, se cierra la sesión sin esperar a un 401 del backend (M-02).
      this.expiryTimer = setTimeout(() => this.logout(), Math.max(0, session.deadlineMs - Date.now()));
    } else {
      sessionStorage.removeItem(STORAGE_KEY);
    }
  }
}

function readStored(): Session | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    const s = raw ? (JSON.parse(raw) as Session) : null;
    return s && typeof s.deadlineMs === 'number' ? s : null;
  } catch {
    return null;
  }
}
