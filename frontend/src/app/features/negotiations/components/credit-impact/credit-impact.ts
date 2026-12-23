import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { CreditImpact } from '../../../../core/api/models';
import { Tooltip } from '../../../../shared/components/tooltip/tooltip';

/**
 * Impacto en el cupo de la cotización (ADR-024). Solo lectura: los saldos los calcula el backend y aquí
 * no se suma ni se resta nada. Presentación pura.
 */
@Component({
  selector: 'app-credit-impact',
  imports: [CurrencyPipe, Tooltip],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './credit-impact.html',
  styleUrl: './credit-impact.css',
})
export class CreditImpactView {
  readonly impact = input.required<CreditImpact>();
}
