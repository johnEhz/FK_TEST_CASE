import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

import { SelectField, SelectOption } from '../select-field/select-field';

export const PAGE_SIZES = [10, 20, 50];

/**
 * Paginador: anterior/siguiente, página actual, total y tamaño de página. Presentación pura:
 * muestra lo que devuelve el backend (meta.page, pageSize, totalItems, totalPages) y emite lo pedido.
 */
@Component({
  selector: 'app-paginator',
  imports: [SelectField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './paginator.html',
  styleUrl: './paginator.css',
})
export class Paginator {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalItems = input.required<number>();
  readonly totalPages = input.required<number>();
  readonly loading = input(false);
  /** Nombre del elemento en plural, para el resumen ("facturas"). */
  readonly noun = input('resultados');
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  readonly sizeOptions = computed<SelectOption[]>(() => {
    const sizes = PAGE_SIZES.includes(this.pageSize()) ? PAGE_SIZES : [...PAGE_SIZES, this.pageSize()].sort((a, b) => a - b);
    return sizes.map((s) => ({ value: String(s), label: String(s) }));
  });

  onSize(value: string): void {
    const n = Number(value);
    if (Number.isInteger(n) && n !== this.pageSize()) this.pageSizeChange.emit(n);
  }
}
