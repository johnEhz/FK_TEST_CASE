import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { Invoice } from '../../../../core/api/models';
import { Tooltip } from '../../../../shared/components/tooltip/tooltip';
import { IneligibleReasonPipe } from '../../../../shared/pipes/ineligible-reason-pipe';
import { InvoiceBadgePipe } from '../../../../shared/pipes/invoice-badge-pipe';
import { InvoiceStatusPipe } from '../../../../shared/pipes/invoice-status-pipe';
import { TermPipe } from '../../../../shared/pipes/term-pipe';

/**
 * Tabla de facturas con casillas (RF-F2). Componente de presentación: muestra lo que entrega el
 * backend y emite el id de la factura al marcarla; la página decide qué hacer con la selección.
 */
@Component({
  selector: 'app-invoice-table',
  imports: [CurrencyPipe, IneligibleReasonPipe, InvoiceBadgePipe, InvoiceStatusPipe, TermPipe, Tooltip],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invoice-table.html',
  styleUrl: './invoice-table.css',
})
export class InvoiceTable {
  readonly invoices = input.required<Invoice[]>();
  readonly selected = input.required<ReadonlySet<string>>();
  readonly limitReached = input(false);
  readonly toggled = output<string>();

  /** El motivo se ofrece cuando no es elegible. En una negociada el estado ya lo explica y un motivo de vencida contradiría la insignia. */
  showReasons(inv: Invoice): boolean {
    return inv.displayStatus !== 'ELIGIBLE' && inv.displayStatus !== 'NEGOTIATED' && inv.ineligibleReasons.length > 0;
  }

  isSelected(id: string): boolean {
    return this.selected().has(id);
  }
}