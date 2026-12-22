import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { Totals } from '../../../../core/api/models';

/** Totales de la cotización tal como los entrega el backend. Solo los formatea: no suma ni redondea. */
@Component({
  selector: 'app-quote-totals',
  imports: [CurrencyPipe],
  templateUrl: './quote-totals.html',
  styleUrl: './quote-totals.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class QuoteTotals {
  readonly totals = input.required<Totals>();
}
