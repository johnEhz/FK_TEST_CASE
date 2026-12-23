import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { InvoiceDisplayStatus } from '../../../../core/api/models';
import { SelectField, SelectOption } from '../../../../shared/components/select-field/select-field';
import { displayStatusLabel } from '../../../../shared/pipes/invoice-badge-pipe';
import { statusTone } from '../../../../shared/utils/status-tone';

/** Valores de `status` que acepta GET /invoices (ADR-024): los de `displayStatus`. */
export const INVOICE_STATUSES: InvoiceDisplayStatus[] = ['ELIGIBLE', 'NOT_ELIGIBLE', 'PAST_DUE', 'RESERVED', 'NEGOTIATED', 'BLOCKED'];

const OPTIONS: SelectOption[] = [
  { value: '', label: 'Todas' },
  ...INVOICE_STATUSES.map((s) => ({ value: s, label: displayStatusLabel(s), tone: statusTone(s) })),
];

/** Filtro de facturas por estado visible (ADR-024). Presentación pura: emite lo elegido ('' = todas). */
@Component({
  selector: 'app-invoices-filter',
  imports: [SelectField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invoices-filter.html',
  styleUrl: './invoices-filter.css',
})
export class InvoicesFilter {
  readonly status = input<InvoiceDisplayStatus | null>(null);
  readonly statusChange = output<string>();

  readonly options = OPTIONS;
}
