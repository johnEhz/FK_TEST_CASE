import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { NegotiationAction } from '../../pages/negotiation-detail-page/negotiation-action';

/**
 * Botones de acción de la negociación según rol y estado (la visibilidad es comodidad; el backend decide).
 * Componente de presentación: emite la acción pedida.
 */
@Component({
  selector: 'app-negotiation-actions',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiation-actions.html',
  styleUrl: './negotiation-actions.css',
})
export class NegotiationActions {
  readonly canCancel = input(false);
  readonly canOperate = input(false);
  readonly busy = input(false);
  readonly requested = output<NegotiationAction>();
}