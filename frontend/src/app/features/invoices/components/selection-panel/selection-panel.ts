import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';

import { hasShortfall } from '../../../../core/api/credit-shortfall';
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
  /** El resumen de la selección actual aún no llegó: Simular espera. */
  readonly summaryLoading = input(false);
  readonly busy = input(false);
  /** El backend dice que el cupo no alcanza para lo elegido (ADR-028). */
  readonly short = computed(() => {
    const ci = this.summary()?.creditImpact;
    return !!ci && hasShortfall(ci);
  });
  readonly remove = output<string>();
  readonly clear = output<void>();
  readonly simulate = output<void>();

  /** Hoja abierta en móvil. En escritorio el panel siempre se ve. */
  readonly open = signal(false);

  toggle(): void {
    this.open.update((v) => !v);
  }
}
