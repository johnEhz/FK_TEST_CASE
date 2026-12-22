import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { NegotiationStatus } from '../../../../core/api/models';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';

/** Filtro por estado. Componente de presentación: emite el valor elegido ('' = todos). */
@Component({
  selector: 'app-negotiations-filter',
  imports: [NegotiationStatusPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiations-filter.html',
  styleUrl: './negotiations-filter.css',
})
export class NegotiationsFilter {
  readonly statuses = input.required<NegotiationStatus[]>();
  readonly status = input<NegotiationStatus | null>(null);
  readonly changed = output<string>();
}