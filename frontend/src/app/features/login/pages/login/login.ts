import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { Router } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { LoginResponse } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { RememberedEmailStore } from '../../../../core/auth/remembered-email.store';
import { DialogService } from '../../../../core/ui/dialog.service';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { Icon } from '../../../../shared/components/icon/icon';
import { ThemeToggle } from '../../../../shared/components/theme-toggle/theme-toggle';
import { LoginCredentials, LoginForm } from '../../components/login-form/login-form';

/** Mensaje único para correo inexistente, clave errónea y usuario inactivo: no revela si el correo existe (ADR-024). */
export const BAD_CREDENTIALS = 'Correo o contraseña incorrectos.';
export const TOO_MANY = 'Demasiados intentos, espera un momento.';

/**
 * Ingreso por correo y contraseña (RF-F1). Sin lista de cuentas. Con varios roles abre una ventana para elegir
 * (DialogService) y, si la elección es otra que la del token, llama a switch-role (ADR-024).
 */
@Component({
  selector: 'app-login',
  imports: [LoginForm, ErrorAlert, Icon, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly emails = inject(RememberedEmailStore);
  private readonly dialogs = inject(DialogService);
  private timer: ReturnType<typeof setInterval> | null = null;

  readonly savedEmail = this.emails.get();
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);
  /** Segundos de espera tras un 429 (de Retry-After). Solo sirve para deshabilitar el botón; el backend decide. */
  readonly waitSeconds = signal(0);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopTimer());
  }

  /** Desmarcar la casilla borra el correo guardado al instante. */
  onRemember(checked: boolean): void {
    if (!checked) this.emails.clear();
  }

  submit({ email, password, remember }: LoginCredentials): void {
    if (this.loading() || this.waitSeconds() > 0) return;
    this.loading.set(true);
    this.error.set(null);
    this.auth.authenticate(email, password).subscribe({
      next: (r) => {
        if (remember) this.emails.set(email);
        else this.emails.clear();
        void this.finish(r, email, password);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(this.present(toDisplayError(err)));
      },
    });
  }

  /**
   * Un rol: entra directo. Varios: ventana para elegir y la sesión solo se guarda al elegir. Si la persona cancela,
   * cierra o pulsa Escape, no hay token ni sesión y se queda en el ingreso. Si elige otro rol que el del token
   * recibido, se vuelve a ingresar con ese rol (POST /auth/login acepta `role`, ADR-021).
   */
  private async finish(r: LoginResponse, email: string, password: string): Promise<void> {
    let session = r;
    if (r.roles.length > 1) {
      const chosen = await this.dialogs.chooseRole(r.roles, r.activeRole);
      if (chosen === null) {
        this.loading.set(false);
        this.error.set({ code: 'ROLE_REQUIRED', message: 'Elija un rol para continuar.', correlationId: null, body: null });
        return;
      }
      if (chosen !== r.activeRole) {
        try {
          session = await new Promise<LoginResponse>((resolve, reject) =>
            this.auth.authenticate(email, password, chosen).subscribe({ next: resolve, error: reject }),
          );
        } catch (err: unknown) {
          this.loading.set(false);
          this.error.set(this.present(toDisplayError(err)));
          return;
        }
      }
    }
    this.auth.start(session, email);
    this.loading.set(false);
    void this.router.navigateByUrl(this.auth.homeFor(session.activeRole));
  }
  private present(e: DisplayError): DisplayError {
    if (e.code === 'UNAUTHENTICATED') return { ...e, message: BAD_CREDENTIALS };
    if (e.code === 'TOO_MANY_ATTEMPTS') {
      this.startWait(e.retryAfterSeconds ?? 0);
      const wait = e.retryAfterSeconds ? ` Reintente en ${e.retryAfterSeconds} s.` : '';
      return { ...e, message: TOO_MANY + wait };
    }
    return e;
  }

  private startWait(seconds: number): void {
    this.stopTimer();
    this.waitSeconds.set(seconds);
    if (seconds <= 0) return;
    this.timer = setInterval(() => {
      this.waitSeconds.update((s) => Math.max(0, s - 1));
      if (this.waitSeconds() === 0) this.stopTimer();
    }, 1000);
  }

  private stopTimer(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = null;
  }
}
