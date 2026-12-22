import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { CreditView } from '../../../core/api/models';
import { AmountOrTextPipe } from '../../pipes/amount-or-text-pipe';

/**
 * Cupo tal como lo entrega GET /api/v1/credit (RF-F6, SUP-10). No calcula nada:
 * solo formatea los textos decimales del backend con CurrencyPipe USD.
 */
@Component({
  selector: 'app-credit-panel',
  imports: [CurrencyPipe, AmountOrTextPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './credit-panel.html',
  styleUrl: './credit-panel.css',
})
export class CreditPanel {
  readonly credit = input.required<CreditView>();
}
