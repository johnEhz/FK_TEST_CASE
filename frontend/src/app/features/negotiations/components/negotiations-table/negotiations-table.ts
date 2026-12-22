import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { NegotiationSummary } from '../../../../core/api/models';
import { BusinessDatePipe } from '../../../../shared/pipes/business-date-pipe';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';

/**
 * Tabla de negociaciones (RF-05, RF-08). Componente de presentación: muestra los valores del backend.
 * La paginación vive en `app-paginator`, en la página.
 */
@Component({
  selector: 'app-negotiations-table',
  imports: [CurrencyPipe, RouterLink, BusinessDatePipe, NegotiationStatusPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiations-table.html',
  styleUrl: './negotiations-table.css',
})
export class NegotiationsTable {
  readonly items = input.required<NegotiationSummary[]>();
  readonly isOperator = input(false);
}
