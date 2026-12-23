import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { Invoice } from '../../../../core/api/models';

/**
 * Bandeja de facturas elegidas: id, vencimiento y valor tal como los entrega la API, con × para quitar cada una.
 * Solo muestra el número de facturas; no suma montos.
 */
@Component({
  selector: 'app-selection-tray',
  imports: [CurrencyPipe],
  templateUrl: './selection-tray.html',
  styleUrl: './selection-tray.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SelectionTray {
  readonly invoices = input.required<readonly Invoice[]>();
  readonly remove = output<string>();
  readonly clear = output<void>();
}