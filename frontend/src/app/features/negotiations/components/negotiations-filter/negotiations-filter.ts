import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

import { NegotiationStatus } from '../../../../core/api/models';
import { SelectField, SelectOption } from '../../../../shared/components/select-field/select-field';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';
import { statusTone } from '../../../../shared/utils/status-tone';

/** Filtro por estado. Componente de presentación: emite el valor elegido ('' = todos). */
@Component({
  selector: 'app-negotiations-filter',
  imports: [SelectField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiations-filter.html',
  styleUrl: './negotiations-filter.css',
})
export class NegotiationsFilter {
  readonly statuses = input.required<NegotiationStatus[]>();
  readonly status = input<NegotiationStatus | null>(null);
  readonly changed = output<string>();

  readonly options = computed<SelectOption[]>(() => {
    const label = new NegotiationStatusPipe();
    return [{ value: '', label: 'Todos' }, ...this.statuses().map((s) => ({ value: s, label: label.transform(s), tone: statusTone(s) }))];
  });
}
