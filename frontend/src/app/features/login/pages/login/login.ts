import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { AuthService } from '../../../../core/auth/auth.service';
import { Icon } from '../../../../shared/components/icon/icon';
import { ThemeToggle } from '../../../../shared/components/theme-toggle/theme-toggle';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { LoginCredentials, LoginForm } from '../../components/login-form/login-form';
import { DemoUsersService } from '../../services/demo-users';

/** Ingreso de desarrollo con un usuario de cada rol (RF-F1). Las contraseñas no se guardan en el código. */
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

  // Cuentas de /auth/demo-users; si la API no las da (fuera de Development), la lista fija (ADR-021).
  readonly users = toSignal(inject(DemoUsersService).list(), { initialValue: null });
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);

  submit({ email, password, role }: LoginCredentials): void {
    // Solo una cuenta con varios roles envia el rol elegido (ADR-021).
    const multi = (this.users()?.find((u) => u.email === email)?.roles.length ?? 0) > 1;
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.auth.login(email, password, multi ? role : undefined).subscribe({
      next: (r) => {
        void this.router.navigateByUrl(this.auth.homeFor(r.activeRole));
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(toDisplayError(err));
      },
    });
  }
}
