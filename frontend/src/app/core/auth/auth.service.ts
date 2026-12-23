import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';

import { API_BASE_URL, LOGIN_PATH, SWITCH_ROLE_PATH } from '../api/api-config';
import { ApiResponse } from '../api/api-response';
import { unwrap } from '../api/api-envelope';
import { LoginResponse, Role } from '../api/models';
import { RememberedEmailStore } from './remembered-email.store';
import { BEARER_OVERRIDE } from '../services/bearer-override';
import { IdempotencyKeyStore } from '../services/idempotency-key.store';
import { QuoteStore } from '../services/quote.store';
import { homeForRole } from './role-routes';
import { Session } from './session';
import { sessionDeadline } from './session-deadline';

const STORAGE_KEY = 'pp.session';
const MAX_TIMEOUT_MS = 2_147_483_647;

/** Sesión en sessionStorage (no localStorage). El rol viene de la respuesta del backend. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);
  private readonly router = inject(Router);
  private readonly keys = inject(IdempotencyKeyStore);
  private readonly quotes = inject(QuoteStore);
  private readonly emails = inject(RememberedEmailStore);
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

  /** `role` solo se envia si la cuenta tiene varios roles (ADR-021). */
  login(email: string, password: string, role?: Role): Observable<LoginResponse> {
    return this.authenticate(email, password, role).pipe(tap((r) => this.start(r, email)));
  }

  /**
   * Verifica las credenciales sin guardar nada: ni sesión ni credencial. Sirve para el ingreso con varios roles,
   * donde la sesión solo existe cuando la persona elige el rol (`start`).
   */
  authenticate(email: string, password: string, role?: Role): Observable<LoginResponse> {
    const body = role ? { email, password, role } : { email, password };
    return this.http.post<ApiResponse<LoginResponse>>(`${this.base}${LOGIN_PATH}`, body).pipe(unwrap());
  }

  /**
   * Cambia de rol durante el ingreso, antes de guardar nada: usa la credencial del primer ingreso, que vive solo en
   * memoria (`BEARER_OVERRIDE`). No guarda la sesión; quien llama decide con `start`. No gasta intentos de login.
   */
  switchRoleWith(accessToken: string, role: Role): Observable<LoginResponse> {
    return this.http
      .post<ApiResponse<LoginResponse>>(
        `${this.base}${SWITCH_ROLE_PATH}`,
        { role },
        { context: new HttpContext().set(BEARER_OVERRIDE, accessToken) },
      )
      .pipe(unwrap());
  }

  /** Guarda la sesión de una respuesta de ingreso ya completa (rol elegido). */
  start(r: LoginResponse, email: string): void {
    this.set(toSession(r, email));
  }

  /**
   * Cambia el rol activo (ADR-021): token nuevo, sin Idempotency-Key. Se descarta el estado de la vista anterior
   * (claves de idempotencia y cotizacion guardada) antes de guardar la sesion nueva.
   */
  switchRole(role: Role): Observable<LoginResponse> {
    const email = this.state()?.email ?? '';
    return this.http.post<ApiResponse<LoginResponse>>(`${this.base}${SWITCH_ROLE_PATH}`, { role }).pipe(
      unwrap(),
      tap((r) => {
        this.keys.clearAll();
        this.quotes.clear();
        this.set(toSession(r, email));
      }),
    );
  }

  /** Limpia todo el estado del cliente (RF-F1) y vuelve al ingreso. */
  logout(): void {
    this.clear();
    void this.router.navigate(['/login']);
  }

  homeFor(role: Role | null): string {
    return homeForRole(role);
  }

  private clear(): void {
    this.set(null);
    this.keys.clearAll();
    this.quotes.clear();
    // El correo recordado no sobrevive al cierre de sesión (ADR-024, SEC-EMAIL).
    this.emails.clear();
  }

  /** setTimeout dispara de inmediato con más de ~24,8 días: se limita el plazo y se rearma si aún no venció. */
  private armExpiry(deadlineMs: number): void {
    const delay = Math.min(Math.max(0, deadlineMs - Date.now()), MAX_TIMEOUT_MS);
    this.expiryTimer = setTimeout(() => (deadlineMs <= Date.now() ? this.logout() : this.armExpiry(deadlineMs)), delay);
  }

  private set(session: Session | null): void {
    if (this.expiryTimer) clearTimeout(this.expiryTimer);
    this.expiryTimer = null;
    this.state.set(session);
    if (session) {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
      // Al vencer, se cierra la sesión sin esperar a un 401 del backend (M-02).
      this.armExpiry(session.deadlineMs);
    } else {
      sessionStorage.removeItem(STORAGE_KEY);
    }
  }
}

function toSession(r: LoginResponse, email: string): Session {
  return {
    accessToken: r.accessToken,
    expiresAt: r.expiresAt,
    deadlineMs: sessionDeadline(r, Date.now()),
    role: r.activeRole,
    roles: r.roles,
    userId: r.userId,
    supplierId: r.supplierId ?? null,
    email,
  };
}

function readStored(): Session | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    const s = raw ? (JSON.parse(raw) as Session) : null;
    if (s && !Array.isArray(s.roles)) s.roles = [s.role];
    return s && typeof s.deadlineMs === 'number' ? s : null;
  } catch {
    return null;
  }
}
