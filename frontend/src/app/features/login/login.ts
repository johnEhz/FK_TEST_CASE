import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

import { DisplayError, toDisplayError } from '../../core/api/api-error';
import { AuthService } from '../../core/auth/auth.service';
import { ErrorAlert } from '../../shared/error-alert';

/** Ingreso de desarrollo con un usuario de cada rol (RF-F1). Las contraseñas no se guardan en el código. */
@Component({
  selector: 'app-login',
  imports: [FormsModule, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card narrow" aria-labelledby="login-title">
      <h1 id="login-title">Ingresar</h1>
      <form (ngSubmit)="submit()" #f="ngForm">
        <div class="field">
          <label for="email">Usuario</label>
          <select id="email" name="email" [(ngModel)]="email" required>
            @for (u of users; track u.email) {
              <option [value]="u.email">{{ u.email }} ({{ u.label }})</option>
            }
          </select>
        </div>
        <div class="field">
          <label for="password">Contraseña</label>
          <input id="password" name="password" type="password" autocomplete="current-password"
                 [(ngModel)]="password" required />
        </div>
        <button type="submit" class="btn btn-primary" [disabled]="loading() || !f.valid">
          {{ loading() ? 'Ingresando…' : 'Ingresar' }}
        </button>
      </form>
      <div aria-live="polite">
        @if (error(); as e) {
          <app-error-alert [error]="e" />
        }
      </div>
    </section>
  `,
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
