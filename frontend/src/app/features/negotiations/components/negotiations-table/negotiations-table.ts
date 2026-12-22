import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';

import { NegotiationPage } from '../../../../core/api/models';
import { BusinessDatePipe } from '../../../../shared/pipes/business-date-pipe';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';

/**
 * Tabla de negociaciones con paginación (RF-05, RF-08). Componente de presentación: muestra los
 * valores del backend y emite el número de página pedido.
 */
@Component({
  selector: 'app-negotiations-table',
  imports: [CurrencyPipe, RouterLink, BusinessDatePipe, NegotiationStatusPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiations-table.html',
  styleUrl: './negotiations-table.css',
})
export class NegotiationsTable {
  readonly data = input.required<NegotiationPage>();
  readonly isOperator = input(false);
  readonly loading = input(false);
  readonly pageChange = output<number>();
}