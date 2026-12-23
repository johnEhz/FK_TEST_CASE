import { Pipe, PipeTransform } from '@angular/core';

/** Código corto de una factura para la insignia cuadrada: "INV-012" se muestra como "012". Solo da formato al id. */
@Pipe({ name: 'invoiceCode' })
export class InvoiceCodePipe implements PipeTransform {
  transform(id: string | null | undefined): string {
    if (!id) return '';
    const digits = /(\d{1,3})\D*$/.exec(id);
    return digits ? digits[1].padStart(3, '0') : id.slice(-3);
  }
}
