import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';

import { Invoice, InvoiceSelectionSummary } from '../../../../core/api/models';
import { Icon } from '../../../../shared/components/icon/icon';
import { Spinner } from '../../../../shared/components/spinner/spinner';
import { InvoiceCodePipe } from '../../../../shared/pipes/invoice-code-pipe';

/**
 * Panel "Elegidas (N)". Escritorio: columna fija a la derecha. Móvil: hoja que sube desde abajo con un botón.
 * Muestra la cantidad y los valores por factura de la API. El "Valor total" solo aparece si el backend
 * entrega el resumen; este componente no suma montos.
 */
@Component({
  selector: 'app-selection-panel',
  imports: [CurrencyPipe, Icon, InvoiceCodePipe, Spinner],
  templateUrl: './selection-panel.html',
  styleUrl: './selection-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SelectionPanel {
  readonly invoices = input.required<readonly Invoice[]>();
  /** Resumen del backend (valor total). Nulo mientras no exista o no haya llegado. */
  readonly summary = input<InvoiceSelectionSummary | null>(null);
  readonly busy = input(false);
  readonly remove = output<string>();
  readonly clear = output<void>();
  readonly simulate = output<void>();

  /** Hoja abierta en móvil. En escritorio el panel siempre se ve. */
  readonly open = signal(false);

  toggle(): void {
    this.open.update((v) => !v);
  }
}
