import { ChangeDetectionStrategy, Component, OnInit, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { Role } from '../../../../core/api/models';
import { AccountPicker } from '../../../../shared/components/account-picker/account-picker';
import { LoginUser } from './login-user';

/** Credenciales que el formulario entrega a la página. `role` es el rol elegido (hoy cada cuenta tiene uno). */
export interface LoginCredentials {
  email: string;
  password: string;
  role?: Role;
}

/**
 * Formulario de ingreso (RF-F1). Componente de presentación: no llama a la API, emite las credenciales.
 */
@Component({
  selector: 'app-login-form',
  imports: [FormsModule, AccountPicker],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login-form.html',
  styleUrl: './login-form.css',
})
export class LoginForm implements OnInit {
  readonly users = input.required<LoginUser[]>();
  readonly loading = input(false);
  readonly submitted = output<LoginCredentials>();

  readonly submitLabel = computed(() => (this.loading() ? 'Ingresando…' : 'Ingresar'));

  readonly email = signal('');
  readonly role = signal<Role | null>(null);
  password = '';

  ngOnInit(): void {
    const first = this.users()[0];
    this.email.set(first?.email ?? '');
    this.role.set(first?.roles[0] ?? null);
  }

  submit(): void {
    if (this.loading()) return;
    const role = this.role();
    this.submitted.emit({ email: this.email(), password: this.password, ...(role ? { role } : {}) });
  }
}
