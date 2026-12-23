import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { AuthService } from '../../../../core/auth/auth.service';

/** Página 404. El botón lleva al inicio del rol activo, o al ingreso si no hay sesión. */
@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  templateUrl: './not-found.html',
  styleUrl: './not-found.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotFound {
  private readonly auth = inject(AuthService);

  protected readonly home = computed(() => this.auth.homeFor(this.auth.role()));
  protected readonly label = computed(() => (this.auth.role() === null ? 'Ir al ingreso' : 'Volver al inicio'));
}