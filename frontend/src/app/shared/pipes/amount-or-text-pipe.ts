import { CurrencyPipe } from '@angular/common';
import { LOCALE_ID, Pipe, PipeTransform, inject } from '@angular/core';

/**
 * Monto del backend en USD, o un texto por defecto cuando no hay valor (por ejemplo "Sin límite").
 * Solo da formato: no calcula ni redondea dinero.
 */
@Pipe({ name: 'amountOrText' })
export class AmountOrTextPipe implements PipeTransform {
  private readonly currency = new CurrencyPipe(inject(LOCALE_ID));

  transform(value: string | null | undefined, fallback = '-'): string {
    return (value ? this.currency.transform(value, 'USD') : null) ?? fallback;
  }
}
