import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { AuthService } from '../../../../core/auth/auth.service';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';

/** Ingreso de desarrollo con un usuario de cada rol (RF-F1). Las contraseñas no se guardan en el código. */
@Component({
  selector: 'app-login',
  imports: [FormsModule, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  // Usuarios ficticios del Anexo A.
  readonly users = [
    { email: 'proveedor1@demo.test', label: 'Proveedor' },
    { email: 'proveedor2@demo.test', label: 'Proveedor' },
    { email: 'operador@demo.test', label: 'Operador' },
  ];
  email = this.users[0].email;
  password = '';
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);

  submit(): void {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.auth.login(this.email, this.password).subscribe({
      next: (r) => {
        this.password = '';
        void this.router.navigateByUrl(this.auth.homeFor(r.role));
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(toDisplayError(err));
      },
    });
  }
}
