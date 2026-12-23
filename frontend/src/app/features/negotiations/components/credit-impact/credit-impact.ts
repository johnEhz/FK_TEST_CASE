import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { hasShortfall, limitingProjection } from '../../../../core/api/credit-shortfall';
import { CreditImpact } from '../../../../core/api/models';
import { Tooltip } from '../../../../shared/components/tooltip/tooltip';

/**
 * Impacto en el cupo de la cotización (ADR-024, ADR-028). Solo lectura: los saldos y el faltante los calcula el backend
 * y aquí no se suma ni se resta nada. Los anchos de la barra son los valores de la API usados como flex-grow.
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
  readonly short = computed(() => hasShortfall(this.impact()));
  /** Cupo que limita, para la barra y la indicación "quite facturas hasta llegar a". */
  readonly limiting = computed(() => limitingProjection(this.impact()));

  /** Ancho relativo de un tramo: el valor de la API como número, sin sumar nada. */
  grow(value: string): number {
    const n = Number(value);
    return Number.isFinite(n) && n > 0 ? n : 0;
  }
}
