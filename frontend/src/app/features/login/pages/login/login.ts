import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { AuthService } from '../../../../core/auth/auth.service';
import { Icon } from '../../../../shared/components/icon/icon';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { LoginCredentials, LoginForm } from '../../components/login-form/login-form';
import { LoginUser } from '../../components/login-form/login-user';

/** Ingreso de desarrollo con un usuario de cada rol (RF-F1). Las contraseñas no se guardan en el código. */
@Component({
  selector: 'app-login',
  imports: [LoginForm, ErrorAlert, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  // Usuarios ficticios del Anexo A. shortcut: un rol por cuenta hasta que el contrato (ADR-021) exponga varios.
  readonly users: LoginUser[] = [
    { email: 'proveedor1@demo.test', roles: ['SUPPLIER'] },
    { email: 'proveedor2@demo.test', roles: ['SUPPLIER'] },
    { email: 'operador@demo.test', roles: ['OPERATOR'] },
  ];
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);

  submit({ email, password }: LoginCredentials): void {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.auth.login(email, password).subscribe({
      next: (r) => {
        void this.router.navigateByUrl(this.auth.homeFor(r.role));
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(toDisplayError(err));
      },
    });
  }
}
