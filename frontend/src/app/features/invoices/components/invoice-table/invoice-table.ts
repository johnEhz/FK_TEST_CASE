import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

import { Invoice } from '../../../../core/api/models';
import { Tooltip } from '../../../../shared/components/tooltip/tooltip';
import { IneligibleReasonPipe } from '../../../../shared/pipes/ineligible-reason-pipe';
import { InvoiceBadgePipe } from '../../../../shared/pipes/invoice-badge-pipe';
import { InvoiceStatusPipe } from '../../../../shared/pipes/invoice-status-pipe';
import { TermPipe } from '../../../../shared/pipes/term-pipe';

/**
 * Tabla de facturas con casillas (RF-F2). Componente de presentación: muestra lo que entrega el
 * backend y emite el id de la factura al marcarla; la página decide qué hacer con la selección.
 */
@Component({
  selector: 'app-invoice-table',
  imports: [CurrencyPipe, IneligibleReasonPipe, InvoiceBadgePipe, InvoiceStatusPipe, TermPipe, Tooltip],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invoice-table.html',
  styleUrl: './invoice-table.css',
})
export class InvoiceTable {
  readonly invoices = input.required<Invoice[]>();
  readonly selected = input.required<ReadonlySet<string>>();
  readonly limitReached = input(false);
  readonly toggled = output<string>();
  /** Casilla de la cabecera: `true` pide marcar todas las elegibles de la página; `false`, desmarcarlas. */
  readonly selectAll = output<boolean>();

  /** Solo ids: cuántas filas de esta página se pueden marcar. No suma dinero. */
  readonly eligibleCount = computed(() => this.invoices().filter((i) => i.displayStatus === 'ELIGIBLE').length);
  private readonly pickedCount = computed(
    () => this.invoices().filter((i) => i.displayStatus === 'ELIGIBLE' && this.selected().has(i.id)).length,
  );
  readonly allSelected = computed(() => this.eligibleCount() > 0 && this.pickedCount() === this.eligibleCount());
  readonly someSelected = computed(() => this.pickedCount() > 0 && !this.allSelected());

  /** La fila se puede marcar: es elegible y no se alcanzó el máximo (salvo para desmarcar). */
  canToggle(inv: Invoice): boolean {
    return inv.displayStatus === 'ELIGIBLE' && (!this.limitReached() || this.isSelected(inv.id));
  }

  /** Un clic en la fila marca o desmarca. Enlaces, botones, la casilla y el tooltip conservan su propio efecto. */
  onRowClick(event: MouseEvent, inv: Invoice): void {
    if (!this.canToggle(inv)) return;
    if ((event.target as HTMLElement).closest('a, button, input, label, app-tooltip')) return;
    this.toggled.emit(inv.id);
  }

  /** Enter o Espacio sobre la fila enfocada (no sobre un control interno). */
  onRowKey(event: KeyboardEvent, inv: Invoice): void {
    if (event.target !== event.currentTarget || !this.canToggle(inv)) return;
    if (event.key !== 'Enter' && event.key !== ' ') return;
    event.preventDefault();
    this.toggled.emit(inv.id);
  }

  /** El motivo se ofrece cuando no es elegible. En una negociada el estado ya lo explica y un motivo de vencida contradiría la insignia. */
  showReasons(inv: Invoice): boolean {
    return inv.displayStatus !== 'ELIGIBLE' && inv.displayStatus !== 'NEGOTIATED' && inv.ineligibleReasons.length > 0;
  }

  isSelected(id: string): boolean {
    return this.selected().has(id);
  }
}