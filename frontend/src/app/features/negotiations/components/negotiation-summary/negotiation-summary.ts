import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { NegotiationDetail } from '../../../../core/api/models';
import { Icon } from '../../../../shared/components/icon/icon';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';

/**
 * Resumen de la negociación: estado, referencia de pago, aviso de pago sin confirmar y estado del sondeo.
 * Componente de presentación: emite `reload` cuando el usuario pide actualizar a mano.
 */
@Component({
  selector: 'app-negotiation-summary',
  imports: [NegotiationStatusPipe, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiation-summary.html',
  styleUrl: './negotiation-summary.css',
})
export class NegotiationSummary {
  readonly detail = input.required<NegotiationDetail>();
  readonly pollingStopped = input(false);
  readonly isFinal = input(false);
  readonly loading = input(false);
  readonly reload = output<void>();
}