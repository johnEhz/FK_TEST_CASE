import { formatPercent } from '@angular/common';
import { LOCALE_ID, Pipe, PipeTransform, inject } from '@angular/core';

/**
 * Tasa en fracción decimal ("0.1050") a porcentaje para mostrar ("10.50%"). Solo da formato:
 * la tasa viene del backend y no se usa en ningún cálculo.
 */
@Pipe({ name: 'ratePercent' })
export class RatePercentPipe implements PipeTransform {
  private readonly locale = inject(LOCALE_ID);

  transform(value: string | number | null | undefined, digits = '1.2-2'): string {
    if (value === null || value === undefined || value === '') return '';
    const n = Number(value);
    return Number.isFinite(n) ? formatPercent(n, this.locale, digits) : String(value);
  }
}
