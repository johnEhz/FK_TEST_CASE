import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { NegotiationItem, Totals } from '../../../../core/api/models';
import { InvoiceCodePipe } from '../../../../shared/pipes/invoice-code-pipe';
import { RatePercentPipe } from '../../../../shared/pipes/rate-percent-pipe';

/**
 * Desglose por factura y totales de una negociación. Componente de presentación: recibe los
 * valores del backend y solo los formatea (CurrencyPipe USD, ratePercent). No calcula dinero.
 */
@Component({
  selector: 'app-items-table',
  imports: [CurrencyPipe, InvoiceCodePipe, RatePercentPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './items-table.html',
  styleUrl: './items-table.css',
})
export class ItemsTable {
  readonly items = input.required<NegotiationItem[]>();
  readonly totals = input.required<Totals>();
  readonly label = input('Desglose por factura');
  /** La cotización muestra los totales en su propio panel; el detalle de la negociación los deja en la tabla. */
  readonly showTotals = input(true);
}
