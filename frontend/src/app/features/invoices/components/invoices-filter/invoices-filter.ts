import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { InvoiceStatus } from '../../../../core/api/models';
import { SelectField, SelectOption } from '../../../../shared/components/select-field/select-field';
import { InvoiceStatusPipe } from '../../../../shared/pipes/invoice-status-pipe';
import { statusTone } from '../../../../shared/utils/status-tone';

export const INVOICE_STATUSES: InvoiceStatus[] = ['AVAILABLE', 'RESERVED', 'NEGOTIATED', 'BLOCKED'];

const label = new InvoiceStatusPipe();
const OPTIONS: SelectOption[] = [
  { value: '', label: 'Todas' },
  ...INVOICE_STATUSES.map((s) => ({ value: s, label: label.transform(s), tone: statusTone(s) })),
];

/** Filtro de facturas: estado y "Solo elegibles". Presentación pura: emite lo elegido ('' = todas). */
@Component({
  selector: 'app-invoices-filter',
  imports: [SelectField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invoices-filter.html',
  styleUrl: './invoices-filter.css',
})
export class InvoicesFilter {
  readonly status = input<InvoiceStatus | null>(null);
  readonly eligibleOnly = input(false);
  readonly statusChange = output<string>();
  readonly eligibleChange = output<boolean>();

  readonly options = OPTIONS;
}
