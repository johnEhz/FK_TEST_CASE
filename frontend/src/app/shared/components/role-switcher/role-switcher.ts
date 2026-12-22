import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { Role } from '../../../core/api/models';
import { RolePipe } from '../../pipes/role-pipe';

/**
 * Cambio de rol activo (ADR-021). Solo se muestra con más de un rol. Presentación pura: emite el rol pedido.
 * La visibilidad por rol es comodidad; el backend decide.
 */
@Component({
  selector: 'app-role-switcher',
  imports: [RolePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './role-switcher.html',
  styleUrl: './role-switcher.css',
})
export class RoleSwitcher {
  readonly roles = input.required<Role[]>();
  readonly active = input.required<Role>();
  readonly busy = input(false);
  readonly changed = output<Role>();

  pick(r: Role): void {
    if (r !== this.active() && !this.busy()) this.changed.emit(r);
  }
}
