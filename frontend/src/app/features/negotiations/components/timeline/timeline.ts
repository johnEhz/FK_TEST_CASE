import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { TimelineEvent } from '../../../../core/api/models';
import { BusinessDatePipe } from '../../../../shared/pipes/business-date-pipe';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';
import { TimelineEventTypePipe } from '../../../../shared/pipes/timeline-event-type-pipe';

/**
 * Línea de tiempo de una negociación (RF-F5, RF-04). Componente de presentación: recibe los eventos
 * del backend en orden cronológico y los muestra. La ambigüedad de pago se marca con texto, no solo con color.
 */
@Component({
  selector: 'app-timeline',
  imports: [CurrencyPipe, BusinessDatePipe, NegotiationStatusPipe, TimelineEventTypePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './timeline.html',
  styleUrl: './timeline.css',
})
export class Timeline {
  readonly events = input.required<TimelineEvent[]>();

  isAmbiguity(ev: TimelineEvent): boolean {
    return ev.type === 'AMBIGUITY_DETECTED' || ev.type === 'AMBIGUITY_RESOLVED';
  }
}
