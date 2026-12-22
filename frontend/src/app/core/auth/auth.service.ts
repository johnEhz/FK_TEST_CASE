import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';

import { ApiService } from '../api/api.service';
import { LoginResponse, Role } from '../api/models';
import { IdempotencyKeyStore } from '../http/idempotency-key.store';

export interface Session {
  accessToken: string;
  expiresAt: string;
  role: Role;
  userId: string;
  supplierId: string | null;
  email: string;
}

const STORAGE_KEY = 'pp.session';

/** Sesión en sessionStorage (no localStorage). El rol viene de la respuesta del backend. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly keys = inject(IdempotencyKeyStore);
  private readonly state = signal<Session | null>(readStored());

  readonly session = this.state.asReadonly();
  readonly isAuthenticated = computed(() => this.state() !== null);
  readonly role = computed(() => this.state()?.role ?? null);

  token(): string | null {
    return this.state()?.accessToken ?? null;
  }

  login(email: string, password: string): Observable<LoginResponse> {
    return this.api.login({ email, password }).pipe(
      tap((r) =>
        this.set({
          accessToken: r.accessToken,
          expiresAt: r.expiresAt,
          role: r.role,
          userId: r.userId,
          supplierId: r.supplierId ?? null,
          email,
        }),
      ),
    );
  }

  /** Limpia todo el estado del cliente (RF-F1). */
  logout(): void {
    this.set(null);
    this.keys.clearAll();
    void this.router.navigate(['/login']);
  }

  homeFor(role: Role | null): string {
    return role === 'SUPPLIER' ? '/invoices' : role === 'OPERATOR' ? '/credit' : '/login';
  }

  private set(session: Session | null): void {
    this.state.set(session);
    if (session) sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    else sessionStorage.removeItem(STORAGE_KEY);
  }
}

function readStored(): Session | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as Session) : null;
  } catch {
    return null;
  }
}
