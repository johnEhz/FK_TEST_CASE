import { ChangeDetectionStrategy, Component, OnInit, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

/** Lo que el formulario entrega a la página. El rol no se elige aquí: si hay varios, la página abre la ventana de elección (ADR-024). */
export interface LoginCredentials {
  email: string;
  password: string;
  remember: boolean;
}

/**
 * Formulario de ingreso por correo y contraseña (RF-F1). Componente de presentación: no llama a la API
 * ni toca el almacenamiento; emite las credenciales y el cambio de la casilla "Recordar mi correo".
 */
@Component({
  selector: 'app-login-form',
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login-form.html',
  styleUrl: './login-form.css',
})
export class LoginForm implements OnInit {
  /** Correo recordado, si lo hay; también marca la casilla. */
  readonly initialEmail = input<string | null>(null);
  readonly loading = input(false);
  /** Segundos que faltan para poder reintentar tras un 429. Con valor mayor que 0 el botón queda deshabilitado. */
  readonly waitSeconds = input(0);
  readonly submitted = output<LoginCredentials>();
  readonly rememberChange = output<boolean>();

  readonly submitLabel = computed(() => {
    if (this.loading()) return 'Ingresando…';
    return this.waitSeconds() > 0 ? `Espere ${this.waitSeconds()} s` : 'Ingresar';
  });

  email = '';
  password = '';
  readonly remember = signal(false);

  ngOnInit(): void {
    const saved = this.initialEmail();
    if (saved) {
      this.email = saved;
      this.remember.set(true);
    }
  }

  onRemember(checked: boolean): void {
    this.remember.set(checked);
    this.rememberChange.emit(checked);
  }

  submit(): void {
    if (this.loading() || this.waitSeconds() > 0) return;
    this.submitted.emit({ email: this.email.trim(), password: this.password, remember: this.remember() });
  }
}
