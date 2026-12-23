import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { Icon } from '../../../../shared/components/icon/icon';
import { Spinner } from '../../../../shared/components/spinner/spinner';

/**
 * Botón flotante "Simular (N)". Aparece solo con una o más facturas elegidas. En escritorio flota abajo a la derecha;
 * en móvil es una barra fija sobre las pestañas. Solo muestra un conteo, no un monto.
 */
@Component({
  selector: 'app-simulate-fab',
  imports: [Icon, Spinner],
  templateUrl: './simulate-fab.html',
  styleUrl: './simulate-fab.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SimulateFab {
  /** Número de facturas elegidas. */
  readonly count = input.required<number>();
  readonly busy = input(false);
  readonly simulate = output<void>();
}