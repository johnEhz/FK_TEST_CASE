import { ChangeDetectionStrategy, Component, OnInit, computed, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { LoginUser } from './login-user';

/** Credenciales que el formulario entrega a la página. */
export interface LoginCredentials {
  email: string;
  password: string;
}

/**
 * Formulario de ingreso (RF-F1). Componente de presentación: no llama a la API, emite las credenciales.
 */
@Component({
  selector: 'app-login-form',
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login-form.html',
  styleUrl: './login-form.css',
})
export class LoginForm implements OnInit {
  readonly users = input.required<LoginUser[]>();
  readonly loading = input(false);
  readonly submitted = output<LoginCredentials>();

  readonly submitLabel = computed(() => (this.loading() ? 'Ingresando…' : 'Ingresar'));

  email = '';
  password = '';

  ngOnInit(): void {
    this.email = this.users()[0]?.email ?? '';
  }

  submit(): void {
    if (this.loading()) return;
    this.submitted.emit({ email: this.email, password: this.password });
  }
}